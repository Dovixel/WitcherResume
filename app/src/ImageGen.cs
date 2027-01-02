// Presentation images for Witcher Resume (1920x1080): the original ink raven and parchment scene
// from art/raven.py, with a console-dashboard style side panel drawn in GDI+.
// No game art, screenshots, console logos or trademarks are used.
// Usage: ImageGen.exe <output folder> <art/out folder>   (writes en\ and es\ sets)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

static class ImageGen
{
    const int W = 1920, H = 1080;
    const string Version = "1.1.0";
    static bool Es;
    static string T(string en, string es) { return Es ? es : en; }

    static readonly Color White = Color.FromArgb(245, 245, 245);
    static readonly Color Muted = Color.FromArgb(170, 172, 176);
    static readonly Color Ink = Color.FromArgb(26, 25, 24);
    static Image SceneImg, RavenImg, IconImg;
    static readonly Color Amber = Color.FromArgb(244, 180, 52);
    static readonly Color Focus = Color.FromArgb(60, 120, 230);

    // ------------------------------------------------------------------ fonts and primitives

    static Font F(string family, float px, FontStyle style)
    {
        Font f = new Font(family, px, style, GraphicsUnit.Pixel);
        if (f.Name != family) { f.Dispose(); f = new Font("Segoe UI", px, style | (family.Contains("Semi") ? FontStyle.Bold : 0), GraphicsUnit.Pixel); }
        return f;
    }
    static Font UI(float px) { return F("Segoe UI", px, FontStyle.Regular); }
    static Font Semi(float px) { return F("Segoe UI Semibold", px, FontStyle.Regular); }
    static Font Display(float px) { return F("Bahnschrift SemiBold", px, FontStyle.Regular); }

    static void Text(Graphics g, string s, Font f, Color c, float x, float y)
    {
        using (Brush b = new SolidBrush(c)) g.DrawString(s, f, b, x, y);
    }

    static void TextRight(Graphics g, string s, Font f, Color c, float right, float y)
    {
        SizeF sz = g.MeasureString(s, f);
        Text(g, s, f, c, right - sz.Width, y);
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

    static void Glow(Graphics g, float cx, float cy, float r, Color c)
    {
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddEllipse(cx - r, cy - r, 2 * r, 2 * r);
            using (PathGradientBrush b = new PathGradientBrush(p))
            {
                b.CenterColor = c;
                b.SurroundColors = new[] { Color.FromArgb(0, c) };
                g.FillPath(b, p);
            }
        }
    }

    static void IconAt(Graphics g, float x, float y, float size)
    {
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(IconImg, x, y, size, size);
    }

    // ------------------------------------------------------------------ background art

    static void Background(Graphics g, int seed)
    {
        g.DrawImage(SceneImg, 0, 0, W, H);
    }

    static void Hero(Graphics g, float cx, float cy, float size) { Hero(g, cx, cy, size, 0); }

    // The ink raven; size is the visual span of the bird (the art has margin for splatter).
    static void Hero(Graphics g, float cx, float cy, float size, float unused)
    {
        float side = size * 1.35f;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(RavenImg, cx - side / 2, cy - side / 2, side, side);
    }

    // ------------------------------------------------------------------ dashboard chrome

    static void StatusArea(Graphics g, string badge)
    {
        using (Font f = Display(34)) TextRight(g, "Dovixel", f, Ink, 1770, 78);
        IconAt(g, 1580, 76, 44);
        using (Font clock = Display(84)) TextRight(g, "17:01", clock, Ink, 1780, 118);
        using (Font bf = Display(30))
        {
            SizeF sz = g.MeasureString(badge, bf);
            float bw = sz.Width + 84, bx = 1772 - bw, by = 222;
            using (GraphicsPath p = Round(bx, by, bw, 60, 4)) Fill(g, p, Color.FromArgb(235, 24, 25, 27));
            using (Brush w = new SolidBrush(White))
                g.FillPolygon(w, new[] { new PointF(bx + 22, by + 16), new PointF(bx + 44, by + 30), new PointF(bx + 22, by + 44) });
            Text(g, badge, bf, White, bx + 60, by + 11);
        }
        using (Font v = F("Georgia", 22, FontStyle.Regular)) TextRight(g, Version, v, Color.FromArgb(120, 108, 92), 1900, 1035);
    }

