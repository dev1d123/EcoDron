using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static EcoDron.EditorTools.Cap1ArtPipeline;

namespace EcoDron.EditorTools
{
    /// <summary>
    /// Capítulo 2 (Jardines): texturas ambientCG, materiales URP/Lit y remapeo de los FBX Cap2_*.
    /// Ver Docs/Cap2_Props_Blender.md.
    /// </summary>
    public static class Cap2ArtPipeline
    {
        public const string ModelsRoot = "Assets/_Project/Models/Environment/Scenario_02";
        public const string BakedRoot = "Assets/_Project/Textures/Scenario_02/Baked";
        public const string TileRoot = "Assets/_Project/Textures/Scenario_02/Tileable";
        public const string MaterialsRoot = "Assets/_Project/Materials/Scenario_02/Cap2";

        private static readonly Dictionary<string, TileSpec> FbxTileMaterials = new Dictionary<string, TileSpec>
        {
            { "MI_Bark004",            new TileSpec("Bark004") },
            { "MI_Bark007",            new TileSpec("Bark007") },
            { "MI_Bark012",            new TileSpec("Bark012") },
            { "MI_Bark013",            new TileSpec("Bark013") },
            { "MI_Bark014",            new TileSpec("Bark014") },
            { "MI_Bark016",            new TileSpec("Bark016") },
            { "MI_Ground054",          new TileSpec("Ground054") },
            { "MI_LeafSet010_Cutout",  new TileSpec("LeafSet010", "#C9DDB0", true) },
            { "MI_LeafSet026_Cutout",  new TileSpec("LeafSet026", "#FFFFFF", true) },
            { "MI_Foliage007_Cutout",  new TileSpec("Foliage007", "#E4EFD2", true) },
            { "MI_Pasto_Cutout",       new TileSpec("Foliage005", "#FFFFFF", true) },
            { "MI_Helecho_Cutout",     new TileSpec("LeafSet019", "#D8F0B8", true) },
        };

        // Mapas que se generan/copian desde ArtSource (ColorAlpha, MetallicSmoothness...)
        private static readonly string[] SourceIds = { "LeafSet010", "LeafSet026", "Foliage005", "Foliage007", "LeafSet019",
            "Bark004", "Bark007", "Bark012", "Bark013", "Bark014", "Bark016", "Ground054" };

        [MenuItem("EcoDron/Capitulo 2/1. Preparar texturas, materiales y modelos")]
        public static void PrepareAll()
        {
            EnsureSourceMaps();
            ConfigureTextureImporters();
            BuildAllMaterials();
            ConfigureModelImporters();
            AssetDatabase.SaveAssets();
            Debug.Log("[Cap2ArtPipeline] Texturas, materiales y modelos del capítulo 2 listos.");
        }

        public static void EnsureSourceMaps() => EnsureSourceMaps(TileRoot, SourceIds);

        internal static void EnsureSourceMaps(string tileRoot, IEnumerable<string> ids)
        {
            foreach (var id in ids)
            {
                string dst = $"{tileRoot}/{id}";
                string src = $"{ArtSourceRoot}/{id}";
                Directory.CreateDirectory(dst);
                foreach (var map in new[] { "Color", "NormalGL", "AmbientOcclusion", "Opacity" })
                {
                    string s = $"{src}/{id}_1K-PNG_{map}.png", d = $"{dst}/{id}_1K-PNG_{map}.png";
                    if (!File.Exists(d) && File.Exists(s)) File.Copy(s, d);
                }
                string ms = $"{dst}/{id}_1K-PNG_MetallicSmoothness.png";
                string rough = $"{src}/{id}_1K-PNG_Roughness.png";
                string metal = $"{src}/{id}_1K-PNG_Metalness.png";
                if (!File.Exists(ms) && File.Exists(rough))
                {
                    var r = LoadRaw(rough); var m = File.Exists(metal) ? LoadRaw(metal) : null;
                    var rp = r.GetPixels32(); var mp = m != null ? m.GetPixels32() : null;
                    var op = new Color32[rp.Length];
                    for (int i = 0; i < rp.Length; i++) { byte mv = mp != null ? mp[i].r : (byte)0; op[i] = new Color32(mv, mv, mv, (byte)(255 - rp[i].r)); }
                    var t = new Texture2D(r.width, r.height, TextureFormat.RGBA32, false, true);
                    t.SetPixels32(op); t.Apply(); File.WriteAllBytes(ms, t.EncodeToPNG());
                }
                string colorAlpha = $"{dst}/{id}_1K-PNG_ColorAlpha.png";
                string opacity = $"{src}/{id}_1K-PNG_Opacity.png", color = $"{src}/{id}_1K-PNG_Color.png";
                if (!File.Exists(colorAlpha) && File.Exists(opacity) && File.Exists(color))
                {
                    var c = LoadRaw(color); var o = LoadRaw(opacity);
                    var cp = c.GetPixels32(); var opx = o.GetPixels32();
                    Dilate(cp, opx, c.width, c.height, 12);
                    for (int i = 0; i < cp.Length; i++) cp[i].a = opx[i].r;
                    var t = new Texture2D(c.width, c.height, TextureFormat.RGBA32, false, false);
                    t.SetPixels32(cp); t.Apply(); File.WriteAllBytes(colorAlpha, t.EncodeToPNG());
                }
            }
            AssetDatabase.Refresh();
        }

