// Vorschau und Pruefung des Spiegelbrunnen-Modells (nur Vorschau; Einstieg /main:RecyclerModel.WellPreview).
// Ergebnis in <Ausgabeordner>:
//  W2_huellenpruefung.txt  Huellen alt/neu, Unity-Meshdaten (wie im Plugin), Shader-Regel, Roentgen-Zaehlung
//  W2_roentgen.png         alt/neu aus sechs Richtungen ohne Boden, Rueckseiten magenta
//  W2_vergleich.png        alt (1.0.0-Geometrie) neben neu, sechs Richtungen, Laufzeit-Texturen und UVs
//  W2_*.png                grosse Ansichten des neuen Modells
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

namespace RecyclerModel
{
    static class WellPreview
    {
        static readonly string[] ViewNames = { "vorne", "rechts", "hinten", "links", "schräg von oben", "schräg von unten" };
        static readonly V3[] ViewEyes = {
            new V3(0.4f, 1.7f, 4.7f), new V3(4.7f, 1.7f, 0.4f), new V3(-0.4f, 1.7f, -4.7f),
            new V3(-4.7f, 1.7f, -0.4f), new V3(-2.6f, 4.4f, 3.0f), new V3(2.8f, -1.6f, 3.4f) };
        static readonly V3 Target = new V3(0f, 0.80f, 0f);

        public static Dictionary<int, string> PartNames() { return new Dictionary<int, string> { { 0, "Basin" }, { Designs.WellCrystal, "Crystal" } }; }
        public static Dictionary<int, V3> PartPivots() { return new Dictionary<int, V3> { { Designs.WellCrystal, Designs.CrystalPivot } }; }

