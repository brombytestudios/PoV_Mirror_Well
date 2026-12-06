// Modelle des Spiegelbrunnens fuer den Mesh-Baukasten des Recyclers (Tools\PoVRecycler\model\src: Geometry, DesignKit,
// Surfaces, MeshBuild). Ohne Unity/Drawing: das Plugin (ab Mirror Well 1.1.0) und die Vorschau kompilieren dieselbe Datei.
// Masse in Metern, Boden y = 0, Vorderseite +z, Achteck mit einer Seite nach vorn (Ecken bei 22,5 + k * 45 Grad).
//  MirrorWellOld(): Nachbau von 1.0.0 (WellModel.cs: Profile Plinth/Basin/Stump/Water, Oktaeder) - nur zum Vergleich.
//  MirrorWell2():   ueberarbeitet (Nutzer: "Der Mirror Well muss auch nochmal ueberarbeitet werden! Sieht nicht gut aus!").
//                   Teil 0 = Becken (fest), Teil 1 = Kristall (dreht und schwebt, Drehpunkt CrystalPivot).
using System;
using System.Collections.Generic;

namespace RecyclerModel
{
    static partial class Designs
    {
        public const int WellCrystal = 1;
        public static readonly V3 CrystalPivot = new V3(0f, 1.42f, 0f);
        const float Cos225 = 0.9238795f, Tan225 = 0.4142136f;

        static V3 DirDeg(double deg) { double a = deg * Math.PI / 180; return new V3((float)Math.Cos(a), 0, (float)Math.Sin(a)); }
        static float CornerR(float apothem) { return apothem / Cos225; }

        // --- 1.0.0 (nur Vergleich) ---
        public static Model MirrorWellOld()
        {
            Model m = new Model { Name = "W1_Spiegelbrunnen", Title = "Spiegelbrunnen 1.0.0" };
            Xf o = Xf.At(0, 0, 0);
            m.Lathe(o, new[] { 1.00f, 0.00f, 1.00f, 0.12f, 0.97f, 0.15f, 0.84f, 0.15f }, 8, 22.5f, M.Marble, false);
            m.Lathe(o, new[] { 0.86f, 0.15f, 0.80f, 0.30f, 0.82f, 0.60f, 0.92f, 0.65f, 0.92f, 0.76f, 0.88f, 0.80f,
                               0.74f, 0.80f, 0.70f, 0.76f, 0.70f, 0.55f, 0.00f, 0.55f }, 8, 22.5f, M.Marble, false);
            m.Lathe(o, new[] { 0.16f, 0.55f, 0.16f, 0.96f, 0.22f, 1.00f, 0.22f, 1.06f, 0.00f, 1.06f }, 8, 22.5f, M.Marble, false);
            m.Lathe(o, new[] { 0.70f, 0.70f, 0.00f, 0.70f }, 8, 22.5f, M.Mirror, false);
            m.Part = WellCrystal;
            m.Begin("gem", true);
            V3 c = CrystalPivot, top = c + new V3(0, 0.30f, 0), bot = c + new V3(0, -0.30f, 0);
            V3[] ring = { c + new V3(0.15f, 0, 0), c + new V3(0, 0, 0.15f), c + new V3(-0.15f, 0, 0), c + new V3(0, 0, -0.15f) };
            for (int i = 0; i < 4; i++)
            {
                V3 a = ring[i], b = ring[(i + 1) % 4];
                V3 nt = (a + b + top - c * 3).N, nb = (a + b + bot - c * 3).N;
                m.AddTri(top, a, b, nt, nt, nt, M.Amethyst, 1);
                m.AddTri(bot, a, b, nb, nb, nb, M.Amethyst, 1);
            }
            m.Part = 0;
            m.Glow(CrystalPivot, new V3(0.64f, 0.36f, 1.0f), 2.2f);
            return m;
        }

