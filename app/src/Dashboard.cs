// Witcher Resume - the panel window. Same layout as the presentation images: dark side panel with the
// suspended games, ink raven on parchment, user name, clock and badge. Painted by hand (GDI+),
// drawn in a fixed 1280x720 logical space and scaled to the screen DPI.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WitcherResume
{
    class Dashboard : Form
    {
        const float W = 1280, H = 720;
        const int TileSlots = 4;
        const float TileTop = 156, TileStep = 100, ActionTop = 566, ActionStep = 42;

        static readonly Color Paper = Color.FromArgb(226, 219, 203);
        static readonly Color Ink = Color.FromArgb(26, 25, 24);
        static readonly Color InkSoft = Color.FromArgb(88, 80, 68);
        static readonly Color RailColor = Color.FromArgb(44, 45, 48);
        static readonly Color PanelColor = Color.FromArgb(33, 34, 36);
        static readonly Color White = Color.FromArgb(240, 240, 240);
        static readonly Color Muted = Color.FromArgb(160, 160, 160);
        static readonly Color Amber = Color.FromArgb(236, 178, 52);
        static readonly Color FocusRing = Color.FromArgb(52, 132, 255);

        class Row
        {
            public string Kind;        // game, playing, all, ini, exit
            public Entry Entry;
            public IntPtr Hwnd;
            public int Pid;
            public string Name, IconPath;
            public DateTime Since;
            public int Windows;        // shown when the program has more than one
            public RectangleF Box;
        }

        readonly App app;                 // null when rendering a sample image
        readonly Image background, appIcon;
        readonly Dictionary<string, Image> gameIcons = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        readonly List<Row> rows = new List<Row>();
        readonly System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer();
        readonly Font fTitle, fGroup, fName, fSmall, fAction, fGlyph, fUser, fClock, fBadge, fHeadline, fSub, fTiny;
        string userName = Environment.UserName, toggleLabel, swapLabel, panelLabel;
        float scale = 1;
        int focus, first;
        bool closeHover, playHover;
        RectangleF playBox;   // the play badge, set while painting
        string lastMinute = "";

        public Dashboard(App app, Settings settings)
        {
            this.app = app;
            toggleLabel = settings.Toggle.Label;
            swapLabel = settings.Swap.Label;
            panelLabel = settings.Panel.Label;
            background = LoadImage("app_bg.jpg");
            appIcon = LoadIcon(64);
            fTitle = MakeFont("Segoe UI Light", 30, FontStyle.Regular);
            fGroup = MakeFont("Segoe UI", 19, FontStyle.Regular);
            fName = MakeFont("Segoe UI Semibold", 18, FontStyle.Regular);
            fSmall = MakeFont("Segoe UI", 14, FontStyle.Regular);
            fAction = MakeFont("Segoe UI", 17, FontStyle.Regular);
            fGlyph = MakeFont("Segoe UI Symbol", 15, FontStyle.Regular);
            fUser = MakeFont("Bahnschrift SemiBold", 23, FontStyle.Regular);
            fClock = MakeFont("Bahnschrift SemiBold", 58, FontStyle.Regular);
            fBadge = MakeFont("Bahnschrift SemiBold", 20, FontStyle.Regular);
            fHeadline = MakeFont("Bahnschrift SemiBold", 40, FontStyle.Regular);
            fSub = MakeFont("Segoe UI", 16, FontStyle.Regular);
            fTiny = MakeFont("Segoe UI", 11, FontStyle.Regular);

            Text = "Witcher Resume";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = PanelColor;
            AutoScaleMode = AutoScaleMode.None;
            try { using (Stream s = typeof(Dashboard).Assembly.GetManifestResourceStream("WitcherResume.ico")) if (s != null) Icon = new Icon(s); }
            catch (Exception) { }

            clock.Interval = 1000;
            clock.Tick += delegate
            {
                string now = DateTime.Now.ToString("HH:mm");
                if (now != lastMinute) { lastMinute = now; Invalidate(); }
            };
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;   // CS_DROPSHADOW
                return cp;
            }
        }

        // ------------------------------------------------------------------ showing

        // prevHwnd/prevPid: the window that was in front before the panel opened (a game to offer to suspend).
        public void ShowPanel(IntPtr prevHwnd, int prevPid)
        {
            BuildRows(prevHwnd, prevPid);
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            float dpi = 96;
            using (Graphics g = CreateGraphics()) dpi = g.DpiX;
            scale = Math.Min(dpi / 96f, Math.Min(wa.Width * 0.94f / W, wa.Height * 0.94f / H));
            Size = new Size((int)(W * scale), (int)(H * scale));
            Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
            lastMinute = DateTime.Now.ToString("HH:mm");
            if (!Visible) Show();
            Native.DwmSetWindowAttribute(Handle, 33, ref Native.DWMWCP_ROUND, 4);   // Windows 11 rounded corners
            Activate();
            clock.Start();
            Invalidate();
        }

        void HidePanel()
        {
            clock.Stop();
            Hide();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (Visible) HidePanel();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && app != null) { e.Cancel = true; HidePanel(); return; }
            base.OnFormClosing(e);
        }

        void BuildRows(IntPtr prevHwnd, int prevPid)
        {
            rows.Clear();
            if (app != null)
            {
                if (prevHwnd != IntPtr.Zero && prevPid > 0)
                {
                    Row p = new Row();
                    p.Kind = "playing"; p.Hwnd = prevHwnd; p.Pid = prevPid;
                    p.Name = Processes.DisplayName(prevPid); p.IconPath = Processes.ImagePath(prevPid);
                    p.Windows = ProgramWindows.CountButtons(ProgramGroup.Find(prevPid));
                    rows.Add(p);
                }
                List<Entry> list = app.Suspended;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    Row r = new Row();
                    r.Kind = "game"; r.Entry = list[i]; r.Pid = list[i].Pid; r.Name = list[i].Name; r.Since = list[i].Since;
                    r.IconPath = Processes.ImagePath(list[i].Pid);
                    r.Windows = list[i].WindowCount;
                    rows.Add(r);
                }
            }
            foreach (string kind in new[] { "all", "ini", "exit" })
            {
                Row a = new Row();
                a.Kind = kind;
                rows.Add(a);
            }
            first = 0;
            focus = TileCount > 0 ? 0 : rows.FindIndex(r => r.Kind == "ini");
        }

        bool IsOn(Row r) { return r.Kind != "all" || HasSuspended; }

        int TileCount
        {
            get { int n = 0; foreach (Row r in rows) if (r.Kind == "game" || r.Kind == "playing") n++; return n; }
        }

        // ------------------------------------------------------------------ input

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Escape: HidePanel(); return true;
                case Keys.Up: case Keys.Left: case Keys.Shift | Keys.Tab: Step(-1); return true;
                case Keys.Down: case Keys.Right: case Keys.Tab: Step(1); return true;
                case Keys.Enter: case Keys.Space: Run(focus); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void Step(int delta)
        {
            int next = focus + delta;
            while (next >= 0 && next < rows.Count && !IsOn(rows[next])) next += delta;
            if (next < 0 || next >= rows.Count) return;
            focus = next;
            int tiles = TileCount;
            if (focus < tiles)
            {
                if (focus < first) first = focus;
                if (focus >= first + TileSlots) first = focus - TileSlots + 1;
            }
            Invalidate();
        }

        PointF Logical(Point p) { return new PointF(p.X / scale, p.Y / scale); }

        static readonly RectangleF CloseBox = new RectangleF(1228, 12, 40, 40);

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            PointF p = Logical(e.Location);
            int hit = HitRow(p);
            bool close = CloseBox.Contains(p);
            bool play = PlayTarget() >= 0 && playBox.Contains(p);
            Cursor = hit >= 0 || close || play ? Cursors.Hand : Cursors.Default;
            if (hit >= 0 && !IsOn(rows[hit])) hit = -1;
            if ((hit >= 0 && hit != focus) || close != closeHover || play != playHover)
            {
                if (hit >= 0) focus = hit;
                closeHover = close;
                playHover = play;
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int tiles = TileCount;
            first = Math.Max(0, Math.Min(Math.Max(0, tiles - TileSlots), first + (e.Delta > 0 ? -1 : 1)));
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            PointF p = Logical(e.Location);
            if (CloseBox.Contains(p)) { HidePanel(); return; }
            if (playBox.Contains(p)) { int target = PlayTarget(); if (target >= 0) Run(target); return; }
            int hit = HitRow(p);
            if (hit >= 0 && IsOn(rows[hit])) Run(hit);
        }

        // The play badge resumes the selected suspended game, or else the most recently suspended one.
        int PlayTarget()
        {
            if (focus >= 0 && focus < rows.Count && rows[focus].Kind == "game") return focus;
            for (int i = 0; i < rows.Count; i++) if (rows[i].Kind == "game") return i;
            return -1;
        }

        // QA: a real left click in the middle of the play badge, through the normal mouse handler.
        public void QaClickPlay(string screenshot)
        {
            Invalidate(); Update();
            if (screenshot != null)
                using (Bitmap bmp = new Bitmap(Width, Height))
                {
                    DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                    using (MemoryStream ms = new MemoryStream()) { bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png); File.WriteAllBytes(screenshot, ms.ToArray()); }
                }
            PointF c = new PointF(playBox.X + playBox.Width / 2, playBox.Y + playBox.Height / 2);
            OnMouseClick(new MouseEventArgs(MouseButtons.Left, 1, (int)(c.X * scale), (int)(c.Y * scale), 0));
        }

        int HitRow(PointF p)
        {
            for (int i = 0; i < rows.Count; i++) if (!rows[i].Box.IsEmpty && rows[i].Box.Contains(p)) return i;
            return -1;
        }

        void Run(int index)
        {
            if (index < 0 || index >= rows.Count || app == null) return;
            Row r = rows[index];
            if (!IsOn(r)) return;
            HidePanel();
            switch (r.Kind)
            {
                case "game": app.ResumeFromPanel(r.Entry); break;
                case "playing": app.SuspendFromPanel(r.Hwnd, r.Pid); break;
                case "all": app.ResumeAllFromPanel(); break;
                case "ini":
                    try { Process.Start("notepad.exe", "\"" + Path.Combine(Settings.Folder, "WitcherResume.ini") + "\""); }
                    catch (Exception) { }
                    break;
                case "exit": app.Quit(); break;
            }
        }

        // ------------------------------------------------------------------ painting

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.ScaleTransform(scale, scale);
            Draw(e.Graphics);
        }

        void Draw(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            if (background != null) g.DrawImage(background, 0, 0, W, H);
            else g.Clear(Paper);

            DrawRail(g);
            DrawPanel(g);
            DrawStatus(g);
        }

        void DrawRail(Graphics g)
        {
            using (GraphicsPath p = Round(24, 20, 76, 680, 14)) Fill(g, p, RailColor);
            if (appIcon != null) g.DrawImage(appIcon, 38, 34, 48, 48);
            using (Pen line = new Pen(Color.FromArgb(70, 72, 76), 1.5f)) g.DrawLine(line, 40, 104, 84, 104);
            float y = 124;
            int shown = 0;
            for (int i = 0; i < rows.Count && shown < 8; i++)
            {
                Row r = rows[i];
                if (r.Kind != "game" && r.Kind != "playing") continue;
                if (i == focus) using (GraphicsPath p = Round(32, y - 6, 60, 52, 8)) Fill(g, p, Color.FromArgb(70, 255, 255, 255));
                Image icon = GameIcon(r.IconPath);
                if (icon != null) g.DrawImage(icon, 44, y + 2, 36, 36);
                y += 60;
                shown++;
            }
        }

        void DrawPanel(Graphics g)
        {
            using (GraphicsPath p = Round(112, 20, 392, 720, 14)) Fill(g, p, PanelColor);
            Str(g, T("Mis juegos", "My games"), fTitle, White, 140, 34);

            int tiles = TileCount;
            Str(g, "Witcher Resume", fGroup, White, 140, 108);
            TextRight(g, tiles.ToString(), fGroup, Muted, 452, 108);
            using (Pen chev = new Pen(White, 2f))
            {
                g.DrawLine(chev, 464, 126, 472, 118);
                g.DrawLine(chev, 472, 118, 480, 126);
            }

            foreach (Row r in rows) r.Box = RectangleF.Empty;
            if (tiles == 0)
            {
                Str(g, T("No hay juegos suspendidos", "No suspended games"), fName, White, 140, 168);
                TextBox(g, string.Format(T("Dentro de un juego pulsa {0} para suspenderlo. Aparecerá aquí, listo para seguir.",
                    "In a game, press {0} to suspend it. It will show up here, ready to continue."), toggleLabel),
                    fSmall, Muted, new RectangleF(140, 200, 340, 80));
            }
            for (int k = 0; k < TileSlots; k++)
            {
                int i = first + k;
                if (i >= tiles) break;
                DrawTile(g, i, TileTop + k * TileStep);
            }
            if (tiles > TileSlots)
            {
                string more = string.Format("{0}-{1} / {2}", first + 1, Math.Min(tiles, first + TileSlots), tiles);
                TextRight(g, more, fSmall, Muted, 480, TileTop + TileSlots * TileStep - 18);
            }

            using (Pen line = new Pen(Color.FromArgb(58, 60, 64), 1.5f)) g.DrawLine(line, 140, ActionTop - 14, 480, ActionTop - 14);
            float y = ActionTop;
            for (int i = tiles; i < rows.Count; i++)
            {
                Row r = rows[i];
                r.Box = new RectangleF(128, y - 4, 364, 38);
                if (i == focus) using (GraphicsPath p = Round(r.Box.X, r.Box.Y, r.Box.Width, r.Box.Height, 6)) Fill(g, p, Color.FromArgb(34, 255, 255, 255));
                string glyph, label;
                bool enabled = true;
                if (r.Kind == "all") { glyph = "\u25B6"; label = T("Reanudar todos", "Resume all"); enabled = HasSuspended; }
                else if (r.Kind == "ini") { glyph = "\u270E"; label = T("Editar atajos", "Edit hotkeys"); }
                else { glyph = "\u2715"; label = T("Salir (reanuda todos)", "Exit (resumes all)"); }
                Color c = enabled ? White : Color.FromArgb(110, 110, 110);
                Str(g, glyph, fGlyph, c, 146, y + 4);
                Str(g, label, fAction, c, 180, y + 1);
                y += ActionStep;
            }
        }

        bool HasSuspended { get { foreach (Row r in rows) if (r.Kind == "game") return true; return false; } }

        void DrawTile(Graphics g, int i, float y)
        {
            Row r = rows[i];
            r.Box = new RectangleF(128, y - 8, 364, TileStep - 4);
            bool focused = i == focus;
            RectangleF tile = new RectangleF(140, y, 84, 84);
            using (GraphicsPath p = Round(tile.X, tile.Y, tile.Width, tile.Height, 4))
            using (LinearGradientBrush b = new LinearGradientBrush(tile, Color.FromArgb(232, 224, 207), Color.FromArgb(198, 188, 168), 60f))
                g.FillPath(b, p);
            Image icon = GameIcon(r.IconPath);
            if (icon != null) g.DrawImage(icon, tile.X + 14, tile.Y + 14, 56, 56);
            if (r.Kind == "playing")
                using (GraphicsPath p = Round(tile.X + 4, tile.Bottom - 22, 54, 18, 3))
                {
                    Fill(g, p, Color.FromArgb(220, 16, 124, 16));
                    Str(g, T("AHORA", "NOW"), fTiny, Color.White, tile.X + 9, tile.Bottom - 22);
                }
            if (focused)
                using (GraphicsPath p = Round(tile.X - 5, tile.Y - 5, tile.Width + 10, tile.Height + 10, 7))
                using (Pen pen = new Pen(FocusRing, 3.5f)) g.DrawPath(pen, p);

            float tx = 240, tw = 244;
            TextBox(g, r.Name ?? "", fName, White, new RectangleF(tx, y + 4, tw, 28));
            string status = r.Kind == "playing" ? T("Jugando ahora", "Playing now") : T("Suspendido · ", "Suspended · ") + Ago(r.Since);
            TextBox(g, status, fSmall, Muted, new RectangleF(tx, y + 34, tw, 22));
            string windows = r.Windows > 1 ? WitcherResume.Text.WindowCount(r.Windows) : "";
            if (focused)
                Str(g, "Enter · " + (r.Kind == "playing" ? T("Suspender", "Suspend") : T("Reanudar", "Resume")) + (windows.Length > 0 ? " · " + windows : ""), fSmall, Amber, tx, y + 58);
            else if (windows.Length > 0) Str(g, windows, fSmall, Muted, tx, y + 58);
        }

        void DrawStatus(Graphics g)
        {
            using (Pen x = new Pen(closeHover ? Ink : InkSoft, 2.2f))
            {
                g.DrawLine(x, 1240, 24, 1256, 40);
                g.DrawLine(x, 1256, 24, 1240, 40);
            }
            float nameW = g.MeasureString(userName, fUser).Width;
            TextRight(g, userName, fUser, Ink, 1218, 52);
            if (appIcon != null) g.DrawImage(appIcon, 1218 - nameW - 40, 54, 30, 30);
            TextRight(g, DateTime.Now.ToString("HH:mm"), fClock, Ink, 1224, 80);

            const string badge = "WITCHER RESUME";
            SizeF sz = g.MeasureString(badge, fBadge);
            float bw = sz.Width + 62, bx = 1218 - bw, by = 162;
            playBox = new RectangleF(bx, by, bw, 44);
            int target = PlayTarget();
            bool live = target >= 0;
            Color face = !live ? Color.FromArgb(150, 24, 25, 27) : playHover ? Color.FromArgb(255, 52, 132, 255) : Color.FromArgb(235, 24, 25, 27);
            using (GraphicsPath p = Round(bx, by, bw, 44, 3)) Fill(g, p, face);
            Color fg = live ? White : Color.FromArgb(150, 150, 150);
            using (Brush w = new SolidBrush(fg))
                g.FillPolygon(w, new[] { new PointF(bx + 16, by + 12), new PointF(bx + 32, by + 22), new PointF(bx + 16, by + 32) });
            Str(g, badge, fBadge, fg, bx + 44, by + 9);
            string hint = live ? T("Reanudar ", "Resume ") + rows[target].Name : T("No hay juegos suspendidos", "No suspended games");
            using (StringFormat fmt = new StringFormat())
            using (Brush b = new SolidBrush(InkSoft))
            {
                fmt.Alignment = StringAlignment.Far;
                fmt.Trimming = StringTrimming.EllipsisCharacter;
                fmt.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(hint, fSmall, b, new RectangleF(bx - 160, by + 50, bw + 160, 22), fmt);
            }

            TextRight(g, T("Suspende. Cambia. Reanuda.", "Suspend. Switch. Resume."), fHeadline, Ink, 1230, 604);
            TextRight(g, string.Format(T("{0} suspender · {1} cambiar · {2} este panel", "{0} suspend · {1} switch · {2} this panel"),
                toggleLabel, swapLabel, panelLabel), fSub, InkSoft, 1228, 658);
            TextRight(g, "Witcher Resume 1.1.0 · Dovixel", fTiny, Color.FromArgb(130, 118, 100), 1240, 694);
        }

        // ------------------------------------------------------------------ helpers

        static string T(string es, string en) { return WitcherResume.Text.T(es, en); }

        static string Ago(DateTime since)
        {
            int m = (int)(DateTime.Now - since).TotalMinutes;
            if (m < 1) return T("hace un momento", "just now");
            if (m < 60) return string.Format(T("hace {0} min", "{0} min ago"), m);
            return string.Format(T("hace {0} h", "{0} h ago"), m / 60);
        }

        static Font MakeFont(string family, float px, FontStyle style)
        {
            Font f = new Font(family, px, style, GraphicsUnit.Pixel);
            if (f.Name != family)
            {
                f.Dispose();
                bool bold = family.Contains("Semi") || family.Contains("Bold");
                f = new Font("Segoe UI", px, bold ? FontStyle.Bold : style, GraphicsUnit.Pixel);
            }
            return f;
        }

        static Image LoadImage(string resource)
        {
            try
            {
                using (Stream s = typeof(Dashboard).Assembly.GetManifestResourceStream(resource))
                    if (s != null) using (Image img = Image.FromStream(s)) return new Bitmap(img);
            }
            catch (Exception) { }
            return null;
        }

        static Image LoadIcon(int size)
        {
            try
            {
                using (Stream s = typeof(Dashboard).Assembly.GetManifestResourceStream("WitcherResume.ico"))
                    if (s != null) using (Icon icon = new Icon(s, size, size)) return icon.ToBitmap();
            }
            catch (Exception) { }
            return null;
        }

        Image GameIcon(string path)
        {
            if (string.IsNullOrEmpty(path)) return appIcon;
            Image img;
            if (gameIcons.TryGetValue(path, out img)) return img;
            img = null;
            try
            {
                IntPtr large, small;
                if (Native.SHDefExtractIcon(path, 0, 0, out large, out small, 64 | (16 << 16)) == 0 && large != IntPtr.Zero)
                {
                    using (Icon icon = Icon.FromHandle(large)) img = icon.ToBitmap();
                    Native.DestroyIcon(large);
                    if (small != IntPtr.Zero) Native.DestroyIcon(small);
                }
                else
                    using (Icon icon = Icon.ExtractAssociatedIcon(path)) if (icon != null) img = icon.ToBitmap();
            }
            catch (Exception) { }
            if (img == null) img = appIcon;
            gameIcons[path] = img;
            return img;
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

        static void Fill(Graphics g, GraphicsPath p, Color c) { using (Brush b = new SolidBrush(c)) g.FillPath(b, p); }

        static void Str(Graphics g, string s, Font f, Color c, float x, float y)
        {
            using (Brush b = new SolidBrush(c)) g.DrawString(s, f, b, x, y);
        }

        static void TextRight(Graphics g, string s, Font f, Color c, float right, float y)
        {
            SizeF sz = g.MeasureString(s, f);
            Str(g, s, f, c, right - sz.Width, y);
        }

        static void TextBox(Graphics g, string s, Font f, Color c, RectangleF box)
        {
            using (StringFormat fmt = new StringFormat())
            using (Brush b = new SolidBrush(c))
            {
                fmt.Trimming = StringTrimming.EllipsisCharacter;
                if (box.Height < f.Height * 1.8f) fmt.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(s, f, b, box, fmt);
            }
        }

        // ------------------------------------------------------------------ QA: render without showing

        // Renders the panel with sample data to a PNG (used by the build to check the layout).
        public static void RenderSample(string pngPath, string witcherExe)
        {
            Settings s = Settings.Defaults();
            using (Dashboard d = new Dashboard(null, s))
            {
                d.userName = "Dovixel";
                d.rows.Clear();
                string[] names = { "The Witcher 3", "Witcher Resume" };
                for (int i = 0; i < names.Length; i++)
                {
                    Row r = new Row();
                    r.Kind = "game"; r.Name = names[i]; r.Since = DateTime.Now.AddMinutes(i == 0 ? -3 : -42);
                    r.IconPath = i == 0 && File.Exists(witcherExe) ? witcherExe : null;
                    d.rows.Add(r);
                }
                foreach (string kind in new[] { "all", "ini", "exit" }) { Row a = new Row(); a.Kind = kind; d.rows.Add(a); }
                using (Bitmap bmp = new Bitmap((int)W, (int)H))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    d.Draw(g);
                    using (MemoryStream ms = new MemoryStream())
                    {
                        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                        File.WriteAllBytes(pngPath, ms.ToArray());
                    }
                }
            }
        }
    }
}
