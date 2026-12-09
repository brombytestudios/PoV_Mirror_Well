// PoV Mirror Well (Spiegelbrunnen): Bauteil am Galdrtisch. Ein voller Rare-Ring (6 Eigenschaften, 7 mit Divine-Zeile)
// wird fuer 25 Divine Azurite Dust (ab 1.1.0; vorher Divine Azurite) gespiegelt: zwei Varianten erscheinen, eine muss gewaehlt werden (Aufschieben geht, der Ring
// bleibt so lange gesperrt). Mit 1,5 % werden alle Werte verdoppelt, sonst werden 2-3 (bei 7 Zeilen 2-4) umgedreht und
// der Rest verdoppelt. Der gewaehlte Ring ist danach Mirrored (gemeinsame Sperre mit PoV Divine Orb, ab 1.2.0 auch ohne ihn) und lila.
// Entscheidungen des Nutzers vom 03.12.2026, Entwurf und Begruendung: Docs\Zusatzmods.md, Abschnitt "PoV Mirror Well".
// Gehoert auf den Server und zu allen Spielern (Jotunn prueft das beim Verbinden). PoV Divine Orb ist optional.
// 1.1.1 (PoV 7, 04.12.2026): Faktoren der gewaehlten Variante beim Werte-Schutz von PoV Divine Orb 1.3.1 angemeldet, damit
// PoVs Neuberechnung beim Laden (AffixRefresh) gespiegelte Ringe nicht auf Normalwerte zuruecksetzt.
// 1.2.0 (04.12.2026, Wunsch des Nutzers: „mirror well soll bitte nicht abhaengig von divine orb sein“): PoV Divine Orb ist
// nur noch weiche Abhaengigkeit, ohne Bau-Referenz (Orb.cs). Ring-/Rare-Pruefung (PoV.cs), Sperre "Mirrored" (Lock.cs) und
// unter PoV 7 der Werte-Schutz (Guard.cs) bringt der Brunnen selbst mit; mit Divine Orb arbeiten beide wie in 1.1.1.
// 1.2.1 (PoV 7.1.2, 05.12.2026; laeuft weiter unter 7.0.2): eigener Werte-Schutz auch fuer Looking-Glass-Legendaries (PoV haengt
// uebernommene Eigenschaften mit Place Reflected hinten an; die Faktoren gelten fuer die ersten, Guard.cs). Wie Divine Orb 1.3.2.
// 1.2.2 (PoV 7.2.1, 06.12.2026, Wunsch des Nutzers): Looking-Glass-Sperre (Lock.cs): gespiegelte Ringe, offene Brunnen-Wahlen,
// Mirror-of-Kalandra-Kopien und Items mit Divine-Zeile nimmt PoVs Looking-Glass-Amboss nicht (Postfix auf ReflectionRecipe.Read,
// wie PoVs eigene Sperre fuer "pt.reflected"). Hat PoV Divine Orb (ab 1.3.3) Read schon gepatcht, sperrt nur er (Orb.OwnsPatch).
// 1.2.3 (PoV 7.4.0, 08.12.2026; laeuft weiter unter 7.3.0 und aelter): lila Tooltip-Kopf an der neuen Stelle (Purple.cs). PoV 7.4.0
// zeichnet den Kopf mit CardHeading (Stil PoV 2.0) oder ClassicCrest (Stil PoV); Crest ist dort eine Huelle ohne Aufrufer, damit
// fielen Farbe und das Wort "Reflected" aus. Was nicht eingehakt ist, steht jetzt zusaetzlich als Warnung im Log.
// Sonst unveraendert gegenueber 1.2.2. Docs\DivineOrb-MirrorWell-PoV740.md.
// 1.2.4 (PoV 7.5.0, 08.12.2026; laeuft weiter unter 7.4.0, 7.3.0 und aelter): PoV 7.5.0 hat den klassischen Tooltip-Stil entfernt
// (ClassicCrest gibt es nicht mehr, es bleiben die Karten "PoV 2.0" mit CardHeading). Ein fehlendes ClassicCrest ist kein Fehler
// mehr: keine Warnung je Start. RailLow, Wash und der Kopf-Nebel (Sheet.ArtBox) sind optional und nur fuer den klassischen Kopf.
// Sonst unveraendert gegenueber 1.2.3. Docs\DivineOrb-MirrorWell-PoV750.md.
// Gebaut mit csc (.NET Framework 4, C# 5): Tools\PoVMirrorWell\Build-PoVMirrorWell-1.2.4.ps1
using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Jotunn.Managers;
using Jotunn.Utils;
using UnityEngine;