        // Block (Mitte c, Laengsrichtung along, Aussennormale outward), leicht verformt.
        static void Block(Model m, V3 c, V3 along, V3 outward, float len, float h, float depth, int mat, float disp, int seed)
        {
            V3 up = V3.Cross(outward.N, along.N).N;
            if (up.Y < 0) up = -up;
            int s = m.Tris.Count;
            m.Box(Xf.FromAxes(c, along.N, up, outward.N), new V3(len, h, depth), mat, Math.Min(0.03f, Math.Min(h, Math.Min(len, depth)) * 0.2f), AxisOf(along));
            if (disp > 0) m.Displace(s, disp, 3.2f, seed);
        }

        // Strich (Kasten) von a nach b in einer Flaeche mit Normale n.
        static void Stroke(Model m, V3 a, V3 b, V3 n, float width, float thick, int mat)
        {
            V3 d = b - a; float len = d.Len;
            V3 al = d.N, ac = V3.Cross(n.N, al).N;
            m.Box(Xf.FromAxes((a + b) * 0.5f, al, n.N, ac), new V3(len + width * 0.6f, thick, width), mat, 0f);
        }

        static readonly float[][] Runes = {
            new[] { 0f, -0.5f, 0f, 0.5f,  0f, 0.1f, -0.32f, 0.5f,  0f, 0.1f, 0.32f, 0.5f },                                    // Algiz
            new[] { -0.32f, -0.5f, -0.32f, 0.5f,  0.32f, -0.5f, 0.32f, 0.5f,  -0.32f, 0.5f, 0.32f, -0.5f,  -0.32f, -0.5f, 0.32f, 0.5f }, // Dagaz
            new[] { 0f, 0.5f, 0.3f, 0f,  0.3f, 0f, 0f, -0.5f,  0f, -0.5f, -0.3f, 0f,  -0.3f, 0f, 0f, 0.5f },                   // Ingwaz
            new[] { -0.2f, 0.5f, 0.2f, 0.12f,  0.2f, 0.12f, -0.2f, -0.12f,  -0.2f, -0.12f, 0.2f, -0.5f },                      // Sowilo
            new[] { 0f, 0.5f, 0.28f, 0.18f,  0.28f, 0.18f, 0f, -0.14f,  0f, -0.14f, -0.28f, 0.18f,  -0.28f, 0.18f, 0f, 0.5f,
                    0f, -0.14f, 0.3f, -0.5f,  0f, -0.14f, -0.3f, -0.5f } };                                                  // Othala

        static void RuneOn(Model m, V3 c, V3 right, V3 up, V3 n, float size, int which)
        {
            float[] s = Runes[which % Runes.Length];
            for (int i = 0; i + 3 < s.Length; i += 4)
                Stroke(m, c + right * (s[i] * size) + up * (s[i + 1] * size), c + right * (s[i + 2] * size) + up * (s[i + 3] * size), n, size * 0.11f, 0.008f, M.Violet);
        }

        static void SilverRivet(Model m, V3 p, V3 n, float r)
        {
            V3 nn = n.N;
            V3 t = Math.Abs(nn.Y) < 0.9f ? V3.Cross(nn, V3.Up).N : V3.Cross(nn, new V3(1, 0, 0)).N;
            m.Dome(Xf.FromAxes(p - nn * 0.001f, t, nn, V3.Cross(t, nn).N), r, r * 0.65f, 6, M.Silver, 0f, 1, true);
        }

        // Kleine Kristallgruppe (3 Steine) auf einer Flaeche bei p.
        static void Cluster(Model m, V3 p, V3 outward, int seed)
        {
            for (int i = 0; i < 3; i++)
            {
                float a = 360f * i / 3 + 40f * Tex.Hash(seed, i, 3);
                V3 d = DirDeg(a);
                V3 pos = p + d * 0.035f + new V3(0, 0.05f + 0.03f * i, 0);
                float tiltX = 18f + 16f * Tex.Hash(seed, i, 4), h = 0.07f + 0.05f * Tex.Hash(seed, i, 5);
                m.Gem(Xf.Make(pos, tiltX * d.Z, a, -tiltX * d.X), 0.026f + 0.012f * Tex.Hash(seed, i, 6), 0.02f, h, 0.05f, 5, M.Amethyst);
            }
        }

