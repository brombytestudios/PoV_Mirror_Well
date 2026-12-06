// Offline-Test gegen echtes PoV (6.0.16) unter .NET Framework x64, ohne Unity: liest "pt.gear"-Eintraege aus einer
// Kopie einer Charakterdatei (.fch), dekodiert sie mit PoVs GearEnvelope.Decode, skaliert Value/Rolled wie der
// Spiegelbrunnen (PoV.Scale) und prueft nach Encode/Decode: Werte mal Faktor, alles andere (Def, Tier, Rev, Place,
// Target, Stat, Form, Overs, Anzahl) unveraendert; unveraenderter Umschlag ergibt denselben Text.
// Aufruf: EnvelopeTest.exe <PathOfValheiman.dll> <Managed-Ordner> <Kopie.fch>
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

static class EnvelopeTest
{
    static int fails;
    static void Check(bool ok, string what) { if (!ok) { fails++; Console.WriteLine("FEHLER: " + what); } }

    static int Main(string[] args)
    {
        string pov = args[0], managed = args[1], fch = args[2];
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object s, ResolveEventArgs e)
        {
            string n = new AssemblyName(e.Name).Name + ".dll";
            foreach (string dir in new[] { managed, Path.GetDirectoryName(pov) })
            {
                string p = Path.Combine(dir, n);
                if (File.Exists(p)) return Assembly.LoadFrom(p);
            }
            return null;
        };
        Assembly asm = Assembly.LoadFrom(pov);
        Type tEnv = asm.GetType("PassiveTree.Loot.GearEnvelope", true);
        Type tAffix = tEnv.GetNestedType("Affix"), tRaw = tEnv.GetNestedType("RawMod");
        BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        MethodInfo decode = tEnv.GetMethod("Decode", all, null, new[] { typeof(string) }, null);
        MethodInfo encode = tEnv.GetMethod("Encode", all, null, Type.EmptyTypes, null);
        FieldInfo fAffixes = tEnv.GetField("Affixes", all);
        FieldInfo fDef = tAffix.GetField("Def", all), fTier = tAffix.GetField("Tier", all), fRev = tAffix.GetField("Rev", all),
            fPlace = tAffix.GetField("Place", all), fTarget = tAffix.GetField("Target", all), fMods = tAffix.GetField("Mods", all);
        FieldInfo fStat = tRaw.GetField("Stat", all), fForm = tRaw.GetField("Form", all), fValue = tRaw.GetField("Value", all),
            fRolled = tRaw.GetField("Rolled", all), fOvers = tRaw.GetField("Overs", all);

