// Witcher Resume 1.1.0 - suspend games in the background and resume them where they were.
// Author: Dovixel. C# 5, .NET Framework 4.x (ships with Windows 10/11).
// Freezes every process of a program with NtSuspendProcess (it stays in RAM, no CPU/GPU work), puts all
// its windows away, mutes its audio sessions so the sound card does not loop the last buffer, and
// restores everything on resume.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Witcher Resume")]
[assembly: System.Reflection.AssemblyProduct("Witcher Resume")]
[assembly: System.Reflection.AssemblyCompany("Dovixel")]
[assembly: System.Reflection.AssemblyVersion("1.1.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.1.0.0")]

namespace WitcherResume
{
    static class Native
    {
        public const uint PROCESS_SUSPEND_RESUME = 0x0800;
        public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        public const int WM_HOTKEY = 0x0312;
        public const int SW_HIDE = 0;
        public const int SW_MINIMIZE = 6;
        public const int SW_SHOWNA = 8;
        public const int SW_RESTORE = 9;
        public const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_WIN = 8, MOD_NOREPEAT = 0x4000;

        [DllImport("ntdll.dll")] public static extern int NtSuspendProcess(IntPtr process);
        [DllImport("ntdll.dll")] public static extern int NtResumeProcess(IntPtr process);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);
        [DllImport("kernel32.dll")] public static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr icon);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        public static int DWMWCP_ROUND = 2;
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        public static extern int SHDefExtractIcon(string path, int index, uint flags, out IntPtr large, out IntPtr small, uint size);
    }

    // ------------------------------------------------------------------ Core Audio (per-process mute)

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumeratorCom { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        void GetCount(out int count);
        void Item(int index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        void Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        void GetAudioSessionControl(IntPtr sessionGuid, int flags, out IntPtr control);
        void GetSimpleAudioVolume(IntPtr sessionGuid, int flags, out IntPtr volume);
        void GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        void GetCount(out int count);
        void GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        void GetState(out int state);
        void GetDisplayName(out IntPtr name);
        void SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid context);
        void GetIconPath(out IntPtr path);
        void SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid context);
        void GetGroupingParam(out Guid grouping);
        void SetGroupingParam(ref Guid grouping, ref Guid context);
        void RegisterAudioSessionNotification(IntPtr client);
        void UnregisterAudioSessionNotification(IntPtr client);
        void GetSessionIdentifier(out IntPtr id);
        void GetSessionInstanceIdentifier(out IntPtr id);
        void GetProcessId(out uint pid);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        void SetMasterVolume(float level, ref Guid context);
        void GetMasterVolume(out float level);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    static class Audio
    {
        static Guid context = new Guid("3E1C43A3-6F2B-4C5D-9D2E-5A0B2F7C9E11");

        // Calls action(volume) for every audio session of these processes on every active output device.
        // Returns the owner of each session it changed.
        static List<int> ForEachSession(ICollection<int> pids, Func<ISimpleAudioVolume, bool> action)
        {
            List<int> touched = new List<int>();
            IMMDeviceEnumerator enumerator = null;
            IMMDeviceCollection devices = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                enumerator.EnumAudioEndpoints(0 /*eRender*/, 1 /*ACTIVE*/, out devices);
                int count;
                devices.GetCount(out count);
                Guid iid = typeof(IAudioSessionManager2).GUID;
                for (int d = 0; d < count; d++)
                {
                    IMMDevice device = null;
                    object managerObj = null;
                    IAudioSessionEnumerator sessions = null;
                    try
                    {
                        devices.Item(d, out device);
                        device.Activate(ref iid, 23 /*CLSCTX_ALL*/, IntPtr.Zero, out managerObj);
                        ((IAudioSessionManager2)managerObj).GetSessionEnumerator(out sessions);
                        int n;
                        sessions.GetCount(out n);
                        for (int i = 0; i < n; i++)
                        {
                            object session = null;
                            try
                            {
                                sessions.GetSession(i, out session);
                                uint owner;
                                ((IAudioSessionControl2)session).GetProcessId(out owner);
                                if (pids.Contains((int)owner) && action((ISimpleAudioVolume)session)) touched.Add((int)owner);
                            }
                            catch (Exception) { }
                            finally { Release(session); }
                        }
                    }
                    catch (Exception) { }
                    finally { Release(sessions); Release(managerObj); Release(device); }
                }
            }
            catch (Exception) { }
            finally { Release(devices); Release(enumerator); }
            return touched;
        }

        static void Release(object o)
        {
            if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o);
        }

        // Mutes the sessions that are currently audible; returns the owner of each one it muted.
        public static List<int> Mute(ICollection<int> pids)
        {
            return ForEachSession(pids, delegate(ISimpleAudioVolume v)
            {
                bool muted;
                v.GetMute(out muted);
                if (muted) return false;
                v.SetMute(true, ref context);
                return true;
            });
        }

        public static List<int> Unmute(ICollection<int> pids)
        {
            return ForEachSession(pids, delegate(ISimpleAudioVolume v)
            {
                bool muted;
                v.GetMute(out muted);
                if (!muted) return false;
                v.SetMute(false, ref context);
                return true;
            });
        }

        public static int CountAllSessions()
        {
            int total = 0;
            ForEachSessionAny(delegate { total++; });
            return total;
        }

        static void ForEachSessionAny(Action counter)
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDeviceCollection devices = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                enumerator.EnumAudioEndpoints(0, 1, out devices);
                int count;
                devices.GetCount(out count);
                Guid iid = typeof(IAudioSessionManager2).GUID;
                for (int d = 0; d < count; d++)
                {
                    IMMDevice device = null; object managerObj = null; IAudioSessionEnumerator sessions = null;
                    try
                    {
                        devices.Item(d, out device);
                        device.Activate(ref iid, 23, IntPtr.Zero, out managerObj);
                        ((IAudioSessionManager2)managerObj).GetSessionEnumerator(out sessions);
                        int n;
                        sessions.GetCount(out n);
                        for (int i = 0; i < n; i++)
                        {
                            object session = null;
                            try
                            {
                                sessions.GetSession(i, out session);
                                uint owner;
                                ((IAudioSessionControl2)session).GetProcessId(out owner);
                                bool m;
                                ((ISimpleAudioVolume)session).GetMute(out m);
                                counter();
                            }
                            finally { Release(session); }
                        }
                    }
                    finally { Release(sessions); Release(managerObj); Release(device); }
                }
            }
            finally { Release(devices); Release(enumerator); }
        }
    }

    // ------------------------------------------------------------------ suspended games

    // One suspended program: all its processes and all its windows, shown as a single tile.
    class Entry
    {
        public int Pid;
        public long StartTicks;
        public string Name;
        public IntPtr Window;       // the one that was in front
        public DateTime Since;
        public readonly List<Member> Members = new List<Member>();
        public readonly List<WindowRef> Windows = new List<WindowRef>();

        public HashSet<int> Pids
        {
            get { HashSet<int> pids = new HashSet<int>(); foreach (Member m in Members) pids.Add(m.Pid); return pids; }
        }

        public int WindowCount
        {
            get { int n = 0; foreach (WindowRef w in Windows) if (w.HasButton) n++; return n; }
        }
    }

    static class Text
    {
        public static readonly bool Es = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es";
        public static string T(string es, string en) { return Es ? es : en; }
        public static string WindowCount(int n) { return string.Format(T("{0} ventanas", "{0} windows"), n); }
    }

    static class Processes
    {
        static readonly string[] Blocked = {
            "explorer", "dwm", "csrss", "winlogon", "lsass", "services", "svchost", "taskmgr", "searchhost",
            "startmenuexperiencehost", "shellexperiencehost", "applicationframehost", "textinputhost", "lockapp",
            "systemsettings", "sihost", "ctfmon", "witcherresume"
        };

        public static string ImagePath(int pid)
        {
            IntPtr h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                StringBuilder sb = new StringBuilder(1024);
                int size = sb.Capacity;
                return Native.QueryFullProcessImageName(h, 0, sb, ref size) ? sb.ToString() : null;
            }
            finally { Native.CloseHandle(h); }
        }

        // Why a process may not be frozen, or null if it may.
        public static string Refusal(int pid)
        {
            if (pid <= 4 || pid == Process.GetCurrentProcess().Id) return Text.T("es un proceso del sistema", "it is a system process");
            string path = ImagePath(pid);
            if (path == null) return Text.T("no hay acceso (¿se ejecuta como administrador?)", "access denied (is it running as administrator?)");
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (path.StartsWith(windows + "\\", StringComparison.OrdinalIgnoreCase)) return Text.T("es un programa de Windows", "it is part of Windows");
            string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            foreach (string b in Blocked) if (name == b) return Text.T("es un proceso protegido", "it is a protected process");
            return null;
        }

        public static bool Signal(int pid, bool suspend)
        {
            IntPtr h = Native.OpenProcess(Native.PROCESS_SUSPEND_RESUME, false, pid);
            if (h == IntPtr.Zero) return false;
            try { return (suspend ? Native.NtSuspendProcess(h) : Native.NtResumeProcess(h)) == 0; }
            finally { Native.CloseHandle(h); }
        }

        // Tells a running process from a later one that got the same id; 0 if it is gone.
        public static long StartTicks(int pid)
        {
            IntPtr h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return 0;
            try
            {
                long creation, exit, kernel, user;
                if (!Native.GetProcessTimes(h, out creation, out exit, out kernel, out user) || exit != 0) return 0;
                return DateTime.FromFileTimeUtc(creation).Ticks;
            }
            finally { Native.CloseHandle(h); }
        }

        public static string DisplayName(int pid)
        {
            try
            {
                using (Process p = Process.GetProcessById(pid))
                {
                    string title = p.MainWindowTitle;
                    if (!string.IsNullOrEmpty(title) && title.Length <= 60) return title;
                    return p.ProcessName;
                }
            }
            catch (Exception) { return "PID " + pid; }
        }
    }

    // ------------------------------------------------------------------ settings

    class Hotkey
    {
        public uint Mods;
        public uint Key;
        public string Label;

        public static Hotkey Parse(string text, string fallback)
        {
            Hotkey h = TryParse(text);
            return h ?? TryParse(fallback);
        }

        static Hotkey TryParse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            Hotkey h = new Hotkey();
            foreach (string raw in text.Split('+'))
            {
                string part = raw.Trim().ToLowerInvariant();
                if (part == "ctrl" || part == "control") h.Mods |= Native.MOD_CONTROL;
                else if (part == "alt") h.Mods |= Native.MOD_ALT;
                else if (part == "shift") h.Mods |= Native.MOD_SHIFT;
                else if (part == "win") h.Mods |= Native.MOD_WIN;
                else
                {
                    Keys k;
                    if (!Enum.TryParse(raw.Trim(), true, out k)) return null;
                    h.Key = (uint)k;
                }
            }
            if (h.Key == 0) return null;
            h.Label = text.Trim();
            return h;
        }
    }

    class Settings
    {
        public Hotkey Toggle, Swap, Panel;
        public int MinimizeDelayMs = 1200;
        public int ResumeDelayMs = 1500;

        public static Settings Defaults()
        {
            Settings s = new Settings();
            s.Toggle = Hotkey.Parse("Ctrl+Alt+F7", "Ctrl+Alt+F7");
            s.Swap = Hotkey.Parse("Ctrl+Alt+F8", "Ctrl+Alt+F8");
            s.Panel = Hotkey.Parse("Ctrl+Alt+F9", "Ctrl+Alt+F9");
            return s;
        }

        public static string Folder { get { return Path.GetDirectoryName(Application.ExecutablePath); } }

        public static Settings Load()
        {
            string path = Path.Combine(Folder, "WitcherResume.ini");
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(path))
            {
                try
                {
                    File.WriteAllText(path,
                        "; Witcher Resume - atajos / hotkeys (Ctrl, Alt, Shift, Win + tecla de System.Windows.Forms.Keys)\r\n" +
                        "; Toggle: suspende el juego en primer plano; desde el escritorio reanuda el ultimo.\r\n" +
                        "; Swap:   suspende el juego actual y reanuda el anterior.\r\n" +
                        "; Panel:  abre el panel de Witcher Resume (juegos suspendidos).\r\n" +
                        "; Tras cambiar algo, cierra y vuelve a abrir Witcher Resume.\r\n" +
                        "Toggle=Ctrl+Alt+F7\r\nSwap=Ctrl+Alt+F8\r\nPanel=Ctrl+Alt+F9\r\n" +
                        "; Milisegundos entre minimizar y congelar (deja al juego soltar la pantalla).\r\nMinimizeDelayMs=1200\r\n" +
                        "; Espera al reanudar (ms): se esperan ademas a que sueltes todas las teclas, para que no lleguen al juego.\r\nResumeDelayMs=1500\r\n");
                }
                catch (Exception) { }
            }
            try
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    string l = line.Trim();
                    if (l.Length == 0 || l.StartsWith(";") || l.StartsWith("#")) continue;
                    int eq = l.IndexOf('=');
                    if (eq > 0) values[l.Substring(0, eq).Trim()] = l.Substring(eq + 1).Trim();
                }
            }
            catch (Exception) { }
            Settings s = new Settings();
            string v;
            s.Toggle = Hotkey.Parse(values.TryGetValue("Toggle", out v) ? v : null, "Ctrl+Alt+F7");
            s.Swap = Hotkey.Parse(values.TryGetValue("Swap", out v) ? v : null, "Ctrl+Alt+F8");
            s.Panel = Hotkey.Parse(values.TryGetValue("Panel", out v) ? v : null, "Ctrl+Alt+F9");
            int ms;
            if (values.TryGetValue("MinimizeDelayMs", out v) && int.TryParse(v, out ms)) s.MinimizeDelayMs = Math.Max(0, Math.Min(10000, ms));
            if (values.TryGetValue("ResumeDelayMs", out v) && int.TryParse(v, out ms)) s.ResumeDelayMs = Math.Max(0, Math.Min(5000, ms));
            return s;
        }
    }

    // ------------------------------------------------------------------ tray application

    class HotkeyWindow : NativeWindow
    {
        public event Action<int> Pressed;
        public HotkeyWindow() { CreateHandle(new CreateParams()); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY && Pressed != null) Pressed(m.WParam.ToInt32());
            base.WndProc(ref m);
        }
    }

    class App : ApplicationContext
    {
        const int HK_TOGGLE = 1, HK_SWAP = 2, HK_PANEL = 3;
        readonly NotifyIcon tray = new NotifyIcon();
        readonly HotkeyWindow hotkeys = new HotkeyWindow();
        readonly List<Entry> suspended = new List<Entry>();   // most recent last
        readonly Settings settings;
        readonly string statePath = Path.Combine(Settings.Folder, "WitcherResume.state");
        bool busy;
        bool closed;
        Dashboard panel;
        ResumeToast toast;
        bool resuming;
        Entry pending;      // windows already put away, not frozen yet

        public int ResumeDelayMs { get { return settings.ResumeDelayMs; } }
        public int MinimizeDelayMs { get { return settings.MinimizeDelayMs; } }

        public List<Entry> Suspended { get { Prune(); return new List<Entry>(suspended); } }

        public App(bool startHidden)
        {
            settings = Settings.Load();
            tray.Icon = MakeIcon();
            tray.Text = "Witcher Resume";
            tray.ContextMenuStrip = new ContextMenuStrip();
            tray.ContextMenuStrip.Opening += delegate { BuildMenu(); };
            tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenPanel(IntPtr.Zero, 0); };
            tray.Visible = true;

            hotkeys.Pressed += OnHotkey;
            string failed = "";
            if (!Native.RegisterHotKey(hotkeys.Handle, HK_TOGGLE, settings.Toggle.Mods | Native.MOD_NOREPEAT, settings.Toggle.Key)) failed += " " + settings.Toggle.Label;
            if (!Native.RegisterHotKey(hotkeys.Handle, HK_SWAP, settings.Swap.Mods | Native.MOD_NOREPEAT, settings.Swap.Key)) failed += " " + settings.Swap.Label;
            if (!Native.RegisterHotKey(hotkeys.Handle, HK_PANEL, settings.Panel.Mods | Native.MOD_NOREPEAT, settings.Panel.Key)) failed += " " + settings.Panel.Label;

            SystemEvents.SessionEnding += delegate { Shutdown(); };
            Application.ApplicationExit += delegate { Shutdown(); };

            int restored = LoadState();
            if (failed.Length > 0)
                Balloon(Text.T("Atajo ocupado por otro programa:", "Hotkey already in use:") + failed + Text.T(". Cámbialo en WitcherResume.ini.", ". Change it in WitcherResume.ini."), ToolTipIcon.Warning);
            else if (restored > 0)
                Balloon(string.Format(Text.T("{0} juego(s) siguen suspendidos de la sesión anterior. Haz clic en el icono para reanudar.",
                    "{0} game(s) are still suspended from the last session. Click the icon to resume."), restored), ToolTipIcon.Info);
            else if (startHidden)
                Balloon(string.Format(Text.T("Listo. {0}: suspender/reanudar · {1}: cambiar · {2}: panel.",
                    "Ready. {0}: suspend/resume · {1}: switch · {2}: panel."), settings.Toggle.Label, settings.Swap.Label, settings.Panel.Label), ToolTipIcon.Info);
            if (!startHidden) OpenPanel(IntPtr.Zero, 0);
        }

        void OpenPanel(IntPtr prevHwnd, int prevPid)
        {
            if (closed) return;
            if (panel == null) panel = new Dashboard(this, settings);
            panel.ShowPanel(prevHwnd, prevPid);
        }

        public void ResumeFromPanel(Entry e) { if (suspended.Contains(e)) Resume(e); }
        public void SuspendFromPanel(IntPtr hwnd, int pid) { if (!busy && Find(pid) == null && Processes.Refusal(pid) == null) Suspend(hwnd, pid, null); }
        public void QaClickPlay(string screenshot) { OpenPanel(IntPtr.Zero, 0); panel.QaClickPlay(screenshot); }
        public void ResumeAllFromPanel() { ResumeSoon(new List<Entry>(suspended)); }
        public void ResumeEverythingNow() { ResumeAll(); }
        public void Quit() { Shutdown(); ExitThread(); }

        // Ink raven icon embedded at build time; picks the tray-sized image from the multi-size .ico.
        static Icon MakeIcon()
        {
            try
            {
                using (Stream s = typeof(App).Assembly.GetManifestResourceStream("WitcherResume.ico"))
                    if (s != null) return new Icon(s, SystemInformation.SmallIconSize);
            }
            catch (Exception) { }
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (Brush bg = new SolidBrush(Color.FromArgb(16, 124, 16))) g.FillEllipse(bg, 1, 1, 30, 30);
                using (Brush fg = new SolidBrush(Color.White))
                {
                    g.FillRectangle(fg, 9, 9, 4, 14);
                    g.FillPolygon(fg, new[] { new Point(15, 9), new Point(25, 16), new Point(15, 23) });
                }
                IntPtr h = bmp.GetHicon();
                Icon icon = (Icon)Icon.FromHandle(h).Clone();
                Native.DestroyIcon(h);
                return icon;
            }
        }

        void Balloon(string text, ToolTipIcon icon)
        {
            tray.BalloonTipTitle = "Witcher Resume";
            tray.BalloonTipText = text;
            tray.BalloonTipIcon = icon;
            tray.ShowBalloonTip(3000);
        }

        void OnHotkey(int id)
        {
            if (busy) return;
            Prune();
            IntPtr hwnd = Native.GetForegroundWindow();
            int pid;
            Native.GetWindowThreadProcessId(hwnd, out pid);
            bool gameInFront = hwnd != IntPtr.Zero && pid > 0 && Processes.Refusal(pid) == null && Find(pid) == null;

            if (id == HK_PANEL)
            {
                if (gameInFront) OpenPanel(hwnd, pid);
                else OpenPanel(IntPtr.Zero, 0);
                return;
            }
            if (id == HK_TOGGLE)
            {
                if (gameInFront) Suspend(hwnd, pid, null);
                else if (suspended.Count > 0) ResumeLast();
                else Balloon(Text.T("No hay ningún juego en primer plano que suspender.", "There is no game in front to suspend."), ToolTipIcon.None);
            }
            else if (id == HK_SWAP)
            {
                Entry previous = suspended.Count > 0 ? suspended[suspended.Count - 1] : null;
                if (gameInFront) Suspend(hwnd, pid, previous);
                else if (previous != null) Resume(previous);
            }
        }

        Entry Find(int pid)
        {
            foreach (Entry e in suspended) foreach (Member m in e.Members) if (m.Pid == pid) return e;
            return null;
        }

        // Mute, put every window away, give the program a moment to release the screen, then freeze all of it.
        void Suspend(IntPtr hwnd, int pid, Entry thenResume)
        {
            busy = true;
            Entry entry = new Entry();
            entry.Pid = pid;
            entry.StartTicks = Processes.StartTicks(pid);
            entry.Name = Processes.DisplayName(pid);
            entry.Window = hwnd;
            pending = entry;
            AddMembers(entry);
            ProgramWindows.Stow(entry.Pids, hwnd, entry.Windows);

            int rounds = 0;
            System.Windows.Forms.Timer delay = new System.Windows.Forms.Timer();
            delay.Interval = Math.Max(1, settings.MinimizeDelayMs);
            delay.Tick += delegate
            {
                if (closed) { delay.Stop(); return; }
                // Windows or processes that turned up meanwhile get the same treatment before the freeze.
                AddMembers(entry);
                if (ProgramWindows.Stow(entry.Pids, hwnd, entry.Windows) && ++rounds <= 3) { delay.Interval = 300; return; }
                delay.Stop();
                delay.Dispose();
                busy = false;
                pending = null;
                if (Freeze(entry))
                {
                    entry.Since = DateTime.Now;
                    suspended.Add(entry);
                    ProgramWindows.ForceAway(entry.Pids, entry.Windows);
                    foreach (WindowRef w in entry.Windows) if (w.HasButton) Taskbar.Hide(w.Handle);      // listed in our panel instead
                    SaveState();
                    if (thenResume != null) Resume(thenResume);
                    else Balloon(Text.T("Suspendido: ", "Suspended: ") + entry.Name + (entry.WindowCount > 1 ? " · " + Text.WindowCount(entry.WindowCount) : ""), ToolTipIcon.Info);
                }
                else
                {
                    BringBack(entry);
                    Balloon(Text.T("No se pudo suspender ", "Could not suspend ") + entry.Name, ToolTipIcon.Error);
                }
            };
            delay.Start();
        }

        // Adds (and mutes) the program's processes that are not in the entry yet; returns the new ones.
        List<Member> AddMembers(Entry entry)
        {
            List<Member> added = new List<Member>();
            HashSet<int> known = entry.Pids;
            foreach (int pid in ProgramGroup.Find(entry.Pid))
            {
                if (known.Contains(pid) || Find(pid) != null) continue;      // never freeze a process twice
                long start = Processes.StartTicks(pid);
                if (start == 0) continue;
                added.Add(new Member { Pid = pid, StartTicks = start });
            }
            entry.Members.AddRange(added);
            List<int> muted = Audio.Mute(entry.Pids);
            foreach (Member m in entry.Members) if (muted.Contains(m.Pid)) m.Muted = true;
            return added;
        }

        // Freezes the process in front first: if that one cannot be frozen, nothing is.
        bool Freeze(Entry entry)
        {
            List<Member> queue = new List<Member>(entry.Members);
            if (queue.Count == 0 || queue[0].Pid != entry.Pid) return false;
            HashSet<int> refused = new HashSet<int>();
            for (int round = 0; round < 4 && queue.Count > 0; round++)
            {
                foreach (Member m in queue)
                {
                    if (Processes.Signal(m.Pid, true)) continue;
                    if (m.Pid == entry.Pid) return false;
                    refused.Add(m.Pid);
                }
                queue = AddMembers(entry);      // started while the others were being frozen
            }
            foreach (Member m in queue) refused.Add(m.Pid);      // added in the last round, still running
            List<int> audible = new List<int>();
            foreach (Member m in entry.Members) if (refused.Contains(m.Pid) && m.Muted) audible.Add(m.Pid);
            if (audible.Count > 0) Audio.Unmute(audible);
            entry.Members.RemoveAll(m => refused.Contains(m.Pid));
            return true;
        }

        // Sound, taskbar buttons and windows of a program that is running again.
        static void BringBack(Entry entry)
        {
            List<int> muted = new List<int>();
            HashSet<int> alive = new HashSet<int>();
            foreach (Member m in entry.Members)
            {
                if (Processes.StartTicks(m.Pid) != m.StartTicks) continue;
                alive.Add(m.Pid);
                if (m.Muted) muted.Add(m.Pid);
            }
            if (muted.Count > 0) Audio.Unmute(muted);
            ProgramWindows.Unstow(alive, entry.Window, entry.Windows);
            if (ProgramWindows.BelongsTo(entry.Window, alive))
            {
                Native.keybd_event(0x12, 0, 0, UIntPtr.Zero);       // Alt tap: lets us take the foreground
                Native.keybd_event(0x12, 0, 2, UIntPtr.Zero);
                Native.SetForegroundWindow(entry.Window);
            }
        }

        void Resume(Entry entry) { ResumeSoon(new List<Entry> { entry }); }

        // Like the console feature: a short "Resuming..." pause, and the game only thaws once every key and
        // mouse button is released, so the hotkey, Enter or a click never reach the game as gameplay input.
        void ResumeSoon(List<Entry> batch)
        {
            batch.RemoveAll(e => !suspended.Contains(e));
            if (batch.Count == 0 || closed || resuming) return;
            resuming = true;
            busy = true;
            if (toast == null) toast = new ResumeToast();
            toast.Begin(batch.Count == 1 ? batch[0].Name : string.Format(Text.T("{0} juegos", "{0} games"), batch.Count));
            DateTime start = DateTime.Now, quietSince = DateTime.Now;
            int delay = settings.ResumeDelayMs;
            System.Windows.Forms.Timer wait = new System.Windows.Forms.Timer();
            wait.Interval = 30;
            wait.Tick += delegate
            {
                bool held = KeyState.AnyDown();
                if (held) quietSince = DateTime.Now;
                double elapsed = (DateTime.Now - start).TotalMilliseconds;
                bool quiet = (DateTime.Now - quietSince).TotalMilliseconds >= 250;
                if (!closed) toast.SetProgress(delay <= 0 ? 1 : Math.Min(1, elapsed / delay), held && elapsed >= delay);
                if (closed || (elapsed >= delay && quiet) || elapsed >= delay + 10000)
                {
                    wait.Stop();
                    wait.Dispose();
                    if (toast != null) toast.Hide();
                    foreach (Entry e in batch) if (suspended.Contains(e)) ResumeNow(e);   // most recent last: it ends in front
                    resuming = false;
                    busy = false;
                }
            };
            wait.Start();
        }

        void ResumeNow(Entry entry)
        {
            suspended.Remove(entry);
            for (int i = entry.Members.Count - 1; i >= 0; i--)      // helpers first, so the main process finds them awake
            {
                Member m = entry.Members[i];
                if (Processes.StartTicks(m.Pid) == m.StartTicks) Processes.Signal(m.Pid, false);
            }
            BringBack(entry);
            SaveState();
        }

        void ResumeLast()
        {
            Prune();
            if (suspended.Count > 0) Resume(suspended[suspended.Count - 1]);
        }

        // Immediate, for exit / log-off / shutdown.
        void ResumeAll()
        {
            while (suspended.Count > 0) ResumeNow(suspended[suspended.Count - 1]);
        }

        void Prune()
        {
            for (int i = suspended.Count - 1; i >= 0; i--)
            {
                Entry e = suspended[i];
                e.Members.RemoveAll(m => Processes.StartTicks(m.Pid) != m.StartTicks);
                if (e.Members.Count == 0) { suspended.RemoveAt(i); continue; }
                if (e.Members.Exists(m => m.Pid == e.Pid)) continue;
                e.Pid = e.Members[0].Pid;      // the main process is gone but others are still frozen
                e.StartTicks = e.Members[0].StartTicks;
            }
        }

        void BuildMenu()
        {
            Prune();
            ContextMenuStrip menu = tray.ContextMenuStrip;
            menu.Items.Clear();
            ToolStripMenuItem open = new ToolStripMenuItem(Text.T("Abrir panel", "Open panel") + "  (" + settings.Panel.Label + ")");
            open.Font = new Font(open.Font, FontStyle.Bold);
            open.Click += delegate { OpenPanel(IntPtr.Zero, 0); };
            menu.Items.Add(open);
            menu.Items.Add(new ToolStripSeparator());
            if (suspended.Count == 0)
            {
                ToolStripMenuItem none = new ToolStripMenuItem(Text.T("No hay juegos suspendidos", "No suspended games"));
                none.Enabled = false;
                menu.Items.Add(none);
            }
            for (int i = suspended.Count - 1; i >= 0; i--)
            {
                Entry e = suspended[i];
                int minutes = (int)(DateTime.Now - e.Since).TotalMinutes;
                ToolStripMenuItem item = new ToolStripMenuItem(string.Format(Text.T("Reanudar {0}  (hace {1} min{2})", "Resume {0}  ({1} min ago{2})"), e.Name, minutes,
                    e.WindowCount > 1 ? " · " + Text.WindowCount(e.WindowCount) : ""));
                item.Click += delegate { Resume(e); };
                menu.Items.Add(item);
            }
            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem all = new ToolStripMenuItem(Text.T("Reanudar todos", "Resume all"));
            all.Enabled = suspended.Count > 0;
            all.Click += delegate { ResumeAllFromPanel(); };
            menu.Items.Add(all);
            ToolStripMenuItem help = new ToolStripMenuItem(string.Format(Text.T("Atajos: {0} suspender/reanudar · {1} cambiar", "Hotkeys: {0} suspend/resume · {1} switch"),
                settings.Toggle.Label, settings.Swap.Label));
            help.Enabled = false;
            menu.Items.Add(help);
            ToolStripMenuItem exit = new ToolStripMenuItem(Text.T("Salir (reanuda todos)", "Exit (resumes all)"));
            exit.Click += delegate { Quit(); };
            menu.Items.Add(exit);
        }

        // Survives a crash of this tool: the next start knows which processes are still frozen.
        // One line per program, followed by its processes (+P) and windows (+W).
        void SaveState()
        {
            try
            {
                if (suspended.Count == 0) { if (File.Exists(statePath)) File.Delete(statePath); return; }
                StringBuilder sb = new StringBuilder();
                foreach (Entry e in suspended)
                {
                    sb.AppendLine(e.Pid + "|" + e.StartTicks + "|" + e.Window.ToInt64() + "|" + e.Since.Ticks + "|" + e.Name.Replace("|", "/"));
                    foreach (Member m in e.Members) sb.AppendLine("+P|" + m.Pid + "|" + m.StartTicks + "|" + (m.Muted ? 1 : 0));
                    foreach (WindowRef w in e.Windows) sb.AppendLine("+W|" + w.Handle.ToInt64() + "|" + (int)w.How + "|" + (w.HasButton ? 1 : 0));
                }
                File.WriteAllText(statePath, sb.ToString());
            }
            catch (Exception) { }
        }

        int LoadState()
        {
            try
            {
                if (!File.Exists(statePath)) return 0;
                foreach (string line in File.ReadAllLines(statePath))
                {
                    string[] f = line.Split(new[] { '|' }, 5);
                    Entry last = suspended.Count > 0 ? suspended[suspended.Count - 1] : null;
                    if (f[0] == "+P" && f.Length == 4 && last != null)
                        last.Members.Add(new Member { Pid = int.Parse(f[1]), StartTicks = long.Parse(f[2]), Muted = f[3] == "1" });
                    else if (f[0] == "+W" && f.Length == 4 && last != null)
                        last.Windows.Add(new WindowRef { Handle = new IntPtr(long.Parse(f[1])), How = (Stowed)int.Parse(f[2]), HasButton = f[3] == "1" });
                    if (f[0].StartsWith("+") || f.Length < 5) continue;
                    Entry e = new Entry();
                    e.Pid = int.Parse(f[0]);
                    e.StartTicks = long.Parse(f[1]);
                    e.Window = new IntPtr(long.Parse(f[2]));
                    e.Since = new DateTime(long.Parse(f[3]));
                    e.Name = f[4];
                    suspended.Add(e);
                }
                foreach (Entry e in suspended)
                    if (e.Members.Count == 0)      // written by version 1.0.0: one process, one window
                    {
                        e.Members.Add(new Member { Pid = e.Pid, StartTicks = e.StartTicks, Muted = true });
                        e.Windows.Add(new WindowRef { Handle = e.Window, How = Stowed.Minimized, HasButton = true });
                    }
                Prune();
                SaveState();
            }
            catch (Exception) { }
            return suspended.Count;
        }

        void Shutdown()
        {
            if (closed) return;
            closed = true;
            if (pending != null) { BringBack(pending); pending = null; }
            ResumeAll();
            Native.UnregisterHotKey(hotkeys.Handle, HK_TOGGLE);
            Native.UnregisterHotKey(hotkeys.Handle, HK_SWAP);
            Native.UnregisterHotKey(hotkeys.Handle, HK_PANEL);
            if (panel != null) { panel.Dispose(); panel = null; }
            if (toast != null) { toast.Dispose(); toast = null; }
            tray.Visible = false;
            tray.Dispose();
        }
    }

    // ------------------------------------------------------------------ entry point and self-test

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--ticker") return Ticker(args[1]);
            if (args.Length == 2 && args[0] == "--selftest") return SelfTest(args[1]);
            if (args.Length == 1 && (args[0] == "--testwindow" || args[0] == "--testsecond")) return TestWindow(args[0] == "--testwindow");
            if (args.Length == 2 && args[0] == "--qa-cycle") { Native.SetProcessDPIAware(); return QaCycle(args[1]); }
            if (args.Length == 3 && args[0] == "--render") { Native.SetProcessDPIAware(); Dashboard.RenderSample(args[1], args[2]); return 0; }
            bool startHidden = Array.IndexOf(args, "--tray") >= 0;
            Native.SetProcessDPIAware();

            bool first;
            using (Mutex mutex = new Mutex(true, "Local\\WitcherResume-Dovixel", out first))
            {
                if (!first)
                {
                    MessageBox.Show(Text.T("Witcher Resume ya se está ejecutando (icono junto al reloj).",
                        "Witcher Resume is already running (icon next to the clock)."), "Witcher Resume");
                    return 0;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new App(startHidden));
            }
            return 0;
        }

        // Helper for --qa-cycle: windows whose titles count up while their process runs. The main process has a
        // window of each kind (plain, maximized, minimized, dialog, floating palette) and starts a second process.
        static int TestWindow(bool main)
        {
            Form f = CounterWindow(main ? "WR Test " : "WR Second ", new Point(main ? 200 : 700, 200));
            if (main)
            {
                Form maximized = CounterWindow("WR Maximized ", new Point(300, 300));
                maximized.WindowState = FormWindowState.Maximized;
                Form minimized = CounterWindow("WR Minimized ", new Point(300, 300));
                minimized.WindowState = FormWindowState.Minimized;
                Form dialog = CounterWindow("WR Dialog ", new Point(260, 260));
                dialog.ShowInTaskbar = false;
                Form palette = CounterWindow("WR Palette ", new Point(700, 500));
                palette.FormBorderStyle = FormBorderStyle.SizableToolWindow;
                palette.ShowInTaskbar = false;
                palette.TopMost = true;
                f.Shown += delegate
                {
                    maximized.Show(); minimized.Show(); palette.Show(); dialog.Show(f);
                    Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--testsecond") { UseShellExecute = false });
                    f.Activate();
                };
            }
            Application.Run(f);
            return 0;
        }

        static Form CounterWindow(string title, Point at)
        {
            Form f = new Form();
            f.Text = title + "0";
            f.Size = new Size(420, 200);
            f.StartPosition = FormStartPosition.Manual;
            f.Location = at;
            long n = 0;
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
            t.Interval = 100;
            t.Tick += delegate { n++; f.Text = title + n; };
            t.Start();
            return f;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int InternalGetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);

        static readonly string[] QaKinds = { "Test", "Second", "Maximized", "Minimized", "Dialog", "Palette" };

        // Handle of each kind of test window, found by its title.
        static Dictionary<string, IntPtr> QaWindows()
        {
            Dictionary<string, IntPtr> found = new Dictionary<string, IntPtr>();
            for (IntPtr h = FindWindowEx(IntPtr.Zero, IntPtr.Zero, null, null); h != IntPtr.Zero; h = FindWindowEx(IntPtr.Zero, h, null, null))
                foreach (string kind in QaKinds) if (TitleCount(h, kind) >= 0) found[kind] = h;
            return found;
        }

        static bool OnScreen(IntPtr h) { return IsWindowVisible(h) && !IsIconic(h); }

        // Reads the helper's counter without sending it a message (it may be frozen).
        static long TitleCount(IntPtr h, string kind = "Test")
        {
            StringBuilder sb = new StringBuilder(64);
            InternalGetWindowText(h, sb, 64);
            long n;
            string t = sb.ToString(), prefix = "WR " + kind + " ";
            return t.StartsWith(prefix) && long.TryParse(t.Substring(prefix.Length), out n) ? n : -1;
        }

        static void Capture(Rectangle r, string path)
        {
            try
            {
                using (Bitmap b = new Bitmap(r.Width, r.Height))
                {
                    using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                    using (MemoryStream ms = new MemoryStream()) { b.Save(ms, System.Drawing.Imaging.ImageFormat.Png); File.WriteAllBytes(path, ms.ToArray()); }
                }
            }
            catch (Exception) { }
        }

        // End-to-end check of the real App: suspend a window, check its taskbar button and the resume wait.
        static int QaCycle(string dir)
        {
            Directory.CreateDirectory(dir);
            StringBuilder log = new StringBuilder();
            bool ok = true;
            string fake = Path.Combine(Path.GetTempPath(), "WRQaGame-" + Guid.NewGuid().ToString("N") + ".exe");
            File.Copy(Application.ExecutablePath, fake);
            Process child = Process.Start(new ProcessStartInfo(fake, "--testwindow") { UseShellExecute = false });
            App app = new App(true);
            Rectangle screen = Screen.PrimaryScreen.Bounds, wa = Screen.PrimaryScreen.WorkingArea;
            int barH = Math.Max(60, screen.Bottom - wa.Bottom);
            Rectangle bar = new Rectangle(screen.Left, screen.Bottom - barH, screen.Width, barH);
            int step = 0;
            IntPtr hwnd = IntPtr.Zero;
            Entry entry = null;
            long c1 = -1, c600 = -1;
            Dictionary<string, IntPtr> windows = null;
            Dictionary<string, long> counts = new Dictionary<string, long>();
            int secondPid = 0;
            DateTime mark = DateTime.Now, resumeAsked = DateTime.Now;
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
            t.Interval = 50;
            t.Tick += delegate
            {
                double since = (DateTime.Now - mark).TotalMilliseconds;
                try
                {
                    if (step == 0)
                    {
                        windows = QaWindows();
                        if (windows.Count == QaKinds.Length && TitleCount(windows["Second"], "Second") > 5)
                        {
                            hwnd = windows["Test"];
                            Native.GetWindowThreadProcessId(windows["Second"], out secondPid);
                            Capture(bar, Path.Combine(dir, "qa-1-taskbar-running.png"));
                            app.SuspendFromPanel(hwnd, child.Id);
                            step = 1; mark = DateTime.Now;
                        }
                        else if (since > 15000) throw new Exception("test window did not appear");
                    }
                    else if (step == 1 && since > app.MinimizeDelayMs + 1200)
                    {
                        foreach (Entry e in app.Suspended) if (e.Pid == child.Id) entry = e;
                        Check(log, ref ok, entry != null, "window process is listed as suspended");
                        Check(log, ref ok, app.Suspended.Count == 1 && entry != null && entry.Members.Count == 2 && entry.Pids.Contains(secondPid),
                            "both processes of the program are in a single entry");
                        Check(log, ref ok, entry != null && entry.WindowCount == 4, "the entry holds its 4 taskbar windows");
                        foreach (string kind in QaKinds)
                        {
                            counts[kind] = TitleCount(windows[kind], kind);
                            Check(log, ref ok, !OnScreen(windows[kind]), "off the screen while suspended: " + kind);
                        }
                        c1 = TitleCount(hwnd);
                        step = 2; mark = DateTime.Now;
                    }
                    else if (step == 2 && since > 1000)
                    {
                        long c2 = TitleCount(hwnd);
                        Check(log, ref ok, c1 > 0 && c1 == c2, "frozen while suspended (" + c1 + " -> " + c2 + ")");
                        foreach (string kind in QaKinds)
                            Check(log, ref ok, counts[kind] >= 0 && TitleCount(windows[kind], kind) == counts[kind], "frozen: " + kind);
                        Capture(bar, Path.Combine(dir, "qa-2-taskbar-suspended.png"));
                        app.QaClickPlay(Path.Combine(dir, "qa-2b-panel.png"));   // resume through the panel's play button
                        resumeAsked = DateTime.Now;
                        step = 3; mark = DateTime.Now;
                    }
                    else if (step == 3 && since > 600)
                    {
                        c600 = TitleCount(hwnd);
                        Check(log, ref ok, c600 == c1, "play button clicked; still frozen 0.6 s later (waits " + app.ResumeDelayMs + " ms)");
                        Rectangle toastArea = new Rectangle(wa.Left + wa.Width / 2 - 400, wa.Bottom - 300, 800, 300);
                        Capture(toastArea, Path.Combine(dir, "qa-3-toast.png"));
                        step = 4; mark = DateTime.Now;
                    }
                    else if (step == 4)
                    {
                        long c = TitleCount(hwnd);
                        if (c > c1)
                        {
                            double waited = (DateTime.Now - resumeAsked).TotalMilliseconds;
                            Check(log, ref ok, waited >= app.ResumeDelayMs - 60, "thawed after the wait (" + (int)waited + " ms)");
                            Check(log, ref ok, app.Suspended.Count == 0, "no game left suspended");
                            step = 5; mark = DateTime.Now;
                        }
                        else if (since > 14000) { Check(log, ref ok, false, "game resumed (timed out)"); step = 6; }
                    }
                    else if (step == 5 && since > 900)
                    {
                        Check(log, ref ok, !IsIconic(hwnd), "window restored (not minimized)");
                        foreach (string kind in QaKinds)
                        {
                            Check(log, ref ok, TitleCount(windows[kind], kind) > counts[kind], "running again: " + kind);
                            Check(log, ref ok, OnScreen(windows[kind]) == (kind != "Minimized"), (kind == "Minimized" ? "still minimized, as it was: " : "back on the screen: ") + kind);
                        }
                        Check(log, ref ok, IsZoomed(windows["Maximized"]), "the maximized window is maximized again");
                        Check(log, ref ok, Native.GetForegroundWindow() == hwnd, "the window that was in front is in front again");
                        Capture(bar, Path.Combine(dir, "qa-4-taskbar-resumed.png"));
                        step = 6;
                    }
                    if (step == 6)
                    {
                        t.Stop();
                        app.ResumeEverythingNow();
                        try { using (Process second = Process.GetProcessById(secondPid)) if (secondPid != 0) { second.Kill(); second.WaitForExit(2000); } } catch (Exception) { }
                        try { child.Kill(); child.WaitForExit(2000); } catch (Exception) { }
                        try { File.Delete(fake); } catch (Exception) { }
                        log.AppendLine(ok ? "RESULT: PASS" : "RESULT: FAIL");
                        File.WriteAllText(Path.Combine(dir, "qa-cycle.txt"), log.ToString());
                        app.Quit();
                    }
                }
                catch (Exception ex)
                {
                    ok = false; log.AppendLine("FAIL: exception " + ex.Message);
                    step = 6;
                }
            };
            t.Start();
            Application.Run(app);
            return ok ? 0 : 1;
        }

        // Helper process for the self-test: counts forever into a file.
        static int Ticker(string file)
        {
            // Loop one second of silence so the helper owns a real audio session.
            MemoryStream wav = new MemoryStream();
            BinaryWriter w = new BinaryWriter(wav);
            int rate = 22050, bytes = rate * 2;
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes); w.Write(new byte[bytes]);
            wav.Position = 0;
            System.Media.SoundPlayer player = new System.Media.SoundPlayer(wav);
            try { player.PlayLooping(); } catch (Exception) { }
            for (long i = 0; ; i++)
            {
                try { File.WriteAllText(file, i.ToString()); } catch (Exception) { }
                Thread.Sleep(50);
            }
        }

        static long ReadCount(string file)
        {
            for (int i = 0; i < 20; i++)
            {
                try { return long.Parse(File.ReadAllText(file)); } catch (Exception) { Thread.Sleep(20); }
            }
            return -1;
        }

        static int SelfTest(string report)
        {
            StringBuilder log = new StringBuilder();
            bool ok = true;
            string counter = Path.Combine(Path.GetTempPath(), "WitcherResume-selftest-" + Guid.NewGuid().ToString("N") + ".txt");
            // A renamed copy stands in for "some game": the tool's own name is on the protected list.
            string fakeGame = Path.Combine(Path.GetTempPath(), "IRSelfTestGame-" + Guid.NewGuid().ToString("N") + ".exe");
            File.Copy(Application.ExecutablePath, fakeGame);
            Process child = Process.Start(new ProcessStartInfo(fakeGame, "--ticker \"" + counter + "\"") { UseShellExecute = false, CreateNoWindow = true });
            try
            {
                Thread.Sleep(800);
                long a = ReadCount(counter);
                bool refusedSelf = Processes.Refusal(Process.GetCurrentProcess().Id) != null;
                string refusalChild = Processes.Refusal(child.Id);
                string explorerRefusal = null;
                foreach (Process p in Process.GetProcessesByName("explorer")) { explorerRefusal = Processes.Refusal(p.Id); p.Dispose(); break; }
                bool suspendedOk = Processes.Signal(child.Id, true);
                Thread.Sleep(300);
                long b = ReadCount(counter);
                Thread.Sleep(1000);
                long c = ReadCount(counter);
                bool resumedOk = Processes.Signal(child.Id, false);
                Thread.Sleep(800);
                long d = ReadCount(counter);
                int sessions = -1;
                string audioError = null;
                try { sessions = Audio.CountAllSessions(); } catch (Exception ex) { audioError = ex.GetType().Name + ": " + ex.Message; }
                int mutedChild = Audio.Mute(new[] { child.Id }).Count;
                bool unmutedChild = Audio.Unmute(new[] { child.Id }).Count == mutedChild;

                Check(log, ref ok, a > 0, "ticker running (count " + a + ")");
                Check(log, ref ok, refusedSelf, "refuses to freeze itself");
                Check(log, ref ok, explorerRefusal != null, "refuses explorer.exe (" + explorerRefusal + ")");
                Check(log, ref ok, refusalChild == null, "accepts a normal program outside Windows folder");
                Check(log, ref ok, ProgramGroup.IsHelper(@"C:\Apps\Foo\Foo.exe", @"C:\Apps\Foo\bin\FooHelper.exe") && !ProgramGroup.IsHelper(@"C:\Apps\Foo\Foo.exe", @"C:\Apps\Bar\Bar.exe"),
                    "helpers in the program's folder belong to it, other programs do not");
                Check(log, ref ok, !ProgramGroup.IsHelper(@"C:\Steam\steam.exe", @"C:\Steam\steamapps\common\Game\Game.exe"), "a launcher does not drag its games along");
                Check(log, ref ok, suspendedOk && b == c, "suspend freezes the process (" + b + " -> " + c + " after 1 s)");
                Check(log, ref ok, resumedOk && d > c, "resume continues where it was (" + c + " -> " + d + ")");
                Check(log, ref ok, audioError == null && sessions >= 0, "Core Audio session enumeration works (" + sessions + " sessions" + (audioError != null ? ", " + audioError : "") + ")");
                Check(log, ref ok, mutedChild >= 1 && unmutedChild, "mutes the helper's own audio session and restores it (" + mutedChild + " session)");
                Check(log, ref ok, Taskbar.Available, "taskbar button control (ITaskbarList) available");
                bool keysRead = true;
                try { KeyState.AnyDown(); } catch (Exception) { keysRead = false; }
                Check(log, ref ok, keysRead, "keyboard state readable (resume waits for released keys)");
                Hotkey h = Hotkey.Parse("Ctrl+Alt+F7", null);
                Check(log, ref ok, h != null && h.Key == (uint)Keys.F7 && h.Mods == (Native.MOD_CONTROL | Native.MOD_ALT), "hotkey parser");
            }
            catch (Exception ex) { ok = false; log.AppendLine("FAIL: exception " + ex); }
            finally
            {
                try { Processes.Signal(child.Id, false); child.Kill(); child.WaitForExit(2000); } catch (Exception) { }
                try { File.Delete(counter); } catch (Exception) { }
                try { File.Delete(fakeGame); } catch (Exception) { }
            }
            log.AppendLine(ok ? "RESULT: PASS" : "RESULT: FAIL");
            File.WriteAllText(report, log.ToString());
            return ok ? 0 : 1;
        }

        static void Check(StringBuilder log, ref bool ok, bool condition, string what)
        {
            log.AppendLine((condition ? "PASS: " : "FAIL: ") + what);
            if (!condition) ok = false;
        }
    }
}
