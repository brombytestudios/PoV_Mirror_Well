// Modell des Spiegelbrunnens, zur Laufzeit gebaut. Ab 1.1.0 der neue Entwurf (Vorschau und Pruefung:
// Tools\PoVMirrorWell\model\, Notiz spiegelbrunnen-1.1.0-vorschau.md):
// - Geometrie model\src\WellDesign.cs (MirrorWell2), Meshdaten aus dem Baukasten des PoV Recyclers (Tools\PoVRecycler\model\src:
//   Geometry, DesignKit, Surfaces, MeshBuild). Dieselben Dateien prueft die Vorschau (Huellen, Roentgen, Unity-Meshdaten).
//   Teile: "Basin" (fest: Sockel, Marmorbecken mit Runen und Silberbeschlaegen, Spiegelwasser, Saeule mit Krallen) und
//   "Crystal" (facettierter Amethyst mit drei Splittern, Drehpunkt 0 / 1,42 / 0; dreht und schwebt, MirrorWell.Update).
// - Materialien: Kopie eines deckenden Materials der Vorlage (WearNTear.m_new, Auswahl nach MaterialRule, alle Kandidaten im
//   Log) mit Valheims Shader und eigenen Farb- und Normal-Texturen (Surfaces.cs). 1.0.0 nahm den ersten Renderer, das war die
//   Schnee-Auflage (Shader "Valheim/Snow Mesh"): Stein und Kristall wirkten flach und durchscheinend.
//   Kristall, Spiegelwasser und Runen leuchten; das Wasser schimmert ueber einen langsamen Texturversatz (Shimmer).
// - "Glow": violettes Punktlicht am Kristall (nur mit Grafik).
// - Kollision: zwei Kaesten (Becken, Saeule mit Kristall).
// Die Optik der Vorlage (Meshes, Collider, LOD, Snappoints, Abnutzungsstufen) wird entfernt; Piece, WearNTear und ZNetView
// bleiben, damit gebaute Brunnen (Prefab senf_mirrorwell) stehen bleiben.
using System;
using System.Collections.Generic;
using System.Text;
using Jotunn.Managers;
using RecyclerModel;
using UnityEngine;

namespace Senfdeckel.PoVMirrorWell
{
    static class WellModel
    {
        public const string RootName = "MirrorWellModel", CrystalName = "Crystal", BasinName = "Basin", CollisionName = "MirrorWellCollision";

        // Kollisionskaesten im Modellraum: Mitte x, y, z, Groesse x, y, z.
        static readonly float[][] Boxes = {
            new[] { 0f, 0.43f, 0f, 1.84f, 0.86f, 1.84f },   // Sockel und Becken bis zur Randabdeckung
            new[] { 0f, 1.15f, 0f, 0.50f, 0.70f, 0.50f }    // Saeule, Krallen, Kristall
        };
        // Rueckfall, falls die Vorlage kein brauchbares Material hat: Vanilla-Steinteile.
        static readonly string[] FallbackPrefabs = { "stone_wall_1x1", "stone_wall_2x1", "stone_floor_2x2", "blackmarble_1x1" };

        static readonly string[] DropTex = { "bump", "normal", "metal", "gloss", "spec", "occlusion", "emission", "detail", "parallax", "height" };
        static readonly string[] DropKeywords = { "_NORMALMAP", "_METALLICGLOSSMAP", "_SPECGLOSSMAP", "_DETAIL_MULX2", "_PARALLAXMAP", "_EMISSION" };
        static readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();
        static int normalMapped;
        static Material mirror;

        static Vector3 ToV(V3 v) { return new Vector3(v.X, v.Y, v.Z); }

        public static Dictionary<int, string> PartNames() { return new Dictionary<int, string> { { 0, BasinName }, { Designs.WellCrystal, CrystalName } }; }
        public static Dictionary<int, V3> PartPivots() { return new Dictionary<int, V3> { { Designs.WellCrystal, Designs.CrystalPivot } }; }

