// Gemeinsame Sperre "Mirrored" (ab 1.2.0 im Brunnen selbst; bis 1.1.1 nur in PoV Divine Orb ab 1.2.0):
// Items mit "senfdeckel.mirrored" (gespiegelt: Brunnen oder Mirror of Kalandra) oder "senfdeckel.well.pending" (offene
// Wahl am Brunnen) nehmen keine PoV-Rune (auch Aufstieg; die Tear of the Nameless mit eigener Meldung), keinen
// Runenamboss und kein Verzaubern/Entzaubern am Runentisch. Im Tooltip stehen "Mirrored" bzw. der Hinweis auf die
// offene Wahl. Dieselben Patches, Texte und Farben wie PoV Divine Orb 1.3.1 (Mono.Cecil-Befund dort).
// Je Methode nur, wenn Divine Orb (ab 1.2.0) sie nicht schon selbst gepatcht hat (Orb.OwnsPatch): mit Divine Orb laeuft
// also genau wie bis 1.1.1 nur seine Sperre, ohne ihn die des Brunnens. Die eigenen Items von Divine Orb (Divine Orb,
// Mirror of Kalandra, Corrupted Divine Orb) prueft er selbst; der Brunnen laesst sie durch.
// 1.2.2: dazu die Looking-Glass-Sperre (PatchGlass, ReflectionRecipe.Read), ebenfalls nur ohne Divine Orb ab 1.3.3.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Senfdeckel.PoVMirrorWell
{
    static class Lock
    {
        const string MirroredText = "Mirrored items cannot be modified";
        const string PendingText = "Choose a reflection at the Mirror Well first";
        const string TearName = "PT_TearOfTheNameless";
        const string TearText = "Mirrored items cast no reflection";
        const string MirroredHex = "#FF4A3A";   // wie die Zeile "Mirrored" von PoV Divine Orb
        static readonly HashSet<string> orbItems = new HashSet<string> { "Senf_DivineOrb", "Senf_MirrorOfKalandra", "Senf_CorruptedDivineOrb" };

        static readonly List<string> own = new List<string>(), shared = new List<string>();
        static FieldInfo fPlanItem, fModelAffixes, fTipName, fTipEffect, fTipKind, fTipTint, fTipAccent, fTipWarn, fTipModified;
        static Type tTipAffix;

        public static bool IsLocked(ItemDrop.ItemData it)
        {
            return Reflect.IsMirrored(it) || Reflect.IsPending(it);
        }

        public static string LockText(ItemDrop.ItemData it)
        {
            return Reflect.IsPending(it) ? PendingText : MirroredText;
        }

        // Fuer die Startzeile im Log.
        public static string Summary
        {
            get
            {
                string s = own.Count > 0 ? "eigene (" + string.Join(", ", own.ToArray()) + ")" : "";
                if (shared.Count > 0) s += (s.Length > 0 ? ", " : "") + "von PoV Divine Orb (" + string.Join(", ", shared.ToArray()) + ")";
                return s.Length > 0 ? s : "keine";
            }
        }

        public static void Patch(Harmony h, List<string> failed)
        {
            Type tRune = AccessTools.TypeByName("PassiveTree.Loot.RuneActions");
            One(h, failed, "Runen", tRune != null ? AccessTools.Method(tRune, "CanTarget") : null, "CanTargetPrefix", null);
            One(h, failed, "Runen-Grund", tRune != null ? AccessTools.Method(tRune, "WhyNot") : null, "WhyNotPrefix", null);
            One(h, failed, "Runen-Anwenden", tRune != null ? AccessTools.Method(tRune, "Apply") : null, "ApplyPrefix", null);

            Type tCraft = AccessTools.TypeByName("PassiveTree.RunicCraft.Craft");
            Type tPlan = tCraft != null ? AccessTools.Inner(tCraft, "Plan") : null;
            fPlanItem = tPlan != null ? AccessTools.Field(tPlan, "Item") : null;
            One(h, failed, "Runenamboss", tCraft != null && fPlanItem != null ? AccessTools.Method(tCraft, "Validate") : null, null, "ValidatePostfix");

            Type tEnch = AccessTools.TypeByName("PassiveTree.RunicCraft.Enchants");
            One(h, failed, "Verzaubern", tEnch != null ? AccessTools.Method(tEnch, "Why") : null, null, "EnchantWhyPostfix");
            One(h, failed, "Entzaubern", tEnch != null ? AccessTools.Method(tEnch, "Remove") : null, "EnchantRemovePrefix", null);

            Type tTip = AccessTools.TypeByName("PassiveTree.UI.ItemTooltip");
            Type tModel = tTip != null ? AccessTools.Inner(tTip, "Model") : null;
            tTipAffix = tTip != null ? AccessTools.Inner(tTip, "Affix") : null;
            fModelAffixes = tModel != null ? AccessTools.Field(tModel, "Affixes") : null;
            if (tTipAffix != null)
            {
                fTipName = AccessTools.Field(tTipAffix, "Name");
                fTipEffect = AccessTools.Field(tTipAffix, "Effect");
                fTipKind = AccessTools.Field(tTipAffix, "Kind");
                fTipTint = AccessTools.Field(tTipAffix, "Tint");
                fTipAccent = AccessTools.Field(tTipAffix, "Accent");
                fTipWarn = AccessTools.Field(tTipAffix, "Warn");
                fTipModified = AccessTools.Field(tTipAffix, "Modified");
            }
            MethodInfo rows = tTip != null && tModel != null ? AccessTools.Method(tTip, "GearRows", new[] { tModel, typeof(ItemDrop.ItemData) }) : null;
            One(h, failed, "Tooltip", rows != null && fModelAffixes != null && fTipName != null ? rows : null, null, "RowsPostfix");
            PatchGlass(h, failed);
        }

        // ---------------------------------------------------------------- Looking-Glass-Sperre (1.2.2)
        // PoV 7.1+ (mit Mono.Cecil in 7.1.2 und 7.2.1 gelesen, gleiches IL): der Spiegel-Amboss liest sein Fach ueber
        // ReflectionRecipe.Read(Inventory) -> Read(List<ItemData>) (Base = Rare, Donor = Unique). PoV sperrt seine
        // "pt.reflected"-Kopien dort ueber recipe.Error; das Fenster (GreatAnvilWindow.Draw) zeigt Error, Forge gibt bei Error
        // null zurueck (MirrorEncounter.Strike verbraucht dann nichts), die Items bleiben im Fach. Gleicher Weg fuer gespiegelte
        // Items (Brunnen und Mirror of Kalandra), offene Brunnen-Wahlen und Items mit Divine-Zeile, als Rare und als Unique.
        // Wie die uebrigen Sperren nur, wenn PoV Divine Orb (ab 1.3.3) Read nicht schon selbst gepatcht hat.
        const string RecipeType = "PassiveTree.Encounters.Mirror.ReflectionRecipe";
        const string DivineKey = "senfdeckel.divine";
        const string GlassMirroredText = "The anvil takes no mirrored items";
        const string GlassDivineText = "The anvil takes no items with a divine property";
        static FieldInfo fBase, fDonor, fError;
        static object lastBase, lastDonor;
        static string lastWhy;
        static int lastSeen;
        public static int GlassHooks;

        static void PatchGlass(Harmony h, List<string> failed)
        {
            Type t = AccessTools.TypeByName(RecipeType);
            if (t == null)
            {
                PoVMirrorWellPlugin.Log.LogInfo("Looking-Glass-Sperre: diese PoV-Version hat keinen Looking-Glass-Amboss (ReflectionRecipe fehlt), nichts zu sperren.");
                return;
            }
            MethodInfo read = AccessTools.Method(t, "Read", new[] { typeof(List<ItemDrop.ItemData>) });
            fBase = AccessTools.Field(t, "Base");
            fDonor = AccessTools.Field(t, "Donor");
            fError = AccessTools.Field(t, "Error");
            bool ok = read != null && read.ReturnType == t && fBase != null && fDonor != null && fError != null &&
                      fBase.FieldType == typeof(ItemDrop.ItemData) && fDonor.FieldType == typeof(ItemDrop.ItemData) && fError.FieldType == typeof(string);
            if (!ok)
                PoVMirrorWellPlugin.Log.LogWarning("Looking-Glass-Sperre nicht moeglich: ReflectionRecipe.Read, Base, Donor oder Error geaendert. Gespiegelte Items sind im Amboss NICHT gesperrt.");
            int before = own.Count;
            One(h, failed, "Looking-Glass", ok ? read : null, null, "GlassReadPostfix");
            if (own.Count > before)
            {
                GlassHooks++;
                PoVMirrorWellPlugin.Log.LogInfo("Looking-Glass-Sperre an (eigene): gespiegelte Items, offene Brunnen-Wahlen und Items mit Divine-Zeile nimmt der Looking-Glass-Amboss nicht (ReflectionRecipe.Read).");
            }
        }

        // Grund, warum der Amboss das Item nicht nimmt, oder null.
        public static string GlassWhy(ItemDrop.ItemData it)
        {
            if (it == null || it.m_customData == null) return null;
            Dictionary<string, string> cd = it.m_customData;
            if (cd.ContainsKey(Reflect.PendingKey)) return PendingText;
            if (cd.ContainsKey(Reflect.MirrorKey) || cd.ContainsKey(Reflect.ReflectedKey)) return GlassMirroredText;
            if (cd.ContainsKey(DivineKey)) return GlassDivineText;
            return null;
        }

        static void GlassReadPostfix(object __result)
        {
            try
            {
                if (__result == null) return;
                var b = fBase.GetValue(__result) as ItemDrop.ItemData;
                var d = fDonor.GetValue(__result) as ItemDrop.ItemData;
                string why = GlassWhy(b);
                bool rare = why != null;
                if (!rare) why = GlassWhy(d);
                if (why == null) return;
                string before = fError.GetValue(__result) as string;
                fError.SetValue(__result, why);
                int now = Environment.TickCount;
                bool same = ReferenceEquals(b, lastBase) && ReferenceEquals(d, lastDonor) && why == lastWhy && unchecked(now - lastSeen) < 5000;
                lastBase = b; lastDonor = d; lastWhy = why; lastSeen = now;
                if (same) return;
                ItemDrop.ItemData it = rare ? b : d;
                PoVMirrorWellPlugin.Log.LogInfo("Looking-Glass-Sperre: " + (it.m_shared != null ? it.m_shared.m_name : "?") + " (" + (rare ? "Rare" : "Unique") +
                    ") nicht angenommen: \"" + why + "\"" + (string.IsNullOrEmpty(before) ? "" : " (PoV meldete sonst: \"" + before + "\")") +
                    "; nichts verbraucht, die Items bleiben im Amboss-Fach.");
            }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("lock-glass", "Looking-Glass-Sperre fehlgeschlagen: " + e.Message); }
        }

        static void One(Harmony h, List<string> failed, string what, MethodInfo target, string prefix, string postfix)
        {
            if (target == null) { failed.Add("Sperre " + what); return; }
            if (Orb.OwnsPatch(target)) { shared.Add(what); return; }
            try
            {
                h.Patch(target, prefix != null ? new HarmonyMethod(typeof(Lock), prefix) : null, postfix != null ? new HarmonyMethod(typeof(Lock), postfix) : null);
                own.Add(what);
            }
            catch (Exception e)
            {
                failed.Add("Sperre " + what);
                PoVMirrorWellPlugin.Log.LogWarning("Sperre " + what + " nicht eingehakt: " + e);
            }
        }

        // Eigene Items von PoV Divine Orb prueft er selbst; jede andere Rune prallt an gesperrten Items ab.
        static string WhyNotAny(string rune, ItemDrop.ItemData it, out bool mine)
        {
            mine = (rune == null || !orbItems.Contains(rune)) && IsLocked(it);
            if (!mine) return null;
            if (rune == TearName && Reflect.IsMirrored(it)) return TearText;
            return LockText(it);
        }

        static bool CanTargetPrefix(string rune, ItemDrop.ItemData it, ref bool __result)
        {
            bool mine;
            WhyNotAny(rune, it, out mine);
            if (!mine) return true;
            __result = false;
            return false;
        }

        static bool WhyNotPrefix(string rune, ItemDrop.ItemData it, ref string __result)
        {
            bool mine;
            string why = WhyNotAny(rune, it, out mine);
            if (!mine) return true;
            __result = why;
            return false;
        }

        static bool ApplyPrefix(string rune, ItemDrop.ItemData it, ref string why, ref string done, ref bool __result)
        {
            bool mine;
            string w = WhyNotAny(rune, it, out mine);
            if (!mine) return true;
            why = w; done = null; __result = false;
            return false;
        }

        // Runenamboss: PoV zeigt den Grund und sperrt die Aktion.
        static void ValidatePostfix(object p, ref string __result)
        {
            try
            {
                if (p == null || fPlanItem == null) return;
                var it = fPlanItem.GetValue(p) as ItemDrop.ItemData;
                if (IsLocked(it)) __result = LockText(it);
            }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("lock-anvil", "Sperre am Runenamboss fehlgeschlagen: " + e.Message); }
        }

        // Verzaubern am Runentisch: Enchants.Apply fragt selbst Enchants.Why; Entfernen hat einen eigenen Prefix.
        static void EnchantWhyPostfix(ItemDrop.ItemData it, ref string __result)
        {
            if (IsLocked(it)) __result = LockText(it);
        }

        static bool EnchantRemovePrefix(ItemDrop.ItemData it, ref string why, ref bool __result)
        {
            if (!IsLocked(it)) return true;
            why = LockText(it);
            __result = false;
            return false;
        }

        // Tooltip: "Mirrored" (rot wie bei PoV Divine Orb) und die offene Wahl (lila).
        static void RowsPostfix(object m, ItemDrop.ItemData item)
        {
            try
            {
                if (m == null) return;
                bool mirrored = Reflect.IsMirrored(item), pending = Reflect.IsPending(item);
                if (!mirrored && !pending) return;
                IList list = fModelAffixes.GetValue(m) as IList;
                if (list == null) return;
                if (mirrored) list.Add(TipRow("<color=" + MirroredHex + ">Mirrored</color>", "M", MirroredHex));
                if (pending)
                {
                    string lilac = "#" + ColorUtility.ToHtmlStringRGB(PoVMirrorWellPlugin.PurpleLight);
                    list.Add(TipRow("<color=" + lilac + ">Two reflections wait at the Mirror Well</color>", "W", lilac));
                }
            }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("lock-tip", "Tooltip-Zeile Mirrored fehlgeschlagen: " + e.Message); }
        }

        static object TipRow(string name, string kind, string hex)
        {
            Color col;
            ColorUtility.TryParseHtmlString(hex, out col);
            object row = Activator.CreateInstance(tTipAffix);
            fTipName.SetValue(row, name);
            if (fTipEffect != null) fTipEffect.SetValue(row, "");
            if (fTipKind != null) fTipKind.SetValue(row, kind);
            if (fTipTint != null) fTipTint.SetValue(row, col);
            if (fTipAccent != null) fTipAccent.SetValue(row, col);
            if (fTipWarn != null) fTipWarn.SetValue(row, true);
            if (fTipModified != null) fTipModified.SetValue(row, false);
            return row;
        }
    }
}
