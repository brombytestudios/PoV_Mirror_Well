// Offline-Pruefung des eigenen Werte-Schutzes von PoV Mirror Well (Guard.cs, ab 1.2.0) mit den Affix-Stufen T1-T3, die
// PoV 7.2 wuerfeln laesst, 06.12.2026. Wie MwGuardTest.cs, nur werden die echten pt.gear-Umschlaege der Charakterkopie
// vorher auf T1/T2/T3 gesetzt (reihum je Eigenschaft, Wurf im Verhaeltnis der Spannen mitgezogen) und von PoVs
// AffixRefresh.Refresh normiert. Dann: Brunnen-Faktoren (x2, x-1) mit altem Stempel, Looking-Glass-Anhang, aktueller Stempel.
// Bau (x64, .NET Framework 4):
//   csc -nologo -target:exe -platform:x64 -out:MwTierTest721.exe -r:<core>\BepInEx.dll -r:<Managed>\assembly_valheim.dll
//       -r:<Managed>\UnityEngine.CoreModule.dll -r:<Managed>\netstandard.dll MwTierTest721.cs
// Aufruf wie MwGuardTest: MwTierTest721.exe "<core>;<managed-patched>;<Managed>;<PoV-Ordner>;<Jotunn-Ordner>;<SeneaL-API-Ordner>"
//         <PathOfValheiman.dll> <PoVMirrorWell.dll> <Kopie.fch>
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx.Logging;

static class MwTierTest721
{
    static string[] dirs;
    static int bad, checks;
    static readonly List<string> logLines = new List<string>();
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static MethodInfo decode, encode, mFind, mTierOf;
    static FieldInfo fAffs, fExt, fMods, fDef, fTier, fPlace, fVal, fRol, fTMax, fTStep, fDefMods;

    static void Check(bool ok, string what) { checks++; if (!ok) { bad++; System.Console.WriteLine("FEHLER: " + what); } }

