// Skizze des Brunnenfensters 1.1.0 (nur Vorschau, kein Spielbild): dieselbe Anordnung wie WellWindow.cs (Masse in
// Canvas-Einheiten, Ursprung oben links), Farben und Formen nach SeneaL UI 1.2.10 (Palette und Stile per Mono.Cecil aus
// SeneaL-UI.dll gelesen: Panel, PanelInner, Card, Req, RowOn, Track, Btn, BtnDark). Schriften sind Windows-Ersatz
// (Constantia fuer SeneaLs "Forum", Cambria fuer den Fliesstext), Ring- und Staub-Symbole sind Platzhalter.
// Texte der Ringzeilen: echte PoV-6.0.16-Texte (offline aus PoVs Katalog erzeugt), Vorzeichen wie Signs.Fix.
// Aufruf: Make-WindowSketch.ps1 -> model\preview\W3_fenster-ring.png, W3_fenster-wahl.png
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;

static class WindowSketch
{
    const float W = 920f, H = 620f, PadX = 22f, ListW = 290f, Gap = 20f, Top = 92f, Bottom = 58f, RowH = 44f, RowGap = 4f, ListTop = 56f, BtnH = 50f;
    const float Margin = 90f, Scale = 1.5f;

    static readonly Color Parchment = Rgb(0xEF, 0xE6, 0xD3), Ash = Rgb(0xA9, 0x9C, 0x86), Linen = Rgb(0xCF, 0xC3, 0xAB),
        Ink = Rgb(0x2A, 0x1F, 0x0A), Moss = Rgb(0x8F, 0xBF, 0x6A), Blood = Rgb(0xC9, 0x4A, 0x3D),
        Purple = Rgb(0xA3, 0x5B, 0xFF), PurpleLight = Rgb(0xC9, 0x9B, 0xFF);
    static readonly Color Label = Lerp(Ash, PurpleLight, 0.6f);
    static Color Brass(float a) { return Color.FromArgb((int)(a * 255), 214, 178, 110); }

    static string FTitle = "Constantia", FBody = "Cambria";