        static int Main(string[] args)
        {
            string outDir = args.Length > 0 ? args[0] : "preview";
            Directory.CreateDirectory(outDir);
            DateTime t0 = DateTime.Now;
            Model oldM = Designs.MirrorWellOld(), newM = Designs.MirrorWell2();
            Model oldG = Designs.MirrorWellOld(), newG = Designs.MirrorWell2();
            oldG.Ground(9f); newG.Ground(9f);

            StringBuilder rep = new StringBuilder();
            rep.AppendLine("Huellenpruefung Spiegelbrunnen, " + DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
            rep.AppendLine("Regel wie im Plugin: Wicklung je Dreieck nach der Ecken-Normalen; Unity zeichnet nur Vorderseiten.");
            rep.AppendLine();
            rep.Append(Checks.Report("alt (Mirror Well 1.0.0)", Checks.Hull(oldM)));
            Checks.Result rn = Checks.Hull(newM);
            rep.Append(Checks.Report("neu (Mirror Well 1.1.0)", rn));
            int meshErrors, ruleErrors;
            rep.Append(Checks.UnityMesh(newM, MeshBuild.Build(newM, PartNames(), PartPivots()), out meshErrors));
            rep.AppendLine(Checks.MaterialRuleTests(out ruleErrors));
            rn.Failed += meshErrors + ruleErrors;
            rep.AppendLine();

            rep.AppendLine("Roentgen (ohne Boden; sichtbare Rueckseiten-Pixel bei 960 x 730):");
            List<Bitmap> xr = new List<Bitmap>();
            int newBack = 0;
            foreach (bool isNew in new[] { false, true })
            {
                StringBuilder line = new StringBuilder(isNew ? "  neu: " : "  alt: ");
                for (int v = 0; v < ViewEyes.Length; v++)
                {
                    Renderer r = new Renderer { XRay = true, Textured = true, W = 480, H = 365, Eye = ViewEyes[v], Target = Target };
                    xr.Add(r.Render(isNew ? newM : oldM));
                    line.Append(ViewNames[v]).Append(' ').Append(r.LastBackPixels).Append(v + 1 < ViewEyes.Length ? ", " : "");
                    if (isNew) newBack += r.LastBackPixels;
                }
                rep.AppendLine(line.ToString());
            }
            Sheet(Path.Combine(outDir, "W2_roentgen.png"), xr, 6, 480, 365, new[] { "alt (1.0.0)", "neu (1.1.0)" }, ViewNames);
            foreach (Bitmap b in xr) b.Dispose();

            List<Bitmap> cmp = new List<Bitmap>();
            for (int v = 0; v < ViewEyes.Length; v++)
                foreach (bool isNew in new[] { false, true })
                {
                    bool below = ViewEyes[v].Y < 0;
                    Renderer r = new Renderer { Textured = true, W = 560, H = 426, Eye = ViewEyes[v], Target = Target };
                    cmp.Add(r.Render(isNew ? (below ? newM : newG) : (below ? oldM : oldG)));
                }
            Sheet(Path.Combine(outDir, "W2_vergleich.png"), cmp, 2, 560, 426, ViewNames, new[] { "alt (1.0.0-Geometrie)", "neu (1.1.0)" });
            foreach (Bitmap b in cmp) b.Dispose();

            Big(newG, "W2_vorne-links.png", new V3(-2.8f, 2.2f, 3.4f), new V3(0, 0.75f, 0), outDir);
            Big(newG, "W2_vorne-rechts.png", new V3(2.9f, 1.9f, 3.2f), new V3(0, 0.75f, 0), outDir);
            Big(newG, "W2_nah-kristall.png", new V3(-1.1f, 1.75f, 1.5f), new V3(0, 1.15f, 0), outDir);
            Big(newG, "W2_nah-rune.png", new V3(0.5f, 0.75f, 1.9f), new V3(0, 0.55f, 0.6f), outDir);
            Big(newG, "W2_von-oben.png", new V3(-1.6f, 3.6f, 2.0f), new V3(0, 0.7f, 0), outDir);

            rep.AppendLine();
            rep.AppendLine("Ergebnis: " + (rn.Failed == 0 && newBack == 0 ? "neu bestanden (alle Huellen geschlossen und nach aussen, keine Rueckseite sichtbar)" : "neu NICHT bestanden"));
            File.WriteAllText(Path.Combine(outDir, "W2_huellenpruefung.txt"), rep.ToString(), new UTF8Encoding(false));
            Console.Write(rep.ToString());
            Console.WriteLine("Dauer " + (DateTime.Now - t0).TotalSeconds.ToString("F0") + " s");
            return rn.Failed == 0 && newBack == 0 ? 0 : 3;
        }

        static void Big(Model m, string file, V3 eye, V3 target, string outDir)
        {
            Renderer r = new Renderer { Textured = true, Eye = eye, Target = target };
            using (Bitmap b = r.Render(m)) b.Save(Path.Combine(outDir, file), ImageFormat.Png);
        }

        static void Sheet(string file, List<Bitmap> imgs, int cols, int w, int h, string[] rowTitles, string[] colTitles)
        {
            int rows = (imgs.Count + cols - 1) / cols, lw = 150, th = 30, pad = 8;
            using (Bitmap sheet = new Bitmap(lw + cols * (w + pad) + pad, th + rows * (h + pad) + pad))
            using (Graphics g = Graphics.FromImage(sheet))
            using (Font f = new Font("Segoe UI", 12, FontStyle.Bold))
            using (Brush txt = new SolidBrush(Color.FromArgb(235, 225, 205)))
            {
                g.Clear(Color.FromArgb(24, 24, 28));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                for (int c = 0; c < cols && c < colTitles.Length; c++) g.DrawString(colTitles[c], f, txt, lw + pad + c * (w + pad), 5);
                for (int r = 0; r < rows && r < rowTitles.Length; r++)
                    g.DrawString(rowTitles[r], f, txt, new RectangleF(6, th + pad + r * (h + pad) + h / 2 - 20, lw - 10, 60));
                for (int i = 0; i < imgs.Count; i++)
                {
                    int r = i / cols, c = i % cols;
                    g.DrawImage(imgs[i], new Rectangle(lw + pad + c * (w + pad), th + pad + r * (h + pad), w, h));
                }
                sheet.Save(file, ImageFormat.Png);
            }
        }
    }
}
