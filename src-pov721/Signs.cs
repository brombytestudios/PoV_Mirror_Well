// Lesbare Vorzeichen fuer umgedrehte Werte (ohne Unity, offline testbar: test\VariantTest.cs).
// PoV setzt Zahlen in Vorlagen wie "+{0} to maximum health" oder "{0}% increased item damage" ein. Mit negativem Wert:
//   "+-20 to maximum health"      -> "-20 to maximum health"
//   "-20% increased item damage"  -> "20% reduced item damage"   (ebenso reduced -> increased, more <-> less)
// Englische Woerter nur (PoVs Standardsprache); "+-" wird in jeder Sprache bereinigt.
using System.Text.RegularExpressions;

namespace Senfdeckel.PoVMirrorWell
{
    public static class Signs
    {
        static readonly Regex Pair = new Regex(@"(?<![\w.])-(\d+(?:\.\d+)?)%(\s+)(increased|reduced|more|less)\b", RegexOptions.CultureInvariant);

        public static string Fix(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('-') < 0) return s;
            string r = s.Replace("+-", "-");
            r = Pair.Replace(r, delegate(Match m)
            {
                string w = m.Groups[3].Value;
                string o = w == "increased" ? "reduced" : w == "reduced" ? "increased" : w == "more" ? "less" : "more";
                return m.Groups[1].Value + "%" + m.Groups[2].Value + o;
            });
            return r;
        }
    }
}
