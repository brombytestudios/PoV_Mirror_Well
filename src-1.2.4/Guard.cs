// PoV 7 (1.2.0): eigener Werte-Schutz fuer gespiegelte Ringe, nur wenn PoV Divine Orb ihn nicht stellt (fehlt, ist
// aelter als 1.3.1 oder hat AffixRefresh nicht eingehakt). Bis 1.1.1 gab es nur den Schutz in Divine Orb 1.3.1.
// PoV 7 (PassiveTree.Loot.AffixRefresh.Refresh, bei Inventory.Load und vor Inventory.AddItem) rechnet jedes Item einmal
// je Katalog-Stempel (GearEnvelope.Extensions[1] gegen LootCatalog.Stamp) neu und setzt jede Eigenschaft auf ihren
// Normalwert; verdoppelte/umgedrehte Werte gingen verloren. Verfahren wie in Divine Orb 1.3.1 (dort im Server mit
// test\RefreshGuardProbe.cs belegt): der Prefix rechnet die Faktoren der gewaehlten Variante heraus, nur wenn PoV
// wirklich neu rechnet (Stempel weicht ab); PoV ordnet die echte Sprosse den heutigen Spannen zu; der Postfix rechnet
// sie wieder hinein. Faktor 0 laesst sich nicht herausrechnen und wird nur wieder angewendet. Nur Items mit
// "senfdeckel.reflected"; die Divine-Zeile liegt in einem eigenen Schluessel und ist nicht betroffen.
// Unter PoV 6 gibt es AffixRefresh nicht: kein Patch.
using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;

namespace Senfdeckel.PoVMirrorWell
{
    static class Guard
    {
        // Ziel des Schutzes oder null (PoV vor 7.0).
        public static MethodInfo Target()
        {
            Type t = AccessTools.TypeByName("PassiveTree.Loot.AffixRefresh");
            return t != null ? AccessTools.Method(t, "Refresh", new[] { typeof(ItemDrop.ItemData) }) : null;
        }

        public static bool Patch(Harmony h, MethodInfo target)
        {
            if (target == null || !PoV.InitGuard()) return false;
            h.Patch(target, new HarmonyMethod(typeof(Guard), "RefreshPrefix"), new HarmonyMethod(typeof(Guard), "RefreshPostfix"));
            return true;
        }

        static void RefreshPrefix(ItemDrop.ItemData item, out float[] __state)
        {
            __state = null;
            try
            {
                if (item == null || item.m_customData == null || !item.m_customData.ContainsKey(Reflect.ReflectedKey)) return;
                string raw;
                if (!item.m_customData.TryGetValue(PoV.GearKey, out raw) || string.IsNullOrEmpty(raw)) return;
                string stamp = PoV.CatalogStamp();
                if (string.IsNullOrEmpty(stamp)) return;                        // PoV rechnet dann nichts
                object env = PoV.Decode(raw);
                if (env == null) return;
                string[] ext = PoV.Extensions(env);
                if (ext != null && ext.Length > 1 && ext[1] == stamp) return;   // schon auf heutigem Stand
                IList affs = PoV.AffixesOf(env);
                if (affs == null || affs.Count == 0) return;
                float[] f = Reflect.RefreshFactors(item);
                if (f == null) return;
                if (f.Length != affs.Count) f = PadAppended(item, f, affs);
                if (f == null) return;
                bool any = false;
                for (int i = 0; i < f.Length; i++)
                    if (f[i] != 1f) { any = true; if (f[i] != 0f) PoV.ScaleAffix(affs[i], 1f / f[i]); }
                if (!any) return;
                PoV.Write(env, item);
                __state = f;
            }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("guard-pre", "Werte-Schutz (vor PoV) fehlgeschlagen: " + e); __state = null; }
        }

        // 1.2.1 (PoV 7.1): Der Looking-Glass-Amboss klont ein Rare samt Item-Daten (auch "senfdeckel.reflected") zum Legendary
        // und haengt die vom Unique uebernommenen Eigenschaften mit Place Reflected (2) hinten an (ReflectionRecipe.Forge).
        // Die Faktoren der Variante gelten dann fuer die ersten Eigenschaften, die angehaengten bleiben 1. Sonst: null.
        const int ReflectedPlace = 2;

        static float[] PadAppended(ItemDrop.ItemData item, float[] f, IList affs)
        {
            bool reflectedTail = f.Length < affs.Count;
            if (reflectedTail)
                for (int i = f.Length; i < affs.Count; i++)
                    if (PoV.PlaceOf(affs[i]) != ReflectedPlace) { reflectedTail = false; break; }
            if (!reflectedTail)
            {
                PoVMirrorWellPlugin.WarnOnce("guard-len", "Werte-Schutz: Faktoren passen nicht zur Zahl der Eigenschaften (" + f.Length + " statt " + affs.Count + ").");
                return null;
            }
            float[] g = new float[affs.Count];
            for (int i = 0; i < g.Length; i++) g[i] = i < f.Length ? f[i] : 1f;
            PoVMirrorWellPlugin.Log.LogInfo("Werte-Schutz: " + (item.m_shared != null ? item.m_shared.m_name : "?") + " hat " + (affs.Count - f.Length) +
                " uebernommene Eigenschaft(en) (Looking-Glass/Legendary); Faktoren fuer die ersten " + f.Length + " von " + affs.Count + ".");
            return g;
        }

        static void RefreshPostfix(ItemDrop.ItemData item, float[] __state)
        {
            if (__state == null) return;
            try
            {
                string raw;
                if (!item.m_customData.TryGetValue(PoV.GearKey, out raw) || string.IsNullOrEmpty(raw)) return;
                object env = PoV.Decode(raw);
                IList affs = env != null ? PoV.AffixesOf(env) : null;
                if (affs == null || affs.Count != __state.Length)
                {
                    PoVMirrorWellPlugin.WarnOnce("guard-post", "Werte-Schutz: nach PoVs Neuberechnung passt die Zahl der Eigenschaften nicht mehr; Faktoren nicht wieder angewendet.");
                    return;
                }
                for (int i = 0; i < __state.Length; i++)
                    if (__state[i] != 1f) PoV.ScaleAffix(affs[i], __state[i]);
                PoV.Write(env, item);
                PoV.Invalidate(item);
            }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("guard-post-ex", "Werte-Schutz (nach PoV) fehlgeschlagen: " + e); }
        }
    }
}
