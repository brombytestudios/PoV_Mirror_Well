// Ablauf am Spiegelbrunnen. Alles geschieht am eigenen Inventar des Spielers (wie PoVs Runen und der Mirror of Kalandra):
// Der Ring verlaesst das Inventar nie, der Brunnen ist nur die Station. Kein Container, kein ZDO-Besitz.
// 1. Spiegeln: Preis pruefen, zwei Varianten wuerfeln, als "senfdeckel.well.pending" an den Ring schreiben, Preis
//    abziehen, Charakter sofort speichern (sonst gaebe Spiel-Abschiessen vor dem Autosave freies Neuwuerfeln).
// 2. Fenster zu: nichts passiert, die Varianten bleiben am Ring; der Ring ist so lange gesperrt (Runen, Runenamboss,
//    Verzaubern: Lock.cs, ab 1.2.0 im Brunnen selbst; mit PoV Divine Orb sperrt der dort auch Divine Orb und Mirror).
// 3. Waehlen: "pending" zuerst loeschen (ein zweiter Klick findet nichts mehr), Werte am selben Item anwenden
//    (Mirrored + Reflected), speichern. Es entsteht und verschwindet kein Item; nichts laesst sich verdoppeln oder verlieren.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Senfdeckel.PoVMirrorWell
{
    static class Reflect
    {
        // Dieselben Schluessel wie in PoV Divine Orb (bis 1.1.1 von dort uebernommen, ab 1.2.0 eigene Konstanten mit
        // demselben Text; test\RingRulesTest.cs vergleicht sie). Nie aendern: gespeicherte Ringe und offene Wahlen haengen daran.
        public const string PendingKey = "senfdeckel.well.pending";
        public const string ReflectedKey = "senfdeckel.reflected";
        public const string MirrorKey = "senfdeckel.mirrored";
        const int MinChangeable = 3;

        static readonly System.Random rng = new System.Random();

        public class Row
        {
            public string Text;
            public char Mark;      // D, N, = (Divine-Zeile wie die anderen)
            public bool Divine;
        }

        public static bool IsPending(ItemDrop.ItemData it)
        {
            return it != null && it.m_customData != null && it.m_customData.ContainsKey(PendingKey);
        }

        public static bool IsMirrored(ItemDrop.ItemData it)
        {
            return it != null && it.m_customData != null && it.m_customData.ContainsKey(MirrorKey);
        }

        // PoV 7 (1.1.1): Faktoren je PoV-Eigenschaft aus der gewaehlten Variante ("1|<Variante>"), fuer den Werte-Schutz in
        // PoV Divine Orb 1.3.1 oder (ab 1.2.0, ohne ihn) den eigenen in Guard.cs. PoVs AffixRefresh setzt beim ersten Laden
        // unter 7.x (und nach jedem PoV-Katalogwechsel) jede Eigenschaft auf ihren Normalwert; der Schutz rechnet diese
        // Faktoren vorher heraus und danach wieder hinein. Die Divine-Zeile liegt in einem eigenen Schluessel und ist davon nicht betroffen.
        public static float[] RefreshFactors(ItemDrop.ItemData it)
        {
            string raw;
            if (it == null || it.m_customData == null || !it.m_customData.TryGetValue(ReflectedKey, out raw)) return null;
            if (string.IsNullOrEmpty(raw) || !raw.StartsWith("1|", StringComparison.Ordinal)) return null;
            string variant = raw.Substring(2);
            int lines = variant.Length - 2;
            float[] f;
            float df;
            if (lines < 1 || !Variants.Factors(variant, lines, PoVMirrorWellPlugin.DoubleFactor, PoVMirrorWellPlugin.InvertFactor, out f, out df))
                return null;
            return f;
        }

        public static bool IsReflected(ItemDrop.ItemData it)
        {
            return it != null && it.m_customData != null && it.m_customData.ContainsKey(ReflectedKey);
        }

        // null = kann gespiegelt werden (oder hat schon eine offene Wahl).
        public static string WhyNot(Player p, ItemDrop.ItemData it)
        {
            if (it == null) return "Choose a ring";
            if (!PoV.IsRing(it)) return "Only rings can be reflected";
            if (IsPending(it)) return null;
            if (IsMirrored(it)) return "Mirrored rings cannot be reflected";
            if (PoV.Worn(p, it)) return "Take the ring off first";
            string why = PoV.WhyNotFullRare(it, "be reflected");
            if (why != null) return why;
            try
            {
                int n = 0;
                foreach (PoV.Line l in PoV.Lines(it)) if (l.Changeable) n++;
                if (Orb.HasDivineLine(it)) n++;
                if (n < MinChangeable) return "This ring has too few properties that can change";
            }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("lines", "Eigenschaften nicht lesbar: " + e); return "The ring cannot be read"; }
            return null;
        }

        // --- Preis ---

        // Zwischenspeicher je Prefab-Name: der Wert kann sich beim Verbinden aendern (Jotunn uebernimmt den Preis des Servers).
        static string costShared, costFor;

        public static string CostToken
        {
            get
            {
                string item = PoVMirrorWellPlugin.CostItem;
                if (costShared != null && costFor == item) return costShared;
                ObjectDB db = ObjectDB.instance;
                GameObject prefab = db != null ? db.GetItemPrefab(item) : null;
                ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                if (drop == null) return null;
                costShared = drop.m_itemData.m_shared.m_name;
                costFor = item;
                return costShared;
            }
        }

        // Symbol des Preises (Item-Icon aus ObjectDB), fuer den Kosten-Chip im Fenster.
        public static Sprite CostIcon
        {
            get
            {
                ObjectDB db = ObjectDB.instance;
                GameObject prefab = db != null ? db.GetItemPrefab(PoVMirrorWellPlugin.CostItem) : null;
                ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                if (drop == null) return null;
                try { return drop.m_itemData.GetIcon(); } catch { return null; }
            }
        }

        public static string CostName
        {
            get
            {
                string t = CostToken;
                return t != null ? Localization.instance.Localize(t) : PoVMirrorWellPlugin.PrettyPrefab(PoVMirrorWellPlugin.CostItem);
            }
        }

        public static int Have(Player p)
        {
            string t = CostToken;
            if (p == null || t == null) return 0;
            return p.GetInventory().CountItems(t, -1, true);
        }

        // --- Anzeige ---

        public static List<Row> Current(ItemDrop.ItemData it)
        {
            return Rows(it, null);
        }

        // Zeilen einer Variante: an einer Kopie angewendet, Texte von PoV selbst (Valheiman.Api.Items.Affixes).
        public static List<Row> Preview(ItemDrop.ItemData it, string variant)
        {
            return Rows(it, variant);
        }

        static List<Row> Rows(ItemDrop.ItemData it, string variant)
        {
            var rows = new List<Row>();
            List<PoV.Line> lines = PoV.Lines(it);
            float[] f = null;
            float df = 1f;
            ItemDrop.ItemData shown = it;
            if (variant != null)
            {
                if (!Variants.Factors(variant, lines.Count, PoVMirrorWellPlugin.DoubleFactor, PoVMirrorWellPlugin.InvertFactor, out f, out df))
                    throw new InvalidOperationException("Variante passt nicht zum Ring: " + variant);
                shown = it.Clone();
                PoV.Scale(shown, f);
            }
            string[] texts = PoV.Texts(shown, lines.Count);
            foreach (PoV.Line l in lines)
            {
                if (l.Place != 0 && l.Place != 1) continue;
                var r = new Row();
                r.Text = texts[l.Index];
                if (r.Text == null)
                {
                    r.Text = l.Def;
                    PoVMirrorWellPlugin.WarnOnce("text:" + l.Def, "Kein PoV-Text fuer " + l.Def + " (Zeile " + l.Index + "), zeige die Def.");
                }
                r.Mark = variant != null ? variant[l.Index] : Variants.Same;
                rows.Add(r);
            }
            string divine = Orb.DivineLineText(it, df);
            if (divine != null)
            {
                var r = new Row();
                r.Text = divine;
                r.Divine = true;
                r.Mark = variant != null ? variant[lines.Count + 1] : Variants.Same;
                rows.Add(r);
            }
            return rows;
        }

        public static bool Pending(ItemDrop.ItemData it, out string a, out string b)
        {
            string sig, raw;
            a = b = null;
            if (it == null || it.m_customData == null || !it.m_customData.TryGetValue(PendingKey, out raw)) return false;
            return Variants.DecodePending(raw, out sig, out a, out b);
        }

        // --- Spiegeln (bezahlen und wuerfeln) ---

        public static bool TryReflect(Player p, ItemDrop.ItemData it, out string msg)
        {
            msg = null;
            if (p == null || it == null) { msg = "Choose a ring"; return false; }
            if (IsPending(it)) { msg = "This ring already shows two reflections"; return false; }
            string why = WhyNot(p, it);
            if (why != null) { msg = why; return false; }
            Inventory inv = p.GetInventory();
            if (!inv.ContainsItem(it)) { msg = "The ring is not in your inventory"; return false; }
            string token = CostToken;
            int cost = PoVMirrorWellPlugin.CostAmount;
            if (token == null) { msg = PoVMirrorWellPlugin.CostItem + " is unknown"; return false; }
            int have = inv.CountItems(token, -1, true);
            if (have < cost) { msg = "You need " + cost + " " + CostName + " (you have " + have + ")"; return false; }

            List<PoV.Line> lines = PoV.Lines(it);
            var changeable = new List<int>();
            int total = 0;
            foreach (PoV.Line l in lines)
            {
                if (l.Place == 0 || l.Place == 1) total++;
                if (l.Changeable) changeable.Add(l.Index);
            }
            bool divine = Orb.HasDivineLine(it);
            if (divine) total++;
            string a, b;
            Variants.RollPair(rng, lines.Count, changeable, divine, total, PoVMirrorWellPlugin.Rules, out a, out b);
            // Vorab an einer Kopie pruefen, dass sich beide Varianten anwenden lassen (sonst nichts bezahlen).
            Preview(it, a);
            Preview(it, b);

            it.m_customData[PendingKey] = Variants.EncodePending(PoV.Signature(it), a, b);
            inv.RemoveItem(token, cost, -1, true);
            Save();
            PoVMirrorWellPlugin.Log.LogInfo("Spiegelbrunnen: " + it.m_shared.m_name + " gespiegelt (" + cost + " " + PoVMirrorWellPlugin.CostItem +
                "), A " + a + (Variants.AllDoubled(a) ? " (alle verdoppelt)" : "") + ", B " + b + (Variants.AllDoubled(b) ? " (alle verdoppelt)" : "") + ".");
            msg = "Two reflections appear. Choose one; until then the ring is bound to the well.";
            return true;
        }

        // --- Waehlen ---

        public static bool TryTake(Player p, ItemDrop.ItemData it, int which, out string msg)
        {
            msg = null;
            string raw, sig, a, b;
            if (it == null || it.m_customData == null || !it.m_customData.TryGetValue(PendingKey, out raw)) { msg = "There is no reflection to choose"; return false; }
            if (p == null || !p.GetInventory().ContainsItem(it)) { msg = "The ring is not in your inventory"; return false; }
            if (PoV.Worn(p, it)) { msg = "Take the ring off first"; return false; }
            if (!Variants.DecodePending(raw, out sig, out a, out b))
            {
                it.m_customData.Remove(PendingKey);
                Save();
                PoVMirrorWellPlugin.Log.LogWarning("Spiegelbrunnen: unlesbare offene Wahl an " + it.m_shared.m_name + " entfernt: " + raw);
                msg = "The reflection faded";
                return false;
            }
            if (PoV.Signature(it) != sig)
            {
                it.m_customData.Remove(PendingKey);
                Save();
                PoVMirrorWellPlugin.Log.LogWarning("Spiegelbrunnen: " + it.m_shared.m_name + " hat sich seit dem Spiegeln veraendert, Wahl verworfen.");
                msg = "The ring changed since it was reflected; the reflection faded";
                return false;
            }
            string variant = which == 0 ? a : b;
            int count = PoV.Lines(it).Count;
            float[] f;
            float df;
            if (!Variants.Factors(variant, count, PoVMirrorWellPlugin.DoubleFactor, PoVMirrorWellPlugin.InvertFactor, out f, out df))
            {
                msg = "The reflection does not fit this ring";
                return false;
            }
            // Erst an einer Kopie, dann am Ring: scheitert PoV, bleibt der Ring unveraendert und die Wahl offen.
            ItemDrop.ItemData test = it.Clone();
            PoV.Scale(test, f);

            it.m_customData.Remove(PendingKey);
            try { PoV.Scale(it, f); }
            catch
            {
                it.m_customData[PendingKey] = raw;
                PoV.Invalidate(it);
                throw;
            }
            if (df != 1f && !Orb.ScaleDivineLine(it, df))
                PoVMirrorWellPlugin.Log.LogWarning("Spiegelbrunnen: Divine-Zeile an " + it.m_shared.m_name + " nicht angepasst" + (Orb.Present ? "." : " (PoV Divine Orb fehlt)."));
            it.m_customData[MirrorKey] = "1";
            it.m_customData[ReflectedKey] = "1|" + variant;
            PoV.Invalidate(it);
            Save();
            PoVMirrorWellPlugin.Log.LogInfo("Spiegelbrunnen: " + it.m_shared.m_name + " Variante " + (which == 0 ? "A" : "B") + " " + variant +
                " gewaehlt (" + Variants.Count(variant, Variants.Doubled) + " verdoppelt, " + Variants.Count(variant, Variants.Inverted) + " umgedreht).");
            msg = Variants.AllDoubled(variant) ? "A perfect reflection. The ring is now mirrored." : "The ring takes the reflection and is now mirrored.";
            return true;
        }

        static void Save()
        {
            try
            {
                if (Game.instance != null) Game.instance.SavePlayerProfile(false, false);
            }
            catch (Exception e) { PoVMirrorWellPlugin.Log.LogWarning("Spiegelbrunnen: Speichern fehlgeschlagen: " + e.Message); }
        }
    }
}