    static int Main(string[] a)
    {
        dirs = a[0].Split(';');
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string n = new AssemblyName(e.Name).Name + ".dll";
            foreach (string d in dirs)
            {
                string p = Path.Combine(d, n);
                if (File.Exists(p)) return Assembly.LoadFrom(p);
            }
            return null;
        };
        foreach (string p in Directory.GetFiles(dirs[1], "*.dll")) Assembly.LoadFrom(p);
        try { return Run(a[1], a[2], a[3]); }
        catch (Exception e) { System.Console.WriteLine("ABBRUCH " + e); return 2; }
    }

    static int Run(string povPath, string wellPath, string fch)
    {
        Assembly pov = Assembly.LoadFrom(povPath);
        Assembly well = Assembly.LoadFrom(wellPath);
        Type tPlug = well.GetType("Senfdeckel.PoVMirrorWell.PoVMirrorWellPlugin", true);
        Type tPoV = well.GetType("Senfdeckel.PoVMirrorWell.PoV", true), tGuard = well.GetType("Senfdeckel.PoVMirrorWell.Guard", true);
        System.Console.WriteLine("Mirror Well " + tPlug.GetField("PluginVersion", All).GetRawConstantValue() + " gegen " + povPath);
        var src = new ManualLogSource("Well");
        src.LogEvent += (s, e) => { string l = "[" + e.Level + "] " + e.Data; logLines.Add(l); if (!l.Contains("uebernommene Eigenschaft")) System.Console.WriteLine("  " + l); };
        tPlug.GetField("Log", All).SetValue(null, src);
        Check((bool)tPoV.GetMethod("Init", All).Invoke(null, null), "PoV.Init");
        Check((bool)tPoV.GetMethod("InitGuard", All).Invoke(null, null), "PoV.InitGuard");

        Type tEnv = pov.GetType("PassiveTree.Loot.GearEnvelope", true), tCat = pov.GetType("PassiveTree.Loot.LootCatalog", true);
        Type tRefresh = pov.GetType("PassiveTree.Loot.AffixRefresh", true);
        Type tAff = tEnv.GetNestedType("Affix"), tRaw = tEnv.GetNestedType("RawMod");
        Type tAffDef = tCat.GetNestedType("AffixDef"), tTierDef = tCat.GetNestedType("TierDef");
        decode = tEnv.GetMethod("Decode", All, null, new[] { typeof(string) }, null); encode = tEnv.GetMethod("Encode", All, null, Type.EmptyTypes, null);
        fAffs = tEnv.GetField("Affixes", All); fExt = tEnv.GetField("Extensions", All);
        fMods = tAff.GetField("Mods", All); fDef = tAff.GetField("Def", All); fTier = tAff.GetField("Tier", All); fPlace = tAff.GetField("Place", All);
        fVal = tRaw.GetField("Value", All); fRol = tRaw.GetField("Rolled", All);
        mFind = tCat.GetMethod("Find", All, null, new[] { typeof(string) }, null); mTierOf = tAffDef.GetMethod("Tier", All, null, new[] { typeof(string) }, null);
        fTMax = tTierDef.GetField("Max", All); fTStep = tTierDef.GetField("Step", All); fDefMods = tAffDef.GetField("Mods", All);
        MethodInfo refresh = tRefresh.GetMethod("Refresh", All, null, new[] { typeof(ItemDrop.ItemData) }, null);
        tCat.GetMethod("Load", All).Invoke(null, null);
        string stamp = tCat.GetProperty("Stamp", All).GetValue(null, null) as string;
        System.Console.WriteLine("  Katalog-Stempel: " + stamp);
        Check(!string.IsNullOrEmpty(stamp), "kein Katalog-Stempel");
        MethodInfo pre = tGuard.GetMethod("RefreshPrefix", All), post = tGuard.GetMethod("RefreshPostfix", All);
        Func<string, Dictionary<string, string>, bool, string> runPov = (raw, extra, guard) =>
        {
            var it = new ItemDrop.ItemData();
            it.m_shared = new ItemDrop.ItemData.SharedData();
            it.m_shared.m_name = "$test_ring";
            it.m_customData = new Dictionary<string, string>();
            it.m_customData["pt.gear"] = raw; it.m_customData["pt.born"] = "2"; /* ab PoV 7.4.0: Item gilt als unter 7.4.0 entstanden (Identify.Current); 7.3.0 stoert die Marke nicht */
            if (extra != null) foreach (var kv in extra) it.m_customData[kv.Key] = kv.Value;
            object[] pa = { it, null };
            if (guard) pre.Invoke(null, pa);
            refresh.Invoke(null, new object[] { it });
            if (guard) post.Invoke(null, new object[] { it, pa[1] });
            return it.m_customData["pt.gear"];
        };
        int seen = 0, withT = 0, tested = 0, legendary = 0;
        var perTier = new Dictionary<string, int> { { "T1", 0 }, { "T2", 0 }, { "T3", 0 } };
        var doneRaw = new HashSet<string>();
        foreach (string raw in Extract(File.ReadAllBytes(fch), "pt.gear"))
        {
            if (!doneRaw.Add(raw)) continue;
            seen++;
            IList a0 = (IList)fAffs.GetValue(decode.Invoke(null, new object[] { raw }));
            if (a0 == null || a0.Count < 3) continue;
            int shifted;
            string high = TierShift(WithStamp(raw, "alt"), out shifted);
            if (shifted == 0) continue;
            withT++;
            string norm = runPov(high, null, false);
            foreach (object af in (IList)fAffs.GetValue(decode.Invoke(null, new object[] { norm })))
            {
                string t = (string)fTier.GetValue(af);
                if (perTier.ContainsKey(t)) perTier[t]++;
            }
            string old = WithStamp(norm, "alt");
            float[] f = new float[a0.Count];
            for (int i = 0; i < f.Length; i++) f[i] = i % 3 == 0 ? 2f : i % 3 == 1 ? -1f : 1f;
            var sb = new StringBuilder();
            foreach (float x in f) sb.Append(x == 2f ? 'D' : x == -1f ? 'N' : '=');
            string variant = sb.Append("/-").ToString();
            var key = new Dictionary<string, string> { { "senfdeckel.reflected", "1|" + variant } };
            float[][] N = Values(runPov(old, null, true));
            float[][] U = Values(runPov(Scaled(old, f), null, true));
            bool povTouches = false;
            for (int i = 0; i < f.Length; i++) if (f[i] != 1f && N[i].Length > 0 && !Near(U[i][0], N[i][0] * f[i])) povTouches = true;
            if (!povTouches) continue;
            tested++;
            float[][] M = Values(runPov(Scaled(old, f), key, true));
            for (int i = 0; i < f.Length; i++) for (int k = 0; k < N[i].Length; k++)
                Check(Near(M[i][k], N[i][k] * f[i]), "Brunnen Zeile " + i + ": " + M[i][k] + " soll " + N[i][k] * f[i]);
            string lg = AppendReflected(tAff, Scaled(old, f));
            if (lg != null)
            {
                legendary++;
                int before = logLines.Count;
                float[][] L = Values(runPov(lg, key, true));
                Check(L.Length == f.Length + 1, "Looking-Glass: " + L.Length + " Eigenschaften");
                for (int i = 0; i < f.Length; i++) for (int k = 0; k < N[i].Length; k++)
                    Check(Near(L[i][k], N[i][k] * f[i]), "Looking-Glass Zeile " + i + ": " + L[i][k] + " soll " + N[i][k] * f[i]);
                bool diag = false;
                for (int i = before; i < logLines.Count; i++) if (logLines[i].Contains("uebernommene Eigenschaft")) diag = true;
                Check(diag, "Looking-Glass: Diagnosezeile fehlt");
            }
            string cur = Scaled(WithStamp(norm, stamp), f);
            float[][] B0 = Values(cur);
            float[][] S0 = Values(runPov(cur, key, true));
            for (int i = 0; i < f.Length; i++) for (int k = 0; k < B0[i].Length; k++)
                Check(S0[i][k] == B0[i][k], "Stempel aktuell, Zeile " + i + " veraendert");
            if (tested == 1)
            {
                IList ta = (IList)fAffs.GetValue(decode.Invoke(null, new object[] { old }));
                for (int i = 0; i < f.Length; i++)
                    if (N[i].Length > 0)
                        System.Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  Beispiel Zeile {0} ({1} {2}): normal {3:0.###} x{4} ohne Schutz {5:0.###} mit Schutz {6:0.###}",
                            i, fDef.GetValue(ta[i]), fTier.GetValue(ta[i]), N[i][0], f[i], U[i][0], M[i][0]));
            }
        }
        Check(tested > 0 && perTier["T1"] > 0 && perTier["T2"] > 0 && perTier["T3"] > 0, "nicht alle Stufen T1-T3 geprueft");
        System.Console.WriteLine("  Umschlaege " + seen + ", mit T1-T3 " + withT + " (T1 " + perTier["T1"] + ", T2 " + perTier["T2"] + ", T3 " + perTier["T3"] +
                                 "), geprueft " + tested + ", davon Looking-Glass-Fall " + legendary);
        System.Console.WriteLine((bad == 0 ? "ALLE PRUEFUNGEN BESTANDEN" : bad + " FEHLER") + " (" + checks + " Pruefungen)");
        return bad == 0 ? 0 : 1;
    }

    static string TierShift(string raw, out int shifted)
    {
        shifted = 0;
        object env = decode.Invoke(null, new object[] { raw });
        IList affs = (IList)fAffs.GetValue(env);
        for (int i = 0; i < affs.Count; i++)
        {
            object a = affs[i];
            object def = mFind.Invoke(null, new object[] { (string)fDef.GetValue(a) });
            if (def == null) continue;
            string want = "T" + (1 + (i % 3));
            object tNew = mTierOf.Invoke(def, new object[] { want });
            object tOld = mTierOf.Invoke(def, new object[] { (string)fTier.GetValue(a) });
            if (tNew == null || tOld == null || (float)fTStep.GetValue(tNew) <= 0f) continue;
            if (((IList)fDefMods.GetValue(def)).Count != ((IList)fMods.GetValue(a)).Count) continue;
            float oldMax = (float)fTMax.GetValue(tOld), newMax = (float)fTMax.GetValue(tNew);
            float r = oldMax != 0f ? newMax / oldMax : 1f;
            foreach (object m in (IList)fMods.GetValue(a))
            {
                fVal.SetValue(m, (float)fVal.GetValue(m) * r);
                fRol.SetValue(m, (float)fRol.GetValue(m) * r);
            }
            fTier.SetValue(a, want);
            shifted++;
        }
        return (string)encode.Invoke(env, null);
    }

    static string WithStamp(string raw, string s)
    {
        object env = decode.Invoke(null, new object[] { raw });
        string[] ext = (string[])fExt.GetValue(env);
        if (ext == null || ext.Length < 2)
        {
            var n = new string[Math.Max(2, ext != null ? ext.Length : 0)];
            if (ext != null) ext.CopyTo(n, 0);
            ext = n;
            fExt.SetValue(env, ext);
        }
        ext[1] = s;
        return (string)encode.Invoke(env, null);
    }

    static string Scaled(string raw, float[] f)
    {
        object env = decode.Invoke(null, new object[] { raw });
        IList affs = (IList)fAffs.GetValue(env);
        for (int i = 0; i < affs.Count && i < f.Length; i++)
            foreach (object m in (IList)fMods.GetValue(affs[i]))
            {
                fVal.SetValue(m, (float)fVal.GetValue(m) * f[i]);
                fRol.SetValue(m, (float)fRol.GetValue(m) * f[i]);
            }
        return (string)encode.Invoke(env, null);
    }

    static string AppendReflected(Type tAff, string raw)
    {
        object env = decode.Invoke(null, new object[] { raw });
        IList affs = (IList)fAffs.GetValue(env);
        object copy = Activator.CreateInstance(tAff);
        foreach (FieldInfo f in tAff.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) f.SetValue(copy, f.GetValue(affs[0]));
        IList mods = (IList)Activator.CreateInstance(fMods.FieldType);
        foreach (object m in (IList)fMods.GetValue(affs[0]))
            mods.Add(m.GetType().GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(m, null));
        fMods.SetValue(copy, mods);
        fPlace.SetValue(copy, Enum.ToObject(fPlace.FieldType, 2));
        affs.Add(copy);
        string outRaw = (string)encode.Invoke(env, null);
        IList back = (IList)fAffs.GetValue(decode.Invoke(null, new object[] { outRaw }));
        if (back.Count != affs.Count || Convert.ToInt32(fPlace.GetValue(back[back.Count - 1])) != 2) return null;   // PoV 7.0.2: kein Reflected
        return outRaw;
    }

    static float[][] Values(string raw)
    {
        IList affs = (IList)fAffs.GetValue(decode.Invoke(null, new object[] { raw }));
        var r = new float[affs.Count][];
        for (int i = 0; i < affs.Count; i++)
        {
            IList mods = (IList)fMods.GetValue(affs[i]);
            r[i] = new float[mods.Count];
            for (int k = 0; k < mods.Count; k++) r[i][k] = (float)fVal.GetValue(mods[k]);
        }
        return r;
    }

    static bool Near(float a, float b) { return Math.Abs(a - b) <= 1e-4f * Math.Max(1f, Math.Abs(b)); }

    static List<string> Extract(byte[] data, string key)
    {
        var list = new List<string>();
        byte[] k = Encoding.UTF8.GetBytes(key);
        for (int i = 0; i + k.Length + 2 < data.Length; i++)
        {
            if (data[i] != k.Length) continue;
            bool hit = true;
            for (int j = 0; j < k.Length; j++) if (data[i + 1 + j] != k[j]) { hit = false; break; }
            if (!hit) continue;
            int p = i + 1 + k.Length, len = 0, shift = 0;
            while (p < data.Length) { int b = data[p++]; len |= (b & 0x7F) << shift; if ((b & 0x80) == 0) break; shift += 7; }
            if (len <= 0 || p + len > data.Length) continue;
            list.Add(Encoding.UTF8.GetString(data, p, len));
        }
        return list;
    }
}
