using System.Collections.Generic;
using System.IO;
using EcoDron.Core;
using EcoDron.Data;
using EcoDron.Drone;
using EcoDron.Gameplay;
using EcoDron.Gameplay.Scenario02;
using EcoDron.Interaction;
using EcoDron.UI.Common;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoDron.EditorTools
{
    /// <summary>
    /// Builds Scenario 2 Level 2 (Level_2_2.unity - "La Arboleda Frondosa") with colored Low Poly
    /// placeholder prefabs structured for easy final-model replacement (Parent -> Visual_Placeholder),
    /// elevated slalom tree layout, progressive forest darkening + drone flashlight, and full HUD.
    /// </summary>
    public static class Scenario2Level2Builder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Scenarios/Scenario_02_Jardines/Level_2_2.unity";
        private const string LevelAssetPath = "Assets/_Project/Data/Levels/Level_2_2.asset";
        private const string CampaignDbPath = "Assets/_Project/Data/CampaignDatabase.asset";
        private const string TerrainAssetPath = "Assets/_Project/Scenes/Scenarios/Scenario_02_Jardines/Terrain_Level_2_2.asset";
        private const string MeshFolder = "Assets/_Project/Meshes/Scenario_02_LowPoly";
        private const string MatFolder = "Assets/_Project/Materials/Scenario_02_LowPoly";
        private const string PrefabFolder = "Assets/_Project/Prefabs/Objects/Scenery_2_LowPoly";

        private const string DroneFbxPath = "Assets/_Project/Models/Dron/EcoDron.fbx";
        private const string BinPrefabPath = "Assets/_Project/Prefabs/Objects/Scenery_2/Prop_TachoParque.prefab";

        private static readonly string[] WastePrefabPaths =
        {
            "Assets/_Project/Prefabs/Waste/Trash_BolsaBasura.prefab",
            "Assets/_Project/Prefabs/Waste/Trash_Botella.prefab",
            "Assets/_Project/Prefabs/Waste/Trash_CajaCarton.prefab",
            "Assets/_Project/Prefabs/Waste/Trash_Lata.prefab"
        };

        private static readonly Color32 SlateTextColor = new Color32(18, 42, 54, 255);

        private struct LowPolyPalette
        {
            public Material barkWarm;
            public Material barkDark;
            public Material canopyForest;
            public Material canopyMoss;
            public Material canopyEmerald;
            public Material canopyHighlight;
            public Material bushGreen;
            public Material rockSlate;
            public Material ironDark;
            public Material lampGlow;
            public Material binBeacon;
            public Material flashlightLens;
        }

        private struct LowPolyMeshes
        {
            public Mesh icosphere;
            public Mesh rock;
            public Mesh trunk;
            public Mesh branch;
            public Mesh lanternGlass;
        }

        private struct LowPolyPrefabs
        {
            public GameObject treeSlenderA;
            public GameObject treeBroadB;
            public GameObject treeYoungC;
            public GameObject fallenLog;
            public GameObject bush;
            public GameObject rock;
            public GameObject lamp;
        }

        [MenuItem("EcoDron/11. Build Scenario 2-2 LowPoly Dark Forest", false, 26)]
        public static void BuildLevel2Scene()
        {
            EnsureFolder(MeshFolder);
            EnsureFolder(MatFolder);
            EnsureFolder(PrefabFolder);

            LowPolyPalette mats = CreateMaterials();
            LowPolyMeshes meshes = CreateFacetedMeshes();
            LowPolyPrefabs prefabs = CreateReplaceablePrefabs(meshes, mats);
            AssetDatabase.SaveAssets();

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            CleanupExistingBuildObjects(scene);

            // 1. Lighting & Skybox (keep fog OFF to prevent URP shader variant spikes on 8GB machines)
            Light sun = ConfigureAtmosphereAndSun();

            // 2. Terrain (dedicated TerrainData asset — never touches Level_2_1 New Terrain.asset)
            Terrain terrain = CreateOrUpdateTerrain();

            // 3. Parent containers
            Transform envRoot = new GameObject("Entorno_Arboleda").transform;
            Transform playableTreesRoot = new GameObject("Arboles_Jugables").transform;
            playableTreesRoot.SetParent(envRoot, false);
            Transform perimeterTreesRoot = new GameObject("Arboles_Perimetro").transform;
            perimeterTreesRoot.SetParent(envRoot, false);
            Transform propsRoot = new GameObject("Props_Bosque").transform;
            propsRoot.SetParent(envRoot, false);
            Transform wasteRoot = new GameObject("Basura_Bosque").transform;
            wasteRoot.SetParent(null, false);

            Vector3 spawnGround = SampleTerrainPoint(terrain, 0f, -3f);
            Vector3 binGround = SampleTerrainPoint(terrain, -2.5f, 26.5f);

            // 4. Populate organic slalom woodland (no fake center highway)
            PopulatePlayableForest(terrain, prefabs, playableTreesRoot, spawnGround, binGround);
            PopulatePerimeterForest(terrain, prefabs, perimeterTreesRoot);
            PopulateForestPropsAndLamps(terrain, prefabs, propsRoot, spawnGround, binGround);

            // 5. Place Trash Bin clearing + 10 Waste items
            TrashBinZone binZone = PlaceTrashBin(binGround, mats);
            PlaceTenWasteItems(terrain, wasteRoot);

            // 6. Invisible play-area boundaries + ceiling
            BuildPlayAreaBoundaries();

            // 7. EcoDron 3D + Spotlight Flashlight + Altimeter
            GameObject drone = ConfigureOrSpawnEcoDron(scene, spawnGround + new Vector3(0f, 2.75f, 0f), mats, out Light flashlight);

            // 8. Elevated Camera Director + Spatial Transition Zones + Tree Canopy Occlusion
            ConfigureForestCamera(drone.transform);

            // 9. Session + HUD + Objective (10 items) + Darkening Controller
            LevelSessionController sessionCtrl = ConfigureLevelSession(scene);
            BuildForestHudAndControllers(sun, flashlight, binZone, sessionCtrl);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Scenario2Level2Builder] Level_2_2.unity construida con prefabs Low Poly listos para reemplazo, 10 residuos, oclusión de copas y oscurecimiento progresivo.");
        }

        public static void BuildAndVerifyBatchmode()
        {
            BuildLevel2Scene();

            string artifactDir = @"C:\Users\Julio\.gemini\antigravity\brain\c98a9a70-34ce-4f0e-b45c-74e6479a0c63";
            Directory.CreateDirectory(artifactDir);

            Camera cam = Camera.main;
            ParkDarkeningController dark = Object.FindAnyObjectByType<ParkDarkeningController>();
            TrashBinZone[] bins = Object.FindObjectsByType<TrashBinZone>();
            GrabbableObject[] waste = Object.FindObjectsByType<GrabbableObject>();
            TreeCanopyFadeTarget[] trees = Object.FindObjectsByType<TreeCanopyFadeTarget>();
            Terrain terrain = Object.FindAnyObjectByType<Terrain>();

            Debug.Log($"[VERIFY_2_2] Trees={trees.Length}, Waste={waste.Length}, Bins={bins.Length}, Terrain={(terrain != null)}, DarkCtrl={(dark != null)}, MainCam={(cam != null)}");

            if (cam != null)
            {
                bool prevAsync = ShaderUtil.allowAsyncCompilation;
                ShaderUtil.allowAsyncCompilation = false;
                try
                {
                    RenderCameraToPng(cam, Path.Combine(artifactDir, "level_2_2_day.png"), 1024, 576);

                    // Preview night lighting + drone flashlight cleanly without modifying saved scene
                    Light sun = RenderSettings.sun;
                    Color origSunColor = sun != null ? sun.color : Color.white;
                    float origSunIntensity = sun != null ? sun.intensity : 1.25f;
                    float origAmbient = RenderSettings.ambientIntensity;
                    Vector3 origCamPos = cam.transform.position;
                    Quaternion origCamRot = cam.transform.rotation;

                    GameObject drone = GameObject.Find("EcoDron");
                    Light flash = drone != null ? drone.GetComponentInChildren<Light>(true) : null;
                    float origFlash = flash != null ? flash.intensity : 2.5f;

                    if (sun != null) { sun.color = new Color(0.22f, 0.30f, 0.54f, 1f); sun.intensity = 0.09f; }
                    RenderSettings.ambientIntensity = 0.16f;
                    if (flash != null) { flash.enabled = true; flash.intensity = 42f; }

                    RenderCameraToPng(cam, Path.Combine(artifactDir, "level_2_2_night.png"), 1024, 576);

                    // Preview dusk view framed on the lit Trash Bin clearing
                    if (sun != null) { sun.color = new Color(0.95f, 0.56f, 0.34f, 1f); sun.intensity = 0.42f; }
                    RenderSettings.ambientIntensity = 0.42f;
                    if (bins.Length > 0 && bins[0] != null)
                    {
                        Vector3 binPos = bins[0].transform.position;
                        cam.transform.position = binPos + new Vector3(2.8f, 12.2f, -9.8f);
                        cam.transform.rotation = Quaternion.Euler(51f, -12f, 0f);
                        RenderCameraToPng(cam, Path.Combine(artifactDir, "level_2_2_bin_dusk.png"), 1024, 576);
                    }

                    // Restore scene state
                    cam.transform.position = origCamPos;
                    cam.transform.rotation = origCamRot;
                    if (sun != null) { sun.color = origSunColor; sun.intensity = origSunIntensity; }
                    RenderSettings.ambientIntensity = origAmbient;
                    if (flash != null) flash.intensity = origFlash;
                }
                finally
                {
                    ShaderUtil.allowAsyncCompilation = prevAsync;
                }
            }
        }

        private static void RenderCameraToPng(Camera cam, string filePath, int width, int height)
        {
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevActive = RenderTexture.active;
            RenderTexture prevTarget = cam.targetTexture;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(filePath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        // =====================================================================
        // 1. MATERIALS (Lean URP Lit — no extra keyword bloat)
        // =====================================================================
        private static LowPolyPalette CreateMaterials()
        {
            return new LowPolyPalette
            {
                barkWarm = GetOrCreateLitMaterial("M_LP_Corteza_Calida", new Color(0.43f, 0.28f, 0.17f), 0.12f),
                barkDark = GetOrCreateLitMaterial("M_LP_Corteza_Oscura", new Color(0.30f, 0.19f, 0.12f), 0.10f),
                canopyForest = GetOrCreateLitMaterial("M_LP_Copa_Bosque", new Color(0.18f, 0.37f, 0.20f), 0.14f),
                canopyMoss = GetOrCreateLitMaterial("M_LP_Copa_Musgo", new Color(0.26f, 0.48f, 0.22f), 0.14f),
                canopyEmerald = GetOrCreateLitMaterial("M_LP_Copa_Esmeralda", new Color(0.14f, 0.31f, 0.19f), 0.16f),
                canopyHighlight = GetOrCreateLitMaterial("M_LP_Copa_Brote", new Color(0.36f, 0.58f, 0.25f), 0.16f),
                bushGreen = GetOrCreateLitMaterial("M_LP_Arbusto", new Color(0.21f, 0.42f, 0.19f), 0.15f),
                rockSlate = GetOrCreateLitMaterial("M_LP_Roca_Musgo", new Color(0.36f, 0.40f, 0.42f), 0.18f),
                ironDark = GetOrCreateLitMaterial("M_LP_Farol_Hierro", new Color(0.14f, 0.16f, 0.18f), 0.55f),
                lampGlow = GetOrCreateEmissiveMaterial("M_LP_Farol_Brillo", new Color(1.00f, 0.85f, 0.48f), new Color(1.00f, 0.78f, 0.35f) * 2.1f, 0.8f),
                binBeacon = GetOrCreateEmissiveMaterial("M_LP_Tacho_Beacon", new Color(0.95f, 0.72f, 0.15f), new Color(0.95f, 0.72f, 0.15f) * 1.4f, 0.7f),
                flashlightLens = GetOrCreateEmissiveMaterial("M_LP_Linterna_Aro", new Color(0.84f, 0.95f, 1.00f), new Color(0.82f, 0.94f, 1.00f) * 1.8f, 0.85f)
            };
        }

        private static Material GetOrCreateLitMaterial(string name, Color baseColor, float smoothness)
        {
            string path = $"{MatFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = lit;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateEmissiveMaterial(string name, Color baseColor, Color emissionColor, float smoothness)
        {
            Material mat = GetOrCreateLitMaterial(name, baseColor, smoothness);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =====================================================================
        // 2. FACETED LOW POLY MESH ASSETS
        // =====================================================================
        private static LowPolyMeshes CreateFacetedMeshes()
        {
            return new LowPolyMeshes
            {
                icosphere = CreateOrUpdateMeshAsset("Mesh_LP_Icosphere_01", BuildFacetedIcosphere(1, 0f, 101)),
                rock = CreateOrUpdateMeshAsset("Mesh_LP_RockFaceted", BuildFacetedIcosphere(1, 0.24f, 404)),
                trunk = CreateOrUpdateMeshAsset("Mesh_LP_TrunkTapered", BuildFacetedPrism(6, 0.42f, 0.22f, 1f)),
                branch = CreateOrUpdateMeshAsset("Mesh_LP_BranchStub", BuildFacetedPrism(5, 0.22f, 0.10f, 1f)),
                lanternGlass = CreateOrUpdateMeshAsset("Mesh_LP_LanternHead", BuildFacetedPrism(6, 0.18f, 0.26f, 0.44f))
            };
        }

        private static Mesh CreateOrUpdateMeshAsset(string assetName, Mesh generated)
        {
            string path = $"{MeshFolder}/{assetName}.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                generated.name = assetName;
                AssetDatabase.CreateAsset(generated, path);
                return generated;
            }

            existing.Clear();
            existing.vertices = generated.vertices;
            existing.triangles = generated.triangles;
            existing.normals = generated.normals;
            existing.uv = generated.uv;
            existing.RecalculateBounds();
            Object.DestroyImmediate(generated);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static Mesh BuildFacetedIcosphere(int subdivisions, float jitter, int seed)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            List<Vector3> baseVerts = new List<Vector3>
            {
                new Vector3(-1,  t,  0).normalized, new Vector3( 1,  t,  0).normalized,
                new Vector3(-1, -t,  0).normalized, new Vector3( 1, -t,  0).normalized,
                new Vector3( 0, -1,  t).normalized, new Vector3( 0,  1,  t).normalized,
                new Vector3( 0, -1, -t).normalized, new Vector3( 0,  1, -t).normalized,
                new Vector3( t,  0, -1).normalized, new Vector3( t,  0,  1).normalized,
                new Vector3(-t,  0, -1).normalized, new Vector3(-t,  0,  1).normalized
            };

            List<int> tris = new List<int>
            {
                0,11,5,  0,5,1,   0,1,7,   0,7,10,  0,10,11,
                1,5,9,   5,11,4,  11,10,2, 10,7,6,  7,1,8,
                3,9,4,   3,4,2,   3,2,6,   3,6,8,   3,8,9,
                4,9,5,   2,4,11,  6,2,10,  8,6,7,   9,8,1
            };

            for (int s = 0; s < subdivisions; s++)
            {
                Dictionary<long, int> midCache = new Dictionary<long, int>();
                List<int> newTris = new List<int>(tris.Count * 4);
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i];
                    int b = tris[i + 1];
                    int c = tris[i + 2];
                    int ab = GetMidpoint(a, b, baseVerts, midCache);
                    int bc = GetMidpoint(b, c, baseVerts, midCache);
                    int ca = GetMidpoint(c, a, baseVerts, midCache);
                    newTris.Add(a); newTris.Add(ab); newTris.Add(ca);
                    newTris.Add(b); newTris.Add(bc); newTris.Add(ab);
                    newTris.Add(c); newTris.Add(ca); newTris.Add(bc);
                    newTris.Add(ab); newTris.Add(bc); newTris.Add(ca);
                }
                tris = newTris;
            }

            if (jitter > 0f)
            {
                System.Random rng = new System.Random(seed);
                for (int i = 0; i < baseVerts.Count; i++)
                {
                    float scale = 1f + ((float)rng.NextDouble() * 2f - 1f) * jitter;
                    Vector3 v = baseVerts[i] * scale;
                    v.y *= 0.72f;
                    baseVerts[i] = v;
                }
            }

            return ToFlatShadedMesh(baseVerts, tris);
        }

        private static int GetMidpoint(int i1, int i2, List<Vector3> verts, Dictionary<long, int> cache)
        {
            long key = ((long)Mathf.Min(i1, i2) << 32) + Mathf.Max(i1, i2);
            if (cache.TryGetValue(key, out int cached)) return cached;
            Vector3 mid = ((verts[i1] + verts[i2]) * 0.5f).normalized;
            int idx = verts.Count;
            verts.Add(mid);
            cache[key] = idx;
            return idx;
        }

        private static Mesh BuildFacetedPrism(int sides, float bottomRadius, float topRadius, float height)
        {
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();

            int bottomCenter = 0; verts.Add(Vector3.zero);
            int topCenter = 1; verts.Add(new Vector3(0f, height, 0f));

            for (int i = 0; i < sides; i++)
            {
                float ang = i * Mathf.PI * 2f / sides;
                float c = Mathf.Cos(ang);
                float s = Mathf.Sin(ang);
                verts.Add(new Vector3(c * bottomRadius, 0f, s * bottomRadius));
                verts.Add(new Vector3(c * topRadius, height, s * topRadius));
            }

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                int b0 = 2 + i * 2;
                int t0 = b0 + 1;
                int b1 = 2 + next * 2;
                int t1 = b1 + 1;

                // Side quad (two triangles, outward normal)
                tris.Add(b0); tris.Add(t0); tris.Add(b1);
                tris.Add(b1); tris.Add(t0); tris.Add(t1);

                // Bottom cap
                tris.Add(bottomCenter); tris.Add(b0); tris.Add(b1);

                // Top cap
                tris.Add(topCenter); tris.Add(t1); tris.Add(t0);
            }

            return ToFlatShadedMesh(verts, tris);
        }

        private static Mesh ToFlatShadedMesh(List<Vector3> verts, List<int> tris)
        {
            Vector3[] flatVerts = new Vector3[tris.Count];
            int[] flatTris = new int[tris.Count];
            Vector2[] uvs = new Vector2[tris.Count];

            for (int i = 0; i < tris.Count; i++)
            {
                flatVerts[i] = verts[tris[i]];
                flatTris[i] = i;
                uvs[i] = new Vector2(flatVerts[i].x + 0.5f, flatVerts[i].z + 0.5f);
            }

            Mesh mesh = new Mesh();
            mesh.vertices = flatVerts;
            mesh.triangles = flatTris;
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // =====================================================================
        // 3. REPLACEABLE LOW POLY PREFABS (Parent -> Visual_Placeholder)
        // =====================================================================
        private static LowPolyPrefabs CreateReplaceablePrefabs(LowPolyMeshes meshes, LowPolyPalette mats)
        {
            return new LowPolyPrefabs
            {
                treeSlenderA = BuildSlenderTreePrefab(meshes, mats),
                treeBroadB = BuildBroadTreePrefab(meshes, mats),
                treeYoungC = BuildYoungTreePrefab(meshes, mats),
                fallenLog = BuildFallenLogPrefab(meshes, mats),
                bush = BuildBushPrefab(meshes, mats),
                rock = BuildRockPrefab(meshes, mats),
                lamp = BuildParkLampPrefab(meshes, mats)
            };
        }

        private static GameObject BuildSlenderTreePrefab(LowPolyMeshes meshes, LowPolyPalette mats)
        {
            GameObject root = new GameObject("LP_Arbol_Esbelto_A");

            // Colliders on Root (remain intact when swapping Visual_Placeholder!)
            CapsuleCollider trunkCol = root.AddComponent<CapsuleCollider>();
            trunkCol.center = new Vector3(0f, 2.75f, 0f);
            trunkCol.radius = 0.42f;
            trunkCol.height = 5.6f;

            SphereCollider crownCol = root.AddComponent<SphereCollider>();
            crownCol.center = new Vector3(0f, 7.6f, 0f);
            crownCol.radius = 1.30f;

            // Visual Placeholder Group
            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);

            GameObject troncoGroup = new GameObject("Tronco_Placeholder");
            troncoGroup.transform.SetParent(visual.transform, false);
            AddMeshPart("Tronco_Principal", troncoGroup.transform, meshes.trunk, mats.barkWarm,
                Vector3.zero, Vector3.zero, new Vector3(1.1f, 6.4f, 1.1f));
            AddMeshPart("Rama_Izquierda", troncoGroup.transform, meshes.branch, mats.barkWarm,
                new Vector3(-0.08f, 4.7f, 0.05f), new Vector3(12f, 18f, 38f), new Vector3(1.0f, 2.1f, 1.0f));
            AddMeshPart("Rama_Derecha", troncoGroup.transform, meshes.branch, mats.barkWarm,
                new Vector3(0.08f, 5.1f, -0.04f), new Vector3(-14f, -20f, -34f), new Vector3(0.95f, 1.9f, 0.95f));

            GameObject copaGroup = new GameObject("Copa_Placeholder");
            copaGroup.transform.SetParent(visual.transform, false);
            List<Renderer> canopyRenderers = new List<Renderer>
            {
                AddMeshPart("Copa_Centro", copaGroup.transform, meshes.icosphere, mats.canopyForest,
                    new Vector3(0f, 7.5f, 0f), new Vector3(8f, 22f, 5f), new Vector3(2.25f, 2.0f, 2.25f)),
                AddMeshPart("Copa_Cumbre", copaGroup.transform, meshes.icosphere, mats.canopyHighlight,
                    new Vector3(0.25f, 9.1f, -0.15f), new Vector3(-12f, 65f, 14f), new Vector3(1.55f, 1.45f, 1.55f)),
                AddMeshPart("Copa_Lateral_Izq", copaGroup.transform, meshes.icosphere, mats.canopyMoss,
                    new Vector3(-1.35f, 6.4f, 0.35f), new Vector3(18f, 110f, -8f), new Vector3(1.35f, 1.25f, 1.35f)),
                AddMeshPart("Copa_Lateral_Der", copaGroup.transform, meshes.icosphere, mats.canopyEmerald,
                    new Vector3(1.25f, 6.6f, -0.35f), new Vector3(-6f, -45f, 16f), new Vector3(1.30f, 1.20f, 1.30f))
            };

            AttachCanopyFadeComponents(root, canopyRenderers.ToArray(), new Vector3(0f, 6.8f, 0f), 1.45f);
            return SaveAsPrefab(root, $"{PrefabFolder}/LP_Arbol_Esbelto_A.prefab");
        }

        private static GameObject BuildBroadTreePrefab(LowPolyMeshes meshes, LowPolyPalette mats)
        {
            GameObject root = new GameObject("LP_Arbol_Frondoso_B");

            CapsuleCollider trunkCol = root.AddComponent<CapsuleCollider>();
            trunkCol.center = new Vector3(0f, 2.55f, 0f);
            trunkCol.radius = 0.48f;
            trunkCol.height = 5.2f;

            SphereCollider crownCol = root.AddComponent<SphereCollider>();
            crownCol.center = new Vector3(0f, 7.2f, 0f);
            crownCol.radius = 1.60f;

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);

            GameObject troncoGroup = new GameObject("Tronco_Placeholder");
            troncoGroup.transform.SetParent(visual.transform, false);
            AddMeshPart("Tronco_Principal", troncoGroup.transform, meshes.trunk, mats.barkDark,
                Vector3.zero, Vector3.zero, new Vector3(1.35f, 5.8f, 1.35f));
            AddMeshPart("Rama_Oeste", troncoGroup.transform, meshes.branch, mats.barkDark,
                new Vector3(-0.12f, 4.3f, 0f), new Vector3(6f, 0f, 44f), new Vector3(1.1f, 2.3f, 1.1f));
            AddMeshPart("Rama_Este", troncoGroup.transform, meshes.branch, mats.barkDark,
                new Vector3(0.12f, 4.5f, 0.1f), new Vector3(-12f, 30f, -42f), new Vector3(1.1f, 2.2f, 1.1f));

            GameObject copaGroup = new GameObject("Copa_Placeholder");
            copaGroup.transform.SetParent(visual.transform, false);
            List<Renderer> canopyRenderers = new List<Renderer>
            {
                AddMeshPart("Copa_Norte", copaGroup.transform, meshes.icosphere, mats.canopyEmerald,
                    new Vector3(0f, 7.1f, 0.85f), new Vector3(12f, 15f, 0f), new Vector3(2.05f, 1.80f, 1.95f)),
                AddMeshPart("Copa_Sur", copaGroup.transform, meshes.icosphere, mats.canopyForest,
                    new Vector3(-0.3f, 6.7f, -0.9f), new Vector3(-8f, 40f, 12f), new Vector3(1.85f, 1.65f, 1.85f)),
                AddMeshPart("Copa_Oeste", copaGroup.transform, meshes.icosphere, mats.canopyMoss,
                    new Vector3(-1.55f, 6.1f, 0.15f), new Vector3(20f, -25f, 10f), new Vector3(1.65f, 1.45f, 1.65f)),
                AddMeshPart("Copa_Este", copaGroup.transform, meshes.icosphere, mats.canopyForest,
                    new Vector3(1.45f, 6.3f, -0.1f), new Vector3(-15f, 70f, -6f), new Vector3(1.70f, 1.50f, 1.70f)),
                AddMeshPart("Copa_Cumbre", copaGroup.transform, meshes.icosphere, mats.canopyHighlight,
                    new Vector3(0.1f, 8.4f, 0f), new Vector3(5f, 55f, 18f), new Vector3(1.80f, 1.55f, 1.80f))
            };

            AttachCanopyFadeComponents(root, canopyRenderers.ToArray(), new Vector3(0f, 6.5f, 0f), 1.60f);
            return SaveAsPrefab(root, $"{PrefabFolder}/LP_Arbol_Frondoso_B.prefab");
        }

        private static GameObject BuildYoungTreePrefab(LowPolyMeshes meshes, LowPolyPalette mats)
        {
            GameObject root = new GameObject("LP_Arbol_Joven_C");

            CapsuleCollider trunkCol = root.AddComponent<CapsuleCollider>();
            trunkCol.center = new Vector3(0f, 2.3f, 0f);
            trunkCol.radius = 0.34f;
            trunkCol.height = 4.7f;

            SphereCollider crownCol = root.AddComponent<SphereCollider>();
            crownCol.center = new Vector3(0f, 6.2f, 0f);
            crownCol.radius = 1.05f;

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);

            GameObject troncoGroup = new GameObject("Tronco_Placeholder");
            troncoGroup.transform.SetParent(visual.transform, false);
            AddMeshPart("Tronco_Principal", troncoGroup.transform, meshes.trunk, mats.barkWarm,
                Vector3.zero, Vector3.zero, new Vector3(0.85f, 5.2f, 0.85f));

            GameObject copaGroup = new GameObject("Copa_Placeholder");
            copaGroup.transform.SetParent(visual.transform, false);
            List<Renderer> canopyRenderers = new List<Renderer>
            {
                AddMeshPart("Copa_Media", copaGroup.transform, meshes.icosphere, mats.canopyMoss,
                    new Vector3(0f, 6.0f, 0f), new Vector3(10f, 35f, 0f), new Vector3(1.85f, 1.75f, 1.85f)),
                AddMeshPart("Copa_Punta", copaGroup.transform, meshes.icosphere, mats.canopyHighlight,
                    new Vector3(-0.15f, 7.45f, 0.1f), new Vector3(-8f, 95f, 12f), new Vector3(1.25f, 1.25f, 1.25f))
            };

            AttachCanopyFadeComponents(root, canopyRenderers.ToArray(), new Vector3(0f, 5.8f, 0f), 1.25f);
            return SaveAsPrefab(root, $"{PrefabFolder}/LP_Arbol_Joven_C.prefab");
        }

        private static GameObject BuildFallenLogPrefab(LowPolyMeshes meshes, LowPolyPalette mats)
        {
            GameObject root = new GameObject("LP_Tronco_Caido");

            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.direction = 0; // X axis
            col.center = new Vector3(0f, 0.44f, 0f);
            col.radius = 0.44f;
            col.height = 3.8f;

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);
            AddMeshPart("Tronco_Tumbado", visual.transform, meshes.trunk, mats.barkDark,
                new Vector3(-1.85f, 0.40f, 0f), new Vector3(0f, 0f, -90f), new Vector3(1.15f, 3.7f, 1.15f));
            AddMeshPart("Rama_Corta", visual.transform, meshes.branch, mats.barkWarm,
                new Vector3(0.45f, 0.65f, 0.12f), new Vector3(24f, 10f, -25f), new Vector3(0.85f, 1.0f, 0.85f));
            AddMeshPart("Musgo_Superior", visual.transform, meshes.rock, mats.bushGreen,
                new Vector3(-0.35f, 0.72f, 0f), new Vector3(0f, 30f, 0f), new Vector3(0.65f, 0.25f, 0.42f));

            return SaveAsPrefab(root, $"{PrefabFolder}/LP_Tronco_Caido.prefab");
        }

        private static GameObject BuildBushPrefab(LowPolyMeshes meshes, LowPolyPalette mats)
        {
            GameObject root = new GameObject("LP_Arbusto_Bosque");
            SphereCollider col = root.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 0.52f, 0f);
            col.radius = 0.75f;

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);
            AddMeshPart("Arbusto_Centro", visual.transform, meshes.icosphere, mats.bushGreen,
                new Vector3(0f, 0.45f, 0f), new Vector3(6f, 15f, 0f), new Vector3(0.82f, 0.65f, 0.82f));
            AddMeshPart("Arbusto_Izq", visual.transform, meshes.icosphere, mats.canopyMoss,
                new Vector3(-0.48f, 0.34f, 0.22f), new Vector3(0f, 55f, 10f), new Vector3(0.58f, 0.48f, 0.58f));
            AddMeshPart("Arbusto_Der", visual.transform, meshes.icosphere, mats.canopyForest,
                new Vector3(0.46f, 0.36f, -0.20f), new Vector3(-12f, 80f, 0f), new Vector3(0.55f, 0.46f, 0.55f));

            return SaveAsPrefab(root, $"{PrefabFolder}/LP_Arbusto_Bosque.prefab");
        }

        private static GameObject BuildRockPrefab(LowPolyMeshes meshes, LowPolyPalette mats)
        {
            GameObject root = new GameObject("LP_Roca_Bosque");
            SphereCollider col = root.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 0.50f, 0f);
            col.radius = 0.88f;

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);
            AddMeshPart("Roca_Principal", visual.transform, meshes.rock, mats.rockSlate,
                new Vector3(0f, 0.42f, 0f), new Vector3(0f, 20f, 0f), new Vector3(0.95f, 0.72f, 0.85f));
            AddMeshPart("Roca_Secundaria", visual.transform, meshes.rock, mats.rockSlate,
                new Vector3(0.68f, 0.28f, 0.35f), new Vector3(14f, 95f, -8f), new Vector3(0.55f, 0.46f, 0.52f));

            return SaveAsPrefab(root, $"{PrefabFolder}/LP_Roca_Bosque.prefab");
        }

        private static GameObject BuildParkLampPrefab(LowPolyMeshes meshes, LowPolyPalette mats)
        {
            GameObject root = new GameObject("LP_Farol_Bosque");
            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 2.25f, 0f);
            col.radius = 0.16f;
            col.height = 4.5f;

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);
            AddMeshPart("Base_Farol", visual.transform, meshes.trunk, mats.ironDark,
                Vector3.zero, Vector3.zero, new Vector3(0.45f, 0.45f, 0.45f));
            AddMeshPart("Poste_Farol", visual.transform, meshes.branch, mats.ironDark,
                new Vector3(0f, 0.40f, 0f), Vector3.zero, new Vector3(0.36f, 3.8f, 0.36f));
            AddMeshPart("Cristal_Farol", visual.transform, meshes.lanternGlass, mats.lampGlow,
                new Vector3(0f, 4.18f, 0f), Vector3.zero, Vector3.one);
            AddMeshPart("Sombrero_Farol", visual.transform, meshes.lanternGlass, mats.ironDark,
                new Vector3(0f, 4.62f, 0f), new Vector3(180f, 0f, 0f), new Vector3(1.25f, 0.42f, 1.25f));

            GameObject lightGo = new GameObject("Luz_Farol");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 4.15f, 0f);
            Light point = lightGo.AddComponent<Light>();
            point.type = LightType.Point;
            point.color = new Color(1.00f, 0.76f, 0.42f, 1f);
            point.intensity = 15f;
            point.range = 15f;
            point.shadows = LightShadows.None;

            return SaveAsPrefab(root, $"{PrefabFolder}/LP_Farol_Bosque.prefab");
        }

        private static void AttachCanopyFadeComponents(GameObject root, Renderer[] canopyRenderers, Vector3 triggerCenter, float triggerRadius)
        {
            TreeCanopyFadeTarget fadeTarget = root.AddComponent<TreeCanopyFadeTarget>();
            fadeTarget.SetCanopyRenderers(canopyRenderers);

            GameObject triggerGo = new GameObject("Copa_CameraFadeTrigger");
            triggerGo.transform.SetParent(root.transform, false);
            triggerGo.layer = 2; // Ignore Raycast so laser aiming & altimeter never hit it
            SphereCollider fadeTrigger = triggerGo.AddComponent<SphereCollider>();
            fadeTrigger.isTrigger = true;
            fadeTrigger.center = triggerCenter;
            fadeTrigger.radius = triggerRadius;
        }

        private static Renderer AddMeshPart(
            string name,
            Transform parent,
            Mesh mesh,
            Material mat,
            Vector3 localPos,
            Vector3 localEuler,
            Vector3 localScale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return mr;
        }

        private static GameObject SaveAsPrefab(GameObject root, string assetPath)
        {
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, assetPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        // =====================================================================
        // 4. TERRAIN (260x48x260 with 360° Woodland Hills & Dirt Trails)
        // =====================================================================
        private static Terrain CreateOrUpdateTerrain()
        {
            const float width = 260f;
            const float height = 48f;
            const float length = 260f;
            const float originX = -130f;
            const float originZ = -110f;
            const int hmRes = 129;
            const int alphaRes = 128;

            TerrainData data = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainAssetPath);
            if (data == null)
            {
                data = new TerrainData();
                AssetDatabase.CreateAsset(data, TerrainAssetPath);
            }

            data.heightmapResolution = hmRes;
            data.alphamapResolution = alphaRes;
            data.size = new Vector3(width, height, length);

            TerrainLayer grass = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Project/Materials/Scenario_02/TerrainLayers/TL_S2_Grass.terrainlayer");
            TerrainLayer dirt = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Project/Materials/Scenario_02/TerrainLayers/TL_S2_DirtSlope.terrainlayer");
            TerrainLayer paving = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Project/Materials/Scenario_02/TerrainLayers/TL_S2_PavingPath.terrainlayer");
            List<TerrainLayer> layers = new List<TerrainLayer>();
            if (grass != null) layers.Add(grass);
            if (dirt != null) layers.Add(dirt);
            if (paving != null) layers.Add(paving);
            if (layers.Count > 0) data.terrainLayers = layers.ToArray();

            float[,] heights = new float[hmRes, hmRes];
            for (int z = 0; z < hmRes; z++)
            {
                float tz = (float)z / (hmRes - 1);
                float wz = originZ + tz * length;
                for (int x = 0; x < hmRes; x++)
                {
                    float tx = (float)x / (hmRes - 1);
                    float wx = originX + tx * width;

                    // Gentle forest floor undulation inside playable rectangle [-40..40, -14..44]
                    float undulation = Mathf.PerlinNoise((wx + 180f) * 0.045f, (wz + 180f) * 0.045f) * 1.15f;

                    // Flatten spawn clearing (0, -3) and bin clearing (-2.5, 26.5) smoothly
                    float dSpawn = Vector2.Distance(new Vector2(wx, wz), new Vector2(0f, -3f));
                    float dBin = Vector2.Distance(new Vector2(wx, wz), new Vector2(-2.5f, 26.5f));
                    float clearFactor = Mathf.Clamp01(Mathf.Min((dSpawn - 2f) / 6f, (dBin - 2.5f) / 6.5f));
                    float baseWorldH = 0.2f + undulation * clearFactor;

                    // 360-degree rolling perimeter woodland hills outside playable box
                    float outX = Mathf.Max(0f, Mathf.Abs(wx) - 41f);
                    float outZ = wz < -15f ? (-15f - wz) : (wz > 45f ? (wz - 45f) : 0f);
                    float outDist = Mathf.Sqrt(outX * outX + outZ * outZ);
                    float hillWave = 0.65f + 0.70f * Mathf.PerlinNoise((wx + 50f) * 0.032f, (wz + 50f) * 0.032f);
                    float hillH = Mathf.Clamp(outDist * 0.42f * hillWave, 0f, 24f);

                    heights[z, x] = Mathf.Clamp01((baseWorldH + hillH) / height);
                }
            }
            data.SetHeights(0, 0, heights);

            if (layers.Count >= 2)
            {
                float[,,] alpha = new float[alphaRes, alphaRes, layers.Count];
                for (int z = 0; z < alphaRes; z++)
                {
                    float tz = (float)z / (alphaRes - 1);
                    float wz = originZ + tz * length;
                    for (int x = 0; x < alphaRes; x++)
                    {
                        float tx = (float)x / (alphaRes - 1);
                        float wx = originX + tx * width;

                        // Winding dirt path from spawn (0,-3) curving past (5, 11) -> (-2.5, 26.5) bin clearing
                        float pathTargetX = Mathf.Sin((wz + 3f) * 0.11f) * 4.8f - (wz > 14f ? (wz - 14f) * 0.18f : 0f);
                        float distMainPath = Mathf.Abs(wx - pathTargetX);
                        float pathMask = (wz >= -6f && wz <= 30f) ? Mathf.Clamp01(1f - (distMainPath - 1.1f) / 2.6f) : 0f;

                        // Branch dirt trail into the east & west groves around Z=14
                        float distCrossTrail = Mathf.Abs(wz - (13.5f + Mathf.Sin(wx * 0.14f) * 2.4f));
                        float crossMask = (Mathf.Abs(wx) <= 32f) ? Mathf.Clamp01(1f - (distCrossTrail - 0.8f) / 2.2f) * 0.65f : 0f;

                        // Clearing dirt around Tacho
                        float dBin = Vector2.Distance(new Vector2(wx, wz), new Vector2(-2.5f, 26.5f));
                        float binPad = Mathf.Clamp01(1f - (dBin - 1.8f) / 3.0f);

                        float dirtW = Mathf.Clamp01(Mathf.Max(pathMask, crossMask));
                        float stoneW = layers.Count >= 3 ? binPad * 0.75f : 0f;
                        float grassW = Mathf.Max(0.05f, 1f - Mathf.Max(dirtW, stoneW));
                        float sum = grassW + dirtW + stoneW;

                        alpha[z, x, 0] = grassW / sum;
                        alpha[z, x, 1] = dirtW / sum;
                        if (layers.Count >= 3) alpha[z, x, 2] = stoneW / sum;
                    }
                }
                data.SetAlphamaps(0, 0, alpha);
            }

            EditorUtility.SetDirty(data);

            GameObject terrainGo = Terrain.CreateTerrainGameObject(data);
            terrainGo.name = "Terreno_Arboleda";
            terrainGo.transform.position = new Vector3(originX, 0f, originZ);
            Terrain t = terrainGo.GetComponent<Terrain>();
            t.drawInstanced = true;
            return t;
        }

        // =====================================================================
        // 5. FOREST POPULATION (Organic Slalom + Clearings + Props + 10 Waste)
        // =====================================================================
        private static void PopulatePlayableForest(
            Terrain terrain,
            LowPolyPrefabs prefabs,
            Transform parent,
            Vector3 spawnCenter,
            Vector3 binCenter)
        {
            // Carefully curated organic tree layout across [-34..34] x [-7..38]
            // Leaves NO fake center boulevard; guarantees >= 5.6m gaps so EcoDron slaloms cleanly!
            Vector2[] treePoints =
            {
                // Foreground & near-spawn framing
                new Vector2(-11.5f, -5.0f), new Vector2(-5.5f, 2.5f), new Vector2(5.6f, 2.0f),
                new Vector2(12.2f, -4.5f), new Vector2(-21.0f, -3.5f), new Vector2(21.5f, -3.0f),

                // Mid-South slalom pocket
                new Vector2(-1.4f, 7.8f), new Vector2(-10.2f, 8.8f), new Vector2(9.2f, 8.6f),
                new Vector2(-19.0f, 6.4f), new Vector2(18.5f, 6.8f), new Vector2(-28.0f, 6.0f),
                new Vector2(28.0f, 5.5f),

                // Heart of the woodland (Z = 13..22)
                new Vector2(-5.8f, 15.0f), new Vector2(4.4f, 15.2f), new Vector2(-14.6f, 15.6f),
                new Vector2(14.2f, 15.8f), new Vector2(-24.5f, 14.6f), new Vector2(24.5f, 14.8f),

                // Upper mid-grove leading toward the lit Bin clearing & flanks
                new Vector2(3.8f, 21.8f), new Vector2(-10.0f, 22.0f), new Vector2(12.2f, 22.5f),
                new Vector2(-20.2f, 23.0f), new Vector2(21.4f, 23.2f), new Vector2(-29.5f, 22.5f),
                new Vector2(29.5f, 22.8f),

                // North grove behind & beside the Bin clearing (Z = 29..37)
                new Vector2(-10.0f, 30.2f), new Vector2(5.4f, 30.8f), new Vector2(15.2f, 30.4f),
                new Vector2(-19.5f, 31.4f), new Vector2(25.0f, 31.2f), new Vector2(-3.2f, 35.8f),
                new Vector2(-14.0f, 36.2f), new Vector2(9.5f, 36.4f), new Vector2(20.5f, 36.0f)
            };

            System.Random rng = new System.Random(202622);
            for (int i = 0; i < treePoints.Length; i++)
            {
                Vector2 p = treePoints[i];
                Vector3 groundPos = SampleTerrainPoint(terrain, p.x, p.y);
                if (Vector2.Distance(p, new Vector2(spawnCenter.x, spawnCenter.z)) < 4.3f) continue;
                if (Vector2.Distance(p, new Vector2(binCenter.x, binCenter.z)) < 5.0f) continue;

                int variant = i % 3;
                GameObject prefab = variant == 0 ? prefabs.treeSlenderA : (variant == 1 ? prefabs.treeBroadB : prefabs.treeYoungC);
                GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                tree.name = $"{prefab.name}_{i + 1:00}";
                tree.transform.position = groundPos;
                tree.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                float uniformScale = 0.92f + (float)rng.NextDouble() * 0.22f;
                tree.transform.localScale = Vector3.one * uniformScale;
            }
        }

        private static void PopulatePerimeterForest(Terrain terrain, LowPolyPrefabs prefabs, Transform parent)
        {
            System.Random rng = new System.Random(884422);
            int idx = 0;

            // North & South perimeter hills (larger scale, sparser ring for 60 FPS performance)
            for (float x = -52f; x <= 52f; x += 14.5f)
            {
                SpawnPerimeterTree(terrain, prefabs, parent, rng, ++idx, x + Jitter(rng, 2.0f), 46.5f + Jitter(rng, 2.2f));
                SpawnPerimeterTree(terrain, prefabs, parent, rng, ++idx, x + Jitter(rng, 2.0f), -17.5f + Jitter(rng, 2.0f));
            }

            // West & East perimeter hills
            for (float z = -6f; z <= 38f; z += 14.0f)
            {
                SpawnPerimeterTree(terrain, prefabs, parent, rng, ++idx, -43.5f + Jitter(rng, 2.0f), z + Jitter(rng, 1.8f));
                SpawnPerimeterTree(terrain, prefabs, parent, rng, ++idx, 43.5f + Jitter(rng, 2.0f), z + Jitter(rng, 1.8f));
            }
        }

        private static void SpawnPerimeterTree(
            Terrain terrain,
            LowPolyPrefabs prefabs,
            Transform parent,
            System.Random rng,
            int index,
            float x,
            float z)
        {
            GameObject prefab = (index % 3 == 0) ? prefabs.treeBroadB : ((index % 2 == 0) ? prefabs.treeSlenderA : prefabs.treeYoungC);
            GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            tree.name = $"Perimetro_{prefab.name}_{index:00}";
            tree.transform.position = SampleTerrainPoint(terrain, x, z);
            tree.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            float scale = 1.25f + (float)rng.NextDouble() * 0.30f;
            tree.transform.localScale = Vector3.one * scale;

            // Perimeter trees don't need dynamic shadows or camera-occlusion checks
            foreach (Renderer r in tree.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            TreeCanopyFadeTarget fade = tree.GetComponent<TreeCanopyFadeTarget>();
            if (fade != null) Object.DestroyImmediate(fade);
            Transform trigger = tree.transform.Find("Copa_CameraFadeTrigger");
            if (trigger != null) Object.DestroyImmediate(trigger.gameObject);
        }

        private static void PopulateForestPropsAndLamps(
            Terrain terrain,
            LowPolyPrefabs prefabs,
            Transform parent,
            Vector3 spawnGround,
            Vector3 binGround)
        {
            // Warm park lanterns lighting the drop-off clearing + central trail landmark (3 lights max for fast URP Forward shading)
            Vector3[] lampCoords =
            {
                new Vector3(binGround.x - 3.6f, 0f, binGround.z + 2.2f),
                new Vector3(binGround.x + 3.8f, 0f, binGround.z + 1.8f),
                new Vector3(3.8f, 0f, -1.0f)
            };

            for (int i = 0; i < lampCoords.Length; i++)
            {
                Vector3 pos = SampleTerrainPoint(terrain, lampCoords[i].x, lampCoords[i].z);
                GameObject lamp = (GameObject)PrefabUtility.InstantiatePrefab(prefabs.lamp, parent);
                lamp.name = $"LP_Farol_{i + 1:00}";
                lamp.transform.position = pos;
                lamp.transform.rotation = Quaternion.Euler(0f, i * 48f, 0f);
            }

            // Fallen logs creating vertical slalom variety
            (Vector2 pos, float yaw)[] logs =
            {
                (new Vector2(-14.0f, 4.2f), 22f),
                (new Vector2(10.5f, 12.4f), -34f),
                (new Vector2(-6.5f, 19.6f), 14f),
                (new Vector2(16.2f, 27.5f), -18f)
            };

            for (int i = 0; i < logs.Length; i++)
            {
                GameObject log = (GameObject)PrefabUtility.InstantiatePrefab(prefabs.fallenLog, parent);
                log.name = $"LP_Tronco_Caido_{i + 1:00}";
                log.transform.position = SampleTerrainPoint(terrain, logs[i].pos.x, logs[i].pos.y);
                log.transform.rotation = Quaternion.Euler(0f, logs[i].yaw, 0f);
            }

            // Woodland Rocks
            Vector2[] rocks =
            {
                new Vector2(-8.2f, 0.2f), new Vector2(9.8f, 4.6f), new Vector2(-21.0f, 11.2f),
                new Vector2(21.4f, 9.8f), new Vector2(-12.5f, 25.0f), new Vector2(8.5f, 26.8f),
                new Vector2(-26.5f, 28.0f), new Vector2(27.0f, 27.2f)
            };

            System.Random rng = new System.Random(55991);
            for (int i = 0; i < rocks.Length; i++)
            {
                GameObject r = (GameObject)PrefabUtility.InstantiatePrefab(prefabs.rock, parent);
                r.name = $"LP_Roca_{i + 1:00}";
                r.transform.position = SampleTerrainPoint(terrain, rocks[i].x, rocks[i].y);
                r.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                r.transform.localScale = Vector3.one * (0.85f + (float)rng.NextDouble() * 0.45f);
            }

            // Undergrowth Bushes
            Vector2[] bushes =
            {
                new Vector2(-6.0f, -4.5f), new Vector2(6.5f, -4.0f), new Vector2(-14.5f, 1.5f),
                new Vector2(15.0f, 1.0f), new Vector2(-4.5f, 10.5f), new Vector2(6.2f, 11.2f),
                new Vector2(-16.5f, 18.8f), new Vector2(16.8f, 18.5f), new Vector2(-25.0f, 19.0f),
                new Vector2(25.2f, 19.5f), new Vector2(-7.8f, 28.4f), new Vector2(4.2f, 28.8f),
                new Vector2(-15.5f, 33.8f), new Vector2(12.5f, 34.2f)
            };

            for (int i = 0; i < bushes.Length; i++)
            {
                GameObject b = (GameObject)PrefabUtility.InstantiatePrefab(prefabs.bush, parent);
                b.name = $"LP_Arbusto_{i + 1:00}";
                b.transform.position = SampleTerrainPoint(terrain, bushes[i].x, bushes[i].y);
                b.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                b.transform.localScale = Vector3.one * (0.9f + (float)rng.NextDouble() * 0.35f);
            }
        }

        private static TrashBinZone PlaceTrashBin(Vector3 binGround, LowPolyPalette mats)
        {
            GameObject binPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BinPrefabPath);
            GameObject binGo;
            if (binPrefab != null)
            {
                binGo = (GameObject)PrefabUtility.InstantiatePrefab(binPrefab);
                binGo.name = "Prop_TachoParque_Acopio";
            }
            else
            {
                binGo = new GameObject("Prop_TachoParque_Acopio");
            }

            binGo.transform.position = binGround;
            binGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            // Add glowing beacon pad/ring under/above the drop-off zone so it stays visible as night falls
            GameObject beaconRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beaconRing.name = "Indicador_Acopio";
            beaconRing.transform.SetParent(binGo.transform, false);
            beaconRing.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            beaconRing.transform.localScale = new Vector3(2.4f, 0.03f, 2.4f);
            Renderer beaconRend = beaconRing.GetComponent<MeshRenderer>();
            beaconRend.sharedMaterial = mats.binBeacon;
            Object.DestroyImmediate(beaconRing.GetComponent<Collider>());

            TrashBinZone zone = binGo.GetComponentInChildren<TrashBinZone>(true);
            if (zone == null)
            {
                GameObject zoneObj = new GameObject("DepositZone_Center");
                zoneObj.transform.SetParent(binGo.transform, false);
                zoneObj.transform.localPosition = new Vector3(0f, 0.65f, 0f);
                BoxCollider bc = zoneObj.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = new Vector3(1.6f, 1.4f, 1.3f);
                zone = zoneObj.AddComponent<TrashBinZone>();
            }

            SerializedObject zoneSo = new SerializedObject(zone);
            zoneSo.FindProperty("indicatorRenderer").objectReferenceValue = beaconRend;
            zoneSo.ApplyModifiedPropertiesWithoutUndo();

            return zone;
        }

        private static void PlaceTenWasteItems(Terrain terrain, Transform wasteRoot)
        {
            GameObject[] wastePrefabs = new GameObject[WastePrefabPaths.Length];
            for (int i = 0; i < WastePrefabPaths.Length; i++)
            {
                wastePrefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(WastePrefabPaths[i]);
            }

            // 10 waste positions placed across clear slalom pockets (left, center, right, far north)
            (Vector2 xz, int prefabIdx, float yaw)[] placements =
            {
                (new Vector2( 2.8f,  4.8f), 1,  15f), // Near-start bottle along main trail
                (new Vector2(-8.0f,  5.6f), 0, -40f), // Left grove garbage bag near rock
                (new Vector2(12.8f,  6.2f), 2,  25f), // Right grove cardboard box
                (new Vector2(-17.8f, 12.2f), 3,  80f), // West lantern clearing can
                (new Vector2( 0.8f, 12.4f), 1, -25f), // Heart of the forest bottle
                (new Vector2(17.2f, 12.6f), 0,  60f), // East lantern clearing bag
                (new Vector2(-12.5f, 20.4f), 2, -15f), // NW slalom cardboard box near log
                (new Vector2( 8.2f, 20.6f), 3, 110f), // NE slalom aluminum can
                (new Vector2(-24.8f, 25.4f), 0,  35f), // Far-West woodland bag
                (new Vector2(18.5f, 31.2f), 1, -55f)  // Far-NE grove bottle
            };

            for (int i = 0; i < placements.Length; i++)
            {
                var p = placements[i];
                GameObject prefab = wastePrefabs[p.prefabIdx % wastePrefabs.Length];
                if (prefab == null) continue;

                GameObject item = (GameObject)PrefabUtility.InstantiatePrefab(prefab, wasteRoot);
                item.name = $"{prefab.name}_{i + 1:00}";
                Vector3 groundPos = SampleTerrainPoint(terrain, p.xz.x, p.xz.y);
                item.transform.position = groundPos + new Vector3(0f, 0.35f, 0f);
                item.transform.rotation = Quaternion.Euler(0f, p.yaw, 0f);

                Rigidbody rb = item.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.constraints = RigidbodyConstraints.None; // Full 3D freedom
                    rb.useGravity = true;
                    rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
                }
            }
        }

        private static void BuildPlayAreaBoundaries()
        {
            GameObject root = new GameObject("Limites_Mapa");
            CreateBoundaryBox("Limite_Norte", root.transform, new Vector3(0f, 10f, 44.5f), new Vector3(84f, 22f, 2f));
            CreateBoundaryBox("Limite_Sur", root.transform, new Vector3(0f, 10f, -14.5f), new Vector3(84f, 22f, 2f));
            CreateBoundaryBox("Limite_Oeste", root.transform, new Vector3(-40.5f, 10f, 15f), new Vector3(2f, 22f, 62f));
            CreateBoundaryBox("Limite_Este", root.transform, new Vector3(40.5f, 10f, 15f), new Vector3(2f, 22f, 62f));
            CreateBoundaryBox("Limite_Techo", root.transform, new Vector3(0f, 16.5f, 15f), new Vector3(84f, 2f, 62f));
        }

        private static void CreateBoundaryBox(string name, Transform parent, Vector3 pos, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        // =====================================================================
        // 6. DRONE, FLASHLIGHT, CAMERA & CONTROLLERS
        // =====================================================================
        private static GameObject ConfigureOrSpawnEcoDron(
            Scene scene,
            Vector3 spawnPos,
            LowPolyPalette mats,
            out Light flashlight)
        {
            GameObject drone = GameObject.Find("EcoDron");
            if (drone == null)
            {
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(DroneFbxPath);
                drone = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
                drone.name = "EcoDron";
            }

            drone.transform.position = spawnPos;
            drone.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            drone.transform.localScale = Vector3.one;

            Rigidbody rb = drone.GetComponent<Rigidbody>() ?? drone.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.constraints = RigidbodyConstraints.FreezeRotation;

            BoxCollider bc = drone.GetComponent<BoxCollider>() ?? drone.AddComponent<BoxCollider>();
            bc.center = Vector3.zero;
            bc.size = new Vector3(2f, 2f, 0.6f);

            DroneController ctrl = drone.GetComponent<DroneController>() ?? drone.AddComponent<DroneController>();
            SerializedObject ctrlSo = new SerializedObject(ctrl);
            ctrlSo.FindProperty("maxHorizontalSpeed").floatValue = 10f;
            ctrlSo.FindProperty("maxVerticalSpeed").floatValue = 9f;
            ctrlSo.FindProperty("full3DFlight").boolValue = true;
            ctrlSo.FindProperty("lockZPosition").boolValue = false;
            ctrlSo.FindProperty("cargoInertiaMultiplier").floatValue = 0.5f;
            ctrlSo.FindProperty("cargoGravitySagSpeed").floatValue = 1.6f;
            ctrlSo.FindProperty("cargoWeightTiltAngle").floatValue = 8f;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            DroneHook hook = drone.GetComponent<DroneHook>() ?? drone.AddComponent<DroneHook>();
            SerializedObject hookSo = new SerializedObject(hook);
            hookSo.FindProperty("maxReach").floatValue = 1.3f;
            hookSo.FindProperty("minReach").floatValue = 0.35f;
            hookSo.FindProperty("grabRadius").floatValue = 1.8f;
            hookSo.FindProperty("clawScale").floatValue = 2.2f;
            hookSo.FindProperty("fingerScale").floatValue = 1.15f;
            hookSo.FindProperty("holdPositionStiffness").floatValue = 65f;
            hookSo.FindProperty("holdVelocityDamping").floatValue = 50f;
            hookSo.FindProperty("maxCargoSwingTilt").floatValue = 8f;
            hookSo.FindProperty("showAimingLaser").boolValue = true;
            hookSo.ApplyModifiedPropertiesWithoutUndo();

            // Clean old flashlight if rebuilding
            Transform oldFlash = drone.transform.Find("Drone_Flashlight");
            if (oldFlash != null) Object.DestroyImmediate(oldFlash.gameObject);

            GameObject flashGo = new GameObject("Drone_Flashlight");
            flashGo.transform.SetParent(drone.transform, false);
            flashGo.transform.position = drone.transform.position + new Vector3(0f, -0.22f, 0.55f);
            flashGo.transform.rotation = Quaternion.Euler(48f, 0f, 0f); // Sweeps forward-down ahead of EcoDron

            flashlight = flashGo.AddComponent<Light>();
            flashlight.type = LightType.Spot;
            flashlight.color = new Color(1.00f, 0.96f, 0.84f, 1f);
            flashlight.intensity = 2.5f;
            flashlight.range = 30f;
            flashlight.spotAngle = 76f;
            flashlight.innerSpotAngle = 40f;
            flashlight.shadows = LightShadows.None; // Avoid extra per-frame URP shadow pass on laptop GPUs

            // Small glowing lens bulb under the nose
            GameObject lens = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lens.name = "Lente_Linterna";
            lens.transform.SetParent(flashGo.transform, false);
            lens.transform.localPosition = Vector3.zero;
            lens.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lens.transform.localScale = new Vector3(0.24f, 0.04f, 0.24f);
            lens.GetComponent<MeshRenderer>().sharedMaterial = mats.flashlightLens;
            Object.DestroyImmediate(lens.GetComponent<Collider>());

            // Altimeter HUD component (identical to Level_2_1)
            GameObject altGo = new GameObject("HUD_Altimeter");
            altGo.AddComponent<DroneAltimeterHUD>();

            return drone;
        }

        private static void ConfigureForestCamera(Transform droneTarget)
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            GameObject camGo = cam.gameObject;
            Camera25D old25D = camGo.GetComponent<Camera25D>();
            if (old25D != null) Object.DestroyImmediate(old25D);

            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 55f;
            camGo.transform.position = droneTarget.position + new Vector3(0f, 13.5f, -10.5f);
            camGo.transform.rotation = Quaternion.Euler(53f, 0f, 0f);

            DynamicCameraDirector director = camGo.GetComponent<DynamicCameraDirector>() ?? camGo.AddComponent<DynamicCameraDirector>();
            SerializedObject dirSo = new SerializedObject(director);
            dirSo.FindProperty("target").objectReferenceValue = droneTarget;
            dirSo.FindProperty("positionSmoothTime").floatValue = 0.24f;
            dirSo.FindProperty("rotationSmoothSpeed").floatValue = 4.2f;
            dirSo.FindProperty("fovSmoothSpeed").floatValue = 4.2f;
            dirSo.FindProperty("allowManualCycleWithC").boolValue = true;
            dirSo.FindProperty("showCameraModeHud").boolValue = true;

            SerializedProperty fallback = dirSo.FindProperty("fallbackPreset");
            fallback.FindPropertyRelative("zoneLabel").stringValue = "PICADO 53° // ARBOLEDA FRONDOSA";
            fallback.FindPropertyRelative("mode").enumValueIndex = (int)CameraPerspectiveMode.IsometricDiorama;
            fallback.FindPropertyRelative("followOffset").vector3Value = new Vector3(0f, 13.5f, -10.5f);
            fallback.FindPropertyRelative("useFixedRotation").boolValue = true;
            fallback.FindPropertyRelative("fixedEulerAngles").vector3Value = new Vector3(53f, 0f, 0f);
            fallback.FindPropertyRelative("fieldOfView").floatValue = 55f;
            fallback.FindPropertyRelative("panOffsetScale").vector3Value = new Vector3(0.08f, 0.04f, 0.06f);
            fallback.FindPropertyRelative("maxPanOffset").floatValue = 2.4f;
            dirSo.ApplyModifiedPropertiesWithoutUndo();

            TreeCameraOcclusionFade occ = camGo.GetComponent<TreeCameraOcclusionFade>() ?? camGo.AddComponent<TreeCameraOcclusionFade>();
            SerializedObject occSo = new SerializedObject(occ);
            occSo.FindProperty("target").objectReferenceValue = droneTarget;
            occSo.FindProperty("probeRadius").floatValue = 0.30f;
            occSo.FindProperty("droneClearanceBack").floatValue = 1.85f;
            occSo.FindProperty("minTreeDistanceFromDrone").floatValue = 2.8f;
            occSo.ApplyModifiedPropertiesWithoutUndo();
            occ.enabled = false; // Disabled so canopies never abruptly pop out when flying near trees

            // Spatial Camera Zones for smooth scenic angling around edges and Bin clearing
            GameObject zonesRoot = new GameObject("Camera_Zones");
            CreateCamZone(zonesRoot.transform, "Zona_Camara_ClaroTacho", new Vector3(-2.5f, 4f, 26.5f),
                new CameraViewPreset
                {
                    zoneLabel = "CLARO DEL TACHO // ZONA DE ACOPIO",
                    mode = CameraPerspectiveMode.IsometricDiorama,
                    followOffset = new Vector3(2.8f, 12.2f, -9.8f),
                    useFixedRotation = true,
                    fixedEulerAngles = new Vector3(51f, -12f, 0f),
                    fieldOfView = 54f,
                    panOffsetScale = new Vector3(0.06f, 0.03f, 0.06f),
                    maxPanOffset = 1.8f
                },
                new Color(0.2f, 0.95f, 0.55f, 0.35f), 5.5f, 10f);

            CreateCamZone(zonesRoot.transform, "Zona_Camara_Oeste", new Vector3(-24f, 4f, 15f),
                new CameraViewPreset
                {
                    zoneLabel = "BOSQUE OESTE // SLALOM ELEVADO",
                    mode = CameraPerspectiveMode.IsometricDiorama,
                    followOffset = new Vector3(3.4f, 13.5f, -10.2f),
                    useFixedRotation = true,
                    fixedEulerAngles = new Vector3(54f, -14f, 0f),
                    fieldOfView = 55f
                },
                new Color(0.25f, 0.78f, 1f, 0.35f), 6.5f, 11f);

            CreateCamZone(zonesRoot.transform, "Zona_Camara_Este", new Vector3(24f, 4f, 15f),
                new CameraViewPreset
                {
                    zoneLabel = "BOSQUE ESTE // SLALOM ELEVADO",
                    mode = CameraPerspectiveMode.IsometricDiorama,
                    followOffset = new Vector3(-3.4f, 13.5f, -10.2f),
                    useFixedRotation = true,
                    fixedEulerAngles = new Vector3(54f, 14f, 0f),
                    fieldOfView = 55f
                },
                new Color(1f, 0.78f, 0.25f, 0.35f), 6.5f, 11f);
        }

        private static void CreateCamZone(
            Transform parent,
            string name,
            Vector3 pos,
            CameraViewPreset preset,
            Color color,
            float inner,
            float blend)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            CameraTransitionZone z = go.AddComponent<CameraTransitionZone>();
            z.Configure(preset, color, inner, blend);
        }

        private static Light ConfigureAtmosphereAndSun()
        {
            RenderSettings.fog = false;
            LevelDataSO level = AssetDatabase.LoadAssetAtPath<LevelDataSO>(LevelAssetPath);
            if (level != null && level.skyboxMaterial != null)
            {
                RenderSettings.skybox = level.skyboxMaterial;
            }
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = level != null ? level.ambientIntensity : 1.1f;

            Light sun = null;
            foreach (Light l in Object.FindObjectsByType<Light>())
            {
                if (l != null && l.type == LightType.Directional)
                {
                    sun = l;
                    break;
                }
            }

            if (sun == null)
            {
                GameObject sunGo = new GameObject("Directional Light");
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            sun.color = level != null ? level.directionalLightColor : new Color(0.98f, 0.99f, 0.94f, 1f);
            sun.intensity = level != null ? level.directionalLightIntensity : 1.25f;
            sun.transform.rotation = Quaternion.Euler(level != null ? level.directionalLightEuler : new Vector3(55f, -20f, 0f));
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            return sun;
        }

        private static LevelSessionController ConfigureLevelSession(Scene scene)
        {
            LevelSessionController session = Object.FindAnyObjectByType<LevelSessionController>();
            if (session == null)
            {
                GameObject go = new GameObject("[LevelSession]");
                session = go.AddComponent<LevelSessionController>();
            }

            CampaignDatabaseSO db = AssetDatabase.LoadAssetAtPath<CampaignDatabaseSO>(CampaignDbPath);
            SerializedObject so = new SerializedObject(session);
            if (db != null) so.FindProperty("campaignDatabase").objectReferenceValue = db;
            so.FindProperty("scenarioId").stringValue = "scenario_02";
            so.FindProperty("levelId").stringValue = "2.2";
            so.FindProperty("showDebugOverlay").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            return session;
        }

        private static void BuildForestHudAndControllers(
            Light sun,
            Light flashlight,
            TrashBinZone binZone,
            LevelSessionController sessionCtrl)
        {
            TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/TrebuchetMS_Bold SDF.asset");
            TMP_FontAsset regularFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/TrebuchetMS_Regular SDF.asset");
            Sprite popupCardSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Shapes/Popup_Card.png");
            Sprite frostedDarkSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Shapes/Panel_FrostedDark.png");
            Sprite greenBtnSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Shapes/Btn_Primary_Green.png");
            Sprite blueBtnSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Shapes/Btn_Blue_Repeat.png");
            Sprite whitePillSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Shapes/Btn_White_Pill.png");
            Sprite starFilledSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Icons/Star_Filled.png");

            GameObject canvasGo = new GameObject("Canvas_LevelHUD");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            LevelObjectiveController objectiveCtrl = canvasGo.AddComponent<LevelObjectiveController>();

            // Top-Left Level Identity Badge
            GameObject levelBadge = CreateUIObject("Badge_LevelInfo", canvasGo.transform);
            RectTransform badgeRt = levelBadge.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0f, 1f);
            badgeRt.anchorMax = new Vector2(0f, 1f);
            badgeRt.pivot = new Vector2(0f, 1f);
            badgeRt.anchoredPosition = new Vector2(28f, -24f);
            badgeRt.sizeDelta = new Vector2(490f, 64f);
            Image badgeBg = levelBadge.AddComponent<Image>();
            if (frostedDarkSprite != null) { badgeBg.sprite = frostedDarkSprite; badgeBg.type = Image.Type.Sliced; }
            else badgeBg.color = new Color(0.06f, 0.13f, 0.18f, 0.85f);
            badgeBg.raycastTarget = false;
            CreateLabel("Text_LevelBadge", levelBadge.transform, boldFont, "NIVEL 2.2  •  LA ARBOLEDA FRONDOSA", 21f,
                Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(16f, 4f), new Vector2(-16f, -4f));

            // Top-Center Daylight / Flashlight Gauge
            GameObject sunBadge = CreateUIObject("Badge_Sunlight", canvasGo.transform);
            RectTransform sunRt = sunBadge.GetComponent<RectTransform>();
            sunRt.anchorMin = new Vector2(0.5f, 1f);
            sunRt.anchorMax = new Vector2(0.5f, 1f);
            sunRt.pivot = new Vector2(0.5f, 1f);
            sunRt.anchoredPosition = new Vector2(-40f, -24f);
            sunRt.sizeDelta = new Vector2(360f, 64f);
            Image sunBg = sunBadge.AddComponent<Image>();
            if (frostedDarkSprite != null) { sunBg.sprite = frostedDarkSprite; sunBg.type = Image.Type.Sliced; }
            else sunBg.color = new Color(0.06f, 0.13f, 0.18f, 0.85f);
            sunBg.raycastTarget = false;

            TextMeshProUGUI sunText = CreateLabel("Text_Sunlight", sunBadge.transform, boldFont, "LUZ DE DÍA  (100%)", 18f,
                Color.white, TextAlignmentOptions.Center, new Vector2(0f, 0.35f), Vector2.one, new Vector2(14f, 0f), new Vector2(-14f, -4f));

            GameObject barBgGo = CreateUIObject("Sunlight_BarBg", sunBadge.transform);
            RectTransform barBgRt = barBgGo.GetComponent<RectTransform>();
            barBgRt.anchorMin = new Vector2(0.08f, 0.14f);
            barBgRt.anchorMax = new Vector2(0.92f, 0.28f);
            barBgRt.offsetMin = Vector2.zero;
            barBgRt.offsetMax = Vector2.zero;
            Image barBgImg = barBgGo.AddComponent<Image>();
            barBgImg.color = new Color(1f, 1f, 1f, 0.18f);

            GameObject barFillGo = CreateUIObject("Sunlight_BarFill", barBgGo.transform);
            StretchFull(barFillGo.GetComponent<RectTransform>());
            Image barFillImg = barFillGo.AddComponent<Image>();
            barFillImg.color = new Color(0.98f, 0.80f, 0.24f, 1f);
            barFillImg.type = Image.Type.Filled;
            barFillImg.fillMethod = Image.FillMethod.Horizontal;
            barFillImg.fillAmount = 1f;

            // Top-Right Objective Banner
            GameObject objPill = CreateUIObject("Objective_Banner", canvasGo.transform);
            RectTransform objRt = objPill.GetComponent<RectTransform>();
            objRt.anchorMin = new Vector2(1f, 1f);
            objRt.anchorMax = new Vector2(1f, 1f);
            objRt.pivot = new Vector2(1f, 1f);
            objRt.anchoredPosition = new Vector2(-28f, -24f);
            objRt.sizeDelta = new Vector2(610f, 64f);
            Image objBg = objPill.AddComponent<Image>();
            objBg.sprite = whitePillSprite;
            objBg.type = Image.Type.Sliced;

            TextMeshProUGUI objTmp = CreateLabel("Text_Objective", objPill.transform, boldFont,
                "OBJETIVO: RESCATA LOS RESIDUOS (0 / 10)", 21f, SlateTextColor,
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(18f, 4f), new Vector2(-18f, -4f));

            // Top-Left slim controls reminder (below level badge so it stays clear of Scene View center and bottom camera banner)
            GameObject hintGo = CreateUIObject("Panel_ControlsHint", canvasGo.transform);
            RectTransform hintRt = hintGo.GetComponent<RectTransform>();
            hintRt.anchorMin = new Vector2(0f, 1f);
            hintRt.anchorMax = new Vector2(0f, 1f);
            hintRt.pivot = new Vector2(0f, 1f);
            hintRt.anchoredPosition = new Vector2(28f, -94f);
            hintRt.sizeDelta = new Vector2(490f, 40f);
            Image hintBg = hintGo.AddComponent<Image>();
            if (frostedDarkSprite != null) { hintBg.sprite = frostedDarkSprite; hintBg.type = Image.Type.Sliced; }
            else hintBg.color = new Color(0.05f, 0.11f, 0.16f, 0.82f);
            hintBg.raycastTarget = false;
            CreateLabel("Text_ControlsHint", hintGo.transform, regularFont,
                "<b>[WASD]</b> Volar  •  <b>[Espacio/Q]</b> Altura  •  <b>[Click/F]</b> Garra  •  <b>[C]</b> Cámara",
                14f, new Color(0.86f, 0.94f, 0.98f, 1f), TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f));

            // Victory Popup
            GameObject overlay = CreateUIObject("Popup_Victory", canvasGo.transform);
            StretchFull(overlay.GetComponent<RectTransform>());
            Image dim = overlay.AddComponent<Image>();
            dim.color = new Color32(10, 24, 32, 175);
            overlay.AddComponent<CanvasGroup>();
            UIPopupWindow victoryPopup = overlay.AddComponent<UIPopupWindow>();

            GameObject card = CreateUIObject("Card", overlay.transform);
            RectTransform cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(780f, 480f);
            Image cardImg = card.AddComponent<Image>();
            cardImg.sprite = popupCardSprite;
            cardImg.type = Image.Type.Sliced;

            TextMeshProUGUI titleTmp = CreateLabel("Text_Title", card.transform, boldFont, "¡BOSQUE LIMPIO!", 44f,
                new Color32(28, 146, 62, 255), TextAlignmentOptions.Center, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(40f, -96f), new Vector2(-40f, -24f));

            GameObject starsRow = CreateUIObject("Stars_Row", card.transform);
            RectTransform starsRt = starsRow.GetComponent<RectTransform>();
            starsRt.anchorMin = new Vector2(0.5f, 1f);
            starsRt.anchorMax = new Vector2(0.5f, 1f);
            starsRt.pivot = new Vector2(0.5f, 1f);
            starsRt.anchoredPosition = new Vector2(0f, -104f);
            starsRt.sizeDelta = new Vector2(240f, 64f);
            HorizontalLayoutGroup starsHlg = starsRow.AddComponent<HorizontalLayoutGroup>();
            starsHlg.spacing = 16f;
            starsHlg.childAlignment = TextAnchor.MiddleCenter;
            starsHlg.childControlWidth = false;
            starsHlg.childControlHeight = false;
            for (int i = 0; i < 3; i++)
            {
                GameObject sGo = CreateUIObject($"Star_{i + 1}", starsRow.transform);
                sGo.GetComponent<RectTransform>().sizeDelta = new Vector2(56f, 56f);
                Image sImg = sGo.AddComponent<Image>();
                sImg.sprite = starFilledSprite;
                sImg.preserveAspect = true;
                sImg.raycastTarget = false;
            }

            TextMeshProUGUI msgTmp = CreateLabel("Text_Message", card.transform, regularFont,
                "¡Has recuperado los 10 residuos de La Arboleda Frondosa antes de la medianoche!", 24f,
                SlateTextColor, TextAlignmentOptions.Center, Vector2.zero, Vector2.one,
                new Vector2(52f, 132f), new Vector2(-52f, -176f));

            GameObject btnRow = CreateUIObject("Buttons_Row", card.transform);
            RectTransform btnRowRt = btnRow.GetComponent<RectTransform>();
            btnRowRt.anchorMin = new Vector2(0.5f, 0f);
            btnRowRt.anchorMax = new Vector2(0.5f, 0f);
            btnRowRt.pivot = new Vector2(0.5f, 0f);
            btnRowRt.anchoredPosition = new Vector2(0f, 34f);
            btnRowRt.sizeDelta = new Vector2(700f, 76f);
            HorizontalLayoutGroup btnHlg = btnRow.AddComponent<HorizontalLayoutGroup>();
            btnHlg.spacing = 18f;
            btnHlg.childAlignment = TextAnchor.MiddleCenter;
            btnHlg.childControlWidth = false;
            btnHlg.childControlHeight = false;

            Button routeBtn = CreatePopupButton("Btn_Ruta", btnRow.transform, whitePillSprite, SlateTextColor, boldFont, "RUTA", 180f);
            Button retryBtn = CreatePopupButton("Btn_Repetir", btnRow.transform, blueBtnSprite, Color.white, boldFont, "REPETIR", 200f);
            Button nextBtn = CreatePopupButton("Btn_Siguiente", btnRow.transform, greenBtnSprite, Color.white, boldFont, "SIGUIENTE", 250f);

            SerializedObject popSo = new SerializedObject(victoryPopup);
            popSo.FindProperty("cardTransform").objectReferenceValue = cardRt;
            popSo.ApplyModifiedPropertiesWithoutUndo();
            overlay.SetActive(false);

            SerializedObject objSo = new SerializedObject(objectiveCtrl);
            objSo.FindProperty("trashBin").objectReferenceValue = binZone;
            objSo.FindProperty("sessionController").objectReferenceValue = sessionCtrl;
            objSo.FindProperty("targetTrashCountOverride").intValue = 10;
            objSo.FindProperty("objectiveHudText").objectReferenceValue = objTmp;
            objSo.FindProperty("victoryPopup").objectReferenceValue = victoryPopup;
            objSo.FindProperty("victoryTitleText").objectReferenceValue = titleTmp;
            objSo.FindProperty("victoryMessageText").objectReferenceValue = msgTmp;
            objSo.FindProperty("nextButton").objectReferenceValue = nextBtn;
            objSo.FindProperty("retryButton").objectReferenceValue = retryBtn;
            objSo.FindProperty("routeButton").objectReferenceValue = routeBtn;
            objSo.ApplyModifiedPropertiesWithoutUndo();

            // Disable Canvas component in EditMode so it NEVER renders floating text in Scene View;
            // ParkDarkeningController.Start() enables it cleanly on frame 1 when pressing Play.
            canvas.enabled = false;

            // Darkening Controller
            GameObject ctrlRoot = new GameObject("[Forest_Controllers]");
            ParkDarkeningController darkCtrl = ctrlRoot.AddComponent<ParkDarkeningController>();
            SerializedObject darkSo = new SerializedObject(darkCtrl);
            darkSo.FindProperty("directionalLight").objectReferenceValue = sun;
            darkSo.FindProperty("droneFlashlight").objectReferenceValue = flashlight;
            darkSo.FindProperty("startDelaySeconds").floatValue = 8f;
            darkSo.FindProperty("darkenDurationSeconds").floatValue = 95f;
            darkSo.FindProperty("hudCanvas").objectReferenceValue = canvas;
            darkSo.FindProperty("darknessHudText").objectReferenceValue = sunText;
            darkSo.FindProperty("darknessBarFill").objectReferenceValue = barFillImg;
            darkSo.ApplyModifiedPropertiesWithoutUndo();

            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) SetLayerRecursively(canvasGo, uiLayer);
            Tools.visibleLayers &= ~(1 << 5);
            SceneVisibilityManager.instance.Hide(canvasGo, true);
        }

        // =====================================================================
        // 7. HELPERS
        // =====================================================================
        private static void CleanupExistingBuildObjects(Scene scene)
        {
            string[] names =
            {
                "Terreno_Arboleda", "Entorno_Arboleda", "Basura_Bosque",
                "Prop_TachoParque_Acopio", "Limites_Mapa", "HUD_Altimeter",
                "Camera_Zones", "Canvas_LevelHUD", "[Forest_Controllers]"
            };

            HashSet<string> targetNames = new HashSet<string>(names);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (targetNames.Contains(root.name))
                {
                    Object.DestroyImmediate(root);
                }
            }
        }

        private static Vector3 SampleTerrainPoint(Terrain terrain, float x, float z)
        {
            float y = terrain != null ? terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y : 0f;
            return new Vector3(x, y, z);
        }

        private static float Jitter(System.Random rng, float amplitude)
        {
            return ((float)rng.NextDouble() * 2f - 1f) * amplitude;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) go.layer = uiLayer;
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void SetLayerRecursively(GameObject root, int layer)
        {
            root.layer = layer;
            foreach (Transform child in root.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static TextMeshProUGUI CreateLabel(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string text,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreatePopupButton(
            string name,
            Transform parent,
            Sprite bgSprite,
            Color textColor,
            TMP_FontAsset font,
            string label,
            float width)
        {
            GameObject go = CreateUIObject(name, parent);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(width, 68f);
            Image img = go.AddComponent<Image>();
            img.sprite = bgSprite;
            img.type = Image.Type.Sliced;
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            go.AddComponent<UIButtonFX>();
            CreateLabel("Label", go.transform, font, label, 23f, textColor, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(10f, 4f), new Vector2(-10f, 0f));
            return btn;
        }
    }
}