    static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : "preview";
        Directory.CreateDirectory(outDir);
        Render(Path.Combine(outDir, "W3_fenster-ring.png"), false);
        Render(Path.Combine(outDir, "W3_fenster-wahl.png"), true);
        Console.WriteLine("Skizzen geschrieben: " + outDir);
        return 0;
    }

    class Ring { public string Name, State; public bool Worn, On; public Color Gem; }

    static void Render(string file, bool choice)
    {
        int bw = (int)((W + 2 * Margin) * Scale), bh = (int)((H + 2 * Margin) * Scale);
        using (Bitmap bmp = new Bitmap(bw, bh))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            // "Spielwelt" dahinter (nur Stimmung) und SeneaLs Abdunkeln (Shade 0,45)
            using (var lg = new LinearGradientBrush(new Rectangle(0, 0, bw, bh), Rgb(0x55, 0x4A, 0x5E), Rgb(0x1E, 0x22, 0x2A), 70f))
                g.FillRectangle(lg, 0, 0, bw, bh);
            using (var b = new SolidBrush(Color.FromArgb(115, 0, 0, 0))) g.FillRectangle(b, 0, 0, bw, bh);
            g.ScaleTransform(Scale, Scale);
            g.TranslateTransform(Margin, Margin);

            // Rahmen (Panel): Schatten, Verlauf, Messinglinie; Innenlinie (PanelInner)
            for (int i = 14; i >= 1; i--)
                using (var b = new SolidBrush(Color.FromArgb((int)(10 + 5 * (14 - i) * 0.35f), 0, 0, 0)))
                    FillRound(g, b, new RectangleF(-i * 1.6f, -i * 1.6f + 10f, W + i * 3.2f, H + i * 3.2f), 10f + i);
            using (var lg = new LinearGradientBrush(new RectangleF(0, 0, W, H), Color.FromArgb(235, 29, 24, 21), Color.FromArgb(237, 19, 15, 12), 90f))
                FillRound(g, lg, new RectangleF(0, 0, W, H), 10f);
            DrawRound(g, Brass(0.32f), new RectangleF(0, 0, W, H), 10f);
            DrawRound(g, Brass(0.12f), new RectangleF(5, 5, W - 10, H - 10), 6f);

            // Titel mit Zierlinien und Rauten
            float tw = Spaced(g, "MIRROR WELL", Font(FTitle, 24f, FontStyle.Regular), PurpleLight, W / 2f, 32f, 0.14f, true);
            float half = (W - 2 * PadX) / 2f, ruleW = Math.Max(40f, half - tw / 2f - 30f - 70f);
            Rule(g, W / 2f - tw / 2f - 28f - ruleW, 32f, ruleW, true, Color.FromArgb(153, PurpleLight));
            Rule(g, W / 2f + tw / 2f + 28f, 32f, ruleW, false, Color.FromArgb(153, PurpleLight));
            Diamond(g, W / 2f - tw / 2f - 17f, 32f, Purple);
            Diamond(g, W / 2f + tw / 2f + 17f, 32f, Purple);
            Text(g, "Lay a full rare ring into the water and pay: it shows two reflections, and one of them becomes the ring.",
                Font(FBody, 14f, FontStyle.Regular), Linen, new RectangleF(PadX + 60, 52, W - 2 * PadX - 120, 22), StringAlignment.Center);

            // Schliessen (BtnDark 38 x 36, Phosphor-x)
            RectangleF cb = new RectangleF(W - 14 - 38, 14, 38, 36);
            using (var lg = new LinearGradientBrush(cb, Rgb(0x3D, 0x32, 0x29), Rgb(0x22, 0x1B, 0x16), 90f)) FillRound(g, lg, cb, 7f);
            DrawRound(g, Brass(0.5f), cb, 7f);
            using (var p = new Pen(Ash, 1.6f)) { float cx = cb.X + 19, cy = cb.Y + 18; g.DrawLine(p, cx - 5, cy - 5, cx + 5, cy + 5); g.DrawLine(p, cx - 5, cy + 5, cx + 5, cy - 5); }

            // Liste
            var rings = new List<Ring>();
            rings.Add(new Ring { Name = "Ring of the Stone Grip", State = choice ? "<color=#C99BFF>Choose a reflection</color>" : "Can be reflected", On = true, Gem = Rgb(0xB0, 0x8A, 0x55) });
            rings.Add(new Ring { Name = "Ring of Embers", State = "<color=#C99BFF>Reflected</color>", Gem = Rgb(0xD0, 0x5A, 0x3A) });
            rings.Add(new Ring { Name = "Ring of the Wolf", State = "Worn - take it off to reflect it", Worn = true, Gem = Rgb(0x8A, 0xA8, 0xC8) });
            rings.Add(new Ring { Name = "Ring of Frost Ward", State = "Worn - take it off to reflect it", Worn = true, Gem = Rgb(0x7A, 0xC8, 0xE0) });
            rings.Add(new Ring { Name = "Ring of Thunder", State = "Worn - take it off to reflect it", Worn = true, Gem = Rgb(0xE0, 0xD0, 0x6A) });
            rings.Add(new Ring { Name = "Ring of the Deep", State = "Worn - take it off to reflect it", Worn = true, Gem = Rgb(0x5A, 0x9A, 0x8A) });
            Spaced(g, "YOUR RINGS (" + rings.Count + ")", Font(FBody, 11f, FontStyle.Bold), Label, PadX + 4, Top + 8, 0.18f, false);
            Text(g, "Worn rings are listed last. Take one off to reflect it.", Font(FBody, 12f, FontStyle.Regular), Ash,
                new RectangleF(PadX + 4, Top + 19, ListW - 8, 34), StringAlignment.Near);
            RectangleF lb = new RectangleF(PadX, Top + ListTop, ListW, H - Bottom - (Top + ListTop));
            using (var b = new SolidBrush(Color.FromArgb(168, 14, 11, 9))) FillRound(g, b, lb, 10f);
            DrawRound(g, Brass(0.24f), lb, 10f);
            for (int i = 0; i < rings.Count; i++)
            {
                Ring r = rings[i];
                RectangleF row = new RectangleF(lb.X + 6, lb.Y + 6 + i * (RowH + RowGap), lb.Width - 18, RowH);
                float alpha = r.Worn ? 0.55f : 1f;
                if (r.On)
                {
                    using (var b = new SolidBrush(Color.FromArgb(46, Purple))) FillRound(g, b, row, 7f);
                    DrawRound(g, Color.FromArgb(150, Lerp(Brass(1f), PurpleLight, 0.6f)), row, 7f);
                }
                RectangleF slot = new RectangleF(row.X + 7, row.Y + 6, 32, 32);
                Slot(g, slot, alpha);
                RingIcon(g, slot, r.Worn ? Gray(r.Gem) : r.Gem, alpha);
                Text(g, r.Name, Font(FBody, 15f, FontStyle.Bold), Fade(Parchment, alpha), new RectangleF(row.X + 48, row.Y + 4, row.Width - 54, 20), StringAlignment.Near);
                Rich(g, r.State, row.X + 48, row.Y + 25, Font(FBody, 11f, FontStyle.Regular), Fade(Ash, alpha), 14f);
            }
            // Rollbalken: blendet sich aus, solange alle Zeilen passen (AutoHide), darum hier nicht gezeichnet.

            float rx = PadX + ListW + Gap, rw = W - rx - PadX, top = Top - 6, bottom = H - Bottom;
            if (!choice)
            {
                Spaced(g, "Ring of the Stone Grip", Font(FTitle, 22f, FontStyle.Regular), Parchment, rx, top + 15, 0.08f, false);
                Text(g, "Can be reflected", Font(FBody, 13f, FontStyle.Regular), Ash, new RectangleF(rx, top + 30, rw, 18), StringAlignment.Near);
                Rule(g, rx, top + 56, rw, false, Color.FromArgb(115, PurpleLight));
                string[] lines = {
                    "6% increased fire damage", "+4% spirit resistance", "+14 to maximum eitr",
                    "+2.5% to elemental resistances", "8% increased blunt damage", "5% increased jump distance" };
                float y = top + 68;
                foreach (string l in lines) { Rich(g, Emph(l, "#C99BFF"), rx, y, Font(FBody, 15f, FontStyle.Regular), Linen, 0f); y += 25f; }

                // Kosten-Chip (Req) und Hauptknopf (Btn)
                RectangleF cc = new RectangleF(rx, bottom - BtnH, rw - 216, BtnH);
                using (var b = new SolidBrush(Color.FromArgb(77, 0, 0, 0))) FillRound(g, b, cc, 8f);
                DrawRound(g, Brass(0.25f), cc, 8f);
                RectangleF cs = new RectangleF(cc.X + 8, cc.Y + 7, 36, 36);
                Slot(g, cs, 1f);
                DustIcon(g, cs);
                Text(g, "Divine Azurite Dust", Font(FBody, 14f, FontStyle.Bold), Parchment, new RectangleF(cc.X + 54, cc.Y + 13, 200, 24), StringAlignment.Near);
                Text(g, "25", Font(FTitle, 18f, FontStyle.Regular), PurpleLight, new RectangleF(cc.Right - 132, cc.Y + 3, 120, 24), StringAlignment.Far);
                Text(g, "you have 34", Font(FBody, 12f, FontStyle.Regular), Ash, new RectangleF(cc.Right - 132, cc.Y + 27, 120, 16), StringAlignment.Far);
                GoldButton(g, new RectangleF(rx + rw - 200, bottom - BtnH, 200, BtnH), "REFLECT", 20f, 0.14f);
                Text(g, "Reflect: pay and see two reflections. One of them must be taken; the ring then becomes Mirrored.",
                    Font(FBody, 14f, FontStyle.Regular), Linen, new RectangleF(PadX + 4, H - Bottom + 12, W - 2 * PadX - 4, 34), StringAlignment.Near, true);
            }
            else
            {
                float cw = (rw - 12f) / 2f;
                string[][] v = {
                    new[] { "D|6% increased fire damage|12% increased fire damage", "N|+4% spirit resistance|−4% spirit resistance",
                            "D|+14 to maximum eitr|+28 to maximum eitr", "D|+2.5% to elemental resistances|+5% to elemental resistances",
                            "N|8% increased blunt damage|8% reduced blunt damage", "D|5% increased jump distance|10% increased jump distance" },
                    new[] { "N|6% increased fire damage|6% reduced fire damage", "D|+4% spirit resistance|+8% spirit resistance",
                            "N|+14 to maximum eitr|-14 to maximum eitr", "D|+2.5% to elemental resistances|+5% to elemental resistances",
                            "D|8% increased blunt damage|16% increased blunt damage", "N|5% increased jump distance|5% reduced jump distance" } };
                for (int i = 0; i < 2; i++)
                {
                    RectangleF card = new RectangleF(rx + i * (cw + 12f), top, cw, bottom - top);
                    using (var b = new SolidBrush(Color.FromArgb(168, 14, 11, 9))) FillRound(g, b, card, 10f);
                    DrawRound(g, Brass(0.24f), card, 10f);
                    Spaced(g, i == 0 ? "REFLECTION A" : "REFLECTION B", Font(FBody, 11f, FontStyle.Bold), Label, card.X + 16, card.Y + 23, 0.18f, false);
                    Rule(g, card.X + 16, card.Y + 38, cw - 32, false, Color.FromArgb(115, PurpleLight));
                    float y = card.Y + 50;
                    foreach (string s in v[i])
                    {
                        string[] p = s.Split('|');
                        bool dbl = p[0] == "D";
                        string col = dbl ? "#8FBF6A" : "#C94A3D";
                        Rich(g, "<color=" + col + ">" + Emph(p[2], null) + "</color>  <color=#A99C86><size=78%>" + (dbl ? "x2" : "x-1") + "</size></color>",
                            card.X + 16, y, Font(FBody, 15f, FontStyle.Regular), Linen, 0f);
                        y += 25f;
                    }
                    GoldButton(g, new RectangleF(card.X + 16, card.Bottom - 14 - 46, cw - 32, 46), i == 0 ? "TAKE A" : "TAKE B", 18f, 0.10f);
                }
                Text(g, "The ring stays bound to the well until you take one reflection. You can leave and come back later.",
                    Font(FBody, 14f, FontStyle.Regular), Linen, new RectangleF(PadX + 4, H - Bottom + 12, W - 2 * PadX - 4, 34), StringAlignment.Near, true);
            }
            bmp.Save(file, ImageFormat.Png);
        }
    }

    // --- Bausteine ---

    static void GoldButton(Graphics g, RectangleF r, string text, float size, float spacing)
    {
        using (var b = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) FillRound(g, b, new RectangleF(r.X, r.Y + 3, r.Width, r.Height), 8f);
        using (var lg = new LinearGradientBrush(r, Rgb(0xE6, 0xC6, 0x7E), Rgb(0xB9, 0x8F, 0x3C), 90f)) FillRound(g, lg, r, 8f);
        DrawRound(g, Rgb(0x6B, 0x54, 0x26), r, 8f);
        using (var p = new Pen(Color.FromArgb(90, 255, 245, 210), 1f)) g.DrawLine(p, r.X + 6, r.Y + 1.5f, r.Right - 6, r.Y + 1.5f);
        Spaced(g, text, Font(FTitle, size, FontStyle.Regular), Ink, r.X + r.Width / 2f, r.Y + r.Height / 2f, spacing, true);
    }

    static void Slot(Graphics g, RectangleF r, float alpha)
    {
        using (var b = new SolidBrush(Color.FromArgb((int)(140 * alpha), 0, 0, 0))) FillRound(g, b, r, 6f);
        DrawRound(g, Brass(0.32f * alpha), r, 6f);
    }

    static void RingIcon(Graphics g, RectangleF s, Color gem, float alpha)
    {
        float cx = s.X + s.Width / 2f, cy = s.Y + s.Height / 2f + 2f, rad = s.Width * 0.27f;
        using (var p = new Pen(Fade(Rgb(0xB8, 0xB4, 0xAA), alpha), 3f)) g.DrawEllipse(p, cx - rad, cy - rad * 0.85f, rad * 2, rad * 1.7f);
        using (var b = new SolidBrush(Fade(gem, alpha))) g.FillEllipse(b, cx - 4.5f, cy - rad * 0.85f - 6f, 9f, 9f);
        using (var b = new SolidBrush(Fade(Color.White, alpha * 0.6f))) g.FillEllipse(b, cx - 2f, cy - rad * 0.85f - 4.5f, 3f, 3f);
    }

    static void DustIcon(Graphics g, RectangleF s)
    {
        var rnd = new Random(7);
        float cx = s.X + s.Width / 2f, cy = s.Y + s.Height / 2f + 4f;
        using (var b = new SolidBrush(Rgb(0x6A, 0x3E, 0xB0))) g.FillEllipse(b, cx - 12, cy - 6, 24, 12);
        for (int i = 0; i < 26; i++)
        {
            float a = (float)(rnd.NextDouble() * Math.PI * 2), d = (float)rnd.NextDouble();
            float x = cx + (float)Math.Cos(a) * 11f * d, y = cy - 3f + (float)Math.Sin(a) * 5f * d - (1f - d) * 6f;
            using (var b = new SolidBrush(Lerp(Purple, Color.White, (float)rnd.NextDouble() * 0.6f))) g.FillEllipse(b, x - 1.3f, y - 1.3f, 2.6f, 2.6f);
        }
    }

    static void Rule(Graphics g, float x, float y, float w, bool rise, Color c)
    {
        RectangleF r = new RectangleF(x, y - 0.5f, w, 1f);
        Color a = Color.FromArgb(0, c), b = c;
        using (var lg = new LinearGradientBrush(new RectangleF(x - 1, y - 1, w + 2, 2), rise ? a : b, rise ? b : a, 0f)) g.FillRectangle(lg, r);
    }

    static void Diamond(Graphics g, float cx, float cy, Color c)
    {
        PointF[] p = { new PointF(cx, cy - 4.2f), new PointF(cx + 4.2f, cy), new PointF(cx, cy + 4.2f), new PointF(cx - 4.2f, cy) };
        using (var b = new SolidBrush(c)) g.FillPolygon(b, p);
    }

    static Font Font(string family, float px, FontStyle st) { return new Font(family, px, st, GraphicsUnit.Pixel); }

    static void Text(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment al, bool vcenter = false)
    {
        using (var b = new SolidBrush(c))
        using (var sf = new StringFormat { Alignment = al, LineAlignment = vcenter ? StringAlignment.Center : StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter })
            g.DrawString(s, f, b, r, sf);
    }

    // Grossbuchstaben mit Zeichenabstand (TMP characterSpacing in em/100); Rueckgabe: Breite.
    static float Spaced(Graphics g, string s, Font f, Color c, float x, float yCenter, float spacingEm, bool center)
    {
        var sf = StringFormat.GenericTypographic;
        float sp = f.Size * spacingEm, w = 0f;
        foreach (char ch in s) w += g.MeasureString(ch.ToString(), f, 1000, sf).Width + sp;
        w -= sp;
        float cx = center ? x - w / 2f : x, h = f.GetHeight(g);
        using (var b = new SolidBrush(c))
            foreach (char ch in s)
            {
                g.DrawString(ch.ToString(), f, b, cx, yCenter - h / 2f, sf);
                cx += g.MeasureString(ch.ToString(), f, 1000, sf).Width + sp;
            }
        return w;
    }

    // Kleiner Rich-Text-Zeichner fuer <color=#..>, <b>, <size=..%> (eine Zeile).
    static void Rich(Graphics g, string s, float x, float y, Font baseFont, Color baseColor, float lineH)
    {
        var colors = new Stack<Color>();
        colors.Push(baseColor);
        bool bold = false;
        float size = baseFont.Size, cx = x;
        var sf = StringFormat.GenericTypographic;
        sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
        int i = 0;
        while (i < s.Length)
        {
            if (s[i] == '<')
            {
                int e = s.IndexOf('>', i);
                string tag = s.Substring(i + 1, e - i - 1);
                if (tag.StartsWith("color=")) colors.Push(ColorTranslator.FromHtml(tag.Substring(6)));
                else if (tag == "/color" && colors.Count > 1) colors.Pop();
                else if (tag == "b") bold = true;
                else if (tag == "/b") bold = false;
                else if (tag.StartsWith("size=")) size = baseFont.Size * float.Parse(tag.Substring(5).TrimEnd('%'), CultureInfo.InvariantCulture) / 100f;
                else if (tag == "/size") size = baseFont.Size;
                i = e + 1;
                continue;
            }
            int j = s.IndexOf('<', i);
            if (j < 0) j = s.Length;
            string run = s.Substring(i, j - i);
            using (Font f = new Font(baseFont.FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            using (var b = new SolidBrush(colors.Peek()))
            {
                float dy = (baseFont.Size - size) * 0.8f;
                g.DrawString(run, f, b, cx, y + dy, sf);
                cx += g.MeasureString(run, f, 2000, sf).Width;
            }
            i = j;
        }
    }

    // Wie WellWindow.Emphasize: Zahlen fett (und farbig).
    static string Emph(string s, string color)
    {
        var sb = new System.Text.StringBuilder();
        int i = 0;
        while (i < s.Length)
        {
            char c = s[i];
            bool sign = (c == '+' || c == '-' || c == '−') && i + 1 < s.Length && char.IsDigit(s[i + 1]);
            if (char.IsDigit(c) || sign)
            {
                int j = i + 1;
                while (j < s.Length && (char.IsDigit(s[j]) || (s[j] == '.' && j + 1 < s.Length && char.IsDigit(s[j + 1])))) j++;
                if (j < s.Length && s[j] == '%') j++;
                sb.Append("<b>");
                if (color != null) sb.Append("<color=").Append(color).Append('>');
                sb.Append(s, i, j - i);
                if (color != null) sb.Append("</color>");
                sb.Append("</b>");
                i = j;
                continue;
            }
            sb.Append(c);
            i++;
        }
        return sb.ToString();
    }

    static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static void FillRound(Graphics g, Brush b, RectangleF r, float rad) { using (var p = Round(r, rad)) g.FillPath(b, p); }

    static void DrawRound(Graphics g, Color c, RectangleF r, float rad)
    {
        using (var p = Round(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), rad))
        using (var pen = new Pen(c, 1f)) g.DrawPath(pen, p);
    }

    static Color Rgb(int r, int g, int b) { return Color.FromArgb(255, r, g, b); }
    static Color Fade(Color c, float a) { return Color.FromArgb((int)(c.A * a), c.R, c.G, c.B); }
    static Color Gray(Color c) { int v = (c.R + c.G + c.B) / 3; return Color.FromArgb(c.A, v, v, v); }
    static Color Lerp(Color a, Color b, float t)
    {
        return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }
}
