// Bauteil "Mirror Well" (Prefab senf_mirrorwell) ueber Jotunn:
// - Klon von blackmarble_1x1 (Ersatz stone_wall_1x1): Piece, WearNTear (Stein), ZNetView bleiben, die Optik wird ersetzt.
// - Modell zur Laufzeit gebaut (WellModel, ab 1.1.0 neuer Entwurf): Steinsockel, Marmorbecken mit Runen und Silberbeschlaegen,
//   schimmerndes violettes Spiegelwasser, Saeule mit Silberkrallen und ein schwebender, facettierter Amethyst mit Licht.
//   Valheims Shader (deckendes Material der Vorlage, nie die Schnee-Auflage) mit eigenen Texturen.
// - Hammer, Kategorie Crafting, Galdrtisch in Reichweite, Baukosten aus der Konfig (Standard BlackMarble 12, Crystal 8, Silver 4).
// - Kein Container, kein Inhalt: der Ring bleibt im Inventar des Spielers (siehe Reflect.cs). Benutzen oeffnet WellWindow.
using System;
using System.Collections.Generic;
using System.Globalization;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Senfdeckel.PoVMirrorWell
{
    static class WellPiece
    {
        public const string PrefabName = "senf_mirrorwell";
        public const string DisplayName = "Mirror Well";
        static readonly string[] Bases = { "blackmarble_1x1", "stone_wall_1x1" };

        public static void Register()
        {
            PrefabManager.OnVanillaPrefabsAvailable -= Register;
            try
            {
                string baseName = null;
                foreach (string b in Bases) if (PrefabManager.Instance.GetPrefab(b) != null) { baseName = b; break; }
                if (baseName == null) { PoVMirrorWellPlugin.Log.LogError("Kein Stein-Bauteil als Vorlage gefunden (" + string.Join(", ", Bases) + "). Brunnen fehlt."); return; }

                PieceConfig cfg = new PieceConfig();
                cfg.Name = DisplayName;
                cfg.Description = "A basin of still, violet water. Lay a full rare ring into it and pay " + PoVMirrorWellPlugin.CostAmount + " " +
                    PoVMirrorWellPlugin.PrettyPrefab(PoVMirrorWellPlugin.CostItem) + ": two reflections of the ring appear, and one of them becomes the ring.";
                cfg.PieceTable = "Hammer";
                cfg.Category = "Crafting";
                string station = PoVMirrorWellPlugin.Station;
                if (!string.IsNullOrEmpty(station)) cfg.CraftingStation = station;
                string recipeText;
                cfg.Requirements = ParseRecipe(PoVMirrorWellPlugin.Recipe, out recipeText);
                CustomPiece cp = new CustomPiece(PrefabName, baseName, cfg);
                GameObject go = cp.PiecePrefab;
                if (go == null) { PoVMirrorWellPlugin.Log.LogError("Jotunn hat den Brunnen nicht angelegt."); return; }

                string model;
                try { model = WellModel.Apply(go); }
                catch (Exception e)
                {
                    model = "eigenes Modell FEHLT, Optik der Vorlage bleibt: " + e.Message;
                    PoVMirrorWellPlugin.Log.LogError("Brunnen-Modell nicht gebaut: " + e);
                }
                go.AddComponent<MirrorWell>();

                if (!GUIManager.IsHeadless())
                {
                    try
                    {
                        Sprite icon = RenderManager.Instance.Render(go, RenderManager.IsometricRotation);
                        Piece piece = go.GetComponent<Piece>();
                        if (icon != null) cfg.Icon = icon;
                        if (icon != null && piece != null) piece.m_icon = icon;
                        else PoVMirrorWellPlugin.Log.LogWarning("Icon nicht gerendert, der Brunnen zeigt das Icon der Vorlage.");
                    }
                    catch (Exception e) { PoVMirrorWellPlugin.Log.LogWarning("Icon nicht gerendert (" + e.Message + "), der Brunnen zeigt das Icon der Vorlage."); }
                }

                PieceManager.Instance.AddPiece(cp);
                PoVMirrorWellPlugin.Log.LogInfo("Spiegelbrunnen registriert: " + PrefabName + " aus " + baseName + ", Hammer/Crafting, " +
                    (string.IsNullOrEmpty(station) ? "ohne Station" : station) + ", " + recipeText + "; " + model);
            }
            catch (Exception e)
            {
                PoVMirrorWellPlugin.Log.LogError("Spiegelbrunnen nicht registriert: " + e);
            }
        }

        // "BlackMarble:12,Crystal:8,Silver:4" -> Anforderungen (beim Abriss zurueck). Unbekanntes wird gemeldet und ausgelassen.
        static RequirementConfig[] ParseRecipe(string text, out string report)
        {
            var list = new List<RequirementConfig>();
            var shown = new List<string>();
            foreach (string part in (text ?? "").Split(','))
            {
                string[] kv = part.Split(':');
                int n;
                string name = kv[0].Trim();
                if (name.Length == 0) continue;
                if (kv.Length != 2 || !int.TryParse(kv[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 1)
                {
                    PoVMirrorWellPlugin.Log.LogWarning("Baukosten-Eintrag nicht lesbar: \"" + part + "\"");
                    continue;
                }
                if (PrefabManager.Instance.GetPrefab(name) == null)
                {
                    PoVMirrorWellPlugin.Log.LogWarning("Baukosten: " + name + " gibt es nicht, ausgelassen.");
                    continue;
                }
                list.Add(new RequirementConfig(name, n, 0, true));
                shown.Add(name + " " + n);
            }
            if (list.Count == 0)
            {
                list.Add(new RequirementConfig("Stone", 20, 0, true));
                shown.Add("Stone 20 (Ersatz)");
            }
            report = string.Join(" + ", shown.ToArray());
            return list.ToArray();
        }
    }

    // Am Brunnen-Prefab: Anzeige beim Hinsehen, Benutzen oeffnet das Fenster; der Kristall dreht sich und schwebt (nur mit Grafik).
    public class MirrorWell : MonoBehaviour, Hoverable, Interactable
    {
        Transform crystal;
        Vector3 crystalBase;
        float t;

        void Awake()
        {
            Transform root = transform.Find(WellModel.RootName);
            crystal = root != null ? root.Find(WellModel.CrystalName) : null;
            if (crystal != null) crystalBase = crystal.localPosition;
            t = UnityEngine.Random.value * 10f;
            if (crystal == null || GUIManager.IsHeadless()) enabled = false;
        }

        void Update()
        {
            t += Time.deltaTime;
            crystal.localRotation = Quaternion.Euler(0f, t * 24f, 0f);
            crystal.localPosition = crystalBase + new Vector3(0f, Mathf.Sin(t * 1.3f) * 0.035f, 0f);
            WellModel.Shimmer();
        }

        void OnDestroy()
        {
            if (WellWindow.IsAt(this)) WellWindow.Close();
        }

        public string GetHoverText()
        {
            return Localization.instance.Localize(WellPiece.DisplayName + "\n[<color=yellow><b>$KEY_Use</b></color>] Reflect a ring") +
                "\n<color=#C99BFF>" + PoVMirrorWellPlugin.CostAmount + " " + Reflect.CostName + " per reflection</color>";
        }

        public string GetHoverName()
        {
            return WellPiece.DisplayName;
        }

        public float GetHoverOffset()
        {
            return 0f;
        }

        public bool Interact(Humanoid user, bool hold, bool alt)
        {
            if (hold) return false;
            Player p = user as Player;
            if (p == null || p != Player.m_localPlayer) return false;
            WellWindow.Open(this);
            return true;
        }

        public bool UseItem(Humanoid user, ItemDrop.ItemData item)
        {
            return false;
        }
    }
}
