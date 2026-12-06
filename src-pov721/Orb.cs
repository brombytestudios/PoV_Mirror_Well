// Optionale Zusammenarbeit mit PoV Divine Orb (ab 1.2.0 des Brunnens). Wunsch des Nutzers (04.12.2026): „mirror well soll
// bitte nicht abhaengig von divine orb sein“. Bis 1.1.1 war Divine Orb eine harte Abhaengigkeit mit Bau-Referenz.
// Jetzt: weiche Abhaengigkeit (laedt Divine Orb, dann vorher) und Zugriff nur per Reflection auf seine oeffentlichen
// Helfer. Ohne Divine Orb laeuft der Brunnen allein: Ring- und Rare-Pruefung (PoV.cs), Sperre (Lock.cs) und unter PoV 7
// der Werte-Schutz (Guard.cs) sind eigene.
// Mit Divine Orb wie bis 1.1.1:
// - Divine-Zeile (ab Divine Orb 1.2.0: HasDivineLine, DivineLineText, ScaleDivineLine): zaehlt beim Wuerfeln als
//   7. Zeile, steht im Fenster und wird mitskaliert. Ohne Divine Orb bleibt ein vorhandener Schluessel
//   "senfdeckel.divine" unberuehrt, die Zeile zaehlt nicht mit.
// - Sperre: Divine Orb ab 1.2.0 sperrt gespiegelte Items und offene Wahlen selbst. Der Brunnen haengt seine Sperre nur an
//   Methoden, die Divine Orb nicht schon gepatcht hat (OwnsPatch), damit nichts doppelt laeuft.
// - Werte-Schutz unter PoV 7 (ab Divine Orb 1.3.1: AddRefreshFactors, RefreshGuardActive): der Brunnen meldet seine
//   Faktoren dort an, genau wie 1.1.1. Nur wenn Divine Orb ihn nicht stellt, patcht der Brunnen selbst.
// Item-Schluessel sind dieselben Texte wie in Divine Orb (Reflect.cs), offline verglichen (test\RingRulesTest.cs).
using System;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace Senfdeckel.PoVMirrorWell
{
    static class Orb
    {
        public const string Guid = "senfdeckel.povdivineorb";
        const string TypeName = "Senfdeckel.PoVDivineOrb.PoVDivineOrbPlugin";
        static readonly System.Version SharedLockFrom = new System.Version(1, 2, 0);

        public static bool Present;
        public static System.Version Version;
        static Type type;
        static Func<ItemDrop.ItemData, bool> hasLine;
        static Func<ItemDrop.ItemData, float, string> lineText;
        static Func<ItemDrop.ItemData, float, bool> scaleLine;
        static MethodInfo mAddRefresh, mGuardActive;

        public static void Init()
        {
            PluginInfo info;
            if (!Chainloader.PluginInfos.TryGetValue(Guid, out info) || info == null) return;
            Version = info.Metadata != null ? info.Metadata.Version : null;
            type = info.Instance != null ? info.Instance.GetType() : AccessTools.TypeByName(TypeName);
            if (type == null) return;
            Present = true;
            hasLine = Bind<Func<ItemDrop.ItemData, bool>>("HasDivineLine");
            lineText = Bind<Func<ItemDrop.ItemData, float, string>>("DivineLineText");
            scaleLine = Bind<Func<ItemDrop.ItemData, float, bool>>("ScaleDivineLine");
            mAddRefresh = AccessTools.Method(type, "AddRefreshFactors", new[] { typeof(Func<ItemDrop.ItemData, float[]>) });
            mGuardActive = AccessTools.PropertyGetter(type, "RefreshGuardActive");
        }

        static T Bind<T>(string name) where T : class
        {
            ParameterInfo[] ps = typeof(T).GetMethod("Invoke").GetParameters();
            var args = new Type[ps.Length];
            for (int i = 0; i < ps.Length; i++) args[i] = ps[i].ParameterType;
            MethodInfo m = AccessTools.Method(type, name, args);
            if (m == null || !m.IsStatic) return null;
            return Delegate.CreateDelegate(typeof(T), m, false) as T;
        }

        public static string Describe
        {
            get
            {
                if (!Present) return "nicht da";
                return (Version != null ? Version.ToString() : "?") + (hasLine != null && lineText != null && scaleLine != null ? ", Divine-Zeile ok" : ", ohne Divine-Zeile");
            }
        }

        // Divine Orb sperrt ab 1.2.0 auch offene Wahlen; nur dann darf der Brunnen ihm die Sperre ueberlassen.
        public static bool SharesLock { get { return Present && Version != null && Version >= SharedLockFrom; } }

        // Hat Divine Orb (ab 1.2.0) diese Methode schon gepatcht? Dann sperrt er dort selbst, der Brunnen nicht noch einmal.
        public static bool OwnsPatch(MethodBase target)
        {
            if (!SharesLock || target == null) return false;
            Patches p = Harmony.GetPatchInfo(target);
            return p != null && p.Owners.Contains(Guid);
        }

        public static bool HasDivineLine(ItemDrop.ItemData it)
        {
            if (hasLine == null || it == null) return false;
            try { return hasLine(it); }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("orb-has", "PoV Divine Orb HasDivineLine fehlgeschlagen: " + e.Message); return false; }
        }

        // Text der Divine-Zeile mal factor oder null (ohne Divine Orb immer null).
        public static string DivineLineText(ItemDrop.ItemData it, float factor)
        {
            if (lineText == null || it == null) return null;
            try { return lineText(it, factor); }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("orb-text", "PoV Divine Orb DivineLineText fehlgeschlagen: " + e.Message); return null; }
        }

        public static bool ScaleDivineLine(ItemDrop.ItemData it, float factor)
        {
            if (scaleLine == null || it == null) return false;
            try { return scaleLine(it, factor); }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("orb-scale", "PoV Divine Orb ScaleDivineLine fehlgeschlagen: " + e.Message); return false; }
        }

        // Faktoren beim Werte-Schutz von Divine Orb (ab 1.3.1) anmelden. false = Divine Orb fehlt oder ist aelter.
        public static bool AddRefreshFactors(Func<ItemDrop.ItemData, float[]> source)
        {
            if (mAddRefresh == null) return false;
            mAddRefresh.Invoke(null, new object[] { source });
            return true;
        }

        // Laeuft der Werte-Schutz von Divine Orb (PoV 7, AffixRefresh gepatcht)? Gibt es erst ab 1.3.1, zusammen mit
        // AddRefreshFactors.
        public static bool GuardActive()
        {
            if (mGuardActive == null) return false;
            try { return (bool)mGuardActive.Invoke(null, null); }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("orb-guard", "PoV Divine Orb RefreshGuardActive nicht lesbar: " + e.Message); return false; }
        }
    }
}