        // Baut das Modell an "go" und entfernt die Optik der Vorlage. Rueckgabe: Bericht fuers Log.
        // Wirft bei einem Fehler, bevor etwas an der Vorlage entfernt wurde.
        public static string Apply(GameObject go)
        {
            // 1. Vorlage und Ebenen merken.
            StringBuilder cand = new StringBuilder();
            int visLayer = go.layer;
            Material template = PickTemplate(go, cand, ref visLayer);
            if (template == null)
                foreach (string name in FallbackPrefabs)
                {
                    GameObject fb = PrefabManager.Instance.GetPrefab(name);
                    if (fb == null) continue;
                    cand.Append(" | Rueckfall ").Append(name).Append(':');
                    int dummy = visLayer;
                    template = PickTemplate(fb, cand, ref dummy);
                    if (template != null) break;
                }
            if (template == null) throw new InvalidOperationException("kein deckendes Vorlagenmaterial gefunden; Kandidaten:" + cand);
            int colLayer = -1;
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
                if (!c.isTrigger) { colLayer = c.gameObject.layer; break; }
            if (colLayer < 0) colLayer = LayerMask.NameToLayer("piece");
            if (colLayer < 0) colLayer = go.layer;
            var oldChildren = new List<Transform>();
            foreach (Transform t in go.transform) oldChildren.Add(t);

            // 2. Modell bauen (noch nichts entfernt).
            Model model = Designs.MirrorWell2();
            List<PartMesh> parts = MeshBuild.Build(model, PartNames(), PartPivots());
            bool gfx = !GUIManager.IsHeadless();
            GameObject root = new GameObject(RootName);
            root.layer = visLayer;
            root.transform.SetParent(go.transform, false);
            int verts = 0;
            try
            {
                foreach (PartMesh pm in parts)
                {
                    GameObject g = new GameObject(pm.Name);
                    g.layer = visLayer;
                    g.transform.SetParent(root.transform, false);
                    g.transform.localPosition = ToV(pm.Pivot);
                    Mesh mesh = ToMesh("senf_mirrorwell_" + pm.Name, pm);
                    verts += mesh.vertexCount;
                    g.AddComponent<MeshFilter>().sharedMesh = mesh;
                    Material[] arr = new Material[pm.Mats.Count];
                    for (int i = 0; i < pm.Mats.Count; i++) arr[i] = MaterialFor(pm.Mats[i], template, gfx);
                    g.AddComponent<MeshRenderer>().sharedMaterials = arr;
                }
                if (gfx)
                {
                    Color main = PoVMirrorWellPlugin.PurpleMain;
                    GameObject lg = new GameObject("Glow");
                    lg.transform.SetParent(root.transform, false);
                    lg.transform.localPosition = ToV(MeshBuild.ToUnity(Designs.CrystalPivot));
                    UnityEngine.Light l = lg.AddComponent<UnityEngine.Light>();
                    l.type = LightType.Point;
                    l.color = main;
                    l.range = 4.5f;
                    l.intensity = 1.3f;
                    l.shadows = LightShadows.None;
                }
            }
            catch
            {
                UnityEngine.Object.DestroyImmediate(root);
                throw;
            }

            // 3. Kollision.
            GameObject col = new GameObject(CollisionName);
            col.layer = colLayer;
            col.transform.SetParent(go.transform, false);
            foreach (float[] b in Boxes)
            {
                BoxCollider bc = col.AddComponent<BoxCollider>();
                bc.center = new Vector3(-b[0], b[1], b[2]);
                bc.size = new Vector3(b[3], b[4], b[5]);
            }

            // 4. Optik der Vorlage entfernen (wie beim PoV Recycler; WearNTear-Verweise darauf sind null-geprueft).
            WearNTear wnt = go.GetComponent<WearNTear>();
            if (wnt != null)
            {
                wnt.m_new = null; wnt.m_worn = null; wnt.m_broken = null; wnt.m_wet = null;
                wnt.m_snow = null; wnt.m_snowWorn = null; wnt.m_snowBroken = null;
                wnt.m_fragmentRoots = null;
                wnt.m_nonSolidRenderers = new List<Renderer>();
            }
            Piece piece = go.GetComponent<Piece>();
            if (piece != null && piece.m_comfortObject != null && piece.m_comfortObject.transform.IsChildOf(go.transform)) piece.m_comfortObject = null;
            int removed = 0;
            foreach (Transform t in oldChildren)
                if (t != null) { UnityEngine.Object.DestroyImmediate(t.gameObject); removed++; }
            foreach (LODGroup c2 in go.GetComponents<LODGroup>()) UnityEngine.Object.DestroyImmediate(c2);
            foreach (MeshRenderer c2 in go.GetComponents<MeshRenderer>()) UnityEngine.Object.DestroyImmediate(c2);
            foreach (MeshFilter c2 in go.GetComponents<MeshFilter>()) UnityEngine.Object.DestroyImmediate(c2);
            foreach (Collider c2 in go.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(c2);

            var sb = new StringBuilder();
            sb.Append("eigenes Modell (1.1.0): ").Append(model.Tris.Count).Append(" Dreiecke, ").Append(verts).Append(" Ecken, ")
              .Append(parts.Count).Append(" Teile, ").Append(Boxes.Length).Append(" Kollisionskaesten (Ebene ").Append(LayerMask.LayerToName(colLayer))
              .Append("), ").Append(removed).Append(" Vorlagen-Objekte entfernt; Vorlage ").Append(template.name)
              .Append(" (Shader ").Append(template.shader != null ? template.shader.name : "?").Append(", Queue ").Append(template.renderQueue).Append(')');
            if (gfx) sb.Append("; ").Append(materials.Count).Append(" Materialien mit eigenen Texturen, Normalmaps ")
                .Append(PoVMirrorWellPlugin.NormalMaps ? normalMapped + " von " + materials.Count : "aus (Config)");
            sb.Append("; Kandidaten:").Append(cand);
            return sb.ToString();
        }

        // Erstes Material mit der besten Wertung (MaterialRule): zuerst die Renderer von WearNTear.m_new, dann alle uebrigen;
        // Schnee-Renderer (m_snow*) nie. Jeder Kandidat kommt in "log".
        static Material PickTemplate(GameObject go, StringBuilder log, ref int visLayer)
        {
            WearNTear wnt = go.GetComponent<WearNTear>();
            var snow = new HashSet<Renderer>();
            var order = new List<MeshRenderer>();
            if (wnt != null)
            {
                if (wnt.m_snow != null) snow.Add(wnt.m_snow);
                if (wnt.m_snowWorn != null) snow.Add(wnt.m_snowWorn);
                if (wnt.m_snowBroken != null) snow.Add(wnt.m_snowBroken);
                if (wnt.m_new != null) order.AddRange(wnt.m_new.GetComponentsInChildren<MeshRenderer>(true));
            }
            foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true)) if (!order.Contains(r)) order.Add(r);
            Material best = null;
            int bestScore = 0;
            foreach (MeshRenderer r in order)
                foreach (Material mt in r.sharedMaterials)
                {
                    if (mt == null) continue;
                    string sh = mt.shader != null ? mt.shader.name : "";
                    int score = MaterialRule.Score(sh, mt.renderQueue, snow.Contains(r));
                    bool take = score > bestScore;
                    log.Append(' ').Append(r.name).Append('=').Append(sh).Append('/').Append(mt.renderQueue)
                       .Append(snow.Contains(r) ? "/Schnee" : "").Append(take ? "*" : "");
                    if (take) { best = mt; bestScore = score; visLayer = r.gameObject.layer; }
                }
            return best;
        }

