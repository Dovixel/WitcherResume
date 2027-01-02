// Witcher Resume - everything that belongs to one program: its processes and all of its windows.

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace WitcherResume
{
    class Member
    {
        public int Pid;
        public long StartTicks;
        public bool Muted;          // silenced by us, so only these get their sound back
    }

    enum Stowed
    {
        Minimized,                  // minimized by us: restore it
        AlreadyMinimized,           // the user had it minimized: only its taskbar button comes back
        Hidden                      // loose palette, no taskbar button: hidden by us
    }

    class WindowRef
    {
        public IntPtr Handle;
        public Stowed How;
        public bool HasButton;      // has a taskbar button
    }

    // ------------------------------------------------------------------ processes of a program

    static class ProgramGroup
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PROCESSENTRY32
        {
            public int dwSize;
            public int cntUsage;
            public int th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public int th32ModuleID;
            public int cntThreads;
            public int th32ParentProcessID;
            public int pcPriClassBase;
            public int dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
        }

        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, int pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool Process32First(IntPtr snapshot, ref PROCESSENTRY32 entry);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Process32Next(IntPtr snapshot, ref PROCESSENTRY32 entry);
        [DllImport("kernel32.dll")] static extern bool ProcessIdToSessionId(int pid, out int session);

        // One executable that runs unrelated programs: two of them are not "the same program".
        static readonly string[] SharedHosts = { "java", "javaw", "python", "pythonw", "py", "pyw", "node", "electron", "dotnet", "wine" };

        // Subfolders where launchers install other programs: suspending the launcher must not freeze its games.
        static readonly string[] Libraries = { "steamapps\\", "games\\" };

        // pid first, then every other process of the same program: same executable, plus its helper processes.
        public static List<int> Find(int pid)
        {
            List<int> found = new List<int> { pid };
            string root = Processes.ImagePath(pid);
            if (root == null) return found;
            int session;
            ProcessIdToSessionId(pid, out session);

            Dictionary<int, int> parents = Parents();
            Dictionary<int, string> paths = new Dictionary<int, string>();
            foreach (int other in parents.Keys)
            {
                int s;
                if (other <= 4 || other == pid || !ProcessIdToSessionId(other, out s) || s != session) continue;
                string path = Processes.ImagePath(other);
                if (path != null) paths[other] = path;
            }

            HashSet<int> set = new HashSet<int> { pid };
            if (Array.IndexOf(SharedHosts, Path.GetFileNameWithoutExtension(root).ToLowerInvariant()) < 0)
                foreach (KeyValuePair<int, string> p in paths)
                    if (string.Equals(p.Value, root, StringComparison.OrdinalIgnoreCase) && Processes.Refusal(p.Key) == null && set.Add(p.Key))
                        found.Add(p.Key);

            for (bool grew = true; grew; )
            {
                grew = false;
                foreach (KeyValuePair<int, string> p in paths)
                {
                    int parent = parents[p.Key];
                    if (set.Contains(p.Key) || !set.Contains(parent) || !IsHelper(root, p.Value)) continue;
                    // A parent id can be reused by a later, unrelated process.
                    if (Processes.StartTicks(p.Key) < Processes.StartTicks(parent) || Processes.Refusal(p.Key) != null) continue;
                    set.Add(p.Key);
                    found.Add(p.Key);
                    grew = true;
                }
            }
            return found;
        }

        // A child process counts as part of the program if it lives in the program's own folder (or is its embedded web view).
        public static bool IsHelper(string root, string child)
        {
            if (string.Equals(Path.GetFileName(child), "msedgewebview2.exe", StringComparison.OrdinalIgnoreCase)) return true;
            string folder = Path.GetDirectoryName(root).TrimEnd('\\') + "\\";
            if (!child.StartsWith(folder, StringComparison.OrdinalIgnoreCase)) return false;
            string inside = child.Substring(folder.Length);
            foreach (string library in Libraries) if (inside.StartsWith(library, StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        static Dictionary<int, int> Parents()
        {
            Dictionary<int, int> parents = new Dictionary<int, int>();
            IntPtr snapshot = CreateToolhelp32Snapshot(2 /*TH32CS_SNAPPROCESS*/, 0);
            if (snapshot == new IntPtr(-1)) return parents;
            try
            {
                PROCESSENTRY32 e = new PROCESSENTRY32();
                e.dwSize = Marshal.SizeOf(typeof(PROCESSENTRY32));
                for (bool more = Process32First(snapshot, ref e); more; more = Process32Next(snapshot, ref e))
                    parents[e.th32ProcessID] = e.th32ParentProcessID;
            }
            finally { Native.CloseHandle(snapshot); }
            return parents;
        }
    }

    // ------------------------------------------------------------------ windows of a program

    static class ProgramWindows
    {
        delegate bool EnumProc(IntPtr hwnd, IntPtr data);

        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, IntPtr data);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd, uint command);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);

        const int WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000, WS_EX_NOACTIVATE = 0x08000000;

        static IntPtr Owner(IntPtr hwnd) { return GetWindow(hwnd, 4 /*GW_OWNER*/); }

        static bool HasButton(IntPtr hwnd)
        {
            int ex = GetWindowLong(hwnd, -20 /*GWL_EXSTYLE*/);
            if ((ex & WS_EX_APPWINDOW) != 0) return true;
            return Owner(hwnd) == IntPtr.Zero && (ex & (WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE)) == 0;
        }

        // Visible top-level windows of these processes, front to back.
        static List<IntPtr> Visible(ICollection<int> pids)
        {
            List<IntPtr> list = new List<IntPtr>();
            EnumWindows(delegate(IntPtr hwnd, IntPtr data)
            {
                int pid, cloaked;
                Native.GetWindowThreadProcessId(hwnd, out pid);
                if (!pids.Contains(pid) || !IsWindowVisible(hwnd)) return true;
                // 1 = the program itself keeps it invisible; windows on another virtual desktop (2) do count.
                if (DwmGetWindowAttribute(hwnd, 14 /*DWMWA_CLOAKED*/, out cloaked, 4) == 0 && (cloaked & 1) != 0) return true;
                list.Add(hwnd);
                return true;
            }, IntPtr.Zero);
            return list;
        }

        public static int CountButtons(ICollection<int> pids)
        {
            int n = 0;
            foreach (IntPtr hwnd in Visible(pids)) if (HasButton(hwnd)) n++;
            return n;
        }

        // Takes every window of the program off the screen and remembers how to bring it back.
        // Call it again before freezing: it catches windows that appeared in the meantime.
        // Returns true if it had to ask something, so the program needs a moment to do it.
        public static bool Stow(ICollection<int> pids, IntPtr front, List<WindowRef> stowed)
        {
            bool asked = false;
            List<IntPtr> visible = Visible(pids);
            foreach (IntPtr hwnd in visible)
            {
                if (!HasButton(hwnd) && !(hwnd == front && Owner(hwnd) == IntPtr.Zero)) continue;
                if (stowed.Exists(w => w.Handle == hwnd)) continue;
                bool iconic = IsIconic(hwnd);
                stowed.Add(new WindowRef { Handle = hwnd, How = iconic ? Stowed.AlreadyMinimized : Stowed.Minimized, HasButton = true });
                if (iconic) continue;
                Native.ShowWindowAsync(hwnd, Native.SW_MINIMIZE);
                asked = true;
            }
            foreach (IntPtr hwnd in visible)
            {
                // Windows hides dialogs together with the minimized window that owns them; loose palettes are on their own.
                if (HasButton(hwnd) || IsIconic(hwnd) || OwnerStowed(hwnd, stowed)) continue;
                if (IsEmpty(hwnd) || stowed.Exists(w => w.Handle == hwnd)) continue;
                stowed.Add(new WindowRef { Handle = hwnd, How = Stowed.Hidden });
                Native.ShowWindowAsync(hwnd, Native.SW_HIDE);
                asked = true;
            }
            return asked;
        }

        // After the freeze: a program that was busy never got to obey, and its windows are still on the screen.
        // SW_FORCEMINIMIZE is made for windows whose program is not responding.
        public static void ForceAway(ICollection<int> pids, List<WindowRef> stowed)
        {
            foreach (IntPtr hwnd in Visible(pids))
            {
                if (IsIconic(hwnd) || IsEmpty(hwnd)) continue;
                WindowRef known = stowed.Find(w => w.Handle == hwnd);
                if (known == null) stowed.Add(new WindowRef { Handle = hwnd, How = Stowed.Minimized, HasButton = HasButton(hwnd) });
                else known.How = Stowed.Minimized;
                ShowWindow(hwnd, 11 /*SW_FORCEMINIMIZE*/);
            }
        }

        static bool IsEmpty(IntPtr hwnd)
        {
            RECT r;
            return !GetWindowRect(hwnd, out r) || r.Right <= r.Left || r.Bottom <= r.Top;
        }

        static bool OwnerStowed(IntPtr hwnd, List<WindowRef> stowed)
        {
            IntPtr owner = Owner(hwnd);
            for (int depth = 0; owner != IntPtr.Zero && depth < 16; depth++)
            {
                if (stowed.Exists(w => w.Handle == owner)) return true;
                owner = Owner(owner);
            }
            return false;
        }

        // Puts the windows back, rear ones first, so they end up stacked as they were.
        public static void Unstow(ICollection<int> pids, IntPtr front, List<WindowRef> stowed)
        {
            List<WindowRef> order = new List<WindowRef>(stowed);
            order.Reverse();
            WindowRef first = order.Find(w => w.Handle == front);
            if (first != null) { order.Remove(first); order.Add(first); }
            foreach (WindowRef w in order)
            {
                if (!BelongsTo(w.Handle, pids)) continue;
                if (w.HasButton) Taskbar.Show(w.Handle);
                if (w.How == Stowed.Minimized) Native.ShowWindowAsync(w.Handle, Native.SW_RESTORE);
                else if (w.How == Stowed.Hidden) Native.ShowWindowAsync(w.Handle, Native.SW_SHOWNA);
            }
        }

        public static bool BelongsTo(IntPtr hwnd, ICollection<int> pids)
        {
            int pid;
            return Native.IsWindow(hwnd) && Native.GetWindowThreadProcessId(hwnd, out pid) != 0 && pids.Contains(pid);
        }
    }
}