    static void Rail(Graphics g)
    {
        using (GraphicsPath p = Round(78, 30, 120, 1010, 18)) Fill(g, p, Color.FromArgb(230, 26, 27, 29));
        IconAt(g, 112, 52, 56);
        using (Pen pen = new Pen(Color.FromArgb(200, 225, 225, 225), 3))
        {
            g.DrawLines(pen, new[] { new PointF(122, 262), new PointF(138, 246), new PointF(154, 262), new PointF(154, 282), new PointF(122, 282), new PointF(122, 262) });
            for (int i = 0; i < 3; i++) g.DrawRectangle(pen, 120 + i * 9, 334, 5, 26);
            g.DrawLine(pen, 150, 334, 157, 360);
            g.DrawLine(Pens.DimGray, 92, 415, 185, 415);
            g.DrawArc(pen, 120, 968, 28, 26, 180, 180);
            g.DrawLine(pen, 120, 981, 120, 996); g.DrawLine(pen, 148, 981, 148, 996); g.DrawLine(pen, 116, 996, 152, 996);
        }
        Color[] tints = { Color.FromArgb(70, 76, 84), Color.FromArgb(96, 40, 36), Color.FromArgb(52, 64, 52), Color.FromArgb(40, 44, 64) };
        for (int i = 0; i < 4; i++)
            using (GraphicsPath p = Round(94, 445 + i * 108, 90, 92, 3))
            {
                Fill(g, p, tints[i]);
                if (i == 0) IconAt(g, 104, 455 + i * 108, 72);
            }
    }

    static void Panel(Graphics g, string title, float height)
    {
        using (GraphicsPath p = Round(155, 30, 540, height, 18)) Fill(g, p, Color.FromArgb(255, 33, 34, 36));
        using (Font f = UI(40)) Text(g, title, f, White, 182, 50);
    }

    static void Chevron(Graphics g, float x, float y, bool up)
    {
        using (Pen pen = new Pen(White, 2.6f))
        {
            float d = up ? -1 : 1;
            g.DrawLines(pen, new[] { new PointF(x - 9, y - 4 * d), new PointF(x, y + 5 * d), new PointF(x + 9, y - 4 * d) });
        }
    }

    static void Group(Graphics g, float y, string label, int count, bool open)
    {
        using (Font f = UI(30))
        {
            Text(g, label, f, White, 184, y);
            TextRight(g, count.ToString(), f, Muted, 616, y);
        }
        Chevron(g, 640, y + 20, open);
    }

    static void GameTile(Graphics g, float x, float y, string tag)
    {
        bool focused = tag.Length > 0;   // an empty tag draws an unfocused tile with a generic gamepad
        if (focused) using (GraphicsPath focus = Round(x - 6, y - 6, 140, 140, 8)) using (Pen p = new Pen(Focus, 5)) g.DrawPath(p, focus);
        using (GraphicsPath tile = Round(x, y, 128, 128, 4))
        {
            using (LinearGradientBrush b = new LinearGradientBrush(new PointF(x, y), new PointF(x, y + 128), Color.FromArgb(236, 231, 218), Color.FromArgb(205, 198, 182)))
                g.FillPath(b, tile);
            if (focused) IconAt(g, x + 12, y + 6, 104);
            else
            {
                using (GraphicsPath pad = Round(x + 26, y + 44, 76, 42, 20)) using (Brush ink = new SolidBrush(Ink)) g.FillPath(ink, pad);
                using (Brush paper = new SolidBrush(Color.FromArgb(222, 214, 196)))
                {
                    g.FillRectangle(paper, x + 40, y + 62, 16, 5); g.FillRectangle(paper, x + 45.5f, y + 56.5f, 5, 16);
                    g.FillEllipse(paper, x + 76, y + 56, 7, 7); g.FillEllipse(paper, x + 84, y + 64, 7, 7);
                }
            }
        }
        using (Font f = Semi(17)) Text(g, tag, f, White, x + 6, y + 102);
    }