namespace Senfdeckel.PoVMirrorWell
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(PovGuid, BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency(Jotunn.Main.ModGuid, BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency(Orb.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(Bridge.ApiGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    public class PoVMirrorWellPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "senfdeckel.povmirrorwell";
        public const string PluginName = "PoV Mirror Well";
        public const string PluginVersion = "1.2.4";
        const string PovGuid = "treextr.pathofvalheiman";

        internal static ManualLogSource Log;
        static readonly HashSet<string> warned = new HashSet<string>();
        static ConfigEntry<string> cfgCostItem, cfgPurple, cfgPurpleLight, cfgRecipe, cfgStation;
        static ConfigEntry<int> cfgCost, cfgInvMin, cfgInvMax6, cfgInvMax7;
        static ConfigEntry<float> cfgJackpot, cfgDouble, cfgInvert;
        static ConfigEntry<bool> cfgNormalMaps;

        public static string CostItem { get { return cfgCostItem != null && !string.IsNullOrEmpty(cfgCostItem.Value) ? cfgCostItem.Value.Trim() : DefaultCostItem; } }
        public static int CostAmount { get { return cfgCost != null ? Mathf.Clamp(cfgCost.Value, 1, 999) : 25; } }
        public static bool NormalMaps { get { return cfgNormalMaps == null || cfgNormalMaps.Value; } }
        public static float DoubleFactor { get { return cfgDouble != null ? cfgDouble.Value : 2f; } }
        public static float InvertFactor { get { return cfgInvert != null ? cfgInvert.Value : -1f; } }
        public static string Recipe { get { return cfgRecipe != null ? cfgRecipe.Value : DefaultRecipe; } }
        public static string Station { get { return cfgStation != null ? cfgStation.Value.Trim() : "piece_magetable"; } }
        public static Color PurpleMain { get { return Hex(cfgPurple, "#A35BFF"); } }
        public static Color PurpleLight { get { return Hex(cfgPurpleLight, "#C99BFF"); } }
        const string DefaultRecipe = "BlackMarble:12,Crystal:8,Silver:4";
        public const string DefaultCostItem = "PT_DivineAzuriteDust";
        const string OldCostItem = "PT_DivineAzurite";
        const int ConfigVersion = 2;

        public static Variants.Rules Rules
        {
            get
            {
                var r = new Variants.Rules();
                if (cfgJackpot != null) r.Jackpot = Mathf.Clamp01(cfgJackpot.Value);
                if (cfgInvMin != null) r.InvertMin = Mathf.Clamp(cfgInvMin.Value, 0, 7);
                if (cfgInvMax6 != null) r.InvertMax6 = Mathf.Clamp(cfgInvMax6.Value, r.InvertMin, 7);
                if (cfgInvMax7 != null) r.InvertMax7 = Mathf.Clamp(cfgInvMax7.Value, r.InvertMin, 7);
                return r;
            }
        }

        void Awake()
        {
            Log = Logger;
            // Preis und Wuerfel kommen vom Server (Jotunn gleicht IsAdminOnly-Werte beim Verbinden ab).
            cfgCostItem = Config.Bind("Cost", "Item", DefaultCostItem, Admin("Prefab-Name des Preises je Spiegelung (ab 1.1.0 Divine Azurite Dust; nicht PT_AzuriteDust oder PT_CorruptedAzuriteDust)."));
            cfgCost = Config.Bind("Cost", "Amount", 25, Admin("Menge je Spiegelung.", new AcceptableValueRange<int>(1, 999)));
            cfgJackpot = Config.Bind("Rolls", "All doubled chance", 0.015f, Admin("Chance je Variante, dass alle veraenderbaren Zeilen verdoppelt werden (0,015 = 1,5 %).", new AcceptableValueRange<float>(0f, 1f)));
            cfgInvMin = Config.Bind("Rolls", "Inverted min", 2, Admin("Mindestens so viele Zeilen werden umgedreht (sonst).", new AcceptableValueRange<int>(0, 7)));
            cfgInvMax6 = Config.Bind("Rolls", "Inverted max (6 lines)", 3, Admin("Hoechstens so viele umgedrehte Zeilen bei 6 Zeilen. Nie alle.", new AcceptableValueRange<int>(0, 7)));
            cfgInvMax7 = Config.Bind("Rolls", "Inverted max (7 lines)", 4, Admin("Hoechstens so viele umgedrehte Zeilen bei 7 Zeilen (mit Divine). Nie alle.", new AcceptableValueRange<int>(0, 7)));
            cfgDouble = Config.Bind("Rolls", "Doubled factor", 2f, Admin("Faktor fuer verdoppelte Zeilen.", new AcceptableValueRange<float>(1f, 5f)));
            cfgInvert = Config.Bind("Rolls", "Inverted factor", -1f, Admin("Faktor fuer umgedrehte Zeilen.", new AcceptableValueRange<float>(-5f, 0f)));
            cfgRecipe = Config.Bind("Piece", "Requirements", DefaultRecipe, Admin("Baukosten als Prefab:Menge, mit Komma getrennt. Wirkt nach Neustart."));
            cfgStation = Config.Bind("Piece", "Crafting station", "piece_magetable", Admin("Station in Reichweite zum Bauen (Galdrtisch). Wirkt nach Neustart."));
            cfgPurple = Config.Bind("Look", "Purple", "#A35BFF", "Hauptfarbe gespiegelter Ringe (Feld, Rahmen).");
            cfgPurpleLight = Config.Bind("Look", "Purple light", "#C99BFF", "Helle Farbe gespiegelter Ringe (Name, Rand).");
            cfgNormalMaps = Config.Bind("Model", "Normal maps", true, "Eigene Normalmaps fuer Stein, Marmor, Silber, Kristall und Wasser (feines Relief). Aus = nur Farbtexturen. Wirkt nach Neustart.");
            MigrateConfig();

            var failed = new List<string>();
            Harmony h = new Harmony(PluginGuid);
            if (!PoV.Init()) Logger.LogError("PoV-Funktionen fehlen:" + PoV.Missing + ". Der Brunnen laesst sich bauen, spiegelt aber nichts.");
            Orb.Init();   // vor der Sperre: Divine Orb laedt als weiche Abhaengigkeit vorher und hat dann schon gepatcht
            try { Purple.Patch(h, failed); }
            catch (Exception e) { failed.Add("Lila: " + e.Message); }
            MethodInfoOrFail(h, typeof(Menu), "Update", "MenuUpdatePrefix", failed);
            try { Lock.Patch(h, failed); }
            catch (Exception e) { failed.Add("Sperre: " + e.Message); Logger.LogError("Sperre nicht eingehakt: " + e); }
            string guard;
            try { guard = SetUpRefreshGuard(h); }
            catch (Exception e)
            {
                guard = "FEHLT";
                Logger.LogWarning("PoV 7: Werte-Schutz fuer gespiegelte Ringe nicht eingerichtet: " + e +
                                  ". Unter PoV 7 fallen gespiegelte Werte beim naechsten Laden auf Normalwerte.");
            }

            PrefabManager.OnVanillaPrefabsAvailable += WellPiece.Register;
            Logger.LogInfo(PluginName + " " + PluginVersion + " aktiv: PoV " + (PoV.Ready ? "ok" : "FEHLT") + ", SeneaL API " + (Bridge.HasApi ? "da" : "nicht da") +
                ", PoV Divine Orb " + Orb.Describe + ", Sperre " + Lock.Summary + ", Werte-Schutz " + guard +
                ", Preis " + CostAmount + " " + CostItem + ", alle verdoppelt " + (Rules.Jackpot * 100f).ToString("0.##") + " %, umgedreht " + Rules.InvertMin + "-" + Rules.InvertMax6 +
                " (6 Zeilen) bzw. " + Rules.InvertMin + "-" + Rules.InvertMax7 + " (7 Zeilen)" + (failed.Count > 0 ? "; FEHLT: " + string.Join(", ", failed.ToArray()) : ""));
            if (failed.Count > 0) Logger.LogWarning(PluginName + ": nicht alles eingehakt (" + string.Join(", ", failed.ToArray()) + ").");
        }

        // PoV 7: Werte-Schutz fuer gespiegelte Ringe (siehe Guard.cs). Mit PoV Divine Orb ab 1.3.1 wie in 1.1.1: Faktoren dort
        // anmelden (auch unter PoV 6, dort ohne Wirkung). Nur wenn dessen Schutz nicht laeuft und PoV AffixRefresh hat,
        // patcht der Brunnen selbst; so rechnet nie ein Schutz die Faktoren zweimal heraus. Rueckgabe: Text fuer die Startzeile.
        static string SetUpRefreshGuard(Harmony h)
        {
            bool viaOrb = Orb.AddRefreshFactors(Reflect.RefreshFactors) && Orb.GuardActive();
            System.Reflection.MethodInfo target = Guard.Target();
            if (viaOrb) return "von PoV Divine Orb";
            if (target == null) return "nicht noetig (PoV vor 7.0)";
            if (Guard.Patch(h, target)) return "eigener (PoV 7)";
            Log.LogWarning("PoV 7: Werte-Schutz nicht moeglich (LootCatalog.Stamp oder GearEnvelope.Extensions fehlt). " +
                              "Gespiegelte Werte fallen beim naechsten PoV-Katalogwechsel auf Normalwerte.");
            return "FEHLT";
        }

        // 1.1.0: Der Preis ist Divine Azurite Dust statt Divine Azurite (Wunsch des Nutzers, 03.12.2026). Auf dem Server und
        // bei den Spielern steht von 1.0.0 schon "Item = PT_DivineAzurite" in der Config; BepInEx behaelt diesen Wert. Darum
        // einmalig: steht dort noch der alte Standard, wird er auf den Dust gesetzt. "[Internal] Config version" merkt sich das,
        // damit ein Admin den alten Preis spaeter bewusst wieder eintragen kann. Der Wert ist IsAdminOnly: Jotunn schickt den
        // (migrierten) Wert des Servers beim Verbinden an die Spieler, es zaehlt also die Migration auf dem Server.
        void MigrateConfig()
        {
            ConfigEntry<int> version = Config.Bind("Internal", "Config version", 0, "Nicht aendern: Stand der Config-Migration (2 = Preis auf Dust umgestellt, ab 1.1.0).");
            if (version.Value >= ConfigVersion) return;
            string old = cfgCostItem.Value != null ? cfgCostItem.Value.Trim() : "";
            if (string.Equals(old, OldCostItem, StringComparison.OrdinalIgnoreCase))
            {
                cfgCostItem.Value = DefaultCostItem;
                Logger.LogInfo("Config migriert: [Cost] Item " + OldCostItem + " -> " + DefaultCostItem + " (Preis ab 1.1.0).");
            }
            version.Value = ConfigVersion;
            Config.Save();
        }

        // Lesbarer Name eines Prefabs, solange ObjectDB ihn noch nicht kennt: "PT_DivineAzuriteDust" -> "Divine Azurite Dust".
        public static string PrettyPrefab(string prefab)
        {
            string s = prefab ?? "";
            if (s.StartsWith("PT_", StringComparison.Ordinal)) s = s.Substring(3);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '_') { sb.Append(' '); continue; }
                if (i > 0 && char.IsUpper(c) && char.IsLower(s[i - 1])) sb.Append(' ');
                sb.Append(c);
            }
            return sb.ToString();
        }

        static ConfigDescription Admin(string text)
        {
            return new ConfigDescription(text, null, new ConfigurationManagerAttributes { IsAdminOnly = true });
        }

        static ConfigDescription Admin(string text, AcceptableValueBase range)
        {
            return new ConfigDescription(text, range, new ConfigurationManagerAttributes { IsAdminOnly = true });
        }

        static void MethodInfoOrFail(Harmony h, Type t, string method, string prefix, List<string> failed)
        {
            var m = AccessTools.Method(t, method);
            if (m == null) { failed.Add(t.Name + "." + method); return; }
            h.Patch(m, new HarmonyMethod(typeof(PoVMirrorWellPlugin), prefix));
        }

        void Update()
        {
            try { WellWindow.Tick(); }
            catch (Exception e)
            {
                WarnOnce("update", "Fehler im Brunnenfenster: " + e);
                WellWindow.Close();
            }
        }

        // Escape schliesst zuerst das Brunnenfenster, statt das Spielmenue zu oeffnen.
        static bool MenuUpdatePrefix()
        {
            if (!WellWindow.IsOpen) return true;
            if (ZInput.GetKeyDown(KeyCode.Escape, false) || ZInput.GetButtonDown("JoyMenu") || ZInput.GetButtonDown("JoyButtonB"))
            {
                WellWindow.Close();
                return false;
            }
            return true;
        }

        static Color Hex(ConfigEntry<string> e, string fallback)
        {
            Color c;
            if (e != null && ColorUtility.TryParseHtmlString(e.Value, out c)) return c;
            ColorUtility.TryParseHtmlString(fallback, out c);
            return c;
        }

        internal static void WarnOnce(string key, string text)
        {
            if (!warned.Add(key)) return;
            if (Log != null) Log.LogWarning(text);
        }
    }
}
