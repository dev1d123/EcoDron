using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace EcoDron.EditorTools
{
    /// <summary>
    /// Capítulo 1 (Colegio): importa los modelos de Blender y las texturas ambientCG,
    /// crea los materiales URP/Lit y los enlaza con cada FBX.
    /// Ver Docs/Cap1_Props_Blender.md.
    /// </summary>
    public static class Cap1ArtPipeline
    {
        public const string ModelsRoot = "Assets/_Project/Models/Environment/Scenario_01";
        public const string BakedRoot = "Assets/_Project/Textures/Scenario_01/Baked";
        public const string TileRoot = "Assets/_Project/Textures/Scenario_01/Tileable";
        public const string MaterialsRoot = "Assets/_Project/Materials/Scenario_01";
        public const string ArtSourceRoot = "D:/Dev/EcoDron_ArtSource/AmbientCG";

        private static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

        // ------------------------------------------------------------------
        // Materiales tileables (modo B) referenciados por los FBX
        // ------------------------------------------------------------------
        public struct TileSpec
        {
            public string id; public string tint; public bool cutout; public float smoothness;
            public TileSpec(string id, string tint = "#FFFFFF", bool cutout = false, float smoothness = 1f)
            { this.id = id; this.tint = tint; this.cutout = cutout; this.smoothness = smoothness; }
        }

        private static readonly Dictionary<string, TileSpec> FbxTileMaterials = new Dictionary<string, TileSpec>
        {
            { "MI_Plaster003_Marfil",            new TileSpec("Plaster003", "#EBE6D6") },
            { "MI_PaintedPlaster017_AzulPizarra", new TileSpec("PaintedPlaster017", "#5A7E95") },
            { "MI_PaintedPlaster001_RojoPeru",   new TileSpec("PaintedPlaster001", "#E8D2CC") },
            { "MI_PaintedMetal012_Grafito",      new TileSpec("PaintedMetal012", "#4A525A") },
            { "MI_Wood051_Oscura",               new TileSpec("Wood051") },
            { "MI_Concrete034",                  new TileSpec("Concrete034", "#D8D6D2") },
            { "MI_Concrete047A",                 new TileSpec("Concrete047A") },
            { "MI_Ground048",                    new TileSpec("Ground048") },
            { "MI_Grass004",                     new TileSpec("Grass004") },
            { "MI_Bark012",                      new TileSpec("Bark012") },
            { "MI_Wood049_VerdeTallo",           new TileSpec("Wood049", "#7C9A55") },
            { "MI_Wood049_Mostrador",            new TileSpec("Wood049") },
            { "MI_Plastic010_VerdeSalida",       new TileSpec("Plastic010", "#1E7A46") },
            { "MI_Plastic010_Blanco",            new TileSpec("Plastic010") },
            { "MI_Plastic006_VanoOscuro",        new TileSpec("Plastic006", "#3A3A3A") },
            { "MI_Metal032_Rejas",               new TileSpec("Metal032") },
            { "MI_Fabric036_RojoToldo",          new TileSpec("Fabric036", "#C8102E") },
            { "MI_Fabric036_BlancoToldo",        new TileSpec("Fabric036", "#F4F2EC") },
            { "MI_LeafSet026_Cutout",            new TileSpec("LeafSet026", "#FFFFFF", true) },
            { "MI_Net004A_Cutout",               new TileSpec("Net004A", "#FFFFFF", true) },
        };

        // ambientCG que necesitan mapas derivados (MetallicSmoothness y/o ColorAlpha) desde ArtSource
        private static readonly string[] DerivedIds = { "PaintedMetal012", "Wood049", "Plastic010", "Plastic006", "Metal032", "Fabric036", "LeafSet026", "Net004A" };

        [MenuItem("EcoDron/Capitulo 1/1. Preparar texturas y modelos")]
        public static void PrepareAll()
        {
            GenerateDerivedTextures();
            ConfigureTextureImporters();
            BuildAllMaterials();
            ConfigureModelImporters();
            AssetDatabase.SaveAssets();
            Debug.Log("[Cap1ArtPipeline] Texturas, materiales y modelos del capítulo 1 listos.");
        }

        // ------------------------------------------------------------------
        // 1. Mapas derivados
        // ------------------------------------------------------------------
        public static void GenerateDerivedTextures()
        {
            foreach (var id in DerivedIds)
            {
                string dst = $"{TileRoot}/{id}";
                Directory.CreateDirectory(dst);
                string src = $"{ArtSourceRoot}/{id}";
                string ms = $"{dst}/{id}_1K-PNG_MetallicSmoothness.png";
                string rough = $"{src}/{id}_1K-PNG_Roughness.png";
                string metal = $"{src}/{id}_1K-PNG_Metalness.png";
                if (!File.Exists(ms) && File.Exists(rough))
                {
                    var r = LoadRaw(rough);
                    var m = File.Exists(metal) ? LoadRaw(metal) : null;
                    var outTex = new Texture2D(r.width, r.height, TextureFormat.RGBA32, false, true);
                    var rp = r.GetPixels32(); var mp = m != null ? m.GetPixels32() : null;
                    var op = new Color32[rp.Length];
                    for (int i = 0; i < rp.Length; i++)
                    {
                        byte mv = mp != null ? mp[i].r : (byte)0;
                        op[i] = new Color32(mv, mv, mv, (byte)(255 - rp[i].r));
                    }
                    outTex.SetPixels32(op); outTex.Apply();
                    File.WriteAllBytes(ms, outTex.EncodeToPNG());
                }

                string opacity = $"{src}/{id}_1K-PNG_Opacity.png";
                string color = $"{src}/{id}_1K-PNG_Color.png";
                string colorAlpha = $"{dst}/{id}_1K-PNG_ColorAlpha.png";
                if (!File.Exists(colorAlpha) && File.Exists(opacity) && File.Exists(color))
                {
                    var c = LoadRaw(color); var o = LoadRaw(opacity);
                    var cp = c.GetPixels32(); var opx = o.GetPixels32();
                    for (int i = 0; i < cp.Length; i++) cp[i].a = opx[i].r;
                    var outTex = new Texture2D(c.width, c.height, TextureFormat.RGBA32, false, false);
                    outTex.SetPixels32(cp); outTex.Apply();
                    File.WriteAllBytes(colorAlpha, outTex.EncodeToPNG());
                }
            }
            AssetDatabase.Refresh();
        }

        private static Texture2D LoadRaw(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            t.LoadImage(File.ReadAllBytes(path));
            return t;
        }

        // ------------------------------------------------------------------
        // 2. Importación de texturas
        // ------------------------------------------------------------------
        public static void ConfigureTextureImporters()
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { BakedRoot, TileRoot });
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var g in guids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (ti == null) continue;
                    string n = Path.GetFileNameWithoutExtension(p);
                    bool changed = false;
                    void Set<T>(T current, T wanted, System.Action<T> apply) { if (!EqualityComparer<T>.Default.Equals(current, wanted)) { apply(wanted); changed = true; } }

                    bool isNormal = n.EndsWith("_Normal") || n.EndsWith("_NormalGL");
                    bool isLinear = n.EndsWith("_MetallicSmoothness") || n.EndsWith("_AO") || n.EndsWith("_AmbientOcclusion") || n.EndsWith("_Opacity") || n.EndsWith("_Roughness");
                    bool hasAlpha = n.EndsWith("_ColorAlpha") || n.Contains("Ramillete");

                    Set(ti.textureType, isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default, v => ti.textureType = v);
                    if (!isNormal) Set(ti.sRGBTexture, !isLinear, v => ti.sRGBTexture = v);
                    Set(ti.alphaSource, (hasAlpha || n.EndsWith("_MetallicSmoothness")) ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None, v => ti.alphaSource = v);
                    Set(ti.alphaIsTransparency, hasAlpha, v => ti.alphaIsTransparency = v);
                    Set(ti.maxTextureSize, 1024, v => ti.maxTextureSize = v);
                    Set(ti.anisoLevel, 4, v => ti.anisoLevel = v);
                    Set(ti.mipmapEnabled, true, v => ti.mipmapEnabled = v);
                    Set(ti.textureCompression, TextureImporterCompression.CompressedHQ, v => ti.textureCompression = v);
                    if (hasAlpha) Set(ti.mipMapsPreserveCoverage, true, v => { ti.mipMapsPreserveCoverage = v; ti.alphaTestReferenceValue = 0.5f; });
                    if (changed) ti.SaveAndReimport();
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
        }

        // ------------------------------------------------------------------
        // 3. Materiales
        // ------------------------------------------------------------------
        public static void BuildAllMaterials()
        {
            Directory.CreateDirectory(MaterialsRoot + "/Baked");
            Directory.CreateDirectory(MaterialsRoot + "/Tileable");
            Directory.CreateDirectory(MaterialsRoot + "/Especiales");
            AssetDatabase.Refresh();

            foreach (var dir in Directory.GetDirectories(BakedRoot))
            {
                string name = Path.GetFileName(dir); // Cap1_X
                string baseTex = $"{BakedRoot}/{name}/T_{name}_BaseColor.png";
                if (!File.Exists(baseTex)) continue;
                bool cutout = name.Contains("Ramillete");
                string matName = cutout ? "MI_Ramillete_Ficus_Cutout" : "M_" + name;
                var mat = GetOrCreate($"{MaterialsRoot}/Baked/{matName}.mat");
                SetupLit(mat,
                    Tex(baseTex),
                    Tex($"{BakedRoot}/{name}/T_{name}_Normal.png"),
                    Tex($"{BakedRoot}/{name}/T_{name}_MetallicSmoothness.png"),
                    Tex($"{BakedRoot}/{name}/T_{name}_AO.png"),
                    Color.white, cutout);
                TuneBaked(mat, name);
            }

            foreach (var kv in FbxTileMaterials)
            {
                var mat = GetOrCreate($"{MaterialsRoot}/Tileable/{kv.Key}.mat");
                ApplyTileSpec(mat, kv.Value);
            }

            // Especiales
            var glass = GetOrCreate($"{MaterialsRoot}/Especiales/MI_Vidrio.mat");
            SetupGlass(glass, new Color(0.78f, 0.86f, 0.90f, 0.18f));

            var fluo = GetOrCreate($"{MaterialsRoot}/Especiales/MI_Emisivo_Fluorescente.mat");
            SetupLit(fluo, null, null, null, null, new Color(0.95f, 0.97f, 1f), false);
            SetEmission(fluo, new Color(0.92f, 0.96f, 1f) * 4.0f);

            var ind = GetOrCreate($"{MaterialsRoot}/Especiales/MI_Indicador.mat");
            SetupLit(ind, null, null, null, null, new Color(0.15f, 0.85f, 0.45f), false);
            SetEmission(ind, new Color(0.15f, 0.85f, 0.45f) * 1.5f);

            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Ajustes por prop tras revisar capturas: el AO horneado de Blender es muy fuerte (bordes de isla negros)
        /// y algunas bases quedaron oscuras respecto a la referencia.
        /// </summary>
        public static void TuneBaked(Material mat, string name)
        {
            mat.SetFloat("_OcclusionStrength", 0.55f);
            var ao = mat.GetTexture("_OcclusionMap") as Texture2D;
            if (ao != null && IsBlack(AssetDatabase.GetAssetPath(ao)))
            {   // bake de AO fallido (todo negro): se descarta
                mat.SetTexture("_OcclusionMap", null);
                Keyword(mat, "_OCCLUSIONMAP", false);
            }
            if (name == "Cap1_Puerta_Aula") mat.SetColor("_BaseColor", new Color(1.55f, 1.42f, 1.30f));
            EditorUtility.SetDirty(mat);
        }

        private static bool IsBlack(string path)
        {
            var t = new Texture2D(2, 2);
            t.LoadImage(File.ReadAllBytes(path));
            var px = t.GetPixels32();
            long sum = 0; int n = 0;
            for (int i = 0; i < px.Length; i += 257) { sum += px[i].r; n++; }
            UnityEngine.Object.DestroyImmediate(t);
            return n > 0 && sum / (float)n < 3f;
        }

        public static void ApplyTileSpec(Material mat, TileSpec s)
        {
            string d = $"{TileRoot}/{s.id}/{s.id}_1K-PNG_";
            var baseMap = s.cutout ? Tex(d + "ColorAlpha.png") : Tex(d + "Color.png");
            SetupLit(mat, baseMap, Tex(d + "NormalGL.png"), Tex(d + "MetallicSmoothness.png"), Tex(d + "AmbientOcclusion.png"), Hex(s.tint), s.cutout);
            mat.SetFloat("_Smoothness", s.smoothness);
        }

        public static Material GetOrCreate(string path)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Lit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != Lit) mat.shader = Lit;
            return mat;
        }

        public static void SetupLit(Material m, Texture baseMap, Texture normal, Texture ms, Texture ao, Color tint, bool cutout)
        {
            m.SetTexture("_BaseMap", baseMap);
            m.SetTexture("_MainTex", baseMap);
            m.SetColor("_BaseColor", tint);
            m.SetColor("_Color", tint);

            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", 1f);
            Keyword(m, "_NORMALMAP", normal != null);

            m.SetTexture("_MetallicGlossMap", ms);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", ms != null ? 1f : 0.35f);
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            Keyword(m, "_METALLICSPECGLOSSMAP", ms != null);

            m.SetTexture("_OcclusionMap", ao);
            m.SetFloat("_OcclusionStrength", 1f);
            Keyword(m, "_OCCLUSIONMAP", ao != null);

            m.SetFloat("_Surface", 0f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 1f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.Zero);
            Keyword(m, "_SURFACE_TYPE_TRANSPARENT", false);
            m.SetOverrideTag("RenderType", cutout ? "TransparentCutout" : "Opaque");
            m.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            m.SetFloat("_Cutoff", 0.5f);
            Keyword(m, "_ALPHATEST_ON", cutout);
            m.SetFloat("_Cull", cutout ? (float)CullMode.Off : (float)CullMode.Back);
            m.renderQueue = cutout ? (int)RenderQueue.AlphaTest : -1;
            m.SetFloat("_EnvironmentReflections", 1f);
            m.SetFloat("_SpecularHighlights", 1f);
            Keyword(m, "_EMISSION", false);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            EditorUtility.SetDirty(m);
        }

        public static void SetupGlass(Material m, Color c)
        {
            SetupLit(m, null, null, null, null, c, false);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_Smoothness", 0.96f);
            m.SetFloat("_Metallic", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            Keyword(m, "_SURFACE_TYPE_TRANSPARENT", true);
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
        }

        public static void SetEmission(Material m, Color hdr)
        {
            m.SetColor("_EmissionColor", hdr);
            Keyword(m, "_EMISSION", true);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
        }

        private static void Keyword(Material m, string k, bool on) { if (on) m.EnableKeyword(k); else m.DisableKeyword(k); }

        public static Texture2D Tex(string path) => File.Exists(path) ? AssetDatabase.LoadAssetAtPath<Texture2D>(path) : null;

        public static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

        // ------------------------------------------------------------------
        // 4. Importación de modelos + remapeo de materiales
        // ------------------------------------------------------------------
        public static void ConfigureModelImporters()
        {
            var allMats = AssetDatabase.FindAssets("t:Material", new[] { MaterialsRoot })
                .Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(m => m != null)
                .GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());

            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { ModelsRoot }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                var mi = AssetImporter.GetAtPath(p) as ModelImporter;
                if (mi == null) continue;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                mi.importCameras = false;
                mi.importLights = false;
                mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.None;
                mi.isReadable = true; // necesario para separar submallas en Unity
                mi.importNormals = ModelImporterNormals.Import;
                mi.importTangents = ModelImporterTangents.CalculateMikk;
                mi.generateSecondaryUV = true;
                mi.meshCompression = ModelImporterMeshCompression.Off;

                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go != null)
                {
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        foreach (var sm in r.sharedMaterials)
                        {
                            if (sm == null) continue;
                            string key = sm.name;
                            if (allMats.TryGetValue(key, out var target))
                                mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), key), target);
                            else
                                Debug.LogWarning($"[Cap1ArtPipeline] Sin material para '{key}' en {p}");
                        }
                }
                mi.SaveAndReimport();
            }
        }
    }
}