        static Mesh ToMesh(string name, PartMesh pm)
        {
            int n = pm.Pos.Count;
            var pos = new List<Vector3>(n);
            var nrm = new List<Vector3>(n);
            var uv = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                pos.Add(ToV(pm.Pos[i]));
                nrm.Add(ToV(pm.Nrm[i]));
                uv.Add(new Vector2(pm.U[i], pm.V[i]));
            }
            Mesh mesh = new Mesh();
            mesh.name = name;
            if (n > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(pos);
            mesh.SetNormals(nrm);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = pm.Subs.Count;
            for (int i = 0; i < pm.Subs.Count; i++) mesh.SetTriangles(pm.Subs[i], i);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        static Material MaterialFor(int mat, Material template, bool gfx)
        {
            Material m;
            if (materials.TryGetValue(mat, out m)) return m;
            m = new Material(template);
            m.name = "senf_mirrorwell_" + Surfaces.Name(mat);
            foreach (string p in m.GetTexturePropertyNames())
            {
                if (p == "_MainTex") continue;
                string l = p.ToLowerInvariant();
                foreach (string d in DropTex)
                    if (l.Contains(d)) { m.SetTexture(p, null); break; }
            }
            foreach (string k in DropKeywords) m.DisableKeyword(k);
            Texture2D color = null, normal = null;
            if (gfx) WellTextures.Make(mat, PoVMirrorWellPlugin.NormalMaps, out color, out normal);
            if (m.HasProperty("_MainTex"))
            {
                m.SetTexture("_MainTex", color);
                m.SetTextureScale("_MainTex", Vector2.one);
                m.SetTextureOffset("_MainTex", Vector2.zero);
            }
            if (normal != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", normal);
                m.SetTextureScale("_BumpMap", Vector2.one);
                m.SetTextureOffset("_BumpMap", Vector2.zero);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
                normalMapped++;
            }
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            bool metal = mat == M.Silver;
            float gloss = metal ? 0.55f : mat == M.Mirror ? 0.9f : mat == M.Amethyst ? 0.7f : mat == M.Marble ? 0.35f : 0.1f;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal ? 0.6f : 0f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_EmissionColor"))
            {
                float glow = mat == M.Amethyst ? 1.4f : mat == M.Mirror ? 0.55f : mat == M.Violet ? 1.1f : 0f;
                if (glow > 0f)
                {
                    V3 b = Surfaces.Base(mat);
                    m.SetColor("_EmissionColor", new Color(b.X, b.Y, b.Z) * glow);
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                else m.SetColor("_EmissionColor", Color.black);
            }
            if (mat == M.Mirror) mirror = m;
            materials[mat] = m;
            return m;
        }

        // Schimmern des Spiegelwassers: langsamer Versatz der Farb- und Normaltextur (ein Material fuer alle Brunnen,
        // darum hoechstens einmal je Bild).
        static int shimmerFrame = -1;

        public static void Shimmer()
        {
            if (mirror == null || shimmerFrame == Time.frameCount) return;
            shimmerFrame = Time.frameCount;
            float t = Time.time;
            Vector2 off = new Vector2(Mathf.Sin(t * 0.11f) * 0.08f + t * 0.006f, Mathf.Cos(t * 0.09f) * 0.08f);
            if (mirror.HasProperty("_MainTex")) mirror.SetTextureOffset("_MainTex", off);
            if (mirror.HasProperty("_BumpMap")) mirror.SetTextureOffset("_BumpMap", new Vector2(-off.y, off.x) * 1.7f);
        }
    }

    // Laufzeit-Texturen des Brunnens (wie beim PoV Recycler): selbst erzeugt, kachelbar, mit Mipmaps, kein fremdes Bildmaterial.
    // Farbe sRGB, Normalmap linear (R = x, G = y, B = z, A = 1), abschaltbar per Config [Model] Normal maps. Nur mit Grafik.
    static class WellTextures
    {
        public static void Make(int mat, bool withNormal, out Texture2D color, out Texture2D normal)
        {
            int n = Surfaces.SizeOf(mat);
            byte[] rgb, nrm;
            Surfaces.Bake(mat, out rgb, out nrm);
            color = Create(n, rgb, false, "senf_mirrorwell_" + Surfaces.Name(mat));
            normal = withNormal ? Create(n, nrm, true, "senf_mirrorwell_" + Surfaces.Name(mat) + "_n") : null;
        }

        static Texture2D Create(int n, byte[] rgb, bool linear, string name)
        {
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2], 255);
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, true, linear);
            t.name = name;
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            t.SetPixels32(px);
            t.Apply(true, true);
            return t;
        }
    }
}
