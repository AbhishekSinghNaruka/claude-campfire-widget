// Connects the parts that make the live widget: CheckTiming decides when to check, Forecast and Store
// remember, ScreenRules builds the screen. LaptopState tells it about locking, sleep and the battery.

using System;
using System.Globalization;
using System.Threading;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace Campfire
{
    // Lives on the thread that made it. Only the check itself runs on another thread.
    public sealed class LiveNumbers : IDisposable
    {
        private static readonly TimeSpan FiveHourWindow = TimeSpan.FromHours(5);
        private static readonly TimeSpan WeekWindow = TimeSpan.FromDays(7);
        private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan ShortestWait = TimeSpan.FromMilliseconds(200);
        // Windows timers can fire a little early, which would cost a second tick for the same moment.
        private static readonly TimeSpan TimerSlack = TimeSpan.FromMilliseconds(20);
        // Test 3b: how far apart two checks without a window must be. After more than about 4 hours a
        // window that the first one started could already be over, so the second would prove nothing.
        private static readonly TimeSpan TestShortest = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan TestLongest = TimeSpan.FromHours(4);
        // How far ahead the reset of a window that a check just started must be.
        private static readonly TimeSpan NewWindowShortest = TimeSpan.FromMinutes(285);
        private static readonly TimeSpan NewWindowLongest = TimeSpan.FromMinutes(305);
        private static readonly TimeSpan SameWindow = TimeSpan.FromMinutes(2);
        private const int StartsNeeded = 2;

        private readonly Func<CheckResult> check;
        private readonly Store store;
        private readonly Func<DateTime> clockUtc;
        private readonly Dispatcher dispatcher;
        private readonly DispatcherTimer timer;
        private readonly TimingState state = new TimingState();
        private CheckResult last;                      // null until this run's first check has ended
        private ForecastMemory five, week;
        private Reading candidate;                     // test 3b: a check that may have started its window
        private DateTime? countedReset;                // of the last window that counted as started by a check
        private int windowStarts;                      // how many counted
        private bool started, checking, checkAgain, wokeMeanwhile, disposed;

        public event Action Changed;                   // the screen may look different: ask for Model again
        internal event Action CheckEnded;              // after Changed

        public LiveNumbers(Func<CheckResult> check, Store store, Func<DateTime> clockUtc)
        {
            if (check == null) throw new ArgumentNullException("check");
            if (store == null) throw new ArgumentNullException("store");
            if (clockUtc == null) throw new ArgumentNullException("clockUtc");
            this.check = check;
            this.store = store;
            this.clockUtc = clockUtc;
            dispatcher = Dispatcher.CurrentDispatcher;
            timer = new DispatcherTimer();
            timer.Tick += delegate
            {
                Raise(Changed);
                Plan();
            };
        }

        public void Start()
        {
            if (started || disposed) return;
            started = true;
            state.CheckStartsWindow = store.LoadSettings().CheckStartsWindow;
            LastData saved = store.LoadLast(clockUtc());
            if (saved != null)
            {
                state.LastGood = saved.Reading;
                five = saved.Five;
                week = saved.Week;
            }
            Raise(Changed);
            Plan();
        }

        public ScreenModel Model(TimeZoneInfo zone, CultureInfo culture)
        {
            DateTime now = clockUtc();
            Reading reading = state.LastGood;
            // No check comes until Claude is used again, so "Reset due, checking" would be wrong.
            if (state.CheckStartsWindow == true && reading != null && reading.FiveHour != null
                && reading.FiveHour.ResetsAtUtc <= now)
            {
                reading = new Reading
                {
                    TakenAtUtc = reading.TakenAtUtc,
                    Weekly = reading.Weekly,
                    ModelWeekly = reading.ModelWeekly,
                    SignInEndsUtc = reading.SignInEndsUtc
                };
            }
            DateTime? next = checking ? null : CheckTiming.Next(state, now);
            return ScreenRules.Build(last, reading, five, week, now, zone, culture, state.LastCheckUtc, next);
        }

        public void CheckNow()
        {
            DateTime now = clockUtc();
            if (checking || !CheckTiming.MayAsk(state, now)) return;
            state.AskedUtc = AfterLastCheck(now);
            Plan();
        }

        // May be called from any thread.
        public void SignInFinished()
        {
            if (!dispatcher.CheckAccess())
            {
                dispatcher.BeginInvoke(new Action(SignInFinished));
                return;
            }
            // A running check may have begun before the sign-in, so another one follows it.
            if (checking) checkAgain = true;
            else state.LastCheckUtc = null;
            Plan();
        }

        // Locked or asleep. False also means "just woke".
        public void SetPaused(bool paused)
        {
            if (paused == state.Paused) return;
            state.Paused = paused;
            if (!paused)
            {
                state.WokeUtc = AfterLastCheck(clockUtc());
                wokeMeanwhile = checking;
                Raise(Changed);                        // the picture may be hours old
            }
            Plan();
        }

        public void SetOnBattery(bool onBattery)
        {
            if (onBattery == state.OnBattery) return;
            state.OnBattery = onBattery;
            Plan();
        }

        // Doesn't wait for a running check. Its result is dropped.
        public void Dispose()
        {
            disposed = true;
            timer.Stop();
        }

        // Starts a check if one is due, and sets the timer for the next check or the next full minute.
        private void Plan()
        {
            if (!started || disposed) return;
            DateTime now = clockUtc();
            TimeSpan wait = LongestWait - TimeSpan.FromTicks(now.Ticks % LongestWait.Ticks);
            if (!checking)
            {
                DateTime? next = CheckTiming.Next(state, now);
                if (next <= now) StartCheck();
                else if (next - now < wait) wait = next.Value - now;
            }
            wait += TimerSlack;
            if (wait < ShortestWait) wait = ShortestWait;
            if (wait > LongestWait) wait = LongestWait;
            timer.Stop();
            timer.Interval = wait;
            timer.Start();
        }

        private void StartCheck()
        {
            checking = true;
            var thread = new Thread(delegate()
            {
                CheckResult result;
                try { result = check(); }
                catch (Exception) { result = null; }
                dispatcher.BeginInvoke(new Action(delegate { EndCheck(result); }));
            });
            thread.IsBackground = true;
            thread.Start();
        }

        private void EndCheck(CheckResult result)
        {
            if (disposed) return;
            checking = false;
            // An exception, or an Ok without the numbers it promises.
            if (result == null || (result.Outcome == CheckOutcome.Ok && (result.Reading == null || result.Reading.Weekly == null)))
                result = new CheckResult { Outcome = CheckOutcome.Failed };

            DateTime now = clockUtc();
            Reading before = state.LastGood;
            bool lastWasOk = last != null && last.Outcome == CheckOutcome.Ok;
            last = result;
            CheckTiming.Record(state, result, now);
            if (result.Outcome == CheckOutcome.Ok)
            {
                Reading reading = result.Reading;
                five = Forecast.Update(five, reading.FiveHour, reading.TakenAtUtc, FiveHourWindow);
                week = Forecast.Update(week, reading.Weekly, reading.TakenAtUtc, WeekWindow);
                store.SaveLast(new LastData { Reading = reading, Five = five, Week = week });
                TestWindow(before, lastWasOk, reading, now);
            }
            else store.LogError(now, result.Outcome);

            // Sleep probably cut this check off, so waking still asks for one.
            if (wokeMeanwhile && result.Outcome != CheckOutcome.Ok) state.WokeUtc = AfterLastCheck(now);
            if (checkAgain) state.LastCheckUtc = null;
            wokeMeanwhile = checkAgain = false;
            Raise(Changed);
            Raise(CheckEnded);
            Plan();
        }

        // Test 3b (SPEC.md section 14): does a check start a 5-hour window? "No" is final. "Yes" is not:
        // it can still turn out that the owner had started those windows.
        private void TestWindow(Reading before, bool directlyBefore, Reading reading, DateTime now)
        {
            if (state.CheckStartsWindow == false || before == null) return;
            if (!HasWindow(reading))
            {
                candidate = null;
                TimeSpan apart = reading.TakenAtUtc - before.TakenAtUtc;
                if (directlyBefore && !HasWindow(before) && apart >= TestShortest && apart <= TestLongest)
                    Settle(false, now);
            }
            else if (state.CheckStartsWindow == null) CountStart(before, reading, now);
        }

        // A new window counts only if a later check still finds it unused, so that nobody was using Claude.
        private void CountStart(Reading before, Reading reading, DateTime now)
        {
            DateTime reset = reading.FiveHour.ResetsAtUtc.Value;
            bool unused = reading.FiveHour.UsedPercent == 0;
            if (candidate != null && unused && IsSameWindow(candidate.FiveHour.ResetsAtUtc, reset))
            {
                if (reading.TakenAtUtc - candidate.TakenAtUtc < TestShortest) return;   // too early to say
                candidate = null;
                countedReset = reset;
                windowStarts++;
                if (windowStarts >= StartsNeeded) Settle(true, now);
                return;
            }

            TimeSpan ahead = reset - reading.TakenAtUtc;
            bool isNew = !HasWindow(before) || before.FiveHour.ResetsAtUtc <= reading.TakenAtUtc;
            candidate = isNew && unused && ahead >= NewWindowShortest && ahead <= NewWindowLongest
                && !IsSameWindow(countedReset, reset) ? reading : null;
        }

        // Two reports can give slightly different reset times for one window.
        private static bool IsSameWindow(DateTime? a, DateTime b)
        {
            return a != null && (a.Value - b).Duration() < SameWindow;
        }

        private void Settle(bool starts, DateTime now)
        {
            state.CheckStartsWindow = starts;
            store.LogWindowTest(now, starts);
            Settings settings = store.LoadSettings();  // the others may have changed since the start
            settings.CheckStartsWindow = starts;
            store.SaveSettings(settings);
        }

        private static bool HasWindow(Reading reading)
        {
            return reading.FiveHour != null && reading.FiveHour.ResetsAtUtc > reading.TakenAtUtc;
        }

        // CheckTiming ignores a request that is not after the last check, and the clock may have been set back.
        private DateTime AfterLastCheck(DateTime now)
        {
            return state.LastCheckUtc >= now ? state.LastCheckUtc.Value.AddTicks(1) : now;
        }

        private void Raise(Action what)
        {
            if (!disposed && what != null) what();
        }
    }

    // Tells LiveNumbers when the laptop is locked, asleep or on battery.
    internal sealed class LaptopState : IDisposable
    {
        private readonly LiveNumbers numbers;
        private readonly Dispatcher dispatcher;
        private bool locked, asleep;                   // apart: a laptop often wakes up still locked
        private bool disposed;

        public LaptopState(LiveNumbers numbers)
        {
            if (numbers == null) throw new ArgumentNullException("numbers");
            this.numbers = numbers;
            dispatcher = Dispatcher.CurrentDispatcher;
            numbers.SetOnBattery(IsOnBattery());
            SystemEvents.SessionSwitch += SessionSwitched;
            SystemEvents.PowerModeChanged += PowerModeChanged;
        }

        // Windows keeps these handlers, and so this object, until they are removed.
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            SystemEvents.SessionSwitch -= SessionSwitched;
            SystemEvents.PowerModeChanged -= PowerModeChanged;
        }

        internal void Lock() { Set(delegate { locked = true; }); }
        internal void Unlock() { Set(delegate { locked = false; }); }
        internal void Suspend() { Set(delegate { asleep = true; }); }
        internal void Resume() { Set(delegate { asleep = false; }); }
        internal void PowerChanged(bool onBattery) { Post(delegate { numbers.SetOnBattery(onBattery); }); }

        private void Set(Action change)
        {
            Post(delegate
            {
                change();
                numbers.SetPaused(locked || asleep);
            });
        }

        // The events come on another thread.
        private void Post(Action what)
        {
            Action unlessDisposed = delegate { if (!disposed) what(); };
            if (dispatcher.CheckAccess()) unlessDisposed();
            else dispatcher.BeginInvoke(unlessDisposed);
        }

        private void SessionSwitched(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock) Lock();
            else if (e.Reason == SessionSwitchReason.SessionUnlock) Unlock();
        }

        private void PowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend)
            {
                Suspend();
                return;
            }
            PowerChanged(IsOnBattery());               // may also have changed during sleep
            if (e.Mode == PowerModes.Resume) Resume();
        }

        private static bool IsOnBattery()
        {
            return Forms.SystemInformation.PowerStatus.PowerLineStatus == Forms.PowerLineStatus.Offline;
        }
    }
}