        public static Model MirrorWell2()
        {
            Model m = new Model { Name = "W2_Spiegelbrunnen", Title = "Spiegelbrunnen (neu)" };
            // --- Sockel: Kern, Seitenquader, Eckbloecke (Stein) ---
            m.Cyl(Xf.Make(new V3(0, 0.08f, 0), 0, 22.5f, 0), CornerR(0.74f), 0.16f, 8, M.Rock, true, false);
            for (int k = 0; k < 8; k++)
            {
                double th = 90 + 45 * k;
                V3 n = DirDeg(th), t = DirDeg(th + 90);
                float aMid = 0.92f - 0.13f;
                Block(m, n * aMid + new V3(0, 0.08f, 0), t, n, 2 * aMid * Tan225 - 0.014f, 0.155f + J(500 + k, 1, 0.006f), 0.26f, M.Stone, 0.012f, 500 + k);
                V3 cn = DirDeg(th + 22.5);
                Block(m, cn * 0.85f + new V3(0, 0.10f, 0), DirDeg(th + 112.5), cn, 0.24f, 0.20f, 0.24f, M.Stone, 0.014f, 520 + k);
            }
            // --- Beckenwand: Marmorplatten, Eckpilaster, Runenfelder, Silberbaender ---
            for (int k = 0; k < 8; k++)
            {
                double th = 90 + 45 * k;
                V3 n = DirDeg(th), t = DirDeg(th + 90), cn = DirDeg(th + 22.5);
                Block(m, n * 0.74f + new V3(0, 0.48f, 0), t, n, 2 * 0.74f * Tan225 - 0.01f, 0.56f, 0.12f, M.Marble, 0.002f, 540 + k);
                Block(m, cn * (CornerR(0.80f) - 0.05f) + new V3(0, 0.50f, 0), DirDeg(th + 112.5), cn, 0.13f, 0.60f, 0.13f, M.Marble, 0.002f, 560 + k);
                V3 face = n * 0.80f;
                RuneOn(m, face + n * 0.003f + new V3(0, 0.48f, 0), t, V3.Up, n, 0.22f, k);
                foreach (float yb in new[] { 0.27f, 0.70f })
                {
                    m.Box(Xf.FromAxes(face + n * 0.006f + new V3(0, yb, 0), t, n, V3.Up), new V3(0.54f, 0.012f, 0.035f), M.Silver, 0.003f);
                    foreach (float s in new[] { -0.23f, 0.23f }) SilverRivet(m, face + n * 0.012f + t * s + new V3(0, yb, 0), n, 0.012f);
                }
            }
            // --- Randabdeckung (geschlossener Ring mit sauberen Gehrungen) und Silberklammern ---
            float[] rim = { 0.86f, 0.76f, 0.86f, 0.80f, 0.84f, 0.83f, 0.66f, 0.83f, 0.64f, 0.81f, 0.64f, 0.76f, 0.86f, 0.76f };
            for (int i = 0; i < rim.Length; i += 2) rim[i] = CornerR(rim[i]);
            m.Lathe(Xf.At(0, 0, 0), rim, 8, 22.5f, M.Marble, true);
            for (int k = 0; k < 8; k++)
            {
                V3 cn = DirDeg(112.5 + 45 * k);
                V3 c = cn * CornerR(0.75f) + new V3(0, 0.834f, 0);
                m.Box(Xf.FromAxes(c + new V3(0, 0.004f, 0), cn, V3.Up, V3.Cross(cn, V3.Up).N), new V3(0.17f, 0.018f, 0.055f), M.Silver, 0.006f);
                SilverRivet(m, c + cn * 0.05f + new V3(0, 0.013f, 0), V3.Up, 0.011f);
                SilverRivet(m, c - cn * 0.05f + new V3(0, 0.013f, 0), V3.Up, 0.011f);
            }
            // --- Spiegelwasser: geschlossener Koerper, Oberflaeche mit feinen Wellen ---
            Pool(m, 0.68f, 0.745f, 0.50f);
            // --- Saeule mit Silberringen, Kapitell, Silberkrallen ---
            m.Cyl(Xf.Make(new V3(0, 0.75f, 0), 0, 22.5f, 0), CornerR(0.12f), 0.50f, 8, M.Marble, true, false);
            m.Ring(Xf.Make(new V3(0, 0.755f, 0), 0, 22.5f, 0), CornerR(0.15f), CornerR(0.118f), 0.03f, 8, M.Silver);
            m.Ring(Xf.Make(new V3(0, 0.93f, 0), 0, 22.5f, 0), CornerR(0.145f), CornerR(0.118f), 0.035f, 8, M.Silver);
            float[] cap = { 0.12f, 0.98f, 0.20f, 1.06f, 0.22f, 1.06f, 0.22f, 1.10f, 0f, 1.10f, 0f, 0.98f, 0.12f, 0.98f };
            for (int i = 0; i < cap.Length; i += 2) cap[i] = CornerR(cap[i]);
            m.Lathe(Xf.At(0, 0, 0), cap, 8, 22.5f, M.Marble, true);
            m.Ring(Xf.Make(new V3(0, 1.08f, 0), 0, 22.5f, 0), CornerR(0.235f), CornerR(0.215f), 0.03f, 8, M.Silver);
            for (int k = 0; k < 4; k++)
            {
                V3 d = DirDeg(45 + 90 * k);
                V3 p0 = d * 0.20f + new V3(0, 1.10f, 0), p1 = d * 0.225f + new V3(0, 1.19f, 0), p2 = d * 0.165f + new V3(0, 1.28f, 0);
                V3 side = V3.Cross(d, V3.Up).N;
                Stroke(m, p0, p1, V3.Cross(side, (p1 - p0).N).N, 0.040f, 0.028f, M.Silver);
                Stroke(m, p1, p2, V3.Cross(side, (p2 - p1).N).N, 0.032f, 0.024f, M.Silver);
                V3 e = (p2 - p1).N, x2 = V3.Cross(e, side).N;
                m.Cyl(Xf.FromAxes(p2 + e * 0.018f, side, e, x2), 0.022f, 0.036f, 4, M.Silver, true, false, 0.003f);
            }
            // --- Kristallgruppen auf drei Eckbloecken, Silberknoepfe auf den uebrigen ---
            for (int k = 0; k < 8; k++)
            {
                V3 cn = DirDeg(112.5 + 45 * k);
                V3 top = cn * 0.85f + new V3(0, 0.20f, 0);
                if (k == 2 || k == 4 || k == 7) Cluster(m, top, cn, 600 + k);
                else SilverRivet(m, top, V3.Up, 0.03f);
            }
            // --- Kristall (dreht): facettierter Amethyst mit drei Splittern ---
            m.Part = WellCrystal;
            m.Gem(Xf.At(CrystalPivot.X, CrystalPivot.Y, CrystalPivot.Z), 0.12f, 0.06f, 0.30f, 0.26f, 6, M.Amethyst);
            for (int i = 0; i < 3; i++)
            {
                float a = 120f * i + 20f;
                V3 d = DirDeg(a);
                V3 pos = CrystalPivot + d * 0.27f + new V3(0, i == 1 ? 0.09f : -0.06f * i - 0.02f, 0);
                m.Gem(Xf.Make(pos, 25f * d.Z, a, -25f * d.X), 0.032f, 0.012f, 0.075f, 0.06f, 5, M.Amethyst);
            }
            m.Part = 0;
            m.Glow(CrystalPivot, new V3(0.64f, 0.36f, 1.0f), 2.4f);
            return m;
        }

