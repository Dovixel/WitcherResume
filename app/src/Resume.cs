// Witcher Resume - taskbar button hiding, "Resuming..." toast and key-release wait.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WitcherResume
{
    // ------------------------------------------------------------------ taskbar button of a frozen game

    [ComImport, Guid("56FDF342-FD6D-11d0-958A-006097C9A090"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITaskbarList
    {
        void HrInit();
        void AddTab(IntPtr hwnd);
        void DeleteTab(IntPtr hwnd);
        void ActivateTab(IntPtr hwnd);
        void SetActiveAlt(IntPtr hwnd);
    }

    [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090")]
    class TaskbarListCom { }

    // Removes a frozen game's button from the taskbar (it is listed in our panel instead) and puts it back on resume.
    // Done by Explorer, so it works even though the game itself is frozen.
    static class Taskbar
    {
        static ITaskbarList list;

        public static bool Available
        {
            get
            {
                try
                {
                    if (list == null) { list = (ITaskbarList)new TaskbarListCom(); list.HrInit(); }
                    return true;
                }
                catch (Exception) { list = null; return false; }
            }
        }

        public static void Hide(IntPtr hwnd) { try { if (Available) list.DeleteTab(hwnd); } catch (Exception) { } }
        public static void Show(IntPtr hwnd) { try { if (Available) list.AddTab(hwnd); } catch (Exception) { } }
    }

    // ------------------------------------------------------------------ keyboard / mouse state

    static class KeyState
    {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

        // True while any key or mouse button is held, so it cannot leak into the game being resumed.
        public static bool AnyDown()
        {
            for (int vk = 1; vk < 255; vk++)
            {
                if (vk == 0x15 || vk == 0x19) continue;   // IME mode keys report odd states
                if ((GetAsyncKeyState(vk) & 0x8000) != 0) return true;
            }
            return false;
        }
    }

    // ------------------------------------------------------------------ "Resuming..." toast

    class ResumeToast : Form
    {
        const float W = 460, H = 104;
        readonly Image icon;
        readonly Font fLabel, fName, fHint;
        string title = "";
        double progress;
        bool waitingKeys;
        float scale = 1;

        public ResumeToast()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(33, 34, 36);
            Text = "Witcher Resume";
            try
            {
                using (Stream s = typeof(ResumeToast).Assembly.GetManifestResourceStream("WitcherResume.ico"))
                    if (s != null) using (Icon i = new Icon(s, 64, 64)) icon = i.ToBitmap();
            }
            catch (Exception) { }
            fLabel = Pick("Bahnschrift SemiBold", 15, FontStyle.Regular);
            fName = Pick("Segoe UI Semibold", 20, FontStyle.Regular);
            fHint = Pick("Segoe UI", 13, FontStyle.Regular);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x80 | 0x8;   // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST
                cp.ClassStyle |= 0x20000;                 // CS_DROPSHADOW
                return cp;
            }
        }

        public void Begin(string name)
        {
            title = name;
            progress = 0;
            waitingKeys = false;
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            float dpi = 96;
            using (Graphics g = CreateGraphics()) dpi = g.DpiX;
            scale = dpi / 96f;
            Size = new Size((int)(W * scale), (int)(H * scale));
            Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Bottom - Height - (int)(56 * scale));
            using (GraphicsPath p = Round(0, 0, Width, Height, 12 * scale)) Region = new Region(p);
            if (!Visible) Show();
            Invalidate();
        }

        public void SetProgress(double fraction, bool keysHeld)
        {
            if (Math.Abs(fraction - progress) < 0.01 && keysHeld == waitingKeys) return;
            progress = fraction;
            waitingKeys = keysHeld;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.ScaleTransform(scale, scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.FromArgb(33, 34, 36));
            using (Pen edge = new Pen(Color.FromArgb(70, 72, 78), 1.5f))
            using (GraphicsPath p = Round(0.75f, 0.75f, W - 1.5f, H - 1.5f, 12)) g.DrawPath(edge, p);
            if (icon != null) g.DrawImage(icon, 20, 20, 64, 64);
            using (Brush amber = new SolidBrush(Color.FromArgb(236, 178, 52)))
                g.DrawString(Text_("REANUDANDO", "RESUMING"), fLabel, amber, 100, 16);
            using (Brush white = new SolidBrush(Color.FromArgb(240, 240, 240)))
            using (StringFormat fmt = new StringFormat())
            {
                fmt.Trimming = StringTrimming.EllipsisCharacter;
                fmt.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(title, fName, white, new RectangleF(100, 36, W - 124, 30), fmt);
            }
            float bx = 100, by = 74, bw = W - 124;
            using (GraphicsPath track = Round(bx, by, bw, 5, 2.5f)) using (Brush b = new SolidBrush(Color.FromArgb(62, 64, 70))) g.FillPath(b, track);
            float fw = (float)(bw * Math.Max(0, Math.Min(1, progress)));
            if (fw > 5) using (GraphicsPath bar = Round(bx, by, fw, 5, 2.5f)) using (Brush b = new SolidBrush(Color.FromArgb(52, 132, 255))) g.FillPath(b, bar);
            if (waitingKeys)
                using (Brush muted = new SolidBrush(Color.FromArgb(170, 170, 170)))
                    g.DrawString(Text_("Suelta las teclas para continuar", "Release the keys to continue"), fHint, muted, bx, by + 8);
        }

        static string Text_(string es, string en) { return WitcherResume.Text.T(es, en); }

        static Font Pick(string family, float px, FontStyle style)
        {
            Font f = new Font(family, px, style, GraphicsUnit.Pixel);
            if (f.Name != family) { f.Dispose(); f = new Font("Segoe UI", px, family.Contains("Semi") ? FontStyle.Bold : style, GraphicsUnit.Pixel); }
            return f;
        }

        static GraphicsPath Round(float x, float y, float w, float h, float r)
        {
            GraphicsPath p = new GraphicsPath();
            float d = r * 2;
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
