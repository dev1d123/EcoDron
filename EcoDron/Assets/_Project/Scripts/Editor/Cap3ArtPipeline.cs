using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static EcoDron.EditorTools.Cap1ArtPipeline;

namespace EcoDron.EditorTools
{
    /// <summary>
    /// Capítulo 3 (Río amazónico): texturas ambientCG, materiales URP/Lit de los FBX Cap3_* y materiales de
    /// superficie (orillas, lecho, palizada) con el shader EcoDron/URP/EnvPBR en proyección de mundo, porque
    /// esas mallas no tienen UV. Ver Docs/Cap3_Props_Blender.md.
    /// </summary>
    public static class Cap3ArtPipeline
    {
        public const string ModelsRoot = "Assets/_Project/Models/Environment/Scenario_03";
        public const string BakedRoot = "Assets/_Project/Textures/Scenario_03/Baked";
        public const string TileRoot = "Assets/_Project/Textures/Scenario_03/Tileable";
        public const string MaterialsRoot = "Assets/_Project/Materials/Scenario_03/Cap3";

        private static readonly Dictionary<string, TileSpec> FbxTileMaterials = new Dictionary<string, TileSpec>
        {
            { "MI_Bark001",              new TileSpec("Bark001") },
            { "MI_Bark001_RaizOscura",   new TileSpec("Bark001", "#6A625A") },
            { "MI_Bark001_Tallo",        new TileSpec("Bark001", "#9AAA7A") },
            { "MI_Bark003",              new TileSpec("Bark003") },
            { "MI_Bark005",              new TileSpec("Bark005") },
            { "MI_Bark006",              new TileSpec("Bark006") },
            { "MI_Bark006_Gigante",      new TileSpec("Bark006") },
            { "MI_Bark006_FrutoAguaje",  new TileSpec("Bark006", "#B05A34") },
            { "MI_Bark009_Bronce",       new TileSpec("Bark009", "#B8A27A") },
            { "MI_Bark011",              new TileSpec("Bark011", "#8C8276") },
            { "MI_Bark011_Gigante",      new TileSpec("Bark011", "#8C8276") },
            { "MI_Aguaje_Cutout",        new TileSpec("LeafSet013", "#A9CF94", true) },
            { "MI_Aguaje_Seco_Cutout",   new TileSpec("LeafSet013", "#C89A66", true) },
            { "MI_Gramalote_Cutout",     new TileSpec("Foliage006", "#E2F0CF", true) },
            { "MI_Huama_Cutout",         new TileSpec("LeafSet009", "#9CCB84", true) },
            { "MI_Red_Cutout",           new TileSpec("Net003B", "#FFFFFF", true) },
        };

        private static readonly string[] SourceIds = { "LeafSet013", "LeafSet009", "Foliage006", "Foliage001", "Net003B",
            "Bark001", "Bark003", "Bark005", "Bark006", "Bark009", "Bark011", "Bark015",
            "Ground025", "Ground100", "Ground050", "Ground080", "Ground022", "Ground076", "Grass001", "Moss003" };

        [MenuItem("EcoDron/Capitulo 3/1. Preparar texturas, materiales y modelos")]
        public static void PrepareAll()
        {
            Cap2ArtPipeline.EnsureSourceMaps(TileRoot, SourceIds);
            Cap2ArtPipeline.ConfigureTextureImporters(BakedRoot, TileRoot);
            BuildAllMaterials();
            ConfigureModelImporters();
            AssetDatabase.SaveAssets();
            Debug.Log("[Cap3ArtPipeline] Texturas, materiales y modelos del capítulo 3 listos.");
        }

