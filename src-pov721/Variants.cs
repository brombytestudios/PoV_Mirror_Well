// Wuerfeln und Speichern der zwei Spiegelbilder, ohne Unity (offline testbar: Tools\PoVMirrorWell\test\VariantTest.cs).
// Regel des Nutzers (03.12.2026, Modell 2): mit 1,5 % werden alle veraenderbaren Zeilen verdoppelt; sonst werden bei
// 6 Zeilen 2-3, bei 7 Zeilen (mit Divine-Zeile) 2-4 Zeilen umgedreht und der Rest verdoppelt. Nie alle umgedreht.
// Effekt-Affixe (PoVs OncePerFamily), Implicits und Ascended bleiben unveraendert und zaehlen nicht mit.
//
// Variante als Text: je PoV-Eigenschaft ein Zeichen (D verdoppelt, N umgedreht, = unveraendert), dann '/' und ein
// Zeichen fuer die Divine-Zeile ('-' ohne Divine). Beispiel "DN=DDN/D".
// Offene Wahl am Ring: m_customData["senfdeckel.well.pending"] = "1|<Fingerabdruck>|<Variante A>|<Variante B>".
// Gewaehlte Variante:  m_customData["senfdeckel.reflected"]  = "1|<Variante>".
using System;
using System.Collections.Generic;

namespace Senfdeckel.PoVMirrorWell
{
    public static class Variants
    {
        public const char Doubled = 'D', Inverted = 'N', Same = '=', NoDivine = '-';

        public class Rules
        {
            public double Jackpot = 0.015;
            public int InvertMin = 2, InvertMax6 = 3, InvertMax7 = 4;
        }

        // lines: Anzahl PoV-Eigenschaften; changeable: deren Indizes, die sich aendern duerfen; divine: Divine-Zeile da
        // (immer veraenderbar). total: Zeilen fuer die Regel (Praefixe + Suffixe + Divine, normal 6 oder 7).
        public static string Roll(Random rng, int lines, IList<int> changeable, bool divine, int total, Rules r, out bool jackpot)
        {
            var pool = new List<int>(changeable);
            if (divine) pool.Add(lines); // Index "lines" = Divine-Zeile
            char[] v = new char[lines + 1];
            for (int i = 0; i < lines; i++) v[i] = Same;
            v[lines] = divine ? Same : NoDivine;
            jackpot = false;
            if (pool.Count > 0)
            {
                foreach (int p in pool) v[p] = Doubled;
                if (rng.NextDouble() < r.Jackpot) jackpot = true;
                else
                {
                    int max = Math.Min(total >= 7 ? r.InvertMax7 : r.InvertMax6, pool.Count - 1);
                    int min = Math.Max(0, Math.Min(r.InvertMin, max));
                    int k = min + rng.Next(Math.Max(0, max - min) + 1);
                    for (int i = 0; i < k; i++)
                    {
                        int j = i + rng.Next(pool.Count - i);
                        int t = pool[i]; pool[i] = pool[j]; pool[j] = t;
                        v[pool[i]] = Inverted;
                    }
                }
            }
            return new string(v, 0, lines) + "/" + v[lines];
        }

        // Zwei verschiedene Varianten (bei sehr wenigen Moeglichkeiten notfalls gleiche).
        public static void RollPair(Random rng, int lines, IList<int> changeable, bool divine, int total, Rules r, out string a, out string b)
        {
            bool j;
            a = Roll(rng, lines, changeable, divine, total, r, out j);
            b = a;
            for (int tries = 0; tries < 40 && b == a; tries++) b = Roll(rng, lines, changeable, divine, total, r, out j);
        }

        public static float Factor(char c, float dbl, float inv)
        {
            return c == Doubled ? dbl : c == Inverted ? inv : 1f;
        }

        // Faktoren je PoV-Eigenschaft; divine = Faktor der Divine-Zeile (1 ohne).
        public static bool Factors(string variant, int lines, float dbl, float inv, out float[] f, out float divine)
        {
            f = null; divine = 1f;
            if (variant == null || variant.Length != lines + 2 || variant[lines] != '/') return false;
            f = new float[lines];
            for (int i = 0; i < lines; i++)
            {
                char c = variant[i];
                if (c != Doubled && c != Inverted && c != Same) return false;
                f[i] = Factor(c, dbl, inv);
            }
            char d = variant[lines + 1];
            if (d != Doubled && d != Inverted && d != Same && d != NoDivine) return false;
            divine = d == NoDivine ? 1f : Factor(d, dbl, inv);
            return true;
        }

        public static bool AllDoubled(string variant)
        {
            if (string.IsNullOrEmpty(variant)) return false;
            bool any = false;
            foreach (char c in variant)
            {
                if (c == Inverted) return false;
                if (c == Doubled) any = true;
            }
            return any;
        }

        public static int Count(string variant, char what)
        {
            int n = 0;
            if (variant != null) foreach (char c in variant) if (c == what) n++;
            return n;
        }

        public static string EncodePending(string sig, string a, string b)
        {
            return "1|" + sig + "|" + a + "|" + b;
        }

        public static bool DecodePending(string raw, out string sig, out string a, out string b)
        {
            sig = a = b = null;
            if (string.IsNullOrEmpty(raw)) return false;
            string[] p = raw.Split('|');
            if (p.Length != 4 || p[0] != "1") return false;
            sig = p[1]; a = p[2]; b = p[3];
            return a.Length > 2 && b.Length > 2;
        }
    }
}
