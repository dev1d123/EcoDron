using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace EcoDron.EditorTools
{
    /// <summary>
    /// Crea (bajo demanda) prefabs variante de los FBX del capítulo 1 con las correcciones
    /// que no se resolvieron en Blender: vidrio separado y transparente, tubos fluorescentes emisivos.
    /// </summary>
    public static class Cap1PrefabFactory
    {
        public const string PrefabRoot = "Assets/_Project/Prefabs/Scenario_01";
        public const string MeshRoot = "Assets/_Project/Meshes/Scenario_01";

        public static GameObject Get(string group, string name, bool rebuild = false)
        {
            string prefabPath = $"{PrefabRoot}/{group}/{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null && !rebuild) return existing;

            string fbx = $"{Cap1ArtPipeline.ModelsRoot}/{group}/{name}.fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (model == null) { Debug.LogError($"[Cap1PrefabFactory] No existe {fbx}"); return null; }

            Directory.CreateDirectory($"{PrefabRoot}/{group}");
            Directory.CreateDirectory(MeshRoot);
            AssetDatabase.Refresh();

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                if (name.StartsWith("Cap1_Ventana_Escolar"))
                    SplitGlass(inst, name, v => Mathf.Abs(v.z) < 0.0105f);
                else if (name == "Cap1_Puerta_Aula")
                    SplitGlass(inst, name, v => v.y > 3.70f && v.y < 4.66f && v.z > 0.075f && v.z < 0.105f);

                else if (name == "Cap1_Reloj_Pared")
                    SplitGlass(inst, name, v => v.z >= 0.054f); // tapa frontal completa (abanico hasta el bisel) = cristal
                else if (name == "Cap1_Vitrina_Trofeos") // dos hojas corredizas: z 0.463–0.478 y 0.493–0.508
                    SplitGlass(inst, name, v => Mathf.Abs(v.x) < 1.02f && v.y > 1.40f && v.y < 3.12f && v.z > 0.460f && v.z < 0.509f);

                // El pórtico del 1.2 cruza el pasadizo: el pilar +X quedaría entre la cámara 2.5D y el plano de juego.
                if (name == "Cap1_Portico_Salida_Patio")
                    RemoveTriangles(inst, name, v => v.x > 3.5f && v.x < 4.31f && v.y < 8.595f); // pilar +X (x 3.55–4.30, y 0–8.59): con el giro y espejo del dresser queda del lado de la cámara

                // Asta 1.3: la tela horneada salió gris. Se separa y se le da UV plano con la textura generada de la bandera.
                if (name == "Cap1_Asta_Bandera")
                    SplitPlanarUV(inst, name, "Bandera", v => v.x < -0.25f && v.y > 12.95f && v.y < 15.05f,
                                  new Rect(-4.172f, 13.0f, 3.883f, 2.0f), EnsureFlagMaterial());

                // Fachadas lejanas: el vidrio casi transparente deja ver el fondo moteado del vano. Vidrio exterior reflectante.
                if (name.Contains("Pabellon"))
                    foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
                        r.sharedMaterials = r.sharedMaterials.Select(m =>
                            m == null ? m
                            : m.name == "MI_Vidrio" ? EnsureExteriorGlass()
                            // las rejas finas con la pintura descascarada se ven como ruido a distancia
                            : m.name == "MI_PaintedMetal012_Grafito" ? EnsureSmoothGraphite()
                            : m).ToArray();

                if (name == "Cap1_Reloj_Pared")
                    AddClockDial(inst, 0.0412f, 0.243f);

                if (name == "Cap1_Simbolos_Patrios")
                    AddFlagCloth(inst, new Vector3(0f, 0f, 0.0365f), new Vector2(1.88f, 0.96f));

                if (name == "Cap1_Pizarra_Verde")
                    AddChalkboardSurface(inst, new Vector3(0f, 0f, 0.0712f), new Vector2(5.8f, 2.2f));

                if (name == "Cap1_Luminaria_Fluorescente")
                    AddTubes(inst, 2.62f, new[] { -0.10f, 0.10f }, 0.012f);

                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                    r.lightProbeUsage = LightProbeUsage.BlendProbes;
                }

                var prefab = PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
                return prefab;
            }
            finally { Object.DestroyImmediate(inst); }
        }

        public static Material EnsureExteriorGlass()
        {
            var m = Cap1ArtPipeline.GetOrCreate($"{Cap1ArtPipeline.MaterialsRoot}/Especiales/MI_Vidrio_Exterior.mat");
            Cap1ArtPipeline.SetupLit(m, null, null, null, null, new Color(0.20f, 0.27f, 0.32f), false);
            m.SetFloat("_Metallic", 0.35f);
            m.SetFloat("_Smoothness", 0.93f);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material EnsureSmoothGraphite()
        {
            var m = Cap1ArtPipeline.GetOrCreate($"{Cap1ArtPipeline.MaterialsRoot}/Especiales/MI_Metal_Grafito_Liso.mat");
            Cap1ArtPipeline.SetupLit(m, null, null, null, null, Cap1ArtPipeline.Hex("#3C444C"), false);
            m.SetFloat("_Metallic", 0.4f);
            m.SetFloat("_Smoothness", 0.45f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Separa los triángulos del predicado en un hijo con UV plano XY (rect en metros del modelo) y el material dado.</summary>
        private static void SplitPlanarUV(GameObject inst, string name, string childName, System.Func<Vector3, bool> pred, Rect uvRect, Material mat)
        {
            var mf = inst.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            var src = mf.sharedMesh;
            var v = src.vertices;
            var rest = new List<int>[src.subMeshCount];
            var part = new List<int>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                rest[s] = new List<int>();
                var t = src.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    bool p = pred(v[t[i]]) && pred(v[t[i + 1]]) && pred(v[t[i + 2]]);
                    (p ? part : rest[s]).AddRange(new[] { t[i], t[i + 1], t[i + 2] });
                }
            }
            if (part.Count == 0) { Debug.LogWarning($"[Cap1PrefabFactory] {name}: nada que separar"); return; }

            var baseMesh = Object.Instantiate(src); baseMesh.name = name + "_Base";
            for (int s = 0; s < src.subMeshCount; s++) baseMesh.SetTriangles(rest[s], s);
            baseMesh.RecalculateBounds();

            var partMesh = Object.Instantiate(src); partMesh.name = name + "_" + childName;
            partMesh.subMeshCount = 1;
            partMesh.SetTriangles(part, 0);
            var uv = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++)
                uv[i] = new Vector2((v[i].x - uvRect.xMin) / uvRect.width, (v[i].y - uvRect.yMin) / uvRect.height);
            partMesh.uv = uv;
            partMesh.RecalculateBounds();

            mf.sharedMesh = SaveMesh(baseMesh);
            var go = new GameObject(childName);
            go.transform.SetParent(inst.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(partMesh);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void RemoveTriangles(GameObject inst, string name, System.Func<Vector3, bool> remove)
        {
            var mf = inst.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            var mesh = Object.Instantiate(mf.sharedMesh); mesh.name = name + "_Recortado";
            var v = mesh.vertices;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var t = mesh.GetTriangles(s); var keep = new List<int>();
                for (int i = 0; i < t.Length; i += 3)
                    if (!(remove(v[t[i]]) && remove(v[t[i + 1]]) && remove(v[t[i + 2]])))
                        keep.AddRange(new[] { t[i], t[i + 1], t[i + 2] });
                mesh.SetTriangles(keep, s);
            }
            mesh.RecalculateBounds();
            mf.sharedMesh = SaveMesh(mesh);
        }

        private static void SplitGlass(GameObject inst, string name, System.Func<Vector3, bool> isGlassVertex)
        {
            var mf = inst.GetComponent<MeshFilter>();
            var mr = inst.GetComponent<MeshRenderer>();
            if (mf == null || mf.sharedMesh == null) return;
            var src = mf.sharedMesh;
            var v = src.vertices; var t = src.triangles;
            var opaque = new List<int>(); var glass = new List<int>();
            for (int i = 0; i < t.Length; i += 3)
            {
                bool g = isGlassVertex(v[t[i]]) && isGlassVertex(v[t[i + 1]]) && isGlassVertex(v[t[i + 2]]);
                (g ? glass : opaque).AddRange(new[] { t[i], t[i + 1], t[i + 2] });
            }
            if (glass.Count == 0) { Debug.LogWarning($"[Cap1PrefabFactory] {name}: no se encontró vidrio"); return; }

            var opaqueMesh = Object.Instantiate(src); opaqueMesh.name = name + "_Opaco";
            opaqueMesh.SetTriangles(opaque, 0); opaqueMesh.RecalculateBounds();
            var glassMesh = Object.Instantiate(src); glassMesh.name = name + "_Vidrio";
            glassMesh.SetTriangles(glass, 0); glassMesh.RecalculateBounds();
            opaqueMesh = SaveMesh(opaqueMesh); glassMesh = SaveMesh(glassMesh);

            mf.sharedMesh = opaqueMesh;
            var g2 = new GameObject("Vidrio");
            g2.transform.SetParent(inst.transform, false);
            g2.AddComponent<MeshFilter>().sharedMesh = glassMesh;
            var gr = g2.AddComponent<MeshRenderer>();
            gr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{Cap1ArtPipeline.MaterialsRoot}/Especiales/MI_Vidrio.mat");
            gr.shadowCastingMode = ShadowCastingMode.Off;
            Debug.Log($"[Cap1PrefabFactory] {name}: vidrio separado ({glass.Count / 3} triángulos).");
        }

        private static void AddTubes(GameObject inst, float length, float[] zs, float y)
        {
            var cyl = Resources.GetBuiltinResource<Mesh>("New-Cylinder.fbx");
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{Cap1ArtPipeline.MaterialsRoot}/Especiales/MI_Emisivo_Fluorescente.mat");
            for (int i = 0; i < zs.Length; i++)
            {
                var tube = new GameObject($"Tubo_Emisivo_{i + 1}");
                tube.transform.SetParent(inst.transform, false);
                tube.transform.localPosition = new Vector3(0f, y, zs[i]);
                tube.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                tube.transform.localScale = new Vector3(0.052f, length * 0.5f, 0.052f);
                tube.AddComponent<MeshFilter>().sharedMesh = cyl;
                var r = tube.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // ------------------------------------------------------------------
        // Pizarra: superficie verde mate con restos de tiza (compuesta aquí,
        // porque el horneado de Blender quedó gris)
        // ------------------------------------------------------------------
        private const string GeneratedRoot = "Assets/_Project/Textures/Scenario_01/Generated";

        private static void AddChalkboardSurface(GameObject inst, Vector3 localPos, Vector2 size)
        {
            var mat = EnsureChalkboardMaterial(size);
            var quad = new GameObject("Superficie_Pizarra");
            quad.transform.SetParent(inst.transform, false);
            quad.transform.localPosition = localPos;
            quad.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // la cara visible del Quad mira a -Z local; el frente del modelo es +Z
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            quad.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var r = quad.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Material EnsureChalkboardMaterial(Vector2 size)
        {
            Directory.CreateDirectory(GeneratedRoot);
            string colorPath = $"{GeneratedRoot}/T_Cap1_Pizarra_BaseColor.png";
            string msPath = $"{GeneratedRoot}/T_Cap1_Pizarra_MetallicSmoothness.png";
            if (!File.Exists(colorPath) || !File.Exists(msPath))
            {
                string src = Cap1ArtPipeline.ArtSourceRoot;
                var smear = Load($"{src}/Smear008/Smear008_1K-PNG_Roughness.png");
                var grain = Load($"{src}/Plaster001/Plaster001_1K-PNG_Color.png");
                int w = smear.width, h = smear.height;
                var sp = smear.GetPixels(); var gp = grain.GetPixels();
                var col = new Color[w * h]; var ms = new Color[w * h];
                Color board = new Color(0.135f, 0.205f, 0.170f);
                Color chalk = new Color(0.74f, 0.77f, 0.75f);
                for (int i = 0; i < col.Length; i++)
                {
                    float dust = Mathf.Clamp01((sp[i].r - 0.30f) / 0.35f);
                    float speck = sp[i].r > 0.66f ? 0.25f : 0f;
                    float g = (gp[i].grayscale - 0.75f) * 0.12f;
                    Color c = Color.Lerp(board, chalk, dust * 0.13f + speck * 0.18f);
                    col[i] = new Color(Mathf.Clamp01(c.r + g), Mathf.Clamp01(c.g + g), Mathf.Clamp01(c.b + g), 1f);
                    float smooth = Mathf.Lerp(0.22f, 0.08f, dust);
                    ms[i] = new Color(0f, 0f, 0f, smooth);
                }
                Save(col, w, h, colorPath, false);
                Save(ms, w, h, msPath, true);
                AssetDatabase.Refresh();
                var ci = (TextureImporter)AssetImporter.GetAtPath(colorPath); ci.sRGBTexture = true; ci.maxTextureSize = 1024; ci.SaveAndReimport();
                var mi = (TextureImporter)AssetImporter.GetAtPath(msPath); mi.sRGBTexture = false; mi.alphaSource = TextureImporterAlphaSource.FromInput; mi.SaveAndReimport();
            }

            var mat = Cap1ArtPipeline.GetOrCreate($"{Cap1ArtPipeline.MaterialsRoot}/Especiales/MT_Cap1_Pizarra_Superficie.mat");
            Cap1ArtPipeline.SetupLit(mat,
                AssetDatabase.LoadAssetAtPath<Texture2D>(colorPath),
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cap1ArtPipeline.TileRoot}/Plaster001/Plaster001_1K-PNG_NormalGL.png"),
                AssetDatabase.LoadAssetAtPath<Texture2D>(msPath),
                null, Color.white, false);
            mat.SetFloat("_BumpScale", 0.15f);
            mat.SetTextureScale("_BaseMap", new Vector2(size.x / size.y * 0.6f, 0.6f));
            return mat;
        }

        // ------------------------------------------------------------------
        // Bandera del Perú: tela nítida (rojo-blanco-rojo) con ondas y trama Fabric036
        // ------------------------------------------------------------------
        public static Material EnsureFlagMaterial()
        {
            Directory.CreateDirectory(GeneratedRoot);
            string path = $"{GeneratedRoot}/T_Cap1_Bandera_Peru.png";
            if (!File.Exists(path))
            {
                var weave = Load($"{Cap1ArtPipeline.ArtSourceRoot}/Fabric036/Fabric036_1K-PNG_Color.png");
                int W = 1024, H = 512;
                var px = new Color[W * H];
                Color red = new Color(0.78f, 0.06f, 0.14f), white = new Color(0.95f, 0.94f, 0.91f);
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float u = x / (float)W, v = y / (float)H;
                        Color c = (u < 1f / 3f || u >= 2f / 3f) ? red : white;
                        float wave = 1f + 0.07f * Mathf.Sin((u * 3.2f + v * 0.6f) * Mathf.PI * 2f) + 0.03f * Mathf.Sin((u * 9f - v * 1.3f) * Mathf.PI * 2f);
                        float g = weave.GetPixel((x * 2) % weave.width, (y * 2) % weave.height).grayscale;
                        float detail = 0.92f + 0.16f * g;
                        c *= wave * detail; c.a = 1f;
                        px[y * W + x] = c;
                    }
                Save(px, W, H, path, false);
                AssetDatabase.Refresh();
            }
            var mat = Cap1ArtPipeline.GetOrCreate($"{Cap1ArtPipeline.MaterialsRoot}/Especiales/MT_Cap1_Bandera_Peru.mat");
            Cap1ArtPipeline.SetupLit(mat, AssetDatabase.LoadAssetAtPath<Texture2D>(path),
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cap1ArtPipeline.TileRoot}/Fabric036/Fabric036_1K-PNG_NormalGL.png"),
                null, null, Color.white, false);
            mat.SetFloat("_Smoothness", 0.18f);
            mat.SetFloat("_BumpScale", 0.6f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            return mat;
        }

        private static void AddFlagCloth(GameObject inst, Vector3 localPos, Vector2 size)
        {
            var q = new GameObject("Tela_Bandera");
            q.transform.SetParent(inst.transform, false);
            q.transform.localPosition = localPos;
            q.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            q.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var r = q.AddComponent<MeshRenderer>(); r.sharedMaterial = EnsureFlagMaterial(); r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------
        // Reloj: esfera con marcas horarias (el horneado salió en blanco liso)
        // ------------------------------------------------------------------
        private static void AddClockDial(GameObject inst, float z, float radius)
        {
            string path = $"{GeneratedRoot}/T_Cap1_Reloj_Esfera.png";
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(GeneratedRoot);
                const int S = 512; float c = (S - 1) * 0.5f;
                var px = new Color[S * S];
                Color paper = new Color(0.95f, 0.94f, 0.91f, 1f), ink = new Color(0.10f, 0.10f, 0.11f, 1f), red = new Color(0.70f, 0.10f, 0.12f, 1f);
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float dx = x - c, dy = y - c, r = Mathf.Sqrt(dx * dx + dy * dy) / c;
                        Color col = paper;
                        if (r > 1f) { px[y * S + x] = new Color(0, 0, 0, 0); continue; }
                        col *= 1f - 0.06f * r * r; col.a = 1f;
                        float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg; if (ang < 0) ang += 360f;
                        float minuteFrac = Mathf.Abs(Mathf.DeltaAngle(ang, Mathf.Round(ang / 6f) * 6f));
                        float hourFrac = Mathf.Abs(Mathf.DeltaAngle(ang, Mathf.Round(ang / 30f) * 30f));
                        bool hourTick = r > 0.74f && r < 0.90f && hourFrac * Mathf.Deg2Rad * r * c < 5.5f;
                        bool minTick = r > 0.84f && r < 0.90f && minuteFrac * Mathf.Deg2Rad * r * c < 1.6f;
                        bool ring = r > 0.93f && r < 0.95f;
                        if (hourTick || minTick || ring) col = ink;
                        if (r > 0.50f && r < 0.56f && Mathf.Abs(Mathf.DeltaAngle(ang, 270f)) < 4f) col = red; // marca de marca genérica
                        px[y * S + x] = col;
                    }
                Save(px, S, S, path, false);
                AssetDatabase.Refresh();
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = true; ti.SaveAndReimport();
            }
            var mat = Cap1ArtPipeline.GetOrCreate($"{Cap1ArtPipeline.MaterialsRoot}/Especiales/MT_Cap1_Reloj_Esfera.mat");
            Cap1ArtPipeline.SetupLit(mat, AssetDatabase.LoadAssetAtPath<Texture2D>(path), null, null, null, Color.white, true);
            mat.SetFloat("_Smoothness", 0.25f);

            var q = new GameObject("Esfera_Marcas");
            q.transform.SetParent(inst.transform, false);
            q.transform.localPosition = new Vector3(0f, 0f, z);
            q.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            q.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
            q.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var rr = q.AddComponent<MeshRenderer>(); rr.sharedMaterial = mat; rr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static Texture2D Load(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            t.LoadImage(File.ReadAllBytes(path));
            return t;
        }

        private static void Save(Color[] px, int w, int h, string path, bool linear)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, linear);
            t.SetPixels(px); t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
        }

        private static Mesh SaveMesh(Mesh m)
        {
            string p = $"{MeshRoot}/{m.name}.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (old != null)
            {   // CopySerialized no refresca el buffer de GPU de una malla ya cargada: se copia con la API de Mesh.
                old.Clear();
                old.indexFormat = m.indexFormat;
                old.vertices = m.vertices; old.normals = m.normals; old.tangents = m.tangents;
                old.uv = m.uv; old.uv2 = m.uv2; old.colors = m.colors;
                old.subMeshCount = m.subMeshCount;
                for (int s = 0; s < m.subMeshCount; s++) old.SetTriangles(m.GetTriangles(s), s);
                old.RecalculateBounds();
                EditorUtility.SetDirty(old);
                Object.DestroyImmediate(m);
                return old;
            }
            AssetDatabase.CreateAsset(m, p);
            return m;
        }
    }
}
