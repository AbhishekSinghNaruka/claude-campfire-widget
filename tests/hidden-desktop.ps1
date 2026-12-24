# Adds [CampfireTools.HiddenDesktop]::Run(commandLine): runs a program on a separate, invisible desktop
# and returns its exit code. Its windows never reach the screen, so tests don't flicker in front of you.
Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace CampfireTools
{
    public static class HiddenDesktop
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Startup
        {
            public int Size;
            public string Reserved, Desktop, Title;
            public int X, Y, Width, Height, Columns, Rows, Fill, Flags;
            public short Show, Reserved2;
            public IntPtr Reserved3, Input, Output, Error;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Started { public IntPtr Process, Thread; public int ProcessId, ThreadId; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, uint flags, uint access, IntPtr security);
        [DllImport("user32.dll")] private static extern bool CloseDesktop(IntPtr desktop);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateProcess(string program, StringBuilder command, IntPtr a, IntPtr b, bool inherit,
            uint flags, IntPtr environment, string folder, ref Startup startup, out Started started);
        [DllImport("kernel32.dll")] private static extern IntPtr GetStdHandle(int which);
        [DllImport("kernel32.dll")] private static extern bool SetHandleInformation(IntPtr handle, uint mask, uint flags);
        [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
        [DllImport("kernel32.dll")] private static extern bool GetExitCodeProcess(IntPtr process, out int code);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

        public static int Run(string commandLine)
        {
            // Its own name each time, so that runs side by side don't share windows.
            string name = "CampfireTests" + Guid.NewGuid().ToString("N");
            IntPtr desktop = CreateDesktop(name, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);   // GENERIC_ALL
            if (desktop == IntPtr.Zero) throw new Win32Exception();
            try
            {
                var startup = new Startup { Desktop = name, Flags = 0x100 };                             // use the handles below
                startup.Size = Marshal.SizeOf(typeof(Startup));
                startup.Input = GetStdHandle(-10);
                startup.Output = GetStdHandle(-11);
                startup.Error = GetStdHandle(-12);
                SetHandleInformation(startup.Output, 1, 1);
                SetHandleInformation(startup.Error, 1, 1);
                Started started;
                if (!CreateProcess(null, new StringBuilder(commandLine), IntPtr.Zero, IntPtr.Zero, true, 0, IntPtr.Zero,
                    null, ref startup, out started)) throw new Win32Exception();
                WaitForSingleObject(started.Process, 0xFFFFFFFF);
                int code;
                GetExitCodeProcess(started.Process, out code);
                CloseHandle(started.Thread);
                CloseHandle(started.Process);
                return code;
            }
            finally { CloseDesktop(desktop); }
        }
    }
}
'@