        List<string> raws = Extract(File.ReadAllBytes(fch), "pt.gear");
        Console.WriteLine("pt.gear-Eintraege in der Datei: " + raws.Count);
        int tested = 0, six = 0;
        var seen = new HashSet<string>();
        foreach (string raw in raws)
        {
            if (!seen.Add(raw)) continue;
            object env;
            try { env = decode.Invoke(null, new object[] { raw }); }
            catch (Exception e) { Check(false, "Decode wirft: " + Inner(e).Message + " bei " + Short(raw)); continue; }
            if (env == null) { Check(false, "Decode null: " + Short(raw)); continue; }
            IList affs = (IList)fAffixes.GetValue(env);
            if (affs.Count == 0) continue;
            string again = (string)encode.Invoke(env, null);
            Check(again == raw, "Rundreise ohne Aenderung weicht ab:\n  alt " + Short(raw) + "\n  neu " + Short(again));

            // Faktoren wie im Brunnen: abwechselnd 2, -1, 1
            float[] f = new float[affs.Count];
            for (int i = 0; i < f.Length; i++) f[i] = i % 3 == 0 ? 2f : i % 3 == 1 ? -1f : 1f;
            var before = Snapshot(affs, fDef, fTier, fRev, fPlace, fTarget, fMods, fStat, fForm, fValue, fRolled, fOvers);
            object env2 = decode.Invoke(null, new object[] { raw });
            IList affs2 = (IList)fAffixes.GetValue(env2);
            for (int i = 0; i < affs2.Count; i++)
                foreach (object m in (IList)fMods.GetValue(affs2[i]))
                {
                    fValue.SetValue(m, (float)fValue.GetValue(m) * f[i]);
                    fRolled.SetValue(m, (float)fRolled.GetValue(m) * f[i]);
                }
            string scaled = (string)encode.Invoke(env2, null);
            object env3 = decode.Invoke(null, new object[] { scaled });
            IList affs3 = (IList)fAffixes.GetValue(env3);
            var after = Snapshot(affs3, fDef, fTier, fRev, fPlace, fTarget, fMods, fStat, fForm, fValue, fRolled, fOvers);
            Check(before.Count == after.Count, "Anzahl Zeilen aendert sich");
            for (int i = 0; i < Math.Min(before.Count, after.Count); i++)
            {
                Row b = before[i], a = after[i];
                Check(a.Fixed == b.Fixed, "Zeile " + i + " feste Felder: " + b.Fixed + " -> " + a.Fixed);
                Check(a.Values.Count == b.Values.Count, "Zeile " + i + " Anzahl Mods");
                for (int k = 0; k < Math.Min(a.Values.Count, b.Values.Count); k++)
                {
                    float wantV = b.Values[k][0] * f[i], wantR = b.Values[k][1] * f[i];
                    Check(Near(a.Values[k][0], wantV) && Near(a.Values[k][1], wantR),
                        "Zeile " + i + " Mod " + k + ": Value " + b.Values[k][0] + "->" + a.Values[k][0] + " (soll " + wantV + "), Rolled " + b.Values[k][1] + "->" + a.Values[k][1] + " (soll " + wantR + ")");
                }
            }
            tested++;
            int pre = 0, suf = 0;
            foreach (Row r in before) { if (r.Place == 0) pre++; else if (r.Place == 1) suf++; }
            if (pre == 3 && suf == 3)
            {
                six++;
                if (six <= 2)
                {
                    Console.WriteLine("Beispiel mit 3+3 Eigenschaften (" + affs.Count + " Eintraege):");
                    for (int i = 0; i < before.Count; i++)
                        Console.WriteLine("  " + before[i].Def + " Ort " + before[i].Place + ": " + Vals(before[i]) + "  x" + f[i] + " -> " + Vals(after[i]));
                }
            }
        }
        Console.WriteLine("Gepruefte Umschlaege: " + tested + " (davon " + six + " mit 3 Praefixen + 3 Suffixen)");
        Check(tested > 0, "kein Umschlag geprueft");
        Console.WriteLine(fails == 0 ? "ALLE PRUEFUNGEN BESTANDEN" : fails + " FEHLER");
        return fails == 0 ? 0 : 1;
    }

    class Row { public string Def; public int Place; public string Fixed; public List<float[]> Values = new List<float[]>(); }

    static List<Row> Snapshot(IList affs, FieldInfo fDef, FieldInfo fTier, FieldInfo fRev, FieldInfo fPlace, FieldInfo fTarget, FieldInfo fMods,
        FieldInfo fStat, FieldInfo fForm, FieldInfo fValue, FieldInfo fRolled, FieldInfo fOvers)
    {
        var list = new List<Row>();
        foreach (object a in affs)
        {
            var r = new Row();
            r.Def = (string)fDef.GetValue(a);
            r.Place = Convert.ToInt32(fPlace.GetValue(a));
            var sb = new StringBuilder();
            sb.Append(r.Def).Append('|').Append(fTier.GetValue(a)).Append('|').Append(fRev.GetValue(a)).Append('|').Append(fPlace.GetValue(a)).Append('|').Append(fTarget.GetValue(a));
            foreach (object m in (IList)fMods.GetValue(a))
            {
                sb.Append('|').Append(fStat.GetValue(m)).Append(',').Append(fForm.GetValue(m));
                int[] ov = (int[])fOvers.GetValue(m);
                if (ov != null) sb.Append(',').Append(string.Join(".", Array.ConvertAll(ov, x => x.ToString())));
                r.Values.Add(new[] { (float)fValue.GetValue(m), (float)fRolled.GetValue(m) });
            }
            r.Fixed = sb.ToString();
            list.Add(r);
        }
        return list;
    }

    static string Vals(Row r)
    {
        var p = new List<string>();
        foreach (float[] v in r.Values) p.Add(v[0].ToString("0.###", CultureInfo.InvariantCulture) + "/" + v[1].ToString("0.###", CultureInfo.InvariantCulture));
        return string.Join(" ", p.ToArray());
    }

    static bool Near(float a, float b) { return Math.Abs(a - b) <= 1e-4f * Math.Max(1f, Math.Abs(b)); }

    static Exception Inner(Exception e) { while (e.InnerException != null) e = e.InnerException; return e; }

    static string Short(string s) { return s == null ? "(null)" : s.Length <= 160 ? s : s.Substring(0, 160) + "..."; }

    // Schluessel als BinaryWriter-String (Laengenbyte + ASCII), danach der Wert (7-Bit-Laenge + UTF-8).
    static List<string> Extract(byte[] b, string key)
    {
        var res = new List<string>();
        byte[] k = Encoding.ASCII.GetBytes(key);
        for (int i = 0; i + k.Length + 2 < b.Length; i++)
        {
            if (b[i] != k.Length) continue;
            bool ok = true;
            for (int j = 0; j < k.Length; j++) if (b[i + 1 + j] != k[j]) { ok = false; break; }
            if (!ok) continue;
            int p = i + 1 + k.Length, len = 0, shift = 0;
            while (p < b.Length)
            {
                byte x = b[p++];
                len |= (x & 0x7F) << shift;
                shift += 7;
                if ((x & 0x80) == 0) break;
                if (shift > 28) { len = -1; break; }
            }
            if (len <= 0 || p + len > b.Length) continue;
            res.Add(Encoding.UTF8.GetString(b, p, len));
        }
        return res;
    }
}