        /// <summary>Extiende el color de las hojas hacia el fondo para evitar halos blancos/negros en los mips.</summary>
        internal static void Dilate(Color32[] col, Color32[] opa, int w, int h, int passes)
        {
            var known = new bool[col.Length];
            for (int i = 0; i < col.Length; i++) known[i] = opa[i].r > 127;
            for (int p = 0; p < passes; p++)
            {
                var next = (bool[])known.Clone();
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x; if (known[i]) continue;
                        int r = 0, g = 0, b = 0, n = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int xx = x + dx, yy = y + dy;
                                if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                                int j = yy * w + xx; if (!known[j]) continue;
                                r += col[j].r; g += col[j].g; b += col[j].b; n++;
                            }
                        if (n > 0) { col[i] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 255); next[i] = true; }
                    }
                known = next;
            }
        }

        internal static Texture2D LoadRaw(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            t.LoadImage(File.ReadAllBytes(path));
            return t;
        }

        public static void ConfigureTextureImporters() => ConfigureTextureImporters(BakedRoot, TileRoot);

        internal static void ConfigureTextureImporters(params string[] roots)
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", roots);
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var g in guids)
                {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (ti == null) continue;
                    string n = Path.GetFileNameWithoutExtension(p);
                    bool isNormal = n.EndsWith("_Normal") || n.EndsWith("_NormalGL");
                    bool isLinear = n.EndsWith("_MetallicSmoothness") || n.EndsWith("_AO") || n.EndsWith("_AmbientOcclusion") || n.EndsWith("_Opacity") || n.EndsWith("_Roughness");
                    bool hasAlpha = n.EndsWith("_ColorAlpha") || (n.Contains("Ramillete") && n.EndsWith("_BaseColor"));
                    ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    if (!isNormal) ti.sRGBTexture = !isLinear;
                    ti.alphaSource = (hasAlpha || n.EndsWith("_MetallicSmoothness")) ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                    ti.alphaIsTransparency = hasAlpha;
                    ti.maxTextureSize = 1024;
                    ti.anisoLevel = 4;
                    ti.mipmapEnabled = true;
                    ti.textureCompression = TextureImporterCompression.CompressedHQ;
                    if (hasAlpha) { ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.5f; }
                    ti.SaveAndReimport();
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
        }

        public static void BuildAllMaterials()
        {
            foreach (var sub in new[] { "Baked", "Tileable", "Especiales" }) Directory.CreateDirectory($"{MaterialsRoot}/{sub}");
            AssetDatabase.Refresh();

            foreach (var dir in Directory.GetDirectories(BakedRoot))
            {
                string name = Path.GetFileName(dir);
                string baseTex = $"{BakedRoot}/{name}/T_{name}_BaseColor.png";
                if (!File.Exists(baseTex)) continue;
                bool leaves = name.StartsWith("Cap2_Ramillete_");
                string matName = leaves ? $"MI_Ramillete_{name.Substring("Cap2_Ramillete_".Length)}_Cutout" : "M_" + name;
                var mat = GetOrCreate($"{MaterialsRoot}/Baked/{matName}.mat");
                SetupLit(mat, Tex(baseTex), Tex($"{BakedRoot}/{name}/T_{name}_Normal.png"),
                    Tex($"{BakedRoot}/{name}/T_{name}_MetallicSmoothness.png"), Tex($"{BakedRoot}/{name}/T_{name}_AO.png"),
                    Color.white, leaves);
                TuneBaked(mat, name);
                if (leaves) LeafLook(mat);
                if (name == "Cap2_Ramillete_Pino") mat.SetColor("_BaseColor", new Color(1.55f, 1.65f, 1.45f)); // el atlas horneado salió casi negro
            }

            foreach (var kv in FbxTileMaterials)
            {
                var mat = GetOrCreate($"{MaterialsRoot}/Tileable/{kv.Key}.mat");
                var s = kv.Value;
                string d = $"{TileRoot}/{s.id}/{s.id}_1K-PNG_";
                var baseMap = s.cutout ? Tex(d + "ColorAlpha.png") : Tex(d + "Color.png");
                SetupLit(mat, baseMap, Tex(d + "NormalGL.png"), Tex(d + "MetallicSmoothness.png"), Tex(d + "AmbientOcclusion.png"), Hex(s.tint), s.cutout);
                if (s.cutout) LeafLook(mat);
                mat.SetFloat("_OcclusionStrength", 0.7f);
            }

            string e = $"{MaterialsRoot}/Especiales";
            SetupGlass(GetOrCreate($"{e}/MI_Vidrio.mat"), new Color(0.80f, 0.86f, 0.84f, 0.22f));

            var farol = GetOrCreate($"{e}/MI_Emisivo_Farol.mat");
            SetupLit(farol, null, null, null, null, Hex("#FFE2B8"), false);
            SetEmission(farol, Hex("#FFC27A") * 3.0f);

            var ind = GetOrCreate($"{e}/MI_Indicador.mat");
            SetupLit(ind, null, null, null, null, new Color(0.95f, 0.72f, 0.15f), false);
            SetEmission(ind, new Color(0.95f, 0.72f, 0.15f) * 1.5f);

            var col = GetOrCreate($"{e}/MI_Collider.mat");
            SetupLit(col, null, null, null, null, new Color(1f, 0f, 1f), false);

            foreach (var c in new[] { ("Cian", "#3FE0FF"), ("Ambar", "#FFB040"), ("Violeta", "#A060FF") })
            {
                var m = GetOrCreate($"{e}/MI_Cristal_{c.Item1}.mat");
                var color = Hex(c.Item2);
                SetupGlass(m, new Color(color.r, color.g, color.b, 0.82f));
                m.SetFloat("_Smoothness", 0.92f);
                SetEmission(m, color * 0.9f); // más alto satura a blanco con el bloom
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Hojas: mate (sin reflejos del cielo), sin brillo especular y AO suave.</summary>
        internal static void LeafLook(Material mat)
        {
            mat.SetFloat("_Cutoff", 0.45f);
            mat.SetFloat("_Smoothness", 0.22f);
            mat.SetFloat("_EnvironmentReflections", 0f);
            mat.SetFloat("_SpecularHighlights", 0f);
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.SetFloat("_OcclusionStrength", 0.5f);
            EditorUtility.SetDirty(mat);
        }

        public static void ConfigureModelImporters()
        {
            var allMats = AssetDatabase.FindAssets("t:Material", new[] { MaterialsRoot })
                .Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(m => m != null).GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.First());

            foreach (var g in AssetDatabase.FindAssets("t:Model Cap2_", new[] { ModelsRoot }))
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
                            else Debug.LogWarning($"[Cap2ArtPipeline] Sin material para '{sm.name}' en {p}");
                        }
                mi.SaveAndReimport();
            }
        }
    }

    /// <summary>
    /// Corrige un defecto de exportación de Blender en los FBX Cap2_* y Cap3_*: los hijos de un Empty llegan con
    /// una rotación extra de 90° en X y la posición permutada (y,z). Las mallas ya están en Y-arriba.
    /// </summary>
    public class Cap2ModelPostprocessor : AssetPostprocessor
    {
        private void OnPostprocessModel(GameObject root)
        {
            string path = assetPath.Replace('\\', '/'), file = Path.GetFileName(assetPath);
            bool cap2 = path.Contains("/Scenario_02/") && file.StartsWith("Cap2_");
            bool cap3 = path.Contains("/Scenario_03/") && file.StartsWith("Cap3_");
            if (!cap2 && !cap3) return;
            var bad = Quaternion.Euler(90f, 0f, 0f);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == root.transform || Quaternion.Angle(t.localRotation, bad) > 0.5f) continue;
                float h = root.transform.InverseTransformPoint(t.parent.position).y;
                var p = t.localPosition;
                t.localRotation = Quaternion.identity;
                t.localPosition = new Vector3(p.x, p.z - h, p.y + h);
            }
        }
    }
}
