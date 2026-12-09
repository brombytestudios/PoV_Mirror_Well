// Offline-Pruefung PoV Divine Orb + PoV Mirror Well zusammen (06.12.2026, Folgeauftrag PoV 7.2.1), gegen echtes PoV
// 7.0.2 / 7.1.2 / 7.2.1 unter .NET Framework, mit echtem Harmony (beide Plugins patchen wie in Awake, gleiche Harmony-Ids,
// Divine Orb zuerst wie als weiche Abhaengigkeit; Divine Orb steht als PluginInfo in Chainloader.PluginInfos, damit der
// Brunnen ihn ueber seinen echten Weg Orb.Init findet).
//  A. Werte-Schutz und Sperren: genau ein Schutz an AffixRefresh.Refresh (Divine Orb, wenn er ihn stellt, sonst der
//     Brunnen), keine Sperr-Methode doppelt gepatcht. Echte pt.gear-Umschlaege einer Charakter-Kopie mit altem
//     Katalog-Stempel durch das echte, gepatchte Refresh: Brunnen-Variante ergibt genau N*f (nicht N*f*f, nicht N),
//     Looking-Glass-Fall (angehaengte Reflected-Eigenschaft) genau eine Polster-Zeile, Stempel aktuell unveraendert.
//     Gegenprobe: ein zweiter Schutz (Brunnen-Guard unter fremder Harmony-Id) wird als doppelte Anwendung erkannt.
//  B. Looking-Glass-Sperre: echter Weg ReflectionRecipe.Read(Inventory) mit einem Amboss-Fach (Inventory) aus einem Rare
//     und einem Unique (pt.rarity), dann Forge wie MirrorEncounter.Strike: eigene Items (gespiegelt, Brunnen-Ring, offene
//     Wahl, Divine-Zeile) als Rare oder Unique -> recipe.Error = unser Text, Forge null, Fach unveraendert, je Ausloesung
//     genau eine Diagnosezeile; fremde Items -> Error wie ohne Plugins. PoV 7.0.2 hat keinen Looking-Glass: nichts gepatcht,
//     eine Logzeile je Plugin. Offline setzt PoV fuer jedes Paar seinen Fehler "Gear" (Potential.Eligible braucht
//     m_dropPrefab), darum vergleicht B gegen PoVs eigenes Ergebnis ohne Plugins.
// Bau (x64, .NET Framework 4):
//   csc -nologo -target:exe -platform:x64 -out:DuoGlassTest721.exe -r:<core>\BepInEx.dll -r:<core>\0Harmony.dll
//       -r:<Managed>\assembly_valheim.dll -r:<Managed>\assembly_utils.dll -r:<Managed>\UnityEngine.CoreModule.dll -r:<Managed>\netstandard.dll DuoGlassTest721.cs
// Aufruf: DuoGlassTest721.exe "<core>;<managed-patched>;<Managed>;<PoV-Ordner>;<Jotunn-Ordner>;<SeneaL-API-Ordner>"
//         <PathOfValheiman.dll> <PoVDivineOrb.dll oder -> <PoVMirrorWell.dll oder -> <Kopie.fch> <Arbeitsordner>
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;

