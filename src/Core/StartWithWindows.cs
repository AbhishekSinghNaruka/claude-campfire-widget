using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace Campfire
{
    // "Start with Windows": one shortcut in the user's Startup folder, the only thing the widget
    // writes outside its own folder. No registry, scheduled task or service.
    public sealed class StartWithWindows
    {
        private readonly string link;     // null when Windows gives no Startup folder
        private readonly string program;

        public StartWithWindows()
            : this(Environment.GetFolderPath(Environment.SpecialFolder.Startup), Assembly.GetExecutingAssembly().Location)
        {
        }

        internal StartWithWindows(string startupFolder, string program)
        {
            // An empty folder name must not turn into a file in the current folder.
            if (!string.IsNullOrEmpty(startupFolder)) link = Path.Combine(startupFolder, "Claude Campfire.lnk");
            this.program = program;
        }

        public bool IsOn
        {
            get { return string.Equals(Target(), program, StringComparison.OrdinalIgnoreCase); }
        }

        // False when it did not work. The Startup folder is never made here.
        public bool TurnOn()
        {
            if (link == null) return false;
            object shortcut = null;
            try
            {
                shortcut = new ShellLink();
                IShellLinkW settings = (IShellLinkW)shortcut;
                settings.SetPath(program);
                settings.SetWorkingDirectory(Path.GetDirectoryName(program));
                settings.SetDescription("Claude Campfire");
                ((IPersistFile)shortcut).Save(link, true);
                return IsOn;
            }
            catch (Exception) { return false; }
            finally { Release(shortcut); }
        }

        public bool TurnOff()
        {
            if (link == null) return true;
            try
            {
                File.Delete(link);      // does nothing when the file is already gone
                return true;
            }
            catch (DirectoryNotFoundException) { return true; }
            catch (Exception) { return false; }
        }

        // After the owner moves the widget's folder, points the old shortcut to the new place.
        // A shortcut to a program that still exists is left alone, and none is ever added.
        public void Repair()
        {
            string target = Target();
            if (target == null) return;
            try
            {
                if (string.Equals(Path.GetFileName(target), "ClaudeCampfire.exe", StringComparison.OrdinalIgnoreCase)
                    && !File.Exists(target) && File.Exists(program))
                    TurnOn();
            }
            catch (Exception) { }
        }

        // Where the shortcut points, or null when it is missing or unreadable.
        // Nothing here resolves the link, so Windows never searches for a missing target or shows a window.
        private string Target()
        {
            if (link == null) return null;
            object shortcut = null;
            try
            {
                if (!File.Exists(link)) return null;
                shortcut = new ShellLink();
                ((IPersistFile)shortcut).Load(link, 0);     // 0: read only
                StringBuilder path = new StringBuilder(1024);
                ((IShellLinkW)shortcut).GetPath(path, path.Capacity, IntPtr.Zero, 4);   // 4: the path as stored
                return path.ToString();
            }
            catch (Exception) { return null; }
            finally { Release(shortcut); }
        }

        private static void Release(object shortcut)
        {
            if (shortcut != null) Marshal.ReleaseComObject(shortcut);
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink
        {
        }

        // Windows finds a method by its place in the list, so the unused ones stay, without their parameters.
        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int size, IntPtr findData, uint flags);
            void GetIDList();
            void SetIDList();
            void GetDescription();
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string description);
            void GetWorkingDirectory();
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
            void GetArguments();
            void SetArguments();
            void GetHotkey();
            void SetHotkey();
            void GetShowCmd();
            void SetShowCmd();
            void GetIconLocation();
            void SetIconLocation();
            void SetRelativePath();
            void Resolve();
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }

        [ComImport, Guid("0000010b-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPersistFile
        {
            void GetClassID();
            void IsDirty();
            void Load([MarshalAs(UnmanagedType.LPWStr)] string file, uint mode);
            void Save([MarshalAs(UnmanagedType.LPWStr)] string file, [MarshalAs(UnmanagedType.Bool)] bool remember);
        }
    }
}