        // Wasserkoerper im Becken: Achteck (Apothem a), Oberflaeche bei yTop mit Wellen, Boden bei yBot; geschlossen.
        static void Pool(Model m, float a, float yTop, float yBot)
        {
            m.Begin("pool", true);
            const int K = 10, S = 4, N = 8 * S;
            float R = CornerR(a);
            V3[] corner = new V3[8];
            for (int j = 0; j < 8; j++) corner[j] = DirDeg(22.5 + 45 * j) * R;
            V3[] edge = new V3[N];
            for (int j = 0; j < 8; j++)
                for (int s = 0; s < S; s++) edge[j * S + s] = corner[j] + (corner[(j + 1) % 8] - corner[j]) * (s / (float)S);
            V3[,] pt = new V3[K + 1, N];
            V3[,] nm = new V3[K + 1, N];
            for (int k = 0; k <= K; k++)
                for (int i = 0; i < N; i++)
                {
                    V3 q = edge[i] * (k / (float)K);
                    float dx, dz;
                    float y = yTop + Ripple(q.X, q.Z, out dx, out dz);
                    pt[k, i] = new V3(q.X, y, q.Z);
                    nm[k, i] = new V3(-dx, 1f, -dz).N;
                }
            for (int k = 1; k <= K; k++)
                for (int i = 0; i < N; i++)
                {
                    int i2 = (i + 1) % N;
                    if (k == 1) m.AddTri(pt[0, 0], pt[1, i], pt[1, i2], nm[0, 0], nm[1, i], nm[1, i2], M.Mirror, 0);
                    else
                    {
                        m.AddTri(pt[k - 1, i], pt[k, i], pt[k, i2], nm[k - 1, i], nm[k, i], nm[k, i2], M.Mirror, 0);
                        m.AddTri(pt[k - 1, i], pt[k, i2], pt[k - 1, i2], nm[k - 1, i], nm[k, i2], nm[k - 1, i2], M.Mirror, 0);
                    }
                }
            V3 down = new V3(0, -1, 0), center = new V3(0, yBot, 0);
            for (int i = 0; i < N; i++)
            {
                int i2 = (i + 1) % N;
                V3 a0 = pt[K, i], a1 = pt[K, i2], b0 = new V3(a0.X, yBot, a0.Z), b1 = new V3(a1.X, yBot, a1.Z);
                V3 mid = (a0 + a1) * 0.5f, sn = new V3(mid.X, 0, mid.Z).N; // Seitenflaeche: nach aussen
                V3 en = V3.Cross(a1 - a0, V3.Up).N; if (V3.Dot(en, sn) < 0) en = -en;
                m.AddTri(a0, b0, b1, en, en, en, M.Mirror, 0);
                m.AddTri(a0, b1, a1, en, en, en, M.Mirror, 0);
                m.AddTri(center, b1, b0, down, down, down, M.Mirror, 0);
            }
        }

        // Feine, ringfoermige Wellen + leichte Querwellen; Rueckgabe: Hoehe, dazu die Ableitungen nach x und z.
        static float Ripple(float x, float z, out float dx, out float dz)
        {
            float r = (float)Math.Sqrt(x * x + z * z);
            const float A1 = 0.006f, K1 = 30f, A2 = 0.003f;
            float s1 = (float)Math.Sin(r * K1), c1 = (float)Math.Cos(r * K1);
            float fall = 0.35f + 0.65f * Math.Min(1f, r / 0.7f);
            float h = A1 * s1 * fall + A2 * (float)Math.Sin(x * 17f + z * 11f);
            float dr = A1 * (c1 * K1 * fall + s1 * (r < 0.7f ? 0.65f / 0.7f : 0f));
            float rx = r > 1e-4f ? x / r : 0f, rz = r > 1e-4f ? z / r : 0f;
            float cq = (float)Math.Cos(x * 17f + z * 11f) * A2;
            dx = dr * rx + cq * 17f;
            dz = dr * rz + cq * 11f;
            return h;
        }
    }
}