        public static void BuildAllMaterials()
        {
            foreach (var sub in new[] { "Baked", "Tileable", "Especiales", "Superficies" }) Directory.CreateDirectory($"{MaterialsRoot}/{sub}");
            AssetDatabase.Refresh();

            foreach (var dir in Directory.GetDirectories(BakedRoot))
            {
                string name = Path.GetFileName(dir);
                string baseTex = $"{BakedRoot}/{name}/T_{name}_BaseColor.png";
                if (!File.Exists(baseTex)) continue;
                bool leaves = name.StartsWith("Cap3_Ramillete_");
                string matName = leaves ? $"MI_Ramillete_{name.Substring("Cap3_Ramillete_".Length)}_Cutout" : "M_" + name;
                var mat = GetOrCreate($"{MaterialsRoot}/Baked/{matName}.mat");
                SetupLit(mat, Tex(baseTex), Tex($"{BakedRoot}/{name}/T_{name}_Normal.png"),
                    Tex($"{BakedRoot}/{name}/T_{name}_MetallicSmoothness.png"), Tex($"{BakedRoot}/{name}/T_{name}_AO.png"),
                    Color.white, leaves);
                TuneBaked(mat, name);
                if (leaves) Cap2ArtPipeline.LeafLook(mat);
            }

            foreach (var kv in FbxTileMaterials)
            {
                var mat = GetOrCreate($"{MaterialsRoot}/Tileable/{kv.Key}.mat");
                var s = kv.Value;
                string d = $"{TileRoot}/{s.id}/{s.id}_1K-PNG_";
                var baseMap = s.cutout ? Tex(d + "ColorAlpha.png") : Tex(d + "Color.png");
                SetupLit(mat, baseMap, Tex(d + "NormalGL.png"), Tex(d + "MetallicSmoothness.png"), Tex(d + "AmbientOcclusion.png"), Hex(s.tint), s.cutout);
                if (s.cutout) Cap2ArtPipeline.LeafLook(mat);
                mat.SetFloat("_OcclusionStrength", 0.7f);
            }

            string e = $"{MaterialsRoot}/Especiales";
            var ind = GetOrCreate($"{e}/MI_Indicador.mat");
            SetupLit(ind, null, null, null, null, new Color(0.95f, 0.72f, 0.15f), false);
            SetEmission(ind, new Color(0.95f, 0.72f, 0.15f) * 1.5f);

            var bractea = GetOrCreate($"{e}/MI_Bractea_Heliconia.mat");
            SetupLit(bractea, null, null, null, null, Hex("#D2302A"), false);
            bractea.SetFloat("_Smoothness", 0.55f);

            var flor = GetOrCreate($"{e}/MI_Flor_Huama.mat");
            SetupLit(flor, null, null, null, null, Hex("#B48AD8"), false);
            flor.SetFloat("_Smoothness", 0.35f);
            SetEmission(flor, Hex("#B48AD8") * 0.12f); // que se lean de noche (3.3) sin brillar de día

            BuildSurfaceMaterials();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------
        // Superficies (mallas de Unity sin UV): EnvPBR con proyección de mundo y línea de agua
        // ------------------------------------------------------------------
        public static string SurfacePath(string key) => $"{MaterialsRoot}/Superficies/M_Cap3_{key}.mat";

        private static void BuildSurfaceMaterials()
        {
            var env = Shader.Find("EcoDron/URP/EnvPBR");
            if (env == null) { Debug.LogError("[Cap3ArtPipeline] Falta el shader EcoDron/URP/EnvPBR"); return; }
            // nivel del agua del 3.1 y el 3.2; el 3.3 copia el perfil (rápido y salto) de su material original
            var cocha = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/DroneIntegrity/Riverbank_Wet_Mat.mat");

            // clave, textura, tiles por metro, proyección de suelo, musgo, perfil de la cocha
            var specs = new (string key, string id, float tiling, bool ground, float moss, bool cochaProfile, string tint)[]
            {
                ("Rio_Ribera",       "Grass001",  0.30f, true,  0.00f, false, "#C9D6B4"),
                ("Rio_Arcilla",      "Ground025", 0.32f, true,  0.10f, false, "#FFFFFF"),
                ("Rio_Arena",        "Ground080", 0.30f, true,  0.00f, false, "#F2EBDD"),
                ("Rio_Lecho",        "Ground100", 0.28f, true,  0.00f, false, "#FFFFFF"),
                ("Muyuna_Orilla",    "Ground100", 0.25f, true,  0.15f, false, "#FFFFFF"),
                ("Muyuna_Fondo",     "Ground022", 0.30f, true,  0.00f, false, "#FFFFFF"),
                ("Muyuna_Horizonte", "Ground076", 0.15f, true,  0.35f, false, "#FFFFFF"),
                ("Cocha_Talud",      "Ground025", 0.25f, true,  0.20f, true,  "#FFFFFF"),
                ("Cocha_Lecho",      "Ground100", 0.25f, true,  0.00f, true,  "#FFFFFF"),
                ("Cocha_Isla",       "Grass001",  0.30f, true,  0.00f, true,  "#C9D6B4"),
                ("Cocha_Palizada",   "Bark006",   0.45f, false, 0.40f, true,  "#FFFFFF"),
                ("Cocha_Musgo",      "Moss003",   0.60f, true,  0.00f, true,  "#FFFFFF"),
            };
            foreach (var s in specs)
            {
                string path = SurfacePath(s.key);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    m = s.cochaProfile && cocha != null ? new Material(cocha) : new Material(env);
                    AssetDatabase.CreateAsset(m, path);
                }
                if (m.shader != env) m.shader = env;
                if (s.cochaProfile && cocha != null)
                    foreach (var p in new[] { "_WaterLevelY", "_WetHeight", "_WetDarken", "_WetSmoothness" }) m.SetFloat(p, cocha.GetFloat(p));
                if (s.cochaProfile && cocha != null) { m.SetVector("_Rapids", cocha.GetVector("_Rapids")); m.SetVector("_Falls", cocha.GetVector("_Falls")); }
                if (!s.cochaProfile)
                {
                    m.SetFloat("_WaterLevelY", 0.5f);
                    m.SetFloat("_WetHeight", 0.7f);
                    m.SetFloat("_WetDarken", 0.45f);
                    m.SetFloat("_WetSmoothness", 0.75f);
                    m.SetVector("_Rapids", new Vector4(0, 1, 0, 0));
                    m.SetVector("_Falls", new Vector4(0, 1, 0, 0));
                }
                string d = $"{TileRoot}/{s.id}/{s.id}_1K-PNG_";
                m.SetTexture("_BaseMap", Tex(d + "Color.png"));
                m.SetTextureScale("_BaseMap", Vector2.one * s.tiling);
                m.SetTextureOffset("_BaseMap", Vector2.zero);
                m.SetColor("_BaseColor", Hex(s.tint));
                m.SetTexture("_BumpMap", Tex(d + "NormalGL.png"));
                m.SetTexture("_MetallicGlossMap", Tex(d + "MetallicSmoothness.png"));
                m.SetTexture("_RoughnessMap", null);
                m.SetFloat("_PackedSmoothness", 1f);
                m.SetFloat("_NormalStrength", 0.9f);
                m.SetFloat("_DrySmoothness", 0.6f);
                m.SetFloat("_GroundProjection", s.ground ? 1f : 0f);
                m.SetFloat("_StoneOnFlatProps", 0f);
                m.SetFloat("_MossAmount", s.moss);
                m.SetColor("_MossColor", new Color(0.30f, 0.45f, 0.14f));
                EditorUtility.SetDirty(m);
            }
        }

        public static void ConfigureModelImporters()
        {
            var allMats = AssetDatabase.FindAssets("t:Material", new[] { MaterialsRoot })
                .Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(m => m != null).GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());

            foreach (var g in AssetDatabase.FindAssets("t:Model Cap3_", new[] { ModelsRoot }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                var mi = AssetImporter.GetAtPath(p) as ModelImporter;
                if (mi == null) continue;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                mi.importCameras = false; mi.importLights = false;
                mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
                mi.isReadable = true;
                mi.importNormals = ModelImporterNormals.Import;
                mi.importTangents = ModelImporterTangents.CalculateMikk;
                mi.generateSecondaryUV = false;
                mi.meshCompression = ModelImporterMeshCompression.Off;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go != null)
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        foreach (var sm in r.sharedMaterials)
                        {
                            if (sm == null) continue;
                            if (allMats.TryGetValue(sm.name, out var target))
                                mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), sm.name), target);
                            else Debug.LogWarning($"[Cap3ArtPipeline] Sin material para '{sm.name}' en {p}");
                        }
                mi.SaveAndReimport();
            }
        }
    }
}