    static void KeyCap(Graphics g, string key, float x, float y, out float right)
    {
        using (Font f = Semi(24))
        {
            SizeF sz = g.MeasureString(key, f);
            float w = Math.Max(56, sz.Width + 24);
            using (GraphicsPath p = Round(x, y, w, 50, 7))
            {
                Fill(g, p, Color.FromArgb(58, 60, 64));
                using (Pen edge = new Pen(Color.FromArgb(120, 124, 130), 2)) g.DrawPath(edge, p);
            }
            Text(g, key, f, White, x + (w - sz.Width) / 2 + 1, y + 9);
            right = x + w;
        }
    }

    static Bitmap Canvas(out Graphics g, int seed)
    {
        Bitmap bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb);
        g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        Background(g, seed);
        return bmp;
    }

    // ------------------------------------------------------------------ the three images

    static Bitmap Cover()
    {
        Graphics g;
        Bitmap bmp = Canvas(out g, 7);
        Hero(g, 1300, 650, 500);
        Rail(g);
        Panel(g, T("My games", "Mis juegos"), 1050);
        Group(g, 160, "Witcher Resume", 2, true);
        GameTile(g, 170, 224, "TW3");
        using (Font f = Semi(24)) Text(g, "The Witcher 3", f, White, 318, 244);
        using (Font f = UI(22)) Text(g, T("Suspended · 3 min ago", "Suspendido · hace 3 min"), f, Muted, 318, 278);
        using (Font f = Semi(22)) Text(g, T("Enter · Resume", "Enter · Reanudar"), f, Amber, 318, 312);
        GameTile(g, 170, 374, "");
        using (Font f = Semi(24)) Text(g, T("Another game", "Otro juego"), f, White, 318, 394);
        using (Font f = UI(22)) Text(g, T("Suspended · 42 min ago", "Suspendido · hace 42 min"), f, Muted, 318, 428);
        using (Pen line = new Pen(Color.FromArgb(58, 60, 64), 2)) g.DrawLine(line, 186, 806, 660, 806);
        using (Font glyph = new Font("Segoe UI Symbol", 22, GraphicsUnit.Pixel))
        using (Font f = UI(26))
        {
            string[][] acts = { new[] { "\u25B6", T("Resume all", "Reanudar todos") }, new[] { "\u270E", T("Edit hotkeys", "Editar atajos") },
                                new[] { "\u2715", T("Exit (resumes all)", "Salir (reanuda todos)") } };
            for (int i = 0; i < acts.Length; i++)
            {
                Text(g, acts[i][0], glyph, White, 196, 834 + i * 62);
                Text(g, acts[i][1], f, White, 246, 828 + i * 62);
            }
        }
        using (Pen ring = new Pen(Ink, 2.4f)) g.DrawEllipse(ring, 742, 174, 28, 28);
        using (Font f = UI(28)) Text(g, T("Pick up exactly where you left off", "Sigue exactamente donde lo dejaste"), f, Ink, 784, 168);
        StatusArea(g, "WITCHER RESUME");
        using (Font big = Display(64)) TextRight(g, T("Suspend. Switch. Resume.", "Suspende. Cambia. Reanuda."), big, Ink, 1880, 920);
        using (Font f = UI(28)) TextRight(g, T("For The Witcher 3 · mod + PC app · by Dovixel", "Para The Witcher 3 · mod + app de PC · por Dovixel"), f, Color.FromArgb(70, 66, 60), 1880, 995);
        g.Dispose();
        return bmp;
    }

    static Bitmap AppHowTo()
    {
        Graphics g;
        Bitmap bmp = Canvas(out g, 21);
        Hero(g, 1200, 600, 470);
        Rail(g);
        Panel(g, T("Witcher Resume App", "Witcher Resume App"), 1050);
        string[][] rows = {
            new[] { "Ctrl|Alt|F7", T("Suspend the game in front", "Suspende el juego que tienes delante"), T("It freezes in RAM, muted. Press again on the desktop to resume.", "Se congela en RAM, sin sonido. Vuelve a pulsar en el escritorio para reanudar.") },
            new[] { "Ctrl|Alt|F8", T("Switch games", "Cambia de juego"), T("Freezes this game and resumes the previous one.", "Congela este juego y reanuda el anterior.") },
            new[] { "TRAY", T("Ctrl+Alt+F9 or click the raven", "Ctrl+Alt+F9 o clic en el cuervo"), T("Opens the panel: your suspended games, resume all, hotkeys.", "Abre el panel: tus juegos suspendidos, reanudar todos, atajos.") },
        };
        float y = 150;
        foreach (string[] row in rows)
        {
            float x = 184, right;
            if (row[0] == "TRAY") { IconAt(g, 186, y - 2, 56); right = 250; }
            else
                foreach (string k in row[0].Split('|'))
                {
                    KeyCap(g, k, x, y, out right);
                    x = right + 10;
                    right = x;
                }
            using (Font f = Semi(28)) Text(g, row[1], f, White, 184, y + 66);
            using (Font f = UI(22))
            {
                RectangleF box = new RectangleF(184, y + 108, 480, 70);
                using (Brush b = new SolidBrush(Muted)) g.DrawString(row[2], f, b, box);
            }
            y += 250;
        }
        using (Font f = UI(21))
        {
            Text(g, T("No install · single .exe · resumes everything on exit", "Sin instalar · un solo .exe · al salir reanuda todo"), f, Muted, 184, 920);
            Text(g, T("Not for online / anti-cheat games", "No usar con juegos online o con antitrampas"), f, Amber, 184, 956);
        }
        StatusArea(g, "WITCHER RESUME");
        // state flow
        string[] states = { T("PLAYING", "JUGANDO"), T("SUSPENDED", "SUSPENDIDO"), T("RESUMED", "REANUDADO") };
        float sx = 790;
        using (Font f = Display(28))
            for (int i = 0; i < states.Length; i++)
            {
                SizeF sz = g.MeasureString(states[i], f);
                using (GraphicsPath p = Round(sx, 952, sz.Width + 36, 54, 27)) Fill(g, p, i == 1 ? Color.FromArgb(230, 200, 140, 30) : Color.FromArgb(220, 24, 25, 27));
                Text(g, states[i], f, White, sx + 18, 961);
                sx += sz.Width + 36;
                if (i < states.Length - 1) { Text(g, "→", f, Ink, sx + 10, 958); sx += 56; }
            }
        using (Font big = Display(56)) Text(g, T("Several games. Zero loading.", "Varios juegos. Cero cargas."), big, Ink, 790, 860);
        g.Dispose();
        return bmp;
    }

    static Bitmap ModPoints()
    {
        Graphics g;
        Bitmap bmp = Canvas(out g, 33);
        Hero(g, 1620, 610, 400);
        Rail(g);
        Panel(g, T("Witcher Resume mod", "Mod Witcher Resume"), 1050);
        Group(g, 140, T("Resume points", "Puntos de reanudación"), 5, true);
        string[][] items = {
            new[] { T("Instant resume at launch", "Reanudar al instante al arrancar"), T("Skips the main menu: loads your latest save", "Sin pasar por el menú: carga tu última partida") },
            new[] { T("When you pause (Esc)", "Al pausar (Esc)"), T("Snapshot of the moment you stopped", "Guarda el momento exacto en que paraste") },
            new[] { T("When you exit", "Al salir"), T("Saves before leaving to menu or desktop", "Guarda antes de salir al menú o al escritorio") },
            new[] { T("Every 10 minutes", "Cada 10 minutos"), T("Real play time only · 5 / 10 / 15 / 30", "Solo tiempo de juego real · 5 / 10 / 15 / 30") },
            new[] { T("F7 · Save and exit", "F7 · Guardar y salir"), T("One press, like a console power button", "Una pulsación, como el botón de una consola") },
        };
        float y = 214;
        foreach (string[] it in items)
        {
            using (Brush a = new SolidBrush(Amber)) g.FillEllipse(a, 188, y + 13, 14, 14);
            using (Font f = Semi(27)) Text(g, it[0], f, White, 220, y);
            using (Font f = UI(21)) Text(g, it[1], f, Muted, 220, y + 40);
            y += 104;
        }
        using (Font f = UI(21))
        {
            Text(g, T("Never saves in combat, dialogue or cutscenes.", "Nunca guarda en combate, diálogos ni escenas."), f, Muted, 184, 770);
            Text(g, T("Uses the quick save slot (1, overwritten).", "Usa la ranura de guardado rápido (1, se sobrescribe)."), f, Muted, 184, 804);
            Text(g, "Remastered 5.x · W3MM · " + T("no files replaced", "sin reemplazar archivos"), f, Amber, 184, 860);
        }

        // Options card mockup
        float cx = 790, cy = 330, cw = 560;
        using (GraphicsPath p = Round(cx, cy, cw, 560, 14)) Fill(g, p, Color.FromArgb(236, 24, 25, 27));
        using (Font f = UI(22)) Text(g, T("Options › Mods", "Opciones › Mods"), f, Muted, cx + 28, cy + 22);
        using (Font f = Semi(32)) Text(g, "Witcher Resume", f, White, cx + 28, cy + 52);
        string[][] opts = {
            new[] { T("Resume instantly at launch", "Reanudar al iniciar el juego"), T("On", "Activado") },
            new[] { T("Resume point when pausing", "Punto al pausar"), T("On", "Activado") },
            new[] { T("Resume point when exiting", "Punto al salir"), T("On", "Activado") },
            new[] { T("Periodic resume point", "Punto periódico"), T("10 min", "10 min") },
            new[] { T("Resume point type", "Tipo de punto"), T("Quick save", "Guardado rápido") },
            new[] { T("Suspend key action", "Tecla Suspender"), T("Desktop", "Escritorio") },
            new[] { T("\"Resumed\" notice", "Aviso \"Reanudado\""), T("On", "Activado") },
        };
        float oy = cy + 116;
        for (int i = 0; i < opts.Length; i++)
        {
            if (i == 0) using (GraphicsPath sel = Round(cx + 14, oy - 8, cw - 28, 54, 6)) Fill(g, sel, Color.FromArgb(70, 60, 120, 230));
            using (Font f = UI(22)) Text(g, opts[i][0], f, White, cx + 28, oy + 4);
            using (Font f = Semi(22)) TextRight(g, "‹ " + opts[i][1] + " ›", f, Amber, cx + cw - 26, oy + 4);
            oy += 62;
        }
        StatusArea(g, "WITCHER RESUME");
        using (Font big = Display(56)) TextRight(g, T("Close it. Come back. Keep going.", "Ciérralo. Vuelve. Sigue."), big, Ink, 1880, 960);
        g.Dispose();
        return bmp;
    }

    static int Main(string[] args)
    {
        string root = args[0];
        SceneImg = Image.FromFile(Path.Combine(args[1], "scene.png"));
        RavenImg = Image.FromFile(Path.Combine(args[1], "raven_art.png"));
        IconImg = Image.FromFile(Path.Combine(args[1], "icon_256.png"));
        foreach (bool es in new[] { false, true })
        {
            Es = es;
            string dir = Path.Combine(root, es ? "es" : "en");
            Directory.CreateDirectory(dir);
            Save(Cover(), Path.Combine(dir, "01-Witcher-Resume.png"));
            Save(AppHowTo(), Path.Combine(dir, es ? "02-App-Como-se-usa.png" : "02-App-How-to-use.png"));
            Save(ModPoints(), Path.Combine(dir, es ? "03-Mod-Puntos-de-reanudacion.png" : "03-Mod-Resume-points.png"));
        }
        return 0;
    }

    static void Save(Bitmap b, string path)
    {
        using (MemoryStream ms = new MemoryStream())
        {
            b.Save(ms, ImageFormat.Png);
            File.WriteAllBytes(path, ms.ToArray());
        }
        b.Dispose();
    }
}
