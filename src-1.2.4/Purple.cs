// Lila Aussehen gespiegelter Ringe ("senfdeckel.reflected"), nur Anzeige, ohne PoVs Seltenheit zu aendern (Preise,
// Entzaubern, Filter, Strahl bleiben "Rare"). Mit Mono.Cecil in PoV 6.0.16 nachgesehen:
// - Inventarfeld: InventorySlotSkin.Dress(element, item) ruft RaritySlotFx.Sync, das fill (Tint, Alpha 0,2), frame (Frame,
//   0,9) und glow neu malt. Postfix auf Dress malt die drei Bilder danach lila.
// - Tooltip: ItemTooltip.Head(m, item, ...) fuellt das Model; Crest(s, m) holt Rarity.Of(m.Rare) und nimmt daraus Name
//   (Namensfarbe), Label (Zeile "Rare Ring"), Rail (Sheet.HeaderEdge = Rahmenlinie, die Background als Perimeter zeichnet).
//   Waehrend Crest fuer einen gespiegelten Ring tauschen wir diese Farben im Rare-Stil kurz gegen Lila (Finalizer stellt sie
//   zurueck), faerben den Kopf-Nebel ("header-fog-v3", Sheet.ArtBox) und schreiben "Reflected Ring" (RarityLabel).
//   Die goldenen Zierleisten im Kopf sind fertige Texturen und bleiben.
// 1.2.3, PoV 7.4.0 (IL mit Mono.Cecil gelesen): ItemTooltip.Show ruft an Stelle 4 CardHeading (Stil "PoV 2.0") und an
//   Stelle 8 ClassicCrest (Stil "PoV"); ClassicCrest ist IL-gleich mit Crest aus 7.3.0, Crest selbst nur noch eine Huelle
//   ohne Aufrufer. Der Tausch sitzt deshalb auf beiden (HeadTargets), bis 7.3.0 weiter auf Crest. CardHeading nimmt aus dem
//   Stil Name (Titel, Trennlinie, Siegel), Label (Zeile "Reflected Ring", weiter ueber RarityLabel) und Rail
//   (Sheet.HeaderEdge, daraus toent CardSurface danach Karte und Metallrahmen); Wash, RailLow und der Kopf-Nebel kommen
//   dort nicht vor. Stil "Vanilla": PoV zeichnet keinen Kopf, dort gibt es wie bisher keine lila Kopfzeile.
// 1.2.4, PoV 7.5.0 (IL mit Mono.Cecil gelesen): ClassicCrest, GemCrest und Sheet.ClassicSurface sind entfernt, ItemTooltip.Show
//   ruft an Stelle 2 nur noch CardHeading (Crest ist eine Huelle darum, ohne Aufrufer). CardHeading nimmt weiter Name, Label
//   (ueber RarityLabel) und Rail; Sheet.ArtBox hat keinen Aufrufer mehr. Fehlt ClassicCrest, gibt es den klassischen Stil
//   nicht: nichts zu faerben, keine Meldung. RailLow, Wash und der Kopf-Nebel sind optional (nur klassischer Kopf).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Senfdeckel.PoVMirrorWell
{
    static class Purple
    {
        const int RareKind = 2;
        static readonly ConditionalWeakTable<object, object> marked = new ConditionalWeakTable<object, object>();
        static readonly object Mark = new object();

        static Type tFx;
        static FieldInfo fFill, fFrame, fGlow;
        static FieldInfo fAll, fName, fLabel, fRail, fRailLow, fWash, fModelRare, fModelTypeWord, fModelNoRarity;
        static bool reflecting;
        static Color sName, sLabel, sRail, sRailLow, sWash;

        public static Color Main { get { return PoVMirrorWellPlugin.PurpleMain; } }
        public static Color Light { get { return PoVMirrorWellPlugin.PurpleLight; } }

        internal static string[] HeadHooks = new string[0];   // Namen der eingehakten Kopf-Methoden (Log, Tests)
        internal static bool ArtHooked;                        // Sheet.ArtBox eingehakt (nur mit klassischem Kopf; Tests)

        // Kopf-Methoden dieser PoV-Fassung, alle mit (Sheet s, Model m): ab 7.5.0 nur CardHeading, unter 7.4.0 dazu ClassicCrest,
        // bis 7.3.0 Crest. Fehlt CardHeading neben ClassicCrest, steht es in missing; fehlen alle, ist die Liste leer und der
        // Aufrufer laesst den Kopf in PoVs Farbe.
        internal static List<MethodInfo> HeadTargets(Type tTip, Type tSheet, Type tModel, List<string> missing)
        {
            var list = new List<MethodInfo>();
            if (tTip == null || tSheet == null || tModel == null) return list;
            MethodInfo card = HeadMethod(tTip, "CardHeading", tSheet, tModel);
            MethodInfo classic = HeadMethod(tTip, "ClassicCrest", tSheet, tModel);   // nur PoV 7.4.0
            if (card == null && classic == null)
            {
                MethodInfo crest = HeadMethod(tTip, "Crest", tSheet, tModel);   // bis PoV 7.3.0
                if (crest != null) list.Add(crest);
                return list;
            }
            if (card != null) list.Add(card); else if (missing != null) missing.Add("CardHeading fehlt, Stil PoV 2.0 ohne Lila");
            if (classic != null) list.Add(classic);
            return list;
        }

        // Klassischer Kopf (PoV bis 7.4.0): nur er nimmt RailLow und Wash und zeichnet den Kopf-Nebel ueber Sheet.ArtBox.
        internal static bool IsClassicHead(string name) { return name == "ClassicCrest" || name == "Crest"; }

        // Ohne AccessTools: eine Methode, die es in dieser PoV-Fassung nicht gibt, soll keine Harmony-Warnung schreiben.
        static MethodInfo HeadMethod(Type t, string name, Type tSheet, Type tModel)
        {
            const BindingFlags f = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            return t.GetMethod(name, f, null, new[] { tSheet, tModel }, null);
        }

        public static void Patch(Harmony h, System.Collections.Generic.List<string> failed)
        {
            Type tSkin = AccessTools.TypeByName("PassiveTree.UI.InventorySlotSkin");
            tFx = AccessTools.TypeByName("PassiveTree.UI.RaritySlotFx");
            MethodInfo dress = tSkin != null ? AccessTools.Method(tSkin, "Dress", new[] { typeof(InventoryElement), typeof(ItemDrop.ItemData) }) : null;
            if (tFx != null)
            {
                fFill = AccessTools.Field(tFx, "fill");
                fFrame = AccessTools.Field(tFx, "frame");
                fGlow = AccessTools.Field(tFx, "glow");
            }
            if (dress != null && fFill != null && fFrame != null && fGlow != null)
                h.Patch(dress, null, new HarmonyMethod(typeof(Purple), "DressPostfix"));
            else failed.Add("Inventarfeld (InventorySlotSkin.Dress/RaritySlotFx)");

            Type tTip = AccessTools.TypeByName("PassiveTree.UI.ItemTooltip");
            Type tModel = tTip != null ? AccessTools.Inner(tTip, "Model") : null;
            Type tSheet = tTip != null ? AccessTools.Inner(tTip, "Sheet") : null;
            Type tRarity = AccessTools.TypeByName("PassiveTree.Rarity");
            Type tStyle = tRarity != null ? AccessTools.Inner(tRarity, "Style") : null;
            if (tStyle != null)
            {
                fAll = AccessTools.Field(tRarity, "All");
                fName = AccessTools.Field(tStyle, "Name");
                fLabel = AccessTools.Field(tStyle, "Label");
                fRail = AccessTools.Field(tStyle, "Rail");
                fRailLow = AccessTools.Field(tStyle, "RailLow");
                fWash = AccessTools.Field(tStyle, "Wash");
            }
            if (tModel != null)
            {
                fModelRare = AccessTools.Field(tModel, "Rare");
                fModelTypeWord = AccessTools.Field(tModel, "TypeWord");
                fModelNoRarity = AccessTools.Field(tModel, "NoRarity");
            }
            MethodInfo head = tTip != null ? AccessTools.Method(tTip, "Head") : null;
            var missing = new List<string>();
            List<MethodInfo> crests = HeadTargets(tTip, tSheet, tModel, missing);
            // RailLow und Wash nimmt nur der klassische Kopf: fehlen sie, bleibt der Rest eingehakt (1.2.4).
            bool tipOk = head != null && crests.Count > 0 && fAll != null && fName != null && fLabel != null && fRail != null
                && fModelRare != null;
            if (tipOk)
            {
                h.Patch(head, null, new HarmonyMethod(typeof(Purple), "HeadPostfix"));
                var hooked = new List<string>();
                foreach (MethodInfo crest in crests)
                {
                    // je Ziel einzeln: scheitert eines, behaelt der andere Stil seinen lila Kopf
                    try
                    {
                        h.Patch(crest, prefix: new HarmonyMethod(typeof(Purple), "CrestPrefix"), finalizer: new HarmonyMethod(typeof(Purple), "CrestFinalizer"));
                        hooked.Add(crest.Name);
                    }
                    catch (Exception e)
                    {
                        missing.Add(crest.Name + " nicht eingehakt");
                        PoVMirrorWellPlugin.WarnOnce("head-" + crest.Name, "Lila Tooltip-Kopf: ItemTooltip." + crest.Name + " nicht eingehakt: " + e.Message);
                    }
                }
                HeadHooks = hooked.ToArray();
                if (hooked.Count > 0)
                {
                    // Kopf-Nebel: nur mit klassischem Kopf (unter 7.5.0 ruft niemand mehr Sheet.ArtBox).
                    bool classicHead = false;
                    foreach (string name in hooked) if (IsClassicHead(name)) classicHead = true;
                    MethodInfo art = classicHead && tSheet != null ? AccessTools.Method(tSheet, "ArtBox") : null;
                    if (art != null) h.Patch(art, new HarmonyMethod(typeof(Purple), "ArtBoxPrefix"));
                    ArtHooked = art != null;
                    MethodInfo label = tStyle != null ? AccessTools.Method(tTip, "RarityLabel", new[] { tModel, tStyle }) : null;
                    if (label != null && fModelTypeWord != null) h.Patch(label, null, new HarmonyMethod(typeof(Purple), "LabelPostfix"));
                    PoVMirrorWellPlugin.Log.LogInfo("Lila Tooltip-Kopf eingehakt: ItemTooltip." + string.Join(", ItemTooltip.", HeadHooks) + ".");
                }
                if (missing.Count > 0) failed.Add("Lila im Tooltip-Kopf (" + string.Join("; ", missing.ToArray()) + ")");
            }
            else failed.Add("Tooltip (ItemTooltip.Head, Kopf CardHeading/ClassicCrest/Crest, Rarity.Style): Kopfzeile bleibt in PoVs Farbe");

            // Vorzeichen in den Eigenschaftszeilen (ItemTooltip.GearRows fuellt Model.Affixes, je Zeile Feld "Name").
            MethodInfo rowsM = tTip != null && tModel != null ? AccessTools.Method(tTip, "GearRows", new[] { tModel, typeof(ItemDrop.ItemData) }) : null;
            fModelAffixes = tModel != null ? AccessTools.Field(tModel, "Affixes") : null;
            Type tTipAffix = tTip != null ? AccessTools.Inner(tTip, "Affix") : null;
            fTipName = tTipAffix != null ? AccessTools.Field(tTipAffix, "Name") : null;
            if (rowsM != null && fModelAffixes != null && fTipName != null)
            {
                HarmonyMethod post = new HarmonyMethod(typeof(Purple), "GearRowsPostfix");
                post.priority = Priority.Last;
                h.Patch(rowsM, postfix: post);
            }
            else failed.Add("Vorzeichen im Tooltip (ItemTooltip.GearRows)");
        }

        static FieldInfo fModelAffixes, fTipName;

        // Nur gespiegelte Ringe: PoV setzt die Zahl in Vorlagen wie "+{0} to maximum health" ein, ein umgedrehter Wert
        // ergaebe "+-20 ...". Daraus wird "-20 ...", aus "-20% increased" wird "20% reduced" (und umgekehrt, ebenso more/less).
        static void GearRowsPostfix(object m, ItemDrop.ItemData item)
        {
            try
            {
                if (m == null || !Reflect.IsReflected(item)) return;
                IList rows = fModelAffixes.GetValue(m) as IList;
                if (rows == null) return;
                foreach (object row in rows)
                {
                    string s = fTipName.GetValue(row) as string;
                    string f = Signs.Fix(s);
                    if (!ReferenceEquals(s, f) && s != f) fTipName.SetValue(row, f);
                }
            }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("signs", "Vorzeichen im Tooltip nicht angepasst: " + e.Message); }
        }

        // --- Inventarfeld ---

        static void DressPostfix(InventoryElement element, ItemDrop.ItemData item)
        {
            try
            {
                if (element == null || element.m_button == null || !Reflect.IsReflected(item)) return;
                Component fx = element.m_button.gameObject.GetComponent(tFx);
                if (fx == null) return;
                Tint(fFill.GetValue(fx) as Image, Main, -1f);
                Tint(fFrame.GetValue(fx) as Image, Light, -1f);
                Tint(fGlow.GetValue(fx) as Image, Light, -1f);
            }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("slot", "Inventarfeld nicht lila: " + e.Message); }
        }

        // Farbe tauschen, Deckkraft von PoV behalten (alpha < 0).
        static void Tint(Graphic g, Color c, float alpha)
        {
            if (g == null) return;
            g.color = new Color(c.r, c.g, c.b, alpha < 0f ? g.color.a : alpha);
        }

        // --- Tooltip ---

        static void HeadPostfix(object m, ItemDrop.ItemData item)
        {
            if (m == null) return;
            if (Reflect.IsReflected(item))
            {
                object o;
                if (!marked.TryGetValue(m, out o)) marked.Add(m, Mark);
            }
        }

        static bool IsMarked(object m)
        {
            object o;
            return m != null && marked.TryGetValue(m, out o);
        }

        static void CrestPrefix(object m, out bool __state)
        {
            __state = false;
            try
            {
                if (reflecting || !IsMarked(m) || Convert.ToInt32(fModelRare.GetValue(m)) != RareKind) return;
                object style = RareStyle();
                if (style == null) return;
                sName = (Color)fName.GetValue(style);
                sLabel = (Color)fLabel.GetValue(style);
                sRail = (Color)fRail.GetValue(style);
                if (fRailLow != null) sRailLow = (Color)fRailLow.GetValue(style);
                if (fWash != null) sWash = (Color)fWash.GetValue(style);
                fName.SetValue(style, Light);
                fLabel.SetValue(style, Light);
                fRail.SetValue(style, Main);
                if (fRailLow != null) fRailLow.SetValue(style, Color.Lerp(Main, Color.black, 0.55f));
                if (fWash != null) fWash.SetValue(style, new Color(Main.r, Main.g, Main.b, sWash.a));
                reflecting = true;
                __state = true;
            }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("crest", "Tooltip nicht lila: " + e.Message); }
        }

        static Exception CrestFinalizer(bool __state, Exception __exception)
        {
            if (__state)
            {
                try
                {
                    object style = RareStyle();
                    if (style != null)
                    {
                        fName.SetValue(style, sName);
                        fLabel.SetValue(style, sLabel);
                        fRail.SetValue(style, sRail);
                        if (fRailLow != null) fRailLow.SetValue(style, sRailLow);
                        if (fWash != null) fWash.SetValue(style, sWash);
                    }
                }
                catch (Exception e) { PoVMirrorWellPlugin.Log.LogError("Rare-Stil nicht zurueckgesetzt: " + e); }
                reflecting = false;
            }
            return __exception;
        }

        static void ArtBoxPrefix(string name, ref Color c)
        {
            if (!reflecting || name == null || !name.StartsWith("header-fog", StringComparison.Ordinal)) return;
            c = new Color(Main.r, Main.g, Main.b, c.a);
        }

        // RarityLabel(Model, Style): Parameternamen nicht geprueft, daher __0.
        static void LabelPostfix(object __0, ref string __result)
        {
            object m = __0;
            if (!reflecting || m == null) return;
            if (fModelNoRarity != null && (bool)fModelNoRarity.GetValue(m)) return;
            string word = fModelTypeWord.GetValue(m) as string;
            __result = string.IsNullOrEmpty(word) ? "Reflected" : "Reflected " + word;
        }

        static object RareStyle()
        {
            IList all = fAll.GetValue(null) as IList;
            return all != null && all.Count > RareKind ? all[RareKind] : null;
        }
    }
}
