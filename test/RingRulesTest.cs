// 1.2.0 (04.12.2026): Offline-Vergleich PoV Mirror Well 1.2.0 (ohne Divine Orb) gegen PoV Divine Orb 1.3.1, mit echtem
// PoV 6.0.16 unter .NET Framework (Valheim-Kopie ueber Patch-ManagedForTests.ps1). Bau und Aufruf: test\Run-OfflineTests.ps1.
// Prueft:
// 1. Item-Schluessel des Brunnens (Reflect.PendingKey/ReflectedKey/MirrorKey in PoVMirrorWell.dll) = die von Divine Orb.
// 2. PoVMirrorWell.dll referenziert PoVDivineOrb nicht; die BepInDependency auf Divine Orb ist weich (ohne
//    Mindestversion), BepInPlugin-Version 1.2.0.
// 3. Ring- und Rare-Regeln: src\PoV.cs (IsRing, WhyNotFullRare) liefert fuer 3000 kuenstliche Items (Ring/kein Ring,
//    jede Seltenheit, 0-3 Praefixe/Suffixe in gemischter Reihenfolge, unidentifiziert, korrumpiert, PoV-7-"pt.reflected")
//    genau das, was Divine Orb liefert (gleiche Texte); jede Art von Grund kommt vor. Die Items haben kein Prefab (geht
//    offline nicht). PoV vergleicht m_dropPrefab ueber UnityEngine.Object, dessen statischer Konstruktor Unity-Nativcode
//    ruft; Run-OfflineTests.ps1 legt dafuer eine Kopie von UnityEngine.CoreModule mit leerem Object-Konstruktor in den
//    Temp-Ordner (Original unberuehrt). Mit null-Verweisen rechnen die Vergleiche dann rein in .NET.
// 4. Sperre (Lock in PoVMirrorWell.dll) gegen Divine Orb: Runen (CanTarget/WhyNot/Apply), Tear of the Nameless,
//    Verzaubern/Entzaubern, Runenamboss, fuer freie, gespiegelte und Items mit offener Wahl. Die eigenen Items von
//    Divine Orb laesst der Brunnen durch. Vom Corrupted Orb korrumpierte Items sperrt nur Divine Orb (PoV sperrt sie
//    ueber "pt.corrupt" ohnehin); sie sind nicht Teil des Vergleichs.
// Usage: RingRulesTest.exe <PathOfValheiman.dll> <Managed dir> <patched Managed dir> <weitere Ordner;...> <PoVDivineOrb.dll> <PoVMirrorWell.dll>
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Senfdeckel.PoVMirrorWell;

namespace Senfdeckel.PoVMirrorWell
{
    // Ersatz fuer die Plugin-Klasse, die src\PoV.cs aufruft.
    public static class PoVMirrorWellPlugin
    {
        public static int Warnings;
        static readonly HashSet<string> seen = new HashSet<string>();
        public static void WarnOnce(string key, string msg) { Warnings++; if (seen.Add(key)) System.Console.WriteLine("WarnOnce[" + key + "]: " + msg); }
    }
}

