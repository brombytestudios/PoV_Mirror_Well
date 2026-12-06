// 1.1.0 (03.12.2026): Offline-Test der Zuordnung PoV.Texts (Def statt Zeiger) gegen echtes PoV 6.0.16, 880 Ringe ohne Fehler.
// Valheims assembly_valheim laedt unter .NET Framework erst nach Patch-ManagedForTests.ps1 (Kopie im Temp-Ordner,
// Standard-Interface-Methoden von IMonoUpdater/ISettingsTab statisch); das Original bleibt unberuehrt.
// Offline test of PoV.Texts / PoV.Scale (src\PoV.cs, unchanged) against real PoV 6.0.16 Api.Items.Affixes.
// Usage: MirrorTest.exe <PathOfValheiman.dll> <Managed dir> <patched Managed dir> <Harmony core dir> <out.txt>
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Senfdeckel.PoVMirrorWell;

namespace Senfdeckel.PoVMirrorWell
{
    // Stub for the plugin class PoV.cs calls.
    public static class PoVMirrorWellPlugin
    {
        public static int Warnings;
        public static void WarnOnce(string key, string msg) { Warnings++; System.Console.WriteLine("WarnOnce[" + key + "]: " + msg); }
    }
}

static class MirrorTest
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    static readonly Dictionary<string, Assembly> loaded = new Dictionary<string, Assembly>();
    static string[] dirs;

    static int Main(string[] args)
    {
        dirs = new[] { args[2], args[1], Path.GetDirectoryName(args[0]), args[3] };
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object s, ResolveEventArgs e)
        {
            string n = new AssemblyName(e.Name).Name;
            Assembly a;
            if (loaded.TryGetValue(n, out a)) return a;
            foreach (string dir in dirs)
            {
                string p = Path.Combine(dir, n + ".dll");
                if (File.Exists(p)) { a = Assembly.LoadFrom(p); loaded[n] = a; return a; }
            }
            return null;
        };
        return Run(args[0], args[4]);
    }

    static Type tCat, tEnv, tAffix, tRaw, tItems, tInfo;
    static MethodInfo mWrite, mOf, mApi;
    static int fails;
    static List<string> failSamples = new List<string>();
    static void Fail(string what) { fails++; if (failSamples.Count < 15) failSamples.Add(what); }
    static object F(object o, string name) { return o.GetType().GetField(name, All).GetValue(o); }
    static void S(object o, string name, object v)
    {
        FieldInfo f = o.GetType().GetField(name, All);
        if (f.FieldType.IsEnum) v = Enum.ToObject(f.FieldType, v);
        f.SetValue(o, v);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Run(string povPath, string outFile)
    {
        Assembly pov = Assembly.LoadFrom(povPath);
        loaded["PathOfValheiman"] = pov;
        var log = new StringBuilder();

        bool ok = PoV.Init();
        System.Console.WriteLine("PoV.Init() = " + ok + (ok ? "" : "  Missing:" + PoV.Missing));
        if (!ok) return 3;

        tCat = pov.GetType("PassiveTree.Loot.LootCatalog", true);
        tEnv = pov.GetType("PassiveTree.Loot.GearEnvelope", true);
        tAffix = tEnv.GetNestedType("Affix", All); tRaw = tEnv.GetNestedType("RawMod", All);
        tItems = pov.GetType("Valheiman.Api.Items", true); tInfo = pov.GetType("Valheiman.Api.AffixInfo", true);
        mWrite = tEnv.GetMethod("Write", All); mOf = tEnv.GetMethod("Of", All); mApi = tItems.GetMethod("Affixes", All);
        tCat.GetMethod("Find", All, null, new[] { typeof(string) }, null).Invoke(null, new object[] { "x" });
        IDictionary byId = (IDictionary)tCat.GetField("ById", All).GetValue(null);

        var pre = new List<object>(); var suf = new List<object>();
        foreach (DictionaryEntry de in byId)
        {
            object d = de.Value; string id = (string)F(d, "Id");
            bool ring = id.StartsWith("ring.");
            foreach (string fld in new[] { "AllowAll", "AllowAny" }) { string[] t = (string[])F(d, fld); if (t != null) foreach (string x in t) if (x == "ring") ring = true; }
            if (!ring) continue;
            if (Convert.ToInt32(F(d, "Place")) == 0) pre.Add(d); else suf.Add(d);
        }
        pre.Sort((a, b) => string.CompareOrdinal((string)F(a, "Id"), (string)F(b, "Id")));
        suf.Sort((a, b) => string.CompareOrdinal((string)F(a, "Id"), (string)F(b, "Id")));
        System.Console.WriteLine("Ring affix pool: " + pre.Count + " prefixes, " + suf.Count + " suffixes");

        var rng = new Random(20261203);
        int rings = 0, lines = 0, oldFailRings = 0, interleavedRings = 0, oldFailInterleaved = 0, signIssues = 0;
        var samples = new Dictionary<string, string>();
        var orders = new List<string>();
        for (int i = 0; i < 40; i++) orders.Add("PPPSSS");
        for (int i = 0; i < 40; i++) orders.Add("PSPSPS");
        for (int i = 0; i < 40; i++) orders.Add("SSSPPP");
        for (int i = 0; i < 300; i++) orders.Add("random");
        for (int i = 0; i < 20; i++) orders.Add("dup");

        foreach (string kind in orders)
        {
            // pick 3 distinct prefixes + 3 distinct suffixes (dup: one Def twice with different values)
            var p3 = Pick(pre, 3, rng); var s3 = Pick(suf, 3, rng);
            var defs = new List<object>();
            string pattern = kind;
            if (kind == "random")
            {
                var bag = new List<object>(); bag.AddRange(p3); bag.AddRange(s3);
                for (int i = bag.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); object t = bag[i]; bag[i] = bag[j]; bag[j] = t; }
                defs = bag;
            }
            else if (kind == "dup")
            {
                // prefix duplicated (or suffix duplicated) at separated positions, interleaved
                bool dupPrefix = rng.Next(2) == 0;
                if (dupPrefix) { p3[2] = p3[0]; defs.AddRange(new[] { p3[0], s3[0], p3[1], s3[1], p3[2], s3[2] }); }
                else { s3[2] = s3[0]; defs.AddRange(new[] { s3[0], p3[0], s3[1], p3[1], s3[2], p3[2] }); }
            }
            else
            {
                int pi = 0, si = 0;
                foreach (char c in kind) defs.Add(c == 'P' ? p3[pi++] : s3[si++]);
            }

            object env = Activator.CreateInstance(tEnv, true);
            IList list = (IList)F(env, "Affixes");
            var usedVals = new HashSet<string>();
            foreach (object d in defs)
            {
                object a;
                // duplicates must get distinct values so a swap would be visible
                int guard = 0;
                do { a = MakeAffix(d, rng); guard++; } while (!usedVals.Add((string)F(d, "Id") + "=" + Rolled(a)) && guard < 50);
                list.Add(a);
            }
            var item = new ItemDrop.ItemData();
            item.m_customData = new Dictionary<string, string>();
            mWrite.Invoke(env, new object[] { item });
            string rawBefore = item.m_customData["pt.gear"];
            bool interleaved = IsInterleaved(item);
            if (interleaved) interleavedRings++;

            // original
            lines += CheckRing(item, "orig/" + kind, samples, ref signIssues, factorsOf: null);
            bool oldFails = OldTextsFails(item);
            if (oldFails) oldFailRings++;
            if (oldFails && interleaved) oldFailInterleaved++;

            // clone scaled with mixed x2 / x-1 (at least one of each), rest x1
            float[] f = new float[6];
            for (int i = 0; i < 6; i++) { int r = rng.Next(3); f[i] = r == 0 ? 2f : r == 1 ? -1f : 1f; }
            f[rng.Next(6)] = 2f; int neg; do { neg = rng.Next(6); } while (f[neg] == 2f && Count(f, 2f) == 1); f[neg] = -1f;
            ItemDrop.ItemData clone = item.Clone();
            PoV.Scale(clone, f);
            PoV.Invalidate(clone);
            if (item.m_customData["pt.gear"] != rawBefore) Fail(kind + ": original pt.gear changed by scaling the clone");
            if (clone.m_customData["pt.gear"] == rawBefore) Fail(kind + ": clone pt.gear unchanged after Scale");
            lines += CheckRing(clone, "clone/" + kind, samples, ref signIssues, factorsOf: f);
            // Lines() smoke test
            var ls = PoV.Lines(clone);
            if (ls.Count != 6) Fail(kind + ": PoV.Lines count " + ls.Count);
            rings += 2;
        }

        log.AppendLine("rings (orig+clone): " + rings + ", lines checked: " + lines + ", failures: " + fails + ", sign issues after Signs.Fix: " + signIssues);
        log.AppendLine("interleaved original rings: " + interleavedRings + "; old 1.0.0 single-pointer logic failed on " + oldFailRings + " original rings (" + oldFailInterleaved + " of them interleaved)");
        foreach (string s in failSamples) log.AppendLine("FAIL " + s);
        foreach (var kv in samples) log.AppendLine("SAMPLE " + kv.Key + ": " + kv.Value);
        log.AppendLine("WarnOnce calls: " + PoVMirrorWellPlugin.Warnings);
        System.Console.Write(log.ToString());
        File.WriteAllText(outFile, log.ToString() + "\n" + detail.ToString(), new UTF8Encoding(false));
        return fails == 0 && signIssues == 0 ? 0 : 1;
    }

    static readonly StringBuilder detail = new StringBuilder();

    static int Count(float[] f, float v) { int n = 0; foreach (float x in f) if (x == v) n++; return n; }

    static List<object> Pick(List<object> pool, int n, Random rng)
    {
        var idx = new List<int>(); while (idx.Count < n) { int i = rng.Next(pool.Count); if (!idx.Contains(i)) idx.Add(i); }
        var r = new List<object>(); foreach (int i in idx) r.Add(pool[i]); return r;
    }

    static float Rolled(object affix) { return (float)F(((IList)F(affix, "Mods"))[0], "Rolled"); }

    static object MakeAffix(object d, Random rng)
    {
        IList tiers = (IList)F(d, "Tiers");
        object tier = tiers.Count > 0 ? tiers[rng.Next(tiers.Count)] : null;
        float v = 10f;
        if (tier != null)
        {
            float mn = (float)F(tier, "Min"), mx = (float)F(tier, "Max"), st = (float)F(tier, "Step");
            if (st <= 0) st = 1;
            int steps = (int)Math.Floor((mx - mn) / st + 0.0001);
            v = (float)Math.Round(mn + st * rng.Next(steps + 1), 3);
        }
        object a = Activator.CreateInstance(tAffix, true);
        S(a, "Def", F(d, "Id")); S(a, "Rev", F(d, "Rev")); S(a, "Place", Convert.ToInt32(F(d, "Place")));
        S(a, "Target", Convert.ToInt32(F(d, "Target"))); S(a, "Tier", tier != null ? (string)F(tier, "Id") : "");
        IList mods = (IList)F(a, "Mods");
        foreach (object t in (IList)F(d, "Mods"))
        {
            object r = Activator.CreateInstance(tRaw, true);
            S(r, "Stat", Convert.ToInt32(F(t, "Stat"))); S(r, "Form", Convert.ToInt32(F(t, "Form")));
            S(r, "Rolled", v); S(r, "Value", v * (float)F(t, "Scale"));
            Array overs = (Array)F(t, "Overs");
            int[] o = new int[overs == null ? 0 : overs.Length];
            for (int i = 0; i < o.Length; i++) o[i] = Convert.ToInt32(overs.GetValue(i));
            S(r, "Overs", o);
            mods.Add(r);
        }
        return a;
    }

    // Oracle: API text of exactly this envelope affix = Api.Items.Affixes on an item holding only that affix.
    static string OracleText(object affix, out string id)
    {
        object env = Activator.CreateInstance(tEnv, true);
        ((IList)F(env, "Affixes")).Add(affix);
        var it = new ItemDrop.ItemData(); it.m_customData = new Dictionary<string, string>();
        mWrite.Invoke(env, new object[] { it });
        id = null;
        foreach (object o in (IEnumerable)mApi.Invoke(null, new object[] { it }))
        {
            id = (string)tInfo.GetProperty("Id").GetValue(o, null);
            return (string)tInfo.GetProperty("Text").GetValue(o, null);
        }
        return null;
    }

    static int CheckRing(ItemDrop.ItemData it, string tag, Dictionary<string, string> samples, ref int signIssues, float[] factorsOf)
    {
        string[] texts = PoV.Texts(it, 6);
        IList affs = (IList)F(mOf.Invoke(null, new object[] { it }), "Affixes");
        int n = 0;
        for (int i = 0; i < 6; i++)
        {
            string def = (string)F(affs[i], "Def");
            string oid; string want = OracleText(affs[i], out oid);
            string got = texts[i];
            n++;
            if (got == null) { Fail(tag + " line " + i + " (" + def + "): null"); continue; }
            if (got == def) { Fail(tag + " line " + i + ": raw Def"); continue; }
            if (oid != def) Fail(tag + " line " + i + ": oracle id " + oid + " != " + def);
            if (got != want) Fail(tag + " line " + i + " (" + def + "): got '" + got + "' want '" + want + "'");
            string fixedText = Signs.Fix(got);
            if (fixedText.Contains("+-") || fixedText.Contains("{0}") || fixedText.Contains(def) || fixedText.Contains("loot.affix."))
            {
                signIssues++;
                if (failSamples.Count < 15) failSamples.Add("SIGN " + tag + " " + def + ": " + fixedText);
            }
            detail.AppendLine(tag + "\t" + i + "\t" + def + "\tP" + Convert.ToInt32(F(affs[i], "Place")) + "\t" + (factorsOf != null ? "x" + factorsOf[i].ToString(CultureInfo.InvariantCulture) : "x1") + "\t" + got + "\t=> " + fixedText);
            string key = factorsOf == null ? "normal" : factorsOf[i] == 2f ? "doubled" : factorsOf[i] == -1f ? "inverted" : null;
            if (key != null && !samples.ContainsKey(key) && (key != "inverted" || got.Contains("+-") || got.Contains("-")))
                samples[key] = def + " | PoV: " + got + " | after Signs.Fix: " + fixedText;
        }
        return n;
    }

    static bool IsInterleaved(ItemDrop.ItemData it)
    {
        IList affs = (IList)F(mOf.Invoke(null, new object[] { it }), "Affixes");
        bool seenSuffix = false;
        foreach (object a in affs) { int p = Convert.ToInt32(F(a, "Place")); if (p == 1) seenSuffix = true; else if (seenSuffix) return true; }
        return false;
    }

    // 1.0.0 logic: one pointer j through the API list in envelope order.
    static bool OldTextsFails(ItemDrop.ItemData it)
    {
        IList affs = (IList)F(mOf.Invoke(null, new object[] { it }), "Affixes");
        var list = new List<object>(); foreach (object o in (IEnumerable)mApi.Invoke(null, new object[] { it })) list.Add(o);
        int j = 0;
        for (int i = 0; i < affs.Count; i++)
        {
            string def = (string)F(affs[i], "Def");
            if (j < list.Count && (string)tInfo.GetProperty("Id").GetValue(list[j], null) == def) j++;
            else return true;
        }
        return false;
    }
}
