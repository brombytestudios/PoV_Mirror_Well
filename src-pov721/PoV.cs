// Zugriff auf Path of Valheiman 6.0.16 per Reflection (mit Mono.Cecil geprueft, Docs\Zusatzmods.md, „PoV Mirror Well“):
// - PoVs Item-Eigenschaften liegen in m_customData["pt.gear"] (PassiveTree.Loot.GearEnvelope). GearEnvelope.Of(item) liest
//   (je ItemData zwischengespeichert), envelope.Write(item) schreibt. Je Affix: Def, Place (0 Praefix, 1 Suffix), Mods.
//   Je RawMod: Value (geht ueber ToMod in die Werte) und Rolled (Rohwurf, fuer AutoText-Zeilen und Tier-Vergleiche).
//   Beide schreibt PoV nur beim Wuerfeln, mit Runen, Korruption und Uniques; beim Laden wird nichts nachgerechnet.
// - GearEvaluator.OncePerFamily(affix): PoVs eigene Regel fuer Effekt-Affixe (Form More, Abklingzeit, fester Wert), die
//   nur einmal je Familie zaehlen. Die bleiben beim Spiegelbrunnen unveraendert.
// - Valheiman.Api.Items.Affixes(item): fertige Zeilentexte (AffixInfo.Text) in Reihenfolge des Umschlags.
// - Gear.UtilitySlots.Rings(player): getragene Ringe.
// - 1.2.0: Ring- und Rare-Pruefung (IsRing, WhyNotFullRare) hier selbst, vorher aus PoV Divine Orb; gleiche Regeln wie
//   PoV Divine Orb 1.3.1 (Valheiman.Api.Equipment.IsRing, Api.Items.IsIdentified/IsCorrupted/RarityOf/AffixLimit,
//   AffixInfo.Place, PoV-7-Kennung "pt.reflected" der Tear of the Nameless). Offline gegen Divine Orb verglichen
//   (test\RingRulesTest.cs).
// - 1.2.0: Zugriff fuer den eigenen Werte-Schutz unter PoV 7 (Guard.cs): GearEnvelope.Extensions, LootCatalog.Stamp.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace Senfdeckel.PoVMirrorWell
{
    static class PoV
    {
        public static bool Ready;
        public static string Missing = "";

        public const string GearKey = "pt.gear";
        static MethodInfo mEnvOf, mEnvWrite, mEnvDecode, mOncePerFamily, mApiAffixes, mRings, mInvalidate;
        static FieldInfo fEnvAffixes, fAffDef, fAffPlace, fAffMods, fRawValue, fRawRolled;
        static PropertyInfo pRawKnown, pInfoText, pInfoId;

        public static bool Init()
        {
            var miss = new List<string>();
            Type tEnv = AccessTools.TypeByName("PassiveTree.Loot.GearEnvelope");
            Type tAffix = tEnv != null ? AccessTools.Inner(tEnv, "Affix") : null;
            Type tRaw = tEnv != null ? AccessTools.Inner(tEnv, "RawMod") : null;
            Type tEval = AccessTools.TypeByName("PassiveTree.Loot.GearEvaluator");
            Type tItems = AccessTools.TypeByName("Valheiman.Api.Items");
            Type tInfo = AccessTools.TypeByName("Valheiman.Api.AffixInfo");
            Type tSlots = AccessTools.TypeByName("PassiveTree.Gear.UtilitySlots");
            if (tEnv == null || tAffix == null || tRaw == null) miss.Add("GearEnvelope");
            else
            {
                mEnvOf = AccessTools.Method(tEnv, "Of", new[] { typeof(ItemDrop.ItemData) });
                mEnvWrite = AccessTools.Method(tEnv, "Write", new[] { typeof(ItemDrop.ItemData) });
                mEnvDecode = AccessTools.Method(tEnv, "Decode", new[] { typeof(string) });
                fEnvAffixes = AccessTools.Field(tEnv, "Affixes");
                fAffDef = AccessTools.Field(tAffix, "Def");
                fAffPlace = AccessTools.Field(tAffix, "Place");
                fAffMods = AccessTools.Field(tAffix, "Mods");
                fRawValue = AccessTools.Field(tRaw, "Value");
                fRawRolled = AccessTools.Field(tRaw, "Rolled");
                pRawKnown = AccessTools.Property(tRaw, "Known");
                if (mEnvOf == null) miss.Add("GearEnvelope.Of");
                if (mEnvWrite == null) miss.Add("GearEnvelope.Write");
                if (mEnvDecode == null) miss.Add("GearEnvelope.Decode");
                if (fEnvAffixes == null || fAffDef == null || fAffPlace == null || fAffMods == null) miss.Add("GearEnvelope.Affix");
                if (fRawValue == null || fRawRolled == null) miss.Add("GearEnvelope.RawMod");
            }
            mOncePerFamily = tEval != null && tAffix != null ? AccessTools.Method(tEval, "OncePerFamily", new[] { tAffix }) : null;
            if (mOncePerFamily == null) miss.Add("GearEvaluator.OncePerFamily");
            mApiAffixes = tItems != null ? AccessTools.Method(tItems, "Affixes", new[] { typeof(ItemDrop.ItemData) }) : null;
            pInfoText = tInfo != null ? AccessTools.Property(tInfo, "Text") : null;
            pInfoId = tInfo != null ? AccessTools.Property(tInfo, "Id") : null;
            if (mApiAffixes == null || pInfoText == null || pInfoId == null) miss.Add("Api.Items.Affixes");
            mRings = tSlots != null ? AccessTools.Method(tSlots, "Rings", new[] { typeof(Player) }) : null;
            if (mRings == null) miss.Add("UtilitySlots.Rings");
            Type tItemAffixes = AccessTools.TypeByName("PassiveTree.ItemAffixes");
            mInvalidate = tItemAffixes != null ? AccessTools.Method(tItemAffixes, "Invalidate", new[] { typeof(ItemDrop.ItemData) }) : null;
            if (mInvalidate == null) miss.Add("ItemAffixes.Invalidate");
            InitRings(tItems, tInfo, miss);
            Missing = miss.Count > 0 ? " " + string.Join(", ", miss.ToArray()) : "";
            Ready = miss.Count == 0;
            return Ready;
        }

        // Eine Zeile des Umschlags. Changeable = Praefix/Suffix, alle Mods bekannt, kein Effekt-Affix.
        public class Line
        {
            public int Index;
            public string Def;
            public int Place;
            public bool Changeable;
        }

        static IList Affixes(object env)
        {
            return env != null ? fEnvAffixes.GetValue(env) as IList : null;
        }

        public static List<Line> Lines(ItemDrop.ItemData it)
        {
            var result = new List<Line>();
            IList affs = Affixes(mEnvOf.Invoke(null, new object[] { it }));
            if (affs == null) return result;
            for (int i = 0; i < affs.Count; i++)
            {
                object a = affs[i];
                var l = new Line();
                l.Index = i;
                l.Def = fAffDef.GetValue(a) as string;
                l.Place = Convert.ToInt32(fAffPlace.GetValue(a));
                bool known = true;
                IList mods = fAffMods.GetValue(a) as IList;
                if (mods == null || mods.Count == 0) known = false;
                else if (pRawKnown != null)
                    foreach (object m in mods) if (!(bool)pRawKnown.GetValue(m, null)) { known = false; break; }
                bool special = (bool)mOncePerFamily.Invoke(null, new object[] { a });
                l.Changeable = (l.Place == 0 || l.Place == 1) && known && !special;
                result.Add(l);
            }
            return result;
        }

        // Werte des Umschlags je Zeile mal Faktor (factors[i] fuer Affix i; 1 = unveraendert) und ins Item schreiben.
        // Arbeitet an einer frisch dekodierten Kopie (GearEnvelope.Decode), nicht am Zwischenspeicher von Of: scheitert
        // etwas vor dem Schreiben, bleibt PoVs Cache (je ItemData, geprueft gegen den Rohtext) unberuehrt.
        public static void Scale(ItemDrop.ItemData it, float[] factors)
        {
            string raw;
            if (it == null || it.m_customData == null || !it.m_customData.TryGetValue(GearKey, out raw) || string.IsNullOrEmpty(raw))
                throw new InvalidOperationException("Item hat keine PoV-Eigenschaften.");
            object env = mEnvDecode.Invoke(null, new object[] { raw });
            IList affs = Affixes(env);
            if (affs == null) throw new InvalidOperationException("Item hat keine PoV-Eigenschaften.");
            if (affs.Count != factors.Length) throw new InvalidOperationException("Anzahl der Eigenschaften passt nicht (" + affs.Count + " statt " + factors.Length + ").");
            for (int i = 0; i < affs.Count; i++)
            {
                float f = factors[i];
                if (f == 1f) continue;
                IList mods = fAffMods.GetValue(affs[i]) as IList;
                if (mods == null) continue;
                foreach (object m in mods)
                {
                    fRawValue.SetValue(m, (float)fRawValue.GetValue(m) * f);
                    fRawRolled.SetValue(m, (float)fRawRolled.GetValue(m) * f);
                }
            }
            mEnvWrite.Invoke(env, new object[] { it });
        }

        // PoVs Zwischenspeicher der Item-Werte leeren (wie der Divine Orb nach jeder Aenderung).
        public static void Invalidate(ItemDrop.ItemData it)
        {
            try { if (mInvalidate != null) mInvalidate.Invoke(null, new object[] { it }); }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("invalidate", "ItemAffixes.Invalidate fehlgeschlagen: " + e.Message); }
        }

        // Zeilentexte in Reihenfolge des Umschlags (null, wo PoV keine Zeile zeigt).
        // Valheiman.Api.Items.Affixes liefert erst alle Praefixe, dann alle Suffixe (je in Umschlag-Reihenfolge), danach
        // Uniques. 1.0.0 ging mit einem Zeiger durch den Umschlag und verlor bei gemischter Reihenfolge alle Suffixe (im
        // Fenster stand dann die Def, z. B. "ring.spirit-resist"). Jetzt: Zuordnung ueber die Def, bei gleicher Def in der
        // Reihenfolge der API (Praefixe vor Suffixen, wie dort).
        public static string[] Texts(ItemDrop.ItemData it, int count)
        {
            var texts = new string[count];
            IList affs = Affixes(mEnvOf.Invoke(null, new object[] { it }));
            var infos = mApiAffixes.Invoke(null, new object[] { it }) as IEnumerable;
            if (affs == null || infos == null) return texts;
            var byDef = new Dictionary<string, Queue<string>>();
            foreach (object o in infos)
            {
                string id = pInfoId.GetValue(o, null) as string;
                if (id == null) continue;
                Queue<string> q;
                if (!byDef.TryGetValue(id, out q)) { q = new Queue<string>(); byDef[id] = q; }
                q.Enqueue(pInfoText.GetValue(o, null) as string);
            }
            // Erst Praefixe, dann Suffixe, dann der Rest - dieselbe Reihenfolge wie die API.
            var order = new List<int>();
            foreach (int place in new[] { 0, 1, -1 })
                for (int i = 0; i < affs.Count && i < count; i++)
                {
                    int pl = Convert.ToInt32(fAffPlace.GetValue(affs[i]));
                    if (place >= 0 ? pl == place : pl != 0 && pl != 1) order.Add(i);
                }
            foreach (int i in order)
            {
                string def = fAffDef.GetValue(affs[i]) as string;
                Queue<string> q;
                if (def != null && byDef.TryGetValue(def, out q) && q.Count > 0) texts[i] = q.Dequeue();
            }
            return texts;
        }

        // Fingerabdruck der Eigenschaften (FNV-1a ueber Def und Werte), um Aenderungen zwischen Wuerfeln und Waehlen zu bemerken.
        public static string Signature(ItemDrop.ItemData it)
        {
            IList affs = Affixes(mEnvOf.Invoke(null, new object[] { it }));
            var sb = new StringBuilder();
            if (affs != null)
                foreach (object a in affs)
                {
                    sb.Append(fAffDef.GetValue(a)).Append(':');
                    IList mods = fAffMods.GetValue(a) as IList;
                    if (mods != null) foreach (object m in mods) sb.Append(((float)fRawValue.GetValue(m)).ToString("R", CultureInfo.InvariantCulture)).Append(',');
                    sb.Append(';');
                }
            uint h = 2166136261;
            string s = sb.ToString();
            for (int i = 0; i < s.Length; i++) { h ^= s[i]; h *= 16777619; }
            return h.ToString("x8");
        }

        // ---------------------------------------------------------------- Ring- und Rare-Pruefung (1.2.0)

        public const string PovReflectedKey = "pt.reflected";
        const string PovReflectedText = "A reflected item keeps its properties: they cannot be changed";
        static MethodInfo mIsRing, mTagsOf, mIsIdentified, mIsCorrupted, mRarityOf, mAffixLimit;
        static PropertyInfo pInfoPlace;
        static Type tRarityEnum, tPlaceEnum;

        static void InitRings(Type tItems, Type tInfo, List<string> miss)
        {
            Type tEquip = AccessTools.TypeByName("Valheiman.Api.Equipment");
            Type tCatalog = AccessTools.TypeByName("Valheiman.Api.AffixCatalog");
            tRarityEnum = AccessTools.TypeByName("Valheiman.Api.Rarity");
            tPlaceEnum = AccessTools.TypeByName("Valheiman.Api.AffixPlace");
            mIsRing = tEquip != null ? AccessTools.Method(tEquip, "IsRing", new[] { typeof(ItemDrop.ItemData) }) : null;
            mTagsOf = tCatalog != null ? AccessTools.Method(tCatalog, "TagsOf", new[] { typeof(ItemDrop.ItemData) }) : null;
            if (mIsRing == null && mTagsOf == null) miss.Add("Api.Equipment.IsRing");
            if (tItems != null)
            {
                mIsIdentified = AccessTools.Method(tItems, "IsIdentified", new[] { typeof(ItemDrop.ItemData) });
                mIsCorrupted = AccessTools.Method(tItems, "IsCorrupted", new[] { typeof(ItemDrop.ItemData) });
                mRarityOf = AccessTools.Method(tItems, "RarityOf", new[] { typeof(ItemDrop.ItemData) });
                try { mAffixLimit = AccessTools.Method(tItems, "AffixLimit"); }
                catch (Exception) { mAffixLimit = null; }   // fehlt sie, gelten 3 Praefixe + 3 Suffixe
            }
            pInfoPlace = tInfo != null ? AccessTools.Property(tInfo, "Place") : null;
            if (mIsIdentified == null || mIsCorrupted == null || mRarityOf == null || pInfoPlace == null) miss.Add("Api.Items (Rare-Pruefung)");
        }

        // Ring laut PoV (Api.Equipment.IsRing), sonst ueber das Merkmal "ring" (wie PoV Divine Orb).
        public static bool IsRing(ItemDrop.ItemData it)
        {
            if (it == null || it.m_shared == null) return false;
            try { if (mIsRing != null) return (bool)mIsRing.Invoke(null, new object[] { it }); }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("isring", "Api.Equipment.IsRing fehlgeschlagen: " + e.Message); }
            try
            {
                var tags = mTagsOf != null ? mTagsOf.Invoke(null, new object[] { it }) as IEnumerable : null;
                if (tags != null) foreach (object o in tags) if (o != null && o.ToString() == "ring") return true;
            }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("tags", "AffixCatalog.TagsOf fehlgeschlagen: " + e.Message); }
            return false;
        }

        // null = identifiziertes, nicht korrumpiertes Rare-Item mit allen 6 Eigenschaften (wie PoV Divine Orb 1.3.1,
        // Texte gleich). what = Satzende ("be reflected").
        public static string WhyNotFullRare(ItemDrop.ItemData it, string what)
        {
            if (it == null) return "No item";
            if (it.m_customData != null && it.m_customData.ContainsKey(PovReflectedKey)) return PovReflectedText;
            try
            {
                if (!(bool)mIsIdentified.Invoke(null, new object[] { it })) return "Identify the item first";
                if ((bool)mIsCorrupted.Invoke(null, new object[] { it })) return "Corrupted items cannot be modified";
                int rarity = Convert.ToInt32(mRarityOf.Invoke(null, new object[] { it }));
                if (rarity >= 3) return "Unique items cannot " + what;
                if (rarity != 2) return "Only rare items with all six properties can " + what;
                int prefixes = 0, suffixes = 0;
                var list = mApiAffixes.Invoke(null, new object[] { it }) as IEnumerable;
                if (list != null)
                    foreach (object a in list)
                    {
                        int place = Convert.ToInt32(pInfoPlace.GetValue(a, null));
                        if (place == 0) prefixes++;
                        else if (place == 1) suffixes++;
                    }
                int maxP = Limit(0), maxS = Limit(1);
                if (prefixes < maxP || suffixes < maxS)
                    return string.Format(CultureInfo.InvariantCulture, "The item needs all six properties first ({0}/{1} prefixes, {2}/{3} suffixes)", prefixes, maxP, suffixes, maxS);
            }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("whynot", "Ring nicht pruefbar: " + e); return "The item cannot be read"; }
            return null;
        }

        static int Limit(int place)
        {
            try
            {
                if (mAffixLimit != null && tRarityEnum != null && tPlaceEnum != null)
                    return Convert.ToInt32(mAffixLimit.Invoke(null, new object[] { Enum.ToObject(tRarityEnum, 2), Enum.ToObject(tPlaceEnum, place) }));
            }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("limit", "Api.Items.AffixLimit fehlgeschlagen: " + e.Message); }
            return 3;
        }

        // ---------------------------------------------------------------- Werte-Schutz unter PoV 7 (1.2.0, Guard.cs)

        static MethodInfo mCatalogStamp;
        static FieldInfo fEnvExtensions;

        // Teile fuer den eigenen Werte-Schutz; false = PoV passt nicht (dann kein Schutz).
        public static bool InitGuard()
        {
            Type tCat = AccessTools.TypeByName("PassiveTree.Loot.LootCatalog");
            Type tEnv = AccessTools.TypeByName("PassiveTree.Loot.GearEnvelope");
            mCatalogStamp = tCat != null ? AccessTools.PropertyGetter(tCat, "Stamp") : null;
            fEnvExtensions = tEnv != null ? AccessTools.Field(tEnv, "Extensions") : null;
            return Ready && mCatalogStamp != null && fEnvExtensions != null && fEnvExtensions.FieldType == typeof(string[]);
        }

        public static string CatalogStamp() { return mCatalogStamp.Invoke(null, null) as string; }
        // Place einer Eigenschaft im Umschlag (0 Praefix, 1 Suffix, PoV 7.1: 2 Reflected vom Looking-Glass).
        public static int PlaceOf(object affix) { return Convert.ToInt32(fAffPlace.GetValue(affix)); }
        public static object Decode(string raw) { return mEnvDecode.Invoke(null, new object[] { raw }); }
        public static IList AffixesOf(object env) { return Affixes(env); }
        public static string[] Extensions(object env) { return fEnvExtensions.GetValue(env) as string[]; }
        public static void Write(object env, ItemDrop.ItemData it) { mEnvWrite.Invoke(env, new object[] { it }); }

        // Value und Rolled aller Mods eines Affixes mal f (wie Scale, fuer einen Affix).
        public static void ScaleAffix(object affix, float f)
        {
            IList mods = fAffMods.GetValue(affix) as IList;
            if (mods == null) return;
            foreach (object m in mods)
            {
                fRawValue.SetValue(m, (float)fRawValue.GetValue(m) * f);
                fRawRolled.SetValue(m, (float)fRawRolled.GetValue(m) * f);
            }
        }

        public static bool Worn(Player p, ItemDrop.ItemData it)
        {
            if (it == null) return false;
            if (it.m_equipped) return true;
            try
            {
                var rings = mRings != null ? mRings.Invoke(null, new object[] { p }) as IEnumerable : null;
                if (rings != null) foreach (object o in rings) if (ReferenceEquals(o, it)) return true;
            }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("rings", "Getragene Ringe nicht lesbar: " + e.Message); }
            return false;
        }
    }
}