static class RingRulesTest
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    static readonly Dictionary<string, Assembly> loaded = new Dictionary<string, Assembly>();
    static readonly List<string> dirs = new List<string>();
    static int fails, checks, shown;

    static void Check(bool ok, string what)
    {
        checks++;
        if (ok) return;
        fails++;
        if (shown++ < 30) System.Console.WriteLine("FEHLER: " + what);
    }

    static int Main(string[] args)
    {
        dirs.Add(args[2]); dirs.Add(args[1]); dirs.Add(Path.GetDirectoryName(args[0]));
        foreach (string d in args[3].Split(';')) if (d.Length > 0) dirs.Add(d);
        dirs.Add(Path.GetDirectoryName(args[4]));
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
        try { return Run(args[0], args[4], args[5]); }
        catch (Exception e) { System.Console.WriteLine("ABBRUCH: " + e); return 2; }
    }

    static Type tOrb, tLock, tEnv, tAffix, tRaw;
    static MethodInfo mWrite;

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Run(string povPath, string orbPath, string wellPath)
    {
        Assembly pov = Assembly.LoadFrom(povPath);
        loaded["PathOfValheiman"] = pov;
        bool ready = PoV.Init();
        Check(ready, "PoV.Init:" + PoV.Missing);
        if (!ready) return 3;

        Assembly orb = Assembly.LoadFrom(orbPath);
        loaded["PoVDivineOrb"] = orb;
        tOrb = orb.GetType("Senfdeckel.PoVDivineOrb.PoVDivineOrbPlugin", true);
        var failed = new List<string>();
        // Divine Orb schreibt Fehler ueber sein Log (sonst in Awake gesetzt); ohne ihn wuerde jeder abgefangene Fehler werfen.
        tOrb.GetField("log", All).SetValue(null, new BepInEx.Logging.ManualLogSource("PoVDivineOrb-Test"));
        bool orbOk = (bool)tOrb.GetMethod("Resolve", All).Invoke(null, new object[] { failed });
        Check(orbOk, "Divine Orb Resolve: " + string.Join(", ", failed.ToArray()));
        if (!orbOk) return 3;
        System.Console.WriteLine("Divine Orb " + tOrb.GetField("PluginVersion", All).GetRawConstantValue() + " aufgeloest.");

        Assembly well = Assembly.LoadFrom(wellPath);
        loaded["PoVMirrorWell"] = well;
        tLock = well.GetType("Senfdeckel.PoVMirrorWell.Lock", true);

        Keys(well);
        References(well);
        Rings(pov);
        Locks(pov);

        System.Console.WriteLine("Pruefungen: " + checks + ", Fehler: " + fails + ", WarnOnce: " + PoVMirrorWellPlugin.Warnings);
        return fails == 0 ? 0 : 1;
    }

    // ---------------------------------------------------------------- 1. Schluessel

    static void Keys(Assembly well)
    {
        Type tRef = well.GetType("Senfdeckel.PoVMirrorWell.Reflect", true);
        foreach (string k in new[] { "PendingKey", "ReflectedKey", "MirrorKey" })
        {
            object a = tRef.GetField(k, All).GetRawConstantValue();
            object b = tOrb.GetField(k, All).GetRawConstantValue();
            Check(Equals(a, b), "Schluessel " + k + ": Brunnen " + a + ", Divine Orb " + b);
            System.Console.WriteLine("Schluessel " + k + " = " + a);
        }
    }

    // ---------------------------------------------------------------- 2. Referenzen und Abhaengigkeiten

    static void References(Assembly well)
    {
        foreach (AssemblyName n in well.GetReferencedAssemblies())
            Check(n.Name != "PoVDivineOrb", "PoVMirrorWell.dll referenziert " + n.FullName);
        Type tPlugin = well.GetType("Senfdeckel.PoVMirrorWell.PoVMirrorWellPlugin", true);
        int orbDeps = 0;
        string version = null;
        foreach (CustomAttributeData cad in CustomAttributeData.GetCustomAttributes(tPlugin))
        {
            string name = cad.AttributeType.Name;
            if (name == "BepInPlugin") version = cad.ConstructorArguments[2].Value as string;
            if (name != "BepInDependency") continue;
            string guid = cad.ConstructorArguments[0].Value as string;
            if (guid != "senfdeckel.povdivineorb") continue;
            orbDeps++;
            bool soft = cad.ConstructorArguments.Count == 2 && cad.ConstructorArguments[1].ArgumentType.Name == "DependencyFlags"
                        && Convert.ToInt32(cad.ConstructorArguments[1].Value) == 2;
            Check(soft, "BepInDependency auf Divine Orb ist nicht weich: " + cad);
            System.Console.WriteLine("Abhaengigkeit: " + cad);
        }
        Check(orbDeps == 1, "BepInDependency auf Divine Orb " + orbDeps + "x statt 1x");
        Check(version == "1.2.0" || version == "1.2.1", "BepInPlugin-Version " + version + " statt 1.2.0/1.2.1");   // 1.2.1: PoV 7.1.2 (src-pov712)
    }

    // ---------------------------------------------------------------- 3. Ring- und Rare-Regeln


    static object F(object o, string name) { return o.GetType().GetField(name, All).GetValue(o); }
    static void S(object o, string name, object v)
    {
        FieldInfo f = o.GetType().GetField(name, All);
        if (f.FieldType.IsEnum) v = Enum.ToObject(f.FieldType, v);
        f.SetValue(o, v);
    }

    static List<object> pre = new List<object>(), suf = new List<object>();
    static string[] rarityIds;

    static void Rings(Assembly pov)
    {
        Type tCat = pov.GetType("PassiveTree.Loot.LootCatalog", true);
        tEnv = pov.GetType("PassiveTree.Loot.GearEnvelope", true);
        tAffix = tEnv.GetNestedType("Affix", All);
        tRaw = tEnv.GetNestedType("RawMod", All);
        mWrite = tEnv.GetMethod("Write", All);
        tCat.GetMethod("Find", All, null, new[] { typeof(string) }, null).Invoke(null, new object[] { "x" });
        IDictionary byId = (IDictionary)tCat.GetField("ById", All).GetValue(null);
        foreach (DictionaryEntry de in byId)
        {
            object d = de.Value;
            string id = (string)F(d, "Id");
            bool ring = id.StartsWith("ring.");
            foreach (string fld in new[] { "AllowAll", "AllowAny" }) { string[] t = (string[])F(d, fld); if (t != null) foreach (string x in t) if (x == "ring") ring = true; }
            if (!ring) continue;
            int place = Convert.ToInt32(F(d, "Place"));
            if (place == 0) pre.Add(d); else if (place == 1) suf.Add(d);
        }
        pre.Sort((a, b) => string.CompareOrdinal((string)F(a, "Id"), (string)F(b, "Id")));
        suf.Sort((a, b) => string.CompareOrdinal((string)F(a, "Id"), (string)F(b, "Id")));
        Array styles = (Array)pov.GetType("PassiveTree.Rarity", true).GetField("All", All).GetValue(null);
        rarityIds = new string[styles.Length];
        for (int i = 0; i < styles.Length; i++) rarityIds[i] = (string)F(styles.GetValue(i), "Id");
        System.Console.WriteLine("Ring-Affixe: " + pre.Count + " Praefixe, " + suf.Count + " Suffixe; Seltenheiten: " + string.Join(", ", rarityIds));

        MethodInfo orbIsRing = tOrb.GetMethod("IsRing", All, null, new[] { typeof(ItemDrop.ItemData) }, null);
        MethodInfo orbWhy = tOrb.GetMethod("WhyNotFullRare", All, null, new[] { typeof(ItemDrop.ItemData), typeof(string) }, null);
        var rng = new Random(20261204);
        var hist = new SortedDictionary<string, int>();
        int rings = 0, noRings = 0;
        for (int n = 0; n < 3000; n++)
        {
            ItemDrop.ItemData it = MakeItem(rng);
            bool ra = PoV.IsRing(it);
            bool rb = (bool)orbIsRing.Invoke(null, new object[] { it });
            Check(ra == rb, "IsRing: Brunnen " + ra + ", Divine Orb " + rb + " bei " + Describe(it));
            if (ra) rings++; else noRings++;
            string wa = PoV.WhyNotFullRare(it, "be reflected");
            string wb = (string)orbWhy.Invoke(null, new object[] { it, "be reflected" });
            Check(wa == wb, "WhyNotFullRare: Brunnen '" + wa + "', Divine Orb '" + wb + "' bei " + Describe(it));
            string key = wa == null ? "(passt)" : wa.StartsWith("The item needs all six") ? "The item needs all six properties first (…)" : wa;
            int c; hist.TryGetValue(key, out c); hist[key] = c + 1;
        }
        System.Console.WriteLine("3000 Items: " + rings + " Ringe, " + noRings + " keine Ringe (Brunnen = Divine Orb); Gruende (Brunnen = Divine Orb):");
        Check(rings > 0 && noRings > 0, "IsRing deckt nicht beide Faelle ab");
        foreach (var kv in hist) System.Console.WriteLine("  " + kv.Value.ToString().PadLeft(5) + "  " + kv.Key);
        Check(!hist.ContainsKey("The item cannot be read"), "PoV liess Items nicht (offline): " + (hist.ContainsKey("The item cannot be read") ? hist["The item cannot be read"] : 0));
        foreach (string want in new[] { "(passt)", "The item needs all six properties first (…)", "Identify the item first", "Corrupted items cannot be modified",
                                        "Unique items cannot be reflected", "Only rare items with all six properties can be reflected",
                                        "A reflected item keeps its properties: they cannot be changed" })
            Check(hist.ContainsKey(want), "Grund kommt nicht vor: " + want);
    }

    static string Describe(ItemDrop.ItemData it)
    {
        var keys = new List<string>();
        foreach (var kv in it.m_customData) if (kv.Key != "pt.gear") keys.Add(kv.Key + "=" + kv.Value);
        return "[" + (it.m_shared != null ? it.m_shared.m_itemType.ToString() : "kein m_shared") + "; " + string.Join(", ", keys.ToArray()) + "]";
    }

    static ItemDrop.ItemData MakeItem(Random rng)
    {
        var it = new ItemDrop.ItemData();
        it.m_shared = new ItemDrop.ItemData.SharedData();
        it.m_customData = new Dictionary<string, string>();
        int kind = rng.Next(10);
        if (kind < 8) { it.m_shared.m_itemType = (ItemDrop.ItemData.ItemType)(rng.Next(2) == 0 ? 18 : 24); it.m_customData["valheiman.ring"] = "1"; }
        else if (kind == 8) it.m_shared.m_itemType = (ItemDrop.ItemData.ItemType)18;   // ohne Ring-Merker
        else it.m_shared.m_itemType = ItemDrop.ItemData.ItemType.OneHandedWeapon;
        int r = rng.Next(10);
        int rarity = r < 6 ? 2 : r < 7 ? 1 : r < 8 ? 3 : r < 9 ? 0 : Math.Min(4, rarityIds.Length - 1);
        if (rarity > 0 || rng.Next(2) == 0) it.m_customData["pt.rarity"] = rarityIds[rarity];
        int np = rng.Next(4) == 0 ? rng.Next(3) : 3, ns = rng.Next(4) == 0 ? rng.Next(3) : 3;
        object env = Activator.CreateInstance(tEnv, true);
        IList list = (IList)F(env, "Affixes");
        foreach (object d in Pick(pre, np, rng)) list.Add(MakeAffix(d, rng));
        foreach (object d in Pick(suf, ns, rng)) list.Add(MakeAffix(d, rng));
        // gemischte Reihenfolge wie bei echten Ringen
        for (int i = list.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); object t = list[i]; list[i] = list[j]; list[j] = t; }
        mWrite.Invoke(env, new object[] { it });
        if (rng.Next(12) == 0) it.m_customData["pt.unid"] = "1";
        if (rng.Next(12) == 0) it.m_customData["pt.corrupt"] = "1";
        if (rng.Next(12) == 0) it.m_customData["pt.reflected"] = "1";
        return it;
    }

    static List<object> Pick(List<object> pool, int n, Random rng)
    {
        var idx = new List<int>();
        while (idx.Count < n) { int i = rng.Next(pool.Count); if (!idx.Contains(i)) idx.Add(i); }
        var r = new List<object>();
        foreach (int i in idx) r.Add(pool[i]);
        return r;
    }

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

    // ---------------------------------------------------------------- 4. Sperre

    static ItemDrop.ItemData Plain(params string[] kv)
    {
        var it = new ItemDrop.ItemData();
        it.m_shared = new ItemDrop.ItemData.SharedData();
        it.m_customData = new Dictionary<string, string>();
        for (int i = 0; i + 1 < kv.Length; i += 2) it.m_customData[kv[i]] = kv[i + 1];
        return it;
    }

    static object[] Call(Type t, string method, params object[] args)
    {
        MethodInfo m = t.GetMethod(method, All);
        if (m == null) throw new MissingMethodException(t.Name + "." + method);
        object ret = m.Invoke(null, args);
        var res = new object[args.Length + 1];
        res[0] = ret;
        Array.Copy(args, 0, res, 1, args.Length);
        return res;
    }

    static string Show(object[] r)
    {
        var parts = new List<string>();
        foreach (object o in r) parts.Add(o == null ? "null" : o is string ? "'" + o + "'" : o is ItemDrop.ItemData ? "Item" : o.ToString());
        return "(" + string.Join(", ", parts.ToArray()) + ")";
    }

    static bool Same(object[] a, object[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (!Equals(a[i], b[i]) && !(a[i] is ItemDrop.ItemData)) return false;
        return true;
    }

    static void Locks(Assembly pov)
    {
        const string pending = "1|abcd1234|DN=DDD/-|DDN=DN/-";
        var items = new Dictionary<string, ItemDrop.ItemData>
        {
            { "frei", Plain() },
            { "frei+Divine", Plain("senfdeckel.divine", "1;x") },
            { "gespiegelt", Plain("senfdeckel.mirrored", "1", "senfdeckel.reflected", "1|DN=DDD/-") },
            { "Mirror-Kopie", Plain("senfdeckel.mirrored", "1") },
            { "offene Wahl", Plain("senfdeckel.well.pending", pending) },
            { "gespiegelt+Wahl", Plain("senfdeckel.mirrored", "1", "senfdeckel.well.pending", pending) },
            { "PoV-reflected", Plain("pt.reflected", "1") },
        };
        string[] povRunes = { "PT_RuneOfInsight", "PT_GreatRuneOfFate", "PT_RuneOfAscent", "PT_TearOfTheNameless", "PT_Whetstone", null };
        string[] orbRunes = { "Senf_DivineOrb", "Senf_MirrorOfKalandra", "Senf_CorruptedDivineOrb" };
        int compared = 0;
        foreach (var kv in items)
        {
            ItemDrop.ItemData it = kv.Value;
            foreach (string rune in povRunes)
            {
                string tag = kv.Key + " / " + (rune ?? "null");
                object[] a = Call(tLock, "WhyNotAny", rune, it, false);
                object[] b = Call(tOrb, "WhyNotAny", rune, it, false);
                Check(Same(a, b), "WhyNotAny " + tag + ": Brunnen " + Show(a) + ", Divine Orb " + Show(b));
                a = Call(tLock, "CanTargetPrefix", rune, it, true);
                b = Call(tOrb, "CanTargetPrefix", rune, it, true);
                Check(Same(a, b), "CanTarget " + tag + ": Brunnen " + Show(a) + ", Divine Orb " + Show(b));
                a = Call(tLock, "WhyNotPrefix", rune, it, "PoV");
                b = Call(tOrb, "WhyNotPrefix", rune, it, "PoV");
                Check(Same(a, b), "WhyNot " + tag + ": Brunnen " + Show(a) + ", Divine Orb " + Show(b));
                // Apply: Divine Orb nennt beim Anwenden fuer die Tear den allgemeinen Sperrtext (WhyNot zeigt schon den eigenen);
                // verglichen wird, ob gesperrt wird und ob die Rune verbraucht wuerde.
                a = Call(tLock, "ApplyPrefix", rune, it, "w", "d", true);
                b = Call(tOrb, "ApplyPrefix", rune, it, "w", "d", true);
                bool sameApply = Equals(a[0], b[0]) && Equals(a[5], b[5]) && Equals(a[4], b[4]) && (a[3] == null) == (b[3] == null);
                Check(sameApply, "Apply " + tag + ": Brunnen " + Show(a) + ", Divine Orb " + Show(b));
                compared += 4;
            }
            foreach (string rune in orbRunes)
            {
                object[] a = Call(tLock, "WhyNotAny", rune, it, false);
                Check(Equals(a[3], false), "Brunnen haelt die Divine-Orb-Rune " + rune + " bei " + kv.Key + " auf: " + Show(a));
                a = Call(tLock, "CanTargetPrefix", rune, it, true);
                Check(Equals(a[0], true), "Brunnen sperrt CanTarget fuer " + rune + " bei " + kv.Key);
            }
            object[] ea = Call(tLock, "EnchantWhyPostfix", it, "PoV");
            object[] eb = Call(tOrb, "EnchantWhyPostfix", it, "PoV");
            Check(Same(ea, eb), "Enchants.Why " + kv.Key + ": Brunnen " + Show(ea) + ", Divine Orb " + Show(eb));
            ea = Call(tLock, "EnchantRemovePrefix", it, "w", true);
            eb = Call(tOrb, "EnchantRemovePrefix", it, "w", true);
            Check(Same(ea, eb), "Enchants.Remove " + kv.Key + ": Brunnen " + Show(ea) + ", Divine Orb " + Show(eb));
            compared += 2;
        }

        // Runenamboss: Craft.Validate(Plan p); beide lesen Plan.Item ueber ein statisches Feld, das sonst Patch/Awake setzt.
        Type tCraft = pov.GetType("PassiveTree.RunicCraft.Craft", true);
        Type tPlan = tCraft.GetNestedType("Plan", All);
        FieldInfo fItem = tPlan.GetField("Item", All);
        tLock.GetField("fPlanItem", All).SetValue(null, fItem);
        tOrb.GetField("fPlanItem", All).SetValue(null, fItem);
        foreach (var kv in items)
        {
            object plan = Activator.CreateInstance(tPlan, true);
            fItem.SetValue(plan, kv.Value);
            object[] va = Call(tLock, "ValidatePostfix", plan, null);
            object[] vb = Call(tOrb, "ValidatePostfix", plan, null);
            Check(Equals(va[2], vb[2]), "Runenamboss " + kv.Key + ": Brunnen " + Show(va) + ", Divine Orb " + Show(vb));
            compared++;
        }
        System.Console.WriteLine("Sperre: " + compared + " Vergleiche mit Divine Orb, Beispiele:");
        foreach (string k in new[] { "gespiegelt", "offene Wahl", "frei" })
            System.Console.WriteLine("  " + k + ": WhyNot(PT_RuneOfInsight) = " + Show(Call(tLock, "WhyNotPrefix", "PT_RuneOfInsight", items[k], "PoV")) +
                              ", Tear = " + Show(Call(tLock, "WhyNotPrefix", "PT_TearOfTheNameless", items[k], "PoV")));
    }
}
