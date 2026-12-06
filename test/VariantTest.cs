// Offline-Test fuer Variants.cs und Signs.cs (ohne Unity/Valheim). Bauen und starten:
//   csc /nologo /out:<tmp>\VariantTest.exe test\VariantTest.cs src\Variants.cs src\Signs.cs ; <tmp>\VariantTest.exe
// Prueft: Anteil "alle verdoppelt" ~1,5 %, Zahl umgedrehter Zeilen 2-3 (6 Zeilen) bzw. 2-4 (7 Zeilen), nie alle umgedreht,
// feste Zeilen bleiben "=", Paare verschieden, Faktoren und Speicherformat, Vorzeichen-Texte.
using System;
using System.Collections.Generic;
using Senfdeckel.PoVMirrorWell;

static class VariantTest
{
    static int fails;

    static void Check(bool ok, string what)
    {
        if (!ok) { fails++; Console.WriteLine("FEHLER: " + what); }
    }

    static void Case(string name, int lines, int[] changeable, bool divine, int total, int minInv, int maxInv, int n, Random rng)
    {
        var rules = new Variants.Rules();
        int jack = 0;
        var hist = new Dictionary<int, int>();
        var fixedSet = new HashSet<int>();
        for (int i = 0; i < lines; i++) fixedSet.Add(i);
        foreach (int c in changeable) fixedSet.Remove(c);
        int pool = changeable.Length + (divine ? 1 : 0);
        for (int t = 0; t < n; t++)
        {
            bool j;
            string v = Variants.Roll(rng, lines, changeable, divine, total, rules, out j);
            Check(v.Length == lines + 2 && v[lines] == '/', name + ": Format " + v);
            int inv = Variants.Count(v, Variants.Inverted), dbl = Variants.Count(v, Variants.Doubled);
            foreach (int f in fixedSet) Check(v[f] == Variants.Same, name + ": feste Zeile " + f + " veraendert in " + v);
            Check(divine ? v[lines + 1] != Variants.NoDivine : v[lines + 1] == Variants.NoDivine, name + ": Divine-Zeichen " + v);
            Check(inv + dbl == pool, name + ": " + (inv + dbl) + " statt " + pool + " veraenderte Zeilen in " + v);
            Check(inv < pool, name + ": alle umgedreht " + v);
            if (j) { jack++; Check(inv == 0 && Variants.AllDoubled(v), name + ": Jackpot mit Umdrehung " + v); }
            else Check(inv >= minInv && inv <= maxInv, name + ": " + inv + " umgedreht ausserhalb " + minInv + "-" + maxInv + " in " + v);
            if (!j) { int c; hist.TryGetValue(inv, out c); hist[inv] = c + 1; }
            float[] fs; float df;
            Check(Variants.Factors(v, lines, 2f, -1f, out fs, out df), name + ": Factors lehnt ab " + v);
            for (int i = 0; i < lines; i++)
                Check(fs[i] == (v[i] == 'D' ? 2f : v[i] == 'N' ? -1f : 1f), name + ": Faktor " + i + " in " + v);
            Check(df == (v[lines + 1] == 'D' ? 2f : v[lines + 1] == 'N' ? -1f : 1f), name + ": Divine-Faktor in " + v);
        }
        double share = 100.0 * jack / n;
        Check(Math.Abs(share - 1.5) < 0.25, name + ": Jackpot " + share.ToString("0.00") + " % statt ~1,5 %");
        var parts = new List<string>();
        var keys = new List<int>(hist.Keys); keys.Sort();
        foreach (int k in keys) parts.Add(k + " umgedreht: " + (100.0 * hist[k] / n).ToString("0.0") + " %");
        Console.WriteLine(name + ": " + n + " Wuerfe, alle verdoppelt " + share.ToString("0.00") + " %, " + string.Join(", ", parts.ToArray()));

        int same = 0;
        for (int t = 0; t < 20000; t++)
        {
            string a, b;
            Variants.RollPair(rng, lines, changeable, divine, total, rules, out a, out b);
            if (a == b) same++;
            string sig, a2, b2;
            Check(Variants.DecodePending(Variants.EncodePending("1a2b3c4d", a, b), out sig, out a2, out b2) && sig == "1a2b3c4d" && a2 == a && b2 == b, name + ": Speicherformat");
        }
        Check(same == 0, name + ": " + same + " gleiche Paare");
    }

    static int Main()
    {
        var rng = new Random(12345);
        const int N = 400000;
        Case("6 Zeilen", 6, new[] { 0, 1, 2, 3, 4, 5 }, false, 6, 2, 3, N, rng);
        Case("7 Zeilen (Divine)", 6, new[] { 0, 1, 2, 3, 4, 5 }, true, 7, 2, 4, N, rng);
        Case("6 Zeilen, 1 Effekt-Affix", 6, new[] { 0, 1, 3, 4, 5 }, false, 6, 2, 3, N, rng);
        Case("3 veraenderbar", 6, new[] { 1, 3, 5 }, false, 6, 2, 2, N, rng);
        Case("8 Affixe (Implicit vorn)", 8, new[] { 2, 3, 4, 5, 6, 7 }, true, 7, 2, 4, N, rng);

        // Speicherformat: kaputte Eintraege werden abgelehnt.
        string s, a, b;
        Check(!Variants.DecodePending("", out s, out a, out b), "leer");
        Check(!Variants.DecodePending("2|x|DDN/-|NDD/-", out s, out a, out b), "falsche Version");
        Check(!Variants.DecodePending("1|x|DDN/-", out s, out a, out b), "zu kurz");
        float[] f; float d;
        Check(!Variants.Factors("DDN/-", 4, 2f, -1f, out f, out d), "falsche Laenge");
        Check(!Variants.Factors("DXN=/-", 4, 2f, -1f, out f, out d), "falsches Zeichen");

        // Vorzeichen
        string[][] signs = {
            new[] { "+-20 to maximum health", "-20 to maximum health" },
            new[] { "+-12.5% to fire resistance", "-12.5% to fire resistance" },
            new[] { "-20% increased item damage", "20% reduced item damage" },
            new[] { "-8% reduced stamina cost of attacks with this item", "8% increased stamina cost of attacks with this item" },
            new[] { "-15% more fire damage", "15% less fire damage" },
            new[] { "40% increased item armour", "40% increased item armour" },
            new[] { "+24 to Might", "+24 to Might" },
            new[] { "Adds 5-10 fire damage", "Adds 5-10 fire damage" },
            new[] { "Adds 5-10% increased x", "Adds 5-10% increased x" },
            new[] { "-30 to maximum stamina", "-30 to maximum stamina" } };
        foreach (string[] p in signs)
        {
            string got = Signs.Fix(p[0]);
            Check(got == p[1], "Signs: \"" + p[0] + "\" -> \"" + got + "\" statt \"" + p[1] + "\"");
        }

        Console.WriteLine(fails == 0 ? "ALLE PRUEFUNGEN BESTANDEN" : fails + " FEHLER");
        return fails == 0 ? 0 : 1;
    }
}