static class DuoGlassTest721
{
    static string[] dirs;
    static int bad, checks;
    static readonly List<string> logLines = new List<string>();
    const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    const string OrbGuid = "senfdeckel.povdivineorb", MwGuid = "senfdeckel.povmirrorwell";
    const string MirroredWhy = "The anvil takes no mirrored items", DivineWhy = "The anvil takes no items with a divine property";
    const string PendingWhy = "Choose a reflection at the Mirror Well first";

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
        try { return Run(a[1], a[2] == "-" ? null : a[2], a[3] == "-" ? null : a[3], a[4], a[5]); }
        catch (Exception e) { System.Console.WriteLine("ABBRUCH " + e); return 2; }
    }

    static ManualLogSource Src(string name)
    {
        var src = new ManualLogSource(name);
        src.LogEvent += (s, e) => { string l = "[" + name + " " + e.Level + "] " + e.Data; logLines.Add(l); System.Console.WriteLine("  " + l); };
        return src;
    }

    static int Count(int from, string a, string b)
    {
        int n = 0;
        for (int i = from; i < logLines.Count; i++) if (logLines[i].Contains(a) && (b == null || logLines[i].Contains(b))) n++;
        return n;
    }

    static int Run(string povPath, string orbPath, string wellPath, string fch, string work)
    {
        SetPaths(work);   // vor jedem Zugriff auf Chainloader (auch Orb.Init des Brunnens ohne Divine Orb)
        Assembly pov = Assembly.LoadFrom(povPath);
        System.Console.WriteLine("PoV " + pov.GetName().Version + " (" + povPath + ")");
        Type tRecipe = AccessTools.TypeByName("PassiveTree.Encounters.Mirror.ReflectionRecipe");
        MethodInfo read = tRecipe != null ? AccessTools.Method(tRecipe, "Read", new[] { typeof(List<ItemDrop.ItemData>) }) : null;

        // B vorab: PoVs eigenes Ergebnis ohne Plugins je Fall (offline "Gear"-Fehler, siehe Kopf).
        List<GlassCase> cases = tRecipe != null ? GlassCases() : null;
        if (cases != null) foreach (GlassCase c in cases) c.PovError = ReadError(tRecipe, c, false);

        // ---------------------------------------------------------------- Plugins laden wie BepInEx
        Type orb = null, glass = null; string orbVer = null;
        int logStart = logLines.Count;
        if (orbPath != null)
        {
            orb = Assembly.LoadFrom(orbPath).GetType("Senfdeckel.PoVDivineOrb.PoVDivineOrbPlugin", true);
            orbVer = (string)orb.GetField("PluginVersion", All).GetRawConstantValue();
            orb.GetField("log", All).SetValue(null, Src("Orb"));
            var failed = new List<string>();
            bool ok = (bool)orb.GetMethod("Resolve", All).Invoke(null, new object[] { failed });
            Check(ok, "Divine Orb Resolve: " + string.Join(", ", failed.ToArray()));
            var h = new Harmony(OrbGuid);
            MethodInfo patch = orb.GetMethod("Patch", All, null, new[] { typeof(Harmony), typeof(List<string>), typeof(bool), typeof(string), typeof(MethodBase), typeof(Type), typeof(string), typeof(string) }, null);
            Type tRune = AccessTools.TypeByName("PassiveTree.Loot.RuneActions"), tTip = AccessTools.TypeByName("PassiveTree.UI.ItemTooltip");
            Type tCraft = AccessTools.TypeByName("PassiveTree.RunicCraft.Craft"), tEnch = AccessTools.TypeByName("PassiveTree.RunicCraft.Enchants");
            // dieselben Aufrufe wie Divine Orb Awake fuer alle Methoden, die auch der Brunnen sperrt
            object[][] orbPatches = {
                new object[] { true, "RuneActions.CanTarget", AccessTools.Method(tRune, "CanTarget"), "CanTargetPrefix", null },
                new object[] { true, "RuneActions.WhyNot", AccessTools.Method(tRune, "WhyNot"), "WhyNotPrefix", null },
                new object[] { true, "RuneActions.Apply", AccessTools.Method(tRune, "Apply"), "ApplyPrefix", null },
                new object[] { false, "ItemTooltip.GearRows", AccessTools.Method(tTip, "GearRows"), "GearRowsPrefix", "GearRowsPostfix" },
                new object[] { false, "RunicCraft.Craft.Validate", tCraft != null ? AccessTools.Method(tCraft, "Validate") : null, null, "ValidatePostfix" },
                new object[] { false, "RunicCraft.Enchants.Why", tEnch != null ? AccessTools.Method(tEnch, "Why") : null, null, "EnchantWhyPostfix" },
                new object[] { false, "RunicCraft.Enchants.Remove", tEnch != null ? AccessTools.Method(tEnch, "Remove") : null, "EnchantRemovePrefix", null },
            };
            foreach (object[] p in orbPatches) patch.Invoke(null, new object[] { h, failed, p[0], p[1], p[2], orb, p[3], p[4] });
            orb.GetMethod("PatchRefreshGuard", All).Invoke(null, new object[] { h });
            glass = orb.GetNestedType("Glass", All);
            if (glass != null) glass.GetMethod("Patch", All).Invoke(null, new object[] { h, failed });
            System.Console.WriteLine("Divine Orb " + orbVer + ": eingehakt, nicht eingehakt: " + (failed.Count == 0 ? "-" : string.Join(", ", failed.ToArray())));
            Check(failed.Count == 0, "Divine Orb: nicht eingehakt " + string.Join(", ", failed.ToArray()));
            RegisterPlugin(orb, OrbGuid, "PoV Divine Orb", orbVer, work);
        }

        Type well = null, lck = null, guard = null; string wellVer = null, guardText = null;
        if (wellPath != null)
        {
            Assembly wa = Assembly.LoadFrom(wellPath);
            well = wa.GetType("Senfdeckel.PoVMirrorWell.PoVMirrorWellPlugin", true);
            lck = wa.GetType("Senfdeckel.PoVMirrorWell.Lock", true);
            guard = wa.GetType("Senfdeckel.PoVMirrorWell.Guard", true);
            wellVer = (string)well.GetField("PluginVersion", All).GetRawConstantValue();
            well.GetField("Log", All).SetValue(null, Src("Well"));
            Type tPoV = wa.GetType("Senfdeckel.PoVMirrorWell.PoV", true), tOrb = wa.GetType("Senfdeckel.PoVMirrorWell.Orb", true);
            Check((bool)tPoV.GetMethod("Init", All).Invoke(null, null), "Brunnen PoV.Init: " + tPoV.GetField("Missing", All).GetValue(null));
            tOrb.GetMethod("Init", All).Invoke(null, null);
            System.Console.WriteLine("Mirror Well " + wellVer + ": Divine Orb " + tOrb.GetProperty("Describe", All).GetValue(null, null));
            Check((bool)tOrb.GetField("Present", All).GetValue(null) == (orb != null), "Brunnen findet Divine Orb ueber Chainloader nicht/falsch");
            var h = new Harmony(MwGuid);
            var failed = new List<string>();
            lck.GetMethod("Patch", All).Invoke(null, new object[] { h, failed });
            guardText = (string)well.GetMethod("SetUpRefreshGuard", All).Invoke(null, new object[] { h });
            System.Console.WriteLine("Mirror Well " + wellVer + ": Sperre " + lck.GetProperty("Summary", All).GetValue(null, null) + "; Werte-Schutz " + guardText +
                                     (failed.Count > 0 ? "; FEHLT: " + string.Join(", ", failed.ToArray()) : ""));
            Check(failed.Count == 0, "Brunnen: nicht eingehakt " + string.Join(", ", failed.ToArray()));
        }

        // ---------------------------------------------------------------- A. wer hat was gepatcht
        System.Console.WriteLine("--- A. Harmony-Besitzer");
        Type tRefresh = AccessTools.TypeByName("PassiveTree.Loot.AffixRefresh");
        MethodInfo refresh = tRefresh != null ? AccessTools.Method(tRefresh, "Refresh", new[] { typeof(ItemDrop.ItemData) }) : null;
        Check(refresh != null, "AffixRefresh.Refresh fehlt (PoV 7 hat es)");
        bool orbGuard = orb != null && orb.GetProperty("RefreshGuardActive", All) != null && (bool)orb.GetProperty("RefreshGuardActive", All).GetValue(null, null);
        string guardOwner = orbGuard ? OrbGuid : well != null ? MwGuid : null;
        Patches rp = Harmony.GetPatchInfo(refresh);
        System.Console.WriteLine("  AffixRefresh.Refresh: " + Owners(rp));
        Check(rp != null && rp.Prefixes.Count == 1 && rp.Postfixes.Count == 1, "Refresh: genau ein Prefix und ein Postfix erwartet, " + Owners(rp));
        Check(rp != null && rp.Prefixes.All(x => x.owner == guardOwner) && rp.Postfixes.All(x => x.owner == guardOwner), "Refresh-Besitzer soll " + guardOwner + " sein");
        if (well != null) Check(guardText == (orbGuard ? "von PoV Divine Orb" : "eigener (PoV 7)"), "Brunnen-Startzeile Werte-Schutz: " + guardText);

        Type tRune2 = AccessTools.TypeByName("PassiveTree.Loot.RuneActions"), tTip2 = AccessTools.TypeByName("PassiveTree.UI.ItemTooltip");
        Type tCraft2 = AccessTools.TypeByName("PassiveTree.RunicCraft.Craft"), tEnch2 = AccessTools.TypeByName("PassiveTree.RunicCraft.Enchants");
        var lockTargets = new List<KeyValuePair<string, MethodBase>> {
            new KeyValuePair<string, MethodBase>("RuneActions.CanTarget", AccessTools.Method(tRune2, "CanTarget")),
            new KeyValuePair<string, MethodBase>("RuneActions.WhyNot", AccessTools.Method(tRune2, "WhyNot")),
            new KeyValuePair<string, MethodBase>("RuneActions.Apply", AccessTools.Method(tRune2, "Apply")),
            new KeyValuePair<string, MethodBase>("Craft.Validate", tCraft2 != null ? AccessTools.Method(tCraft2, "Validate") : null),
            new KeyValuePair<string, MethodBase>("Enchants.Why", tEnch2 != null ? AccessTools.Method(tEnch2, "Why") : null),
            new KeyValuePair<string, MethodBase>("Enchants.Remove", tEnch2 != null ? AccessTools.Method(tEnch2, "Remove") : null),
            new KeyValuePair<string, MethodBase>("ItemTooltip.GearRows", AccessTools.Method(tTip2, "GearRows")),
        };
        if (read != null) lockTargets.Add(new KeyValuePair<string, MethodBase>("ReflectionRecipe.Read", read));
        foreach (var kv in lockTargets)
        {
            if (kv.Value == null) { System.Console.WriteLine("  " + kv.Key + ": gibt es in dieser PoV-Version nicht"); continue; }
            Patches p = Harmony.GetPatchInfo(kv.Value);
            bool o = p != null && p.Owners.Contains(OrbGuid), m = p != null && p.Owners.Contains(MwGuid);
            System.Console.WriteLine("  " + kv.Key + ": " + Owners(p));
            Check(!(o && m), kv.Key + ": Divine Orb UND Brunnen gepatcht (doppelte Sperre)");
            if (kv.Key != "ReflectionRecipe.Read") Check(o || m, kv.Key + ": keine Sperre");
        }

        // ---------------------------------------------------------------- A. Werte durch das echte, gepatchte Refresh
        if (well != null) Values(pov, refresh, guard, orbGuard, fch);
        else System.Console.WriteLine("--- A. Werte: ohne Brunnen nicht noetig (Divine Orb allein: Tools\\PoVDivineOrb\\test\\Pov712Test.cs)");

        // ---------------------------------------------------------------- B. Looking-Glass-Sperre
        System.Console.WriteLine("--- B. Looking-Glass-Sperre");
        bool orbGlass = glass != null, mwGlass = lck != null && lck.GetMethod("PatchGlass", All) != null;
        int info = Count(logStart, "Looking-Glass-Sperre: diese PoV-Version hat keinen Looking-Glass-Amboss", null);
        if (tRecipe == null)
        {
            int expect = (orbGlass ? 1 : 0) + (mwGlass ? 1 : 0);
            System.Console.WriteLine("  PoV ohne ReflectionRecipe: nichts zu sperren; Hinweiszeilen " + info + " (erwartet " + expect + ", je Plugin mit Sperre eine)");
            Check(info == expect, "Hinweiszeile ohne Looking-Glass: " + info + " statt " + expect);
            Check(orbGlass ? (int)glass.GetField("Hooks", All).GetValue(null) == 0 : true, "Divine Orb hat ohne Looking-Glass etwas eingehakt");
            Check(mwGlass ? (int)lck.GetField("GlassHooks", All).GetValue(null) == 0 : true, "Brunnen hat ohne Looking-Glass etwas eingehakt");
        }
        else
        {
            string owner = orbGlass ? OrbGuid : mwGlass ? MwGuid : null;
            Patches p = Harmony.GetPatchInfo(read);
            int posts = p != null ? p.Postfixes.Count : 0;
            Check(posts == (owner != null ? 1 : 0) && (owner == null || p.Postfixes[0].owner == owner), "Read: " + posts + " Postfixe, Besitzer soll " + (owner ?? "keiner") + " sein: " + Owners(p));
            Check(info == 0, "Hinweis 'kein Looking-Glass' trotz ReflectionRecipe");
            if (owner == null)
                System.Console.WriteLine("  BEFUND: keine der beiden Fassungen sperrt den Looking-Glass-Amboss (Divine Orb " + (orbVer ?? "-") + ", Brunnen " + (wellVer ?? "-") + ").");
            else
            {
                System.Console.WriteLine("  Sperre von " + (owner == OrbGuid ? "Divine Orb " + orbVer : "Mirror Well " + wellVer));
                Glass(tRecipe, cases);
            }
        }

        System.Console.WriteLine((bad == 0 ? "ALLE PRUEFUNGEN BESTANDEN" : bad + " FEHLER") + " (" + checks + " Pruefungen)");
        return bad == 0 ? 0 : 1;
    }

    static string Owners(Patches p)
    {
        if (p == null) return "nicht gepatcht";
        var sb = new StringBuilder();
        foreach (Patch x in p.Prefixes) sb.Append("Prefix ").Append(x.owner).Append("; ");
        foreach (Patch x in p.Postfixes) sb.Append("Postfix ").Append(x.owner).Append("; ");
        foreach (Patch x in p.Transpilers) sb.Append("Transpiler ").Append(x.owner).Append("; ");
        foreach (Patch x in p.Finalizers) sb.Append("Finalizer ").Append(x.owner).Append("; ");
        return sb.Length > 0 ? sb.ToString().TrimEnd(' ', ';') : "nicht gepatcht";
    }

    // Wie BepInEx: Divine Orb steht in Chainloader.PluginInfos (Instance bleibt leer, der Brunnen nimmt dann den Typnamen).
    // Chainloader liest beim ersten Zugriff BepInEx.cfg ueber Paths; offline zeigt Paths in einen Arbeitsordner. Der Zugriff
    // auf Chainloader steht in einer eigenen Methode: der JIT fuehrt dessen Typ-Initialisierer (beforefieldinit) schon beim
    // Uebersetzen der zugreifenden Methode aus, also vor SetExecutablePath, wenn beides in einer Methode stuende.
    static void RegisterPlugin(Type plug, string guid, string name, string ver, string work)
    {
        AddPluginInfo(plug, guid, name, ver);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void AddPluginInfo(Type plug, string guid, string name, string ver)
    {
        var info = (PluginInfo)Activator.CreateInstance(typeof(PluginInfo), true);
        typeof(PluginInfo).GetProperty("Metadata", All).GetSetMethod(true).Invoke(info, new object[] { new BepInPlugin(guid, name, ver) });
        typeof(PluginInfo).GetProperty("TypeName", All).GetSetMethod(true).Invoke(info, new object[] { plug.FullName });
        Chainloader.PluginInfos[guid] = info;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static void SetPaths(string work)
    {
        string root = Path.Combine(work, "bepinex-fake");
        Directory.CreateDirectory(root);
        MethodInfo set = typeof(Paths).GetMethod("SetExecutablePath", All);
        if (set != null && Paths.BepInExRootPath == null)
        {
            ParameterInfo[] ps = set.GetParameters();
            var args = new object[ps.Length];
            args[0] = Path.Combine(root, "valheim.exe");
            if (ps.Length > 1) args[1] = Path.Combine(root, "BepInEx");
            for (int i = 2; i < ps.Length; i++) args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : null;
            set.Invoke(null, args);
        }
    }

    // ---------------------------------------------------------------- A. Werte
    static void Values(Assembly pov, MethodInfo refresh, Type guard, bool orbGuard, string fch)
    {
        System.Console.WriteLine("--- A. Werte durch das echte, gepatchte AffixRefresh.Refresh");
        Type tEnv = pov.GetType("PassiveTree.Loot.GearEnvelope", true), tCat = pov.GetType("PassiveTree.Loot.LootCatalog", true);
        Type tAff = tEnv.GetNestedType("Affix"), tRaw = tEnv.GetNestedType("RawMod");
        MethodInfo decode = tEnv.GetMethod("Decode", All, null, new[] { typeof(string) }, null), encode = tEnv.GetMethod("Encode", All, null, Type.EmptyTypes, null);
        FieldInfo fAffs = tEnv.GetField("Affixes", All), fExt = tEnv.GetField("Extensions", All);
        FieldInfo fMods = tAff.GetField("Mods", All), fPlace = tAff.GetField("Place", All);
        FieldInfo fVal = tRaw.GetField("Value", All), fRol = tRaw.GetField("Rolled", All);
        tCat.GetMethod("Load", All).Invoke(null, null);
        string stamp = tCat.GetProperty("Stamp", All).GetValue(null, null) as string;
        System.Console.WriteLine("  Katalog-Stempel: " + stamp);
        Check(!string.IsNullOrEmpty(stamp), "kein Katalog-Stempel");
        Func<string, Dictionary<string, string>, float[][]> runPov = (raw, extra) =>
        {
            var it = new ItemDrop.ItemData();
            it.m_shared = new ItemDrop.ItemData.SharedData();
            it.m_shared.m_name = "$test_ring";
            it.m_customData = new Dictionary<string, string>();
            it.m_customData["pt.gear"] = raw; it.m_customData["pt.born"] = "2"; /* ab PoV 7.4.0: Item gilt als unter 7.4.0 entstanden (Identify.Current); 7.3.0 stoert die Marke nicht */
            if (extra != null) foreach (var kv in extra) it.m_customData[kv.Key] = kv.Value;
            refresh.Invoke(null, new object[] { it });
            return Values(decode, fAffs, fMods, fVal, it.m_customData["pt.gear"]);
        };
        int seen = 0, tested = 0, legendary = 0, pads = 0;
        string firstOld = null; float[] firstF = null; float[][] firstN = null;
        var doneRaw = new HashSet<string>();
        foreach (string raw in Extract(File.ReadAllBytes(fch), "pt.gear"))
        {
            if (!doneRaw.Add(raw)) continue;
            seen++;
            IList a0 = (IList)fAffs.GetValue(decode.Invoke(null, new object[] { raw }));
            if (a0 == null || a0.Count < 3) continue;
            string old = WithStamp(decode, encode, fExt, raw, "alt");
            float[] f = new float[a0.Count];
            for (int i = 0; i < f.Length; i++) f[i] = i % 3 == 0 ? 2f : i % 3 == 1 ? -1f : 1f;
            var sb = new StringBuilder();
            foreach (float x in f) sb.Append(x == 2f ? 'D' : x == -1f ? 'N' : '=');
            var key = new Dictionary<string, string> { { "senfdeckel.reflected", "1|" + sb.Append("/-") } };
            float[][] N = runPov(old, null);
            float[][] U = runPov(Scaled(decode, encode, fAffs, fMods, fVal, fRol, old, f), null);
            bool povTouches = false;
            for (int i = 0; i < f.Length; i++) if (f[i] != 1f && N[i].Length > 0 && !Near(U[i][0], N[i][0] * f[i])) povTouches = true;
            if (!povTouches) continue;
            tested++;
            if (firstOld == null) { firstOld = old; firstF = f; firstN = N; }
            float[][] M = runPov(Scaled(decode, encode, fAffs, fMods, fVal, fRol, old, f), key);
            for (int i = 0; i < f.Length; i++) for (int k = 0; k < N[i].Length; k++)
                Check(Near(M[i][k], N[i][k] * f[i]), "Brunnen Zeile " + i + ": " + M[i][k] + " soll " + N[i][k] * f[i] + " (einmal Faktor " + f[i] + ")");
            string lg = AppendReflected(decode, encode, fAffs, fMods, fPlace, tAff, Scaled(decode, encode, fAffs, fMods, fVal, fRol, old, f));
            if (lg != null)
            {
                legendary++;
                int before = logLines.Count;
                float[][] L = runPov(lg, key);
                Check(L.Length == f.Length + 1, "Looking-Glass: " + L.Length + " Eigenschaften");
                for (int i = 0; i < f.Length; i++) for (int k = 0; k < N[i].Length; k++)
                    Check(Near(L[i][k], N[i][k] * f[i]), "Looking-Glass Zeile " + i + ": " + L[i][k] + " soll " + N[i][k] * f[i]);
                for (int k = 0; k < U[0].Length && L.Length > f.Length; k++)
                    Check(Near(L[f.Length][k], U[0][k]), "Looking-Glass angehaengte Zeile: " + L[f.Length][k] + " soll " + U[0][k]);
                int padLines = Count(before, "uebernommene Eigenschaft", null);
                pads += padLines;
                Check(padLines == 1, "Looking-Glass: " + padLines + " Polster-Zeilen statt genau einer");
            }
            string cur = Scaled(decode, encode, fAffs, fMods, fVal, fRol, WithStamp(decode, encode, fExt, raw, stamp), f);
            float[][] B0 = Values(decode, fAffs, fMods, fVal, cur);
            float[][] S0 = runPov(cur, key);
            for (int i = 0; i < f.Length; i++) for (int k = 0; k < B0[i].Length; k++)
                Check(S0[i][k] == B0[i][k], "Stempel aktuell, Zeile " + i + " veraendert");
        }
        Check(tested > 0, "kein Umschlag geprueft");
        System.Console.WriteLine("  Umschlaege " + seen + ", geprueft " + tested + ", davon Looking-Glass-Fall " + legendary + " (Polster-Zeilen " + pads + ")");

        // Gegenprobe: ein zweiter Schutz unter fremder Id muss als doppelte Anwendung auffallen.
        if (orbGuard && firstOld != null)
        {
            var ctl = new Harmony("test.control");
            guard.GetMethod("Patch", All).Invoke(null, new object[] { ctl, refresh });
            var key = new Dictionary<string, string>();
            var sb = new StringBuilder();
            foreach (float x in firstF) sb.Append(x == 2f ? 'D' : x == -1f ? 'N' : '=');
            key["senfdeckel.reflected"] = "1|" + sb.Append("/-");
            float[][] D = runPov(Scaled(decode, encode, fAffs, fMods, fVal, fRol, firstOld, firstF), key);
            bool differs = false;
            for (int i = 0; i < firstF.Length; i++) for (int k = 0; k < firstN[i].Length; k++)
                if (firstF[i] != 1f && !Near(D[i][k], firstN[i][k] * firstF[i])) differs = true;
            ctl.UnpatchSelf();
            System.Console.WriteLine("  Gegenprobe zwei Schutze (Divine Orb + Brunnen-Guard): " + (differs ? "Abweichung erkannt (Test greift)" : "KEINE Abweichung"));
            Check(differs, "Gegenprobe: doppelter Schutz faellt nicht auf");
            Patches rp = Harmony.GetPatchInfo(refresh);
            Check(rp.Prefixes.Count == 1 && rp.Postfixes.Count == 1, "nach Gegenprobe nicht zurueckgesetzt");
        }
    }

    // ---------------------------------------------------------------- B. Looking-Glass
    class GlassCase
    {
        public string Name, Expect;
        public bool RareRole;          // Grund vom Rare (sonst vom Unique)
        public Dictionary<string, string> RareKeys, UniqueKeys;
        public bool Single;            // nur das Rare im Fach
        public string PovError;
    }

    static GlassCase Case(string name, string expect, bool rare, Dictionary<string, string> rk, Dictionary<string, string> uk)
    {
        return new GlassCase { Name = name, Expect = expect, RareRole = rare, RareKeys = rk, UniqueKeys = uk };
    }

    static Dictionary<string, string> K(params string[] kv)
    {
        var d = new Dictionary<string, string>();
        for (int i = 0; i + 1 < kv.Length; i += 2) d[kv[i]] = kv[i + 1];
        return d;
    }

    static List<GlassCase> GlassCases()
    {
        var l = new List<GlassCase> {
            Case("Rare gespiegelt (Mirror of Kalandra/Brunnen)", MirroredWhy, true, K("senfdeckel.mirrored", "1"), null),
            Case("Rare Brunnen-Ring (nur senfdeckel.reflected)", MirroredWhy, true, K("senfdeckel.reflected", "1|DN=DN=/-"), null),
            Case("Rare offene Brunnen-Wahl", PendingWhy, true, K("senfdeckel.well.pending", "1|DN=DN=/-|D=ND=N/-"), null),
            Case("Rare mit Divine-Zeile", DivineWhy, true, K("senfdeckel.divine", "1|x"), null),
            Case("Rare offene Wahl + Divine (Wahl zuerst)", PendingWhy, true, K("senfdeckel.well.pending", "1|x|y", "senfdeckel.divine", "1|x"), null),
            Case("Unique gespiegelt", MirroredWhy, false, null, K("senfdeckel.mirrored", "1")),
            Case("Unique mit Divine-Zeile", DivineWhy, false, null, K("senfdeckel.divine", "1|x")),
            Case("Unique offene Brunnen-Wahl", PendingWhy, false, null, K("senfdeckel.well.pending", "1|x|y")),
            Case("beide eigene (Rare zuerst)", DivineWhy, true, K("senfdeckel.divine", "1|x"), K("senfdeckel.mirrored", "1")),
            Case("fremd: normales Paar", null, true, null, null),
            Case("fremd: PoV pt.reflected", null, true, K("pt.reflected", "1"), null),
            Case("fremd: Corrupted-Orb-Schluessel allein", null, true, K("senfdeckel.corrupted", "1|0|x|2"), null),
        };
        GlassCase single = Case("nur ein gespiegeltes Rare im Fach", MirroredWhy, true, K("senfdeckel.mirrored", "1"), null);
        single.Single = true;
        l.Add(single);
        return l;
    }

    static string rareId, uniqueId;

    static ItemDrop.ItemData Item(string name, bool unique, Dictionary<string, string> keys)
    {
        if (rareId == null)
        {
            Type tRar = AccessTools.TypeByName("PassiveTree.Rarity");
            Array all = (Array)AccessTools.Field(tRar, "All").GetValue(null);
            foreach (object s in all)
            {
                int kind = Convert.ToInt32(AccessTools.Field(s.GetType(), "Kind").GetValue(s));
                string id = (string)AccessTools.Field(s.GetType(), "Id").GetValue(s);
                if (kind == 2 && rareId == null) rareId = id;
                if (kind == 3 && uniqueId == null) uniqueId = id;
            }
        }
        var it = new ItemDrop.ItemData();
        it.m_shared = new ItemDrop.ItemData.SharedData();
        it.m_shared.m_name = name;
        it.m_shared.m_maxStackSize = 1;
        it.m_shared.m_itemType = ItemDrop.ItemData.ItemType.Chest;
        it.m_stack = 1;
        it.m_customData = new Dictionary<string, string>();
        it.m_customData["pt.rarity"] = unique ? uniqueId : rareId;
        if (keys != null) foreach (var kv in keys) it.m_customData[kv.Key] = kv.Value;
        return it;
    }

    static Inventory Fach(GlassCase c, out List<ItemDrop.ItemData> items)
    {
        var inv = new Inventory("LookingGlass", null, 2, 1);
        items = new List<ItemDrop.ItemData> { Item("$test_rare", false, c.RareKeys) };
        if (!c.Single) items.Add(Item("$test_unique", true, c.UniqueKeys));
        foreach (ItemDrop.ItemData it in items)
            if (!inv.AddItem(it)) throw new Exception("AddItem ins Amboss-Fach fehlgeschlagen");
        return inv;
    }

    static string Snap(Inventory inv)
    {
        var sb = new StringBuilder();
        foreach (ItemDrop.ItemData it in inv.GetAllItems())
        {
            sb.Append(it.m_shared.m_name).Append('@').Append(it.m_gridPos.x).Append(',').Append(it.m_gridPos.y).Append(" x").Append(it.m_stack).Append(' ');
            foreach (var kv in it.m_customData.OrderBy(x => x.Key, StringComparer.Ordinal)) sb.Append(kv.Key).Append('=').Append(kv.Value).Append(';');
            sb.Append('|');
        }
        return sb.ToString();
    }

    // Echter Weg wie MirrorEncounter.Strike / GreatAnvilWindow.Draw: ReflectionRecipe.Read(Inventory).
    static object ReadInv(Type tRecipe, Inventory inv)
    {
        return AccessTools.Method(tRecipe, "Read", new[] { typeof(Inventory) }).Invoke(null, new object[] { inv });
    }

    static string ReadError(Type tRecipe, GlassCase c, bool unused)
    {
        List<ItemDrop.ItemData> items;
        Inventory inv = Fach(c, out items);
        object r = ReadInv(tRecipe, inv);
        return AccessTools.Field(tRecipe, "Error").GetValue(r) as string;
    }

    static void Glass(Type tRecipe, List<GlassCase> cases)
    {
        FieldInfo fBase = AccessTools.Field(tRecipe, "Base"), fDonor = AccessTools.Field(tRecipe, "Donor"), fError = AccessTools.Field(tRecipe, "Error");
        MethodInfo forge = AccessTools.Method(tRecipe, "Forge", new[] { typeof(int), typeof(int), typeof(System.Random) });
        Check(forge != null, "ReflectionRecipe.Forge(int,int,Random) fehlt");
        foreach (GlassCase c in cases)
        {
            List<ItemDrop.ItemData> items;
            Inventory inv = Fach(c, out items);
            string before = Snap(inv);
            int log0 = logLines.Count;
            object r = ReadInv(tRecipe, inv);
            var b = fBase.GetValue(r) as ItemDrop.ItemData;
            var d = fDonor.GetValue(r) as ItemDrop.ItemData;
            string err = fError.GetValue(r) as string;
            int lines = Count(log0, "Looking-Glass-Sperre: ", "nicht angenommen");
            Check(ReferenceEquals(b, items[0]), c.Name + ": PoV hat das Rare nicht als Base erkannt (Testaufbau)");
            if (!c.Single) Check(ReferenceEquals(d, items[1]), c.Name + ": PoV hat das Unique nicht als Donor erkannt (Testaufbau)");
            if (c.Expect != null)
            {
                Check(err == c.Expect, c.Name + ": Error \"" + err + "\" soll \"" + c.Expect + "\"");
                Check(lines == 1, c.Name + ": " + lines + " Diagnosezeilen statt einer");
                if (lines == 1)
                {
                    string l = logLines[logLines.Count - 1];
                    Check(l.Contains("(" + (c.RareRole ? "Rare" : "Unique") + ")"), c.Name + ": Rolle in der Diagnosezeile falsch: " + l);
                    Check(string.IsNullOrEmpty(c.PovError) || l.Contains("PoV meldete sonst: \"" + c.PovError + "\""), c.Name + ": PoVs eigener Fehler fehlt in der Zeile");
                }
                // gleiches Fach noch einmal (das Fenster liest jedes Bild): Fehler bleibt, keine neue Zeile
                int log1 = logLines.Count;
                object r2 = ReadInv(tRecipe, inv);
                Check((fError.GetValue(r2) as string) == c.Expect, c.Name + ": zweites Read ohne Sperre");
                Check(Count(log1, "Looking-Glass-Sperre: ", null) == 0, c.Name + ": zweites Read schreibt erneut eine Diagnosezeile");
                object made = forge.Invoke(r2, new object[] { 0, 1, new System.Random(7) });
                Check(made == null, c.Name + ": Forge liefert trotz Sperre ein Item");
            }
            else
            {
                Check(err == c.PovError, c.Name + ": Error \"" + err + "\" soll wie ohne Plugins \"" + c.PovError + "\" sein");
                Check(lines == 0, c.Name + ": Diagnosezeile bei fremdem Item");
            }
            Check(Snap(inv) == before, c.Name + ": Amboss-Fach veraendert");
            Check(inv.GetAllItems().Count == items.Count && items.All(x => inv.GetAllItems().Contains(x)), c.Name + ": Items nicht mehr im Fach");
            System.Console.WriteLine(string.Format("  {0}: Error \"{1}\"{2}, Diagnosezeilen {3}, Fach unveraendert", c.Name, err,
                c.Expect != null ? "" : " (wie ohne Plugins)", lines));
        }
    }

    // ---------------------------------------------------------------- Hilfen (wie MwGuardTest.cs)
    static string WithStamp(MethodInfo decode, MethodInfo encode, FieldInfo fExt, string raw, string s)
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

    static string Scaled(MethodInfo decode, MethodInfo encode, FieldInfo fAffs, FieldInfo fMods, FieldInfo fVal, FieldInfo fRol, string raw, float[] f)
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

    static string AppendReflected(MethodInfo decode, MethodInfo encode, FieldInfo fAffs, FieldInfo fMods, FieldInfo fPlace, Type tAff, string raw)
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
        if (back.Count != affs.Count || Convert.ToInt32(fPlace.GetValue(back[back.Count - 1])) != 2) return null;
        return outRaw;
    }

    static float[][] Values(MethodInfo decode, FieldInfo fAffs, FieldInfo fMods, FieldInfo fVal, string raw)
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
