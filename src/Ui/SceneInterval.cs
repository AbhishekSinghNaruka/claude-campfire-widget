// The small window behind the menu's "Other...": change every so many hours or days. It is the only place where
// something is typed. Shown without a modal loop, so the widget carries on; its keys are therefore handled here.

using System;
using System.Windows.Forms;
using Drawing = System.Drawing;

namespace Campfire
{
    internal sealed class SceneInterval : IDisposable
    {
        private const int MaxDays = SceneTimer.MaxHours / 24;

        private readonly Action<int> chosen;           // given hours
        private Form window;                           // null while closed
        private NumericUpDown number;
        private ComboBox unit;
        private Button cancel;

        public SceneInterval(Action<int> chosen)
        {
            if (chosen == null) throw new ArgumentNullException("chosen");
            this.chosen = chosen;
        }

        internal Form Window { get { return window; } }
        internal NumericUpDown Number { get { return number; } }
        internal ComboBox Unit { get { return unit; } }
        private bool Days { get { return unit.SelectedIndex == 1; } }

        // near is in real pixels. hours is the present value, 0 when off.
        public void Open(int hours, Drawing.Point near)
        {
            if (window != null)                        // one at a time
            {
                window.Activate();
                return;
            }
            Create(hours);
            Drawing.Rectangle area = Screen.FromPoint(near).WorkingArea;
            window.Show();
            window.Location = SampleMenu.Corner(near, window.Size, area);   // the size is final only now
            window.Activate();
            number.Select();
            number.Select(0, number.Text.Length);
        }

        // Closing also disposes it.
        public void Close()
        {
            if (window != null) window.Close();
        }

        public void Dispose()
        {
            Close();
        }

        internal void Accept()
        {
            if (window == null) return;
            int hours = (int)number.Value * (Days ? 24 : 1);   // Value takes in what was just typed, within limits
            Close();
            chosen(hours);
        }

        private void Create(int hours)
        {
            Application.EnableVisualStyles();
            window = new Form
            {
                Text = "Change scene",
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MinimizeBox = false,
                MaximizeBox = false,
                ShowIcon = false,
                ShowInTaskbar = false,
                TopMost = true,                        // or the widget could cover it
                StartPosition = FormStartPosition.Manual,
                KeyPreview = true,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Font = Drawing.SystemFonts.MessageBoxFont
            };
            int em = window.Font.Height;

            bool days = hours == 0 || hours % 24 == 0; // off starts at one day
            number = new NumericUpDown { Minimum = 1, Maximum = days ? MaxDays : SceneTimer.MaxHours, Width = em * 4 };
            number.Value = hours == 0 ? 1 : days ? hours / 24 : hours;
            unit = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = em * 5 };
            unit.Items.AddRange(new object[] { "hours", "days" });
            unit.SelectedIndex = days ? 1 : 0;
            unit.SelectedIndexChanged += delegate { number.Maximum = Days ? MaxDays : SceneTimer.MaxHours; };

            var ok = new Button { Text = "OK", AutoSize = true };
            cancel = new Button { Text = "Cancel", AutoSize = true };
            ok.Click += delegate { Accept(); };
            cancel.Click += delegate { Close(); };

            var top = Row();
            top.Controls.Add(new Label { Text = "Change every", AutoSize = true, Anchor = AnchorStyles.Left });
            top.Controls.Add(number);
            top.Controls.Add(unit);
            var buttons = Row();
            buttons.Anchor = AnchorStyles.Right;
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            var all = Row();
            all.FlowDirection = FlowDirection.TopDown;
            all.Padding = new Padding(em / 2);
            all.Controls.Add(top);
            all.Controls.Add(buttons);
            window.Controls.Add(all);

            window.KeyDown += Key;
            window.FormClosed += delegate { window = null; };
        }

        private static FlowLayoutPanel Row()
        {
            return new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false };
        }

        // Enter, Escape and Tab. An open list keeps its own keys.
        private void Key(object sender, KeyEventArgs e)
        {
            if (unit.DroppedDown) return;
            if (e.KeyCode == Keys.Enter)
            {
                if (cancel.Focused) Close();
                else Accept();
            }
            else if (e.KeyCode == Keys.Escape) Close();
            else if (e.KeyCode == Keys.Tab) window.SelectNextControl(Focused(window), !e.Shift, true, true, true);
            else return;
            e.Handled = e.SuppressKeyPress = true;
        }

        // The control that has the keyboard, looking inside the rows.
        private static Control Focused(Control from)
        {
            var container = from as ContainerControl;
            if (container != null && !(from is UpDownBase) && container.ActiveControl != null)
                return Focused(container.ActiveControl);
            return from;
        }
    }
}
