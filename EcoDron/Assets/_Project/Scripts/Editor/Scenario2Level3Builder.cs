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
    /// Builds Scenario 2 Level 3 (Level_2_3.unity - "El Invernadero / Ruinas del Viento")
    /// inspired by the vibrant Low Poly overgrown stone-arch courtyard with autumn/emerald trees,
    /// hollow logs, glowing crystals, 12 waste items, and periodic wind gusts.
    /// Every prefab keeps colliders/scripts on Root and visual meshes inside Visual_Placeholder.
    /// </summary>
    public static class Scenario2Level3Builder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Scenarios/Scenario_02_Jardines/Level_2_3.unity";
        private const string LevelAssetPath = "Assets/_Project/Data/Levels/Level_2_3.asset";
        private const string CampaignDbPath = "Assets/_Project/Data/CampaignDatabase.asset";
        private const string TerrainAssetPath = "Assets/_Project/Scenes/Scenarios/Scenario_02_Jardines/Terrain_Level_2_3.asset";
        private const string MeshFolder = "Assets/_Project/Meshes/Scenario_02_Level3";
        private const string MatFolder = "Assets/_Project/Materials/Scenario_02_Level3";
        private const string PrefabFolder = "Assets/_Project/Prefabs/Objects/Scenery_2_Level3";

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

        private struct L3Palette
        {
            public Material stoneLight;
            public Material stoneMid;
            public Material mossBright;
            public Material vineLeaf;
            public Material barkWarm;
            public Material barkHollowDark;
            public Material woodPlank;
            public Material canopyLime;
            public Material canopyOlive;
            public Material canopyOrange;
            public Material canopyPine;
            public Material crystalCyan;
            public Material crystalViolet;
            public Material crystalAmber;
            public Material windSwirl;
            public Material chimeGold;
            public Material binBeacon;
        }

        private struct L3Meshes
        {
            public Mesh block;
            public Mesh octagon;
            public Mesh icosphere;
            public Mesh rock;
            public Mesh cone;
            public Mesh trunk;
            public Mesh crystal;
            public Mesh windSwirl;
        }

        private struct L3Prefabs
        {
            public GameObject stoneArch;
            public GameObject lowWall;
            public GameObject cornerWallL;
            public GameObject brokenColumn;
            public GameObject hollowLog;
            public GameObject crystalCyan;
            public GameObject crystalViolet;
            public GameObject crystalAmber;
            public GameObject woodFence;
            public GameObject pineTree;
            public GameObject greenTree;
            public GameObject orangeTree;
            public GameObject windChime;
            public GameObject mossyRock;
            public GameObject bush;
            public GameObject windSwirl;
        }

        [MenuItem("EcoDron/12. Build Scenario 2-3 LowPoly Wind Sanctuary", false, 27)]
        public static void BuildLevel3Scene()
        {
            EnsureFolder(MeshFolder);
            EnsureFolder(MatFolder);
            EnsureFolder(PrefabFolder);

            L3Palette mats = CreateMaterials();
            L3Meshes meshes = CreateFacetedMeshes();
            L3Prefabs prefabs = CreateReplaceablePrefabs(meshes, mats);
            AssetDatabase.SaveAssets();

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            CleanupExistingBuildObjects(scene);

            // 1. Lighting & Skybox (keep fog OFF so URP shader variants remain lightweight)
            ConfigureAtmosphereAndSun();

            // 2. Terrain (260x48x260 with cross-shaped courtyard dirt trails & 360 forested hills)
            Terrain terrain = CreateOrUpdateTerrain();

            // 3. Scene Containers
            Transform envRoot = new GameObject("Entorno_Santuario").transform;
            Transform ruinsRoot = new GameObject("Ruinas_Jardin").transform;
            ruinsRoot.SetParent(envRoot, false);
            Transform crystalsRoot = new GameObject("Cristales_Luminosos").transform;
            crystalsRoot.SetParent(envRoot, false);
            Transform treesRoot = new GameObject("Arboles_Jardin").transform;
            treesRoot.SetParent(envRoot, false);
            Transform perimeterRoot = new GameObject("Arboles_Perimetro").transform;
            perimeterRoot.SetParent(envRoot, false);
            Transform windFxRoot = new GameObject("Efectos_Viento").transform;
            windFxRoot.SetParent(envRoot, false);
            Transform wasteRoot = new GameObject("Basura_Viento").transform;

            Vector3 spawnGround = SampleTerrainPoint(terrain, 0f, -6.5f);
            Vector3 binGround = SampleTerrainPoint(terrain, -7.2f, 27.5f);

            // 4. Populate Ruined Garden Sanctuary (matching user reference image!)
            PopulateRuinsAndLogs(terrain, prefabs, ruinsRoot);
            PopulateCrystalsAndProps(terrain, prefabs, crystalsRoot);
            List<Transform> chimes = PopulateGardenTreesAndChimes(terrain, prefabs, treesRoot);
            PopulatePerimeterForest(terrain, prefabs, perimeterRoot);
            List<Transform> swirls = SpawnWindSwirls(terrain, prefabs, windFxRoot);

            // 5. Bin clearing + 12 Waste items (matching Level_2_3.asset wasteCount = 12)
            TrashBinZone binZone = PlaceTrashBin(binGround, mats);
            PlaceTwelveWasteItems(terrain, wasteRoot);

            // 6. Boundaries + Ceiling
            BuildPlayAreaBoundaries();

            // 7. EcoDron 3D + Altimeter
            GameObject drone = ConfigureOrSpawnEcoDron(scene, spawnGround + new Vector3(0f, 2.8f, 0f));

            // 8. Elevated Diorama Camera + Spatial Zones
            ConfigureCourtyardCamera(drone.transform);

            // 9. Session + HUD + Objective (12) + Periodic Wind Gust Controller
            LevelSessionController sessionCtrl = ConfigureLevelSession();
            BuildHudAndWindController(binZone, sessionCtrl, swirls.ToArray(), chimes.ToArray());

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Scenario2Level3Builder] Level_2_3.unity construida con arcos de piedra, muros musgosos, cristales, troncos huecos, 12 residuos y ráfagas de viento.");
        }

        public static void BuildAndVerifyBatchmode()
        {
            BuildLevel3Scene();

            string artifactDir = @"C:\Users\Julio\.gemini\antigravity\brain\c98a9a70-34ce-4f0e-b45c-74e6479a0c63";
            Directory.CreateDirectory(artifactDir);

            Camera cam = Camera.main;
            ParkWindGustController wind = Object.FindAnyObjectByType<ParkWindGustController>();
            TrashBinZone[] bins = Object.FindObjectsByType<TrashBinZone>();
            GrabbableObject[] waste = Object.FindObjectsByType<GrabbableObject>();
            Terrain terrain = Object.FindAnyObjectByType<Terrain>();

            Debug.Log($"[VERIFY_2_3] Waste={waste.Length}, Bins={bins.Length}, Terrain={(terrain != null)}, WindCtrl={(wind != null)}, MainCam={(cam != null)}");

            if (cam != null)
            {
                bool prevAsync = ShaderUtil.allowAsyncCompilation;
                ShaderUtil.allowAsyncCompilation = false;
                Vector3 origPos = cam.transform.position;
                Quaternion origRot = cam.transform.rotation;
                try
                {
                    // Spawn framing
                    RenderCameraToPng(cam, Path.Combine(artifactDir, "level_2_3_spawn.png"), 1024, 576);

                    // Elevated diorama overview framing the central arches, maze, crystals & autumn/pine trees
                    cam.transform.position = new Vector3(0f, 27.5f, -9.5f);
                    cam.transform.rotation = Quaternion.Euler(46f, 0f, 0f);
                    RenderCameraToPng(cam, Path.Combine(artifactDir, "level_2_3_diorama.png"), 1024, 576);
                }
                finally
                {
                    cam.transform.position = origPos;
                    cam.transform.rotation = origRot;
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
        // 1. MATERIALS (Lean URP Lit + GPU Instancing)
        // =====================================================================
        private static L3Palette CreateMaterials()
        {
            return new L3Palette
            {
                stoneLight = GetOrCreateLitMaterial("M_LP3_Piedra_Clara", new Color(0.66f, 0.68f, 0.65f), 0.14f),
                stoneMid = GetOrCreateLitMaterial("M_LP3_Piedra_Media", new Color(0.51f, 0.54f, 0.52f), 0.16f),
                mossBright = GetOrCreateLitMaterial("M_LP3_Musgo_Vivo", new Color(0.42f, 0.67f, 0.22f), 0.14f),
                vineLeaf = GetOrCreateLitMaterial("M_LP3_Enredadera", new Color(0.28f, 0.56f, 0.22f), 0.15f),
                barkWarm = GetOrCreateLitMaterial("M_LP3_Corteza", new Color(0.46f, 0.29f, 0.16f), 0.12f),
                barkHollowDark = GetOrCreateLitMaterial("M_LP3_Tronco_Hueco", new Color(0.22f, 0.13f, 0.08f), 0.08f),
                woodPlank = GetOrCreateLitMaterial("M_LP3_Madera_Cerca", new Color(0.56f, 0.37f, 0.21f), 0.16f),
                canopyLime = GetOrCreateLitMaterial("M_LP3_Copa_Lima", new Color(0.48f, 0.68f, 0.22f), 0.14f),
                canopyOlive = GetOrCreateLitMaterial("M_LP3_Copa_Bosque", new Color(0.24f, 0.50f, 0.22f), 0.14f),
                canopyOrange = GetOrCreateLitMaterial("M_LP3_Copa_Otono", new Color(0.90f, 0.48f, 0.14f), 0.16f),
                canopyPine = GetOrCreateLitMaterial("M_LP3_Pino_Esmeralda", new Color(0.18f, 0.44f, 0.24f), 0.14f),
                crystalCyan = GetOrCreateEmissiveMaterial("M_LP3_Cristal_Cian", new Color(0.24f, 0.88f, 1.00f), new Color(0.14f, 0.72f, 0.96f) * 1.15f, 0.75f),
                crystalViolet = GetOrCreateEmissiveMaterial("M_LP3_Cristal_Violeta", new Color(0.68f, 0.34f, 0.96f), new Color(0.56f, 0.22f, 0.88f) * 1.10f, 0.75f),
                crystalAmber = GetOrCreateEmissiveMaterial("M_LP3_Cristal_Ambar", new Color(1.00f, 0.64f, 0.16f), new Color(0.96f, 0.52f, 0.10f) * 1.10f, 0.75f),
                windSwirl = GetOrCreateEmissiveMaterial("M_LP3_Racha_Viento", new Color(0.88f, 0.96f, 1.00f), new Color(0.65f, 0.86f, 0.98f) * 0.85f, 0.45f),
                chimeGold = GetOrCreateLitMaterial("M_LP3_Campana", new Color(0.84f, 0.72f, 0.46f), 0.45f),
                binBeacon = GetOrCreateEmissiveMaterial("M_LP3_Tacho_Beacon", new Color(0.95f, 0.72f, 0.15f), new Color(0.95f, 0.72f, 0.15f) * 1.35f, 0.7f)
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
        // 2. FACETED LOW POLY MESHES
        // =====================================================================
        private static L3Meshes CreateFacetedMeshes()
        {
            return new L3Meshes
            {
                block = CreateOrUpdateMeshAsset("Mesh_LP3_StoneBlock", BuildFacetedBox()),
                octagon = CreateOrUpdateMeshAsset("Mesh_LP3_OctagonPrism", BuildFacetedPrism(8, 0.50f, 0.46f, 1f)),
                icosphere = CreateOrUpdateMeshAsset("Mesh_LP3_Icosphere", BuildFacetedIcosphere(1, 0f, 303)),
                rock = CreateOrUpdateMeshAsset("Mesh_LP3_Rock", BuildFacetedIcosphere(1, 0.25f, 707)),
                cone = CreateOrUpdateMeshAsset("Mesh_LP3_PineCone", BuildFacetedPrism(6, 1.0f, 0.08f, 1f)),
                trunk = CreateOrUpdateMeshAsset("Mesh_LP3_Trunk", BuildFacetedPrism(6, 0.44f, 0.24f, 1f)),
                crystal = CreateOrUpdateMeshAsset("Mesh_LP3_Crystal", BuildCrystalShardMesh()),
                windSwirl = CreateOrUpdateMeshAsset("Mesh_LP3_WindSwirl", BuildWindRibbonMesh())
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

        private static Mesh BuildFacetedBox()
        {
            List<Vector3> verts = new List<Vector3>
            {
                new Vector3(-0.5f, -0.5f, -0.5f), new Vector3( 0.5f, -0.5f, -0.5f),
                new Vector3( 0.5f,  0.5f, -0.5f), new Vector3(-0.5f,  0.5f, -0.5f),
                new Vector3(-0.5f, -0.5f,  0.5f), new Vector3( 0.5f, -0.5f,  0.5f),
                new Vector3( 0.5f,  0.5f,  0.5f), new Vector3(-0.5f,  0.5f,  0.5f)
            };
            List<int> tris = new List<int>
            {
                0,2,1, 0,3,2, // Front (-Z)
                4,5,6, 4,6,7, // Back (+Z)
                3,6,2, 3,7,6, // Top (+Y)
                0,1,5, 0,5,4, // Bottom (-Y)
                0,4,7, 0,7,3, // Left (-X)
                1,2,6, 1,6,5  // Right (+X)
            };
            return ToFlatShadedMesh(verts, tris);
        }

        private static Mesh BuildCrystalShardMesh()
        {
            List<Vector3> verts = new List<Vector3> { Vector3.zero, new Vector3(0f, 1.35f, 0f) };
            const int sides = 5;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.24f, 0f, Mathf.Sin(a) * 0.24f));
                verts.Add(new Vector3(Mathf.Cos(a + 0.15f) * 0.30f, 0.92f, Mathf.Sin(a + 0.15f) * 0.30f));
            }
            List<int> tris = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                int b0 = 2 + i * 2, t0 = b0 + 1;
                int b1 = 2 + next * 2, t1 = b1 + 1;
                tris.Add(b0); tris.Add(t0); tris.Add(b1);
                tris.Add(b1); tris.Add(t0); tris.Add(t1);
                tris.Add(1); tris.Add(t1); tris.Add(t0);
                tris.Add(0); tris.Add(b0); tris.Add(b1);
            }
            return ToFlatShadedMesh(verts, tris);
        }

        private static Mesh BuildWindRibbonMesh()
        {
            // S-curve streamlined ribbon floating horizontally along X/Z
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();
            const int segs = 12;
            for (int i = 0; i <= segs; i++)
            {
                float u = (float)i / segs;
                float x = (u - 0.5f) * 3.8f;
                float z = Mathf.Sin(u * Mathf.PI * 2f) * 0.55f;
                float width = Mathf.Sin(u * Mathf.PI) * 0.14f + 0.02f;
                verts.Add(new Vector3(x, 0.04f, z - width));
                verts.Add(new Vector3(x, 0.04f, z + width));
                verts.Add(new Vector3(x, -0.04f, z));
            }
            for (int i = 0; i < segs; i++)
            {
                int a = i * 3, b = a + 3;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(b); tris.Add(a + 1); tris.Add(b + 1);
                tris.Add(a + 2); tris.Add(a); tris.Add(b);
                tris.Add(b); tris.Add(b + 2); tris.Add(a + 2);
            }
            return ToFlatShadedMesh(verts, tris);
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
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
                1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
                4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };
            for (int s = 0; s < subdivisions; s++)
            {
                Dictionary<long, int> cache = new Dictionary<long, int>();
                List<int> nextTris = new List<int>(tris.Count * 4);
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = GetMid(a, b, baseVerts, cache), bc = GetMid(b, c, baseVerts, cache), ca = GetMid(c, a, baseVerts, cache);
                    nextTris.Add(a); nextTris.Add(ab); nextTris.Add(ca);
                    nextTris.Add(b); nextTris.Add(bc); nextTris.Add(ab);
                    nextTris.Add(c); nextTris.Add(ca); nextTris.Add(bc);
                    nextTris.Add(ab); nextTris.Add(bc); nextTris.Add(ca);
                }
                tris = nextTris;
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

        private static int GetMid(int i1, int i2, List<Vector3> verts, Dictionary<long, int> cache)
        {
            long key = ((long)Mathf.Min(i1, i2) << 32) + Mathf.Max(i1, i2);
            if (cache.TryGetValue(key, out int cached)) return cached;
            int idx = verts.Count;
            verts.Add(((verts[i1] + verts[i2]) * 0.5f).normalized);
            cache[key] = idx;
            return idx;
        }

        private static Mesh BuildFacetedPrism(int sides, float bottomRadius, float topRadius, float height)
        {
            List<Vector3> verts = new List<Vector3> { Vector3.zero, new Vector3(0f, height, 0f) };
            List<int> tris = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float ang = i * Mathf.PI * 2f / sides;
                verts.Add(new Vector3(Mathf.Cos(ang) * bottomRadius, 0f, Mathf.Sin(ang) * bottomRadius));
                verts.Add(new Vector3(Mathf.Cos(ang) * topRadius, height, Mathf.Sin(ang) * topRadius));
            }
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                int b0 = 2 + i * 2, t0 = b0 + 1, b1 = 2 + next * 2, t1 = b1 + 1;
                tris.Add(b0); tris.Add(t0); tris.Add(b1);
                tris.Add(b1); tris.Add(t0); tris.Add(t1);
                tris.Add(0); tris.Add(b0); tris.Add(b1);
                tris.Add(1); tris.Add(t1); tris.Add(t0);
            }
            return ToFlatShadedMesh(verts, tris);
        }

        private static Mesh ToFlatShadedMesh(List<Vector3> verts, List<int> tris)
        {
            Vector3[] fVerts = new Vector3[tris.Count];
            int[] fTris = new int[tris.Count];
            Vector2[] uvs = new Vector2[tris.Count];
            for (int i = 0; i < tris.Count; i++)
            {
                fVerts[i] = verts[tris[i]];
                fTris[i] = i;
                uvs[i] = new Vector2(fVerts[i].x + 0.5f, fVerts[i].z + 0.5f);
            }
            Mesh m = new Mesh();
            m.vertices = fVerts;
            m.triangles = fTris;
            m.uv = uvs;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // =====================================================================
        // 3. REPLACEABLE LOW POLY PREFABS (Root -> Visual_Placeholder)
        // =====================================================================
        private static L3Prefabs CreateReplaceablePrefabs(L3Meshes meshes, L3Palette mats)
        {
            return new L3Prefabs
            {
                stoneArch = BuildStoneArchPrefab(meshes, mats),
                lowWall = BuildLowRuinedWallPrefab(meshes, mats),
                cornerWallL = BuildCornerWallLPrefab(meshes, mats),
                brokenColumn = BuildBrokenColumnPrefab(meshes, mats),
                hollowLog = BuildHollowLogPrefab(meshes, mats),
                crystalCyan = BuildCrystalPrefab("LP3_Cristal_Cian", meshes, mats, mats.crystalCyan),
                crystalViolet = BuildCrystalPrefab("LP3_Cristal_Violeta", meshes, mats, mats.crystalViolet),
                crystalAmber = BuildCrystalPrefab("LP3_Cristal_Ambar", meshes, mats, mats.crystalAmber),
                woodFence = BuildWoodFencePrefab(meshes, mats),
                pineTree = BuildPineTreePrefab(meshes, mats),
                greenTree = BuildRoundTreePrefab("LP3_Arbol_Verde", meshes, mats, mats.canopyLime, mats.canopyOlive),
                orangeTree = BuildRoundTreePrefab("LP3_Arbol_Naranja", meshes, mats, mats.canopyOrange, mats.canopyOrange),
                windChime = BuildWindChimePrefab(meshes, mats),
                mossyRock = BuildMossyRockPrefab(meshes, mats),
                bush = BuildBushPrefab(meshes, mats),
                windSwirl = BuildWindSwirlPrefab(meshes, mats)
            };
        }

        private static GameObject BuildStoneArchPrefab(L3Meshes meshes, L3Palette mats)
        {
            GameObject root = new GameObject("LP3_Arco_Piedra_Musgo");

            // Colliders on Root leaving center doorway wide open (4.2m wide x 4.0m high)
            BoxCollider leftPillar = root.AddComponent<BoxCollider>();
            leftPillar.center = new Vector3(-2.65f, 1.95f, 0f);
            leftPillar.size = new Vector3(1.1f, 3.9f, 1.15f);

            BoxCollider rightPillar = root.AddComponent<BoxCollider>();
            rightPillar.center = new Vector3(2.65f, 1.95f, 0f);
            rightPillar.size = new Vector3(1.1f, 3.9f, 1.15f);

            BoxCollider topBeam = root.AddComponent<BoxCollider>();
            topBeam.center = new Vector3(0f, 4.7f, 0f);
            topBeam.size = new Vector3(4.8f, 1.25f, 1.15f);

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);

            // Segmented curved stone arch blocks
            const int segments = 9;
            for (int i = 0; i < segments; i++)
            {
                float t = (float)i / (segments - 1);
                float angleDeg = Mathf.Lerp(172f, 8f, t);
                float rad = angleDeg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * 2.55f, 2.55f + Mathf.Sin(rad) * 2.35f, 0f);
                Material stoneMat = (i % 2 == 0) ? mats.stoneLight : mats.stoneMid;
                AddMeshPart($"Arco_Bloque_{i}", visual.transform, meshes.block, stoneMat,
                    pos, new Vector3(0f, 0f, angleDeg - 90f), new Vector3(0.95f, 1.05f, 1.05f));
            }

            // Left & Right Stone Pillar Bases
            AddMeshPart("Pilar_Izq_Base", visual.transform, meshes.block, mats.stoneMid,
                new Vector3(-2.65f, 0.70f, 0f), Vector3.zero, new Vector3(1.15f, 1.4f, 1.18f));
            AddMeshPart("Pilar_Izq_Sup", visual.transform, meshes.block, mats.stoneLight,
                new Vector3(-2.60f, 1.95f, 0f), new Vector3(0f, 4f, 0f), new Vector3(0.98f, 1.2f, 1.05f));

            AddMeshPart("Pilar_Der_Base", visual.transform, meshes.block, mats.stoneMid,
                new Vector3(2.65f, 0.70f, 0f), Vector3.zero, new Vector3(1.15f, 1.4f, 1.18f));
            AddMeshPart("Pilar_Der_Sup", visual.transform, meshes.block, mats.stoneLight,
                new Vector3(2.60f, 1.95f, 0f), new Vector3(0f, -5f, 0f), new Vector3(0.98f, 1.2f, 1.05f));

            // Moss caps & trailing vines on the arch
            AddMeshPart("Musgo_Cumbre", visual.transform, meshes.rock, mats.mossBright,
                new Vector3(-0.35f, 5.25f, 0f), new Vector3(0f, 20f, 8f), new Vector3(1.25f, 0.35f, 0.95f));
            AddMeshPart("Musgo_Lado_Izq", visual.transform, meshes.rock, mats.vineLeaf,
                new Vector3(-2.15f, 3.65f, 0.45f), new Vector3(12f, 0f, -20f), new Vector3(0.55f, 0.65f, 0.42f));
            AddMeshPart("Musgo_Lado_Der", visual.transform, meshes.rock, mats.mossBright,
                new Vector3(2.10f, 3.85f, -0.42f), new Vector3(-10f, 35f, 15f), new Vector3(0.62f, 0.55f, 0.45f));

            return SaveAsPrefab(root, $"{PrefabFolder}/LP3_Arco_Piedra_Musgo.prefab");
        }

        private static GameObject BuildLowRuinedWallPrefab(L3Meshes meshes, L3Palette mats)
        {
            GameObject root = new GameObject("LP3_Muro_Ruina_Bajo");
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.05f, 0f);
            col.size = new Vector3(4.5f, 2.1f, 0.95f);

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);

            AddMeshPart("Muro_Base", visual.transform, meshes.block, mats.stoneMid,
                new Vector3(0f, 0.42f, 0f), Vector3.zero, new Vector3(4.45f, 0.84f, 0.92f));
            AddMeshPart("Muro_Bloque_Izq", visual.transform, meshes.block, mats.stoneLight,
                new Vector3(-1.35f, 1.22f, 0f), Vector3.zero, new Vector3(1.55f, 0.78f, 0.85f));
            AddMeshPart("Muro_Bloque_Centro", visual.transform, meshes.block, mats.stoneMid,
                new Vector3(0.15f, 1.28f, 0f), new Vector3(0f, 2f, 0f), new Vector3(1.30f, 0.88f, 0.86f));
            AddMeshPart("Muro_Bloque_Der", visual.transform, meshes.block, mats.stoneLight,
                new Vector3(1.48f, 1.08f, 0f), new Vector3(0f, -3f, 0f), new Vector3(1.22f, 0.52f, 0.84f));
            AddMeshPart("Muro_Remate_Alto", visual.transform, meshes.block, mats.stoneLight,
                new Vector3(-0.65f, 1.82f, 0f), Vector3.zero, new Vector3(1.25f, 0.44f, 0.80f));

            AddMeshPart("Musgo_Techo_1", visual.transform, meshes.rock, mats.mossBright,
                new Vector3(-0.75f, 2.02f, 0f), new Vector3(0f, 15f, 0f), new Vector3(0.95f, 0.28f, 0.65f));
            AddMeshPart("Musgo_Techo_2", visual.transform, meshes.rock, mats.vineLeaf,
                new Vector3(1.35f, 1.35f, 0.25f), new Vector3(8f, 45f, 0f), new Vector3(0.75f, 0.30f, 0.55f));

            return SaveAsPrefab(root, $"{PrefabFolder}/LP3_Muro_Ruina_Bajo.prefab");
        }

        private static GameObject BuildCornerWallLPrefab(L3Meshes meshes, L3Palette mats)
        {
            GameObject root = new GameObject("LP3_Muro_Esquina_L");
            BoxCollider colA = root.AddComponent<BoxCollider>();
            colA.center = new Vector3(1.5f, 1.05f, 0f);
            colA.size = new Vector3(3.6f, 2.1f, 0.92f);

            BoxCollider colB = root.AddComponent<BoxCollider>();
            colB.center = new Vector3(0f, 1.05f, 1.5f);
            colB.size = new Vector3(0.92f, 2.1f, 3.6f);

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);

            // Cornerstone
            AddMeshPart("Esquina_Pilar", visual.transform, meshes.block, mats.stoneLight,
                new Vector3(0f, 1.05f, 0f), Vector3.zero, new Vector3(1.05f, 2.1f, 1.05f));
            // Arm X
            AddMeshPart("Ala_X_Base", visual.transform, meshes.block, mats.stoneMid,
                new Vector3(1.65f, 0.45f, 0f), Vector3.zero, new Vector3(3.2f, 0.90f, 0.88f));
            AddMeshPart("Ala_X_Sup", visual.transform, meshes.block, mats.stoneLight,
                new Vector3(1.30f, 1.30f, 0f), Vector3.zero, new Vector3(2.2f, 0.80f, 0.82f));
            // Arm Z
            AddMeshPart("Ala_Z_Base", visual.transform, meshes.block, mats.stoneMid,
                new Vector3(0f, 0.45f, 1.65f), Vector3.zero, new Vector3(0.88f, 0.90f, 3.2f));
            AddMeshPart("Ala_Z_Sup", visual.transform, meshes.block, mats.stoneLight,
                new Vector3(0f, 1.30f, 1.25f), Vector3.zero, new Vector3(0.82f, 0.80f, 2.1f));

            AddMeshPart("Musgo_Esquina", visual.transform, meshes.rock, mats.mossBright,
                new Vector3(0.25f, 2.08f, 0.20f), Vector3.zero, new Vector3(0.88f, 0.28f, 0.88f));
            AddMeshPart("Musgo_Ala", visual.transform, meshes.rock, mats.vineLeaf,
                new Vector3(2.55f, 0.92f, 0.1f), new Vector3(0f, 30f, 0f), new Vector3(0.75f, 0.26f, 0.58f));

            return SaveAsPrefab(root, $"{PrefabFolder}/LP3_Muro_Esquina_L.prefab");
        }

        private static GameObject BuildBrokenColumnPrefab(L3Meshes meshes, L3Palette mats)
        {
            GameObject root = new GameObject("LP3_Columna_Rota");
            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.5f, 0f);
            col.radius = 0.56f;
            col.height = 3.0f;

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);
            AddMeshPart("Pedestal", visual.transform, meshes.block, mats.stoneMid,
                new Vector3(0f, 0.25f, 0f), Vector3.zero, new Vector3(1.25f, 0.50f, 1.25f));
            AddMeshPart("Fuste", visual.transform, meshes.octagon, mats.stoneLight,
                new Vector3(0f, 0.50f, 0f), Vector3.zero, new Vector3(0.95f, 2.20f, 0.95f));
            AddMeshPart("Capitel_Roto", visual.transform, meshes.block, mats.stoneMid,
                new Vector3(0.05f, 2.78f, -0.04f), new Vector3(5f, 18f, -8f), new Vector3(1.08f, 0.36f, 1.02f));
            AddMeshPart("Musgo_Columna", visual.transform, meshes.rock, mats.mossBright,
                new Vector3(0f, 2.98f, 0f), Vector3.zero, new Vector3(0.65f, 0.24f, 0.65f));

            return SaveAsPrefab(root, $"{PrefabFolder}/LP3_Columna_Rota.prefab");
        }

        private static GameObject BuildHollowLogPrefab(L3Meshes meshes, L3Palette mats)
        {
            GameObject root = new GameObject("LP3_Tronco_Hueco");
            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.direction = 0; // X axis
            col.center = new Vector3(0f, 0.62f, 0f);
            col.radius = 0.65f;
            col.height = 4.9f;

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);
            AddMeshPart("Cuerpo_Tronco", visual.transform, meshes.trunk, mats.barkWarm,
                new Vector3(-2.35f, 0.60f, 0f), new Vector3(0f, 0f, -90f), new Vector3(1.68f, 4.7f, 1.68f));
            AddMeshPart("Hueco_Interior", visual.transform, meshes.octagon, mats.barkHollowDark,
                new Vector3(2.34f, 0.60f, 0f), new Vector3(0f, 0f, -90f), new Vector3(0.62f, 0.08f, 0.62f));
            AddMeshPart("Hueco_Opuesto", visual.transform, meshes.octagon, mats.barkHollowDark,
                new Vector3(-2.36f, 0.60f, 0f), new Vector3(0f, 0f, -90f), new Vector3(0.95f, 0.08f, 0.95f));
            AddMeshPart("Rama_Rota", visual.transform, meshes.trunk, mats.barkWarm,
                new Vector3(0.55f, 1.02f, 0.12f), new Vector3(18f, 20f, -32f), new Vector3(0.65f, 0.95f, 0.65f));
            AddMeshPart("Musgo_Lomo", visual.transform, meshes.rock, mats.mossBright,
                new Vector3(-0.65f, 1.15f, 0f), Vector3.zero, new Vector3(1.05f, 0.24f, 0.58f));

            return SaveAsPrefab(root, $"{PrefabFolder}/LP3_Tronco_Hueco.prefab");
        }

        private static GameObject BuildCrystalPrefab(string prefabName, L3Meshes meshes, L3Palette mats, Material crystalMat)
        {
            GameObject root = new GameObject(prefabName);
            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.1f, 0f);
            col.radius = 0.72f;
            col.height = 2.2f;

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);
            AddMeshPart("Base_Roca", visual.transform, meshes.rock, mats.stoneMid,
                new Vector3(0f, 0.25f, 0f), Vector3.zero, new Vector3(0.85f, 0.45f, 0.85f));
            AddMeshPart("Cristal_Mayor", visual.transform, meshes.crystal, crystalMat,
                new Vector3(0f, 0.25f, 0f), new Vector3(6f, 12f, -8f), new Vector3(1.15f, 1.75f, 1.15f));
            AddMeshPart("Cristal_Mediano", visual.transform, meshes.crystal, crystalMat,
                new Vector3(-0.38f, 0.18f, 0.22f), new Vector3(14f, 65f, 22f), new Vector3(0.85f, 1.20f, 0.85f));
            AddMeshPart("Cristal_Menor", visual.transform, meshes.crystal, crystalMat,
                new Vector3(0.42f, 0.16f, -0.18f), new Vector3(-16f, -40f, -24f), new Vector3(0.72f, 0.95f, 0.72f));

            return SaveAsPrefab(root, $"{PrefabFolder}/{prefabName}.prefab");
        }

        private static GameObject BuildWoodFencePrefab(L3Meshes meshes, L3Palette mats)
        {
            GameObject root = new GameObject("LP3_Puente_Cerca");
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.55f, 0f);
            col.size = new Vector3(3.3f, 1.1f, 0.45f);

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);
            AddMeshPart("Poste_Izq", visual.transform, meshes.block, mats.barkWarm,
                new Vector3(-1.45f, 0.55f, 0f), Vector3.zero, new Vector3(0.22f, 1.1f, 0.22f));
            AddMeshPart("Poste_Centro", visual.transform, meshes.block, mats.barkWarm,
                new Vector3(0f, 0.55f, 0f), Vector3.zero, new Vector3(0.22f, 1.1f, 0.22f));
            AddMeshPart("Poste_Der", visual.transform, meshes.block, mats.barkWarm,
                new Vector3(1.45f, 0.55f, 0f), Vector3.zero, new Vector3(0.22f, 1.1f, 0.22f));
            AddMeshPart("Travesano_Sup", visual.transform, meshes.block, mats.woodPlank,
                new Vector3(0f, 0.84f, 0f), new Vector3(0f, 0f, -1.5f), new Vector3(3.3f, 0.16f, 0.14f));
            AddMeshPart("Travesano_Inf", visual.transform, meshes.block, mats.woodPlank,
                new Vector3(0f, 0.44f, 0f), Vector3.zero, new Vector3(3.3f, 0.16f, 0.14f));

            return SaveAsPrefab(root, $"{PrefabFolder}/LP3_Puente_Cerca.prefab");
        }

        private static GameObject BuildPineTreePrefab(L3Meshes meshes, L3Palette mats)
        {
            GameObject root = new GameObject("LP3_Pino");
            CapsuleCollider trunkCol = root.AddComponent<CapsuleCollider>();
            trunkCol.center = new Vector3(0f, 2.2f, 0f);
            trunkCol.radius = 0.42f;
            trunkCol.height = 4.5f;

            SphereCollider crownCol = root.AddComponent<SphereCollider>();
            crownCol.center = new Vector3(0f, 5.5f, 0f);
            crownCol.radius = 1.45f;

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);
            AddMeshPart("Tronco", visual.transform, meshes.trunk, mats.barkWarm,
                Vector3.zero, Vector3.zero, new Vector3(1.05f, 3.6f, 1.05f));
            AddMeshPart("Pino_Capa_1", visual.transform, meshes.cone, mats.canopyPine,
                new Vector3(0f, 2.6f, 0f), Vector3.zero, new Vector3(2.55f, 2.8f, 2.55f));
            AddMeshPart("Pino_Capa_2", visual.transform, meshes.cone, mats.canopyPine,
                new Vector3(0f, 4.4f, 0f), new Vector3(0f, 28f, 0f), new Vector3(2.05f, 2.6f, 2.05f));
            AddMeshPart("Pino_Capa_3", visual.transform, meshes.cone, mats.canopyOlive,
                new Vector3(0f, 6.2f, 0f), new Vector3(0f, 55f, 0f), new Vector3(1.45f, 2.4f, 1.45f));

            return SaveAsPrefab(root, $"{PrefabFolder}/LP3_Pino.prefab");
        }

        private static GameObject BuildRoundTreePrefab(string prefabName, L3Meshes meshes, L3Palette mats, Material mainLeaf, Material secLeaf)
        {
            GameObject root = new GameObject(prefabName);
            CapsuleCollider trunkCol = root.AddComponent<CapsuleCollider>();
            trunkCol.center = new Vector3(0f, 2.5f, 0f);
            trunkCol.radius = 0.44f;
            trunkCol.height = 5.1f;

            SphereCollider crownCol = root.AddComponent<SphereCollider>();
            crownCol.center = new Vector3(0f, 6.8f, 0f);
            crownCol.radius = 1.45f;

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);
            AddMeshPart("Tronco", visual.transform, meshes.trunk, mats.barkWarm,
                Vector3.zero, Vector3.zero, new Vector3(1.15f, 5.6f, 1.15f));
            AddMeshPart("Copa_Centro", visual.transform, meshes.icosphere, mainLeaf,
                new Vector3(0f, 6.6f, 0f), new Vector3(6f, 18f, 0f), new Vector3(2.15f, 1.95f, 2.15f));
            AddMeshPart("Copa_Alta", visual.transform, meshes.icosphere, secLeaf,
                new Vector3(0.35f, 8.1f, -0.2f), new Vector3(-8f, 70f, 12f), new Vector3(1.45f, 1.35f, 1.45f));
            AddMeshPart("Copa_Lado", visual.transform, meshes.icosphere, mainLeaf,
                new Vector3(-1.35f, 5.8f, 0.3f), new Vector3(12f, 110f, -6f), new Vector3(1.30f, 1.20f, 1.30f));

            return SaveAsPrefab(root, $"{PrefabFolder}/{prefabName}.prefab");
        }

        private static GameObject BuildWindChimePrefab(L3Meshes meshes, L3Palette mats)
        {
            GameObject root = new GameObject("LP3_Campanas_Viento");
            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.6f, 0f);
            col.radius = 0.22f;
            col.height = 3.2f;

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);
            AddMeshPart("Poste", visual.transform, meshes.trunk, mats.barkWarm,
                Vector3.zero, Vector3.zero, new Vector3(0.35f, 3.2f, 0.35f));
            AddMeshPart("Brazo_Horiz", visual.transform, meshes.block, mats.woodPlank,
                new Vector3(0.45f, 3.12f, 0f), Vector3.zero, new Vector3(1.05f, 0.14f, 0.14f));

            GameObject pivot = new GameObject("Pivot_Campana");
            pivot.transform.SetParent(visual.transform, false);
            pivot.transform.localPosition = new Vector3(0.88f, 3.05f, 0f);
            AddMeshPart("Disco_Campana", pivot.transform, meshes.octagon, mats.woodPlank,
                new Vector3(0f, -0.18f, 0f), Vector3.zero, new Vector3(0.42f, 0.08f, 0.42f));
            AddMeshPart("Tubo_1", pivot.transform, meshes.trunk, mats.chimeGold,
                new Vector3(-0.10f, -0.72f, 0.06f), Vector3.zero, new Vector3(0.10f, 0.55f, 0.10f));
            AddMeshPart("Tubo_2", pivot.transform, meshes.trunk, mats.chimeGold,
                new Vector3(0.08f, -0.82f, -0.05f), Vector3.zero, new Vector3(0.10f, 0.65f, 0.10f));
            AddMeshPart("Tubo_3", pivot.transform, meshes.trunk, mats.chimeGold,
                new Vector3(0.02f, -0.66f, 0.12f), Vector3.zero, new Vector3(0.10f, 0.48f, 0.10f));

            return SaveAsPrefab(root, $"{PrefabFolder}/LP3_Campanas_Viento.prefab");
        }

        private static GameObject BuildMossyRockPrefab(L3Meshes meshes, L3Palette mats)
        {
            GameObject root = new GameObject("LP3_Roca_Musgo");
            SphereCollider col = root.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 0.55f, 0f);
            col.radius = 0.92f;

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);
            AddMeshPart("Roca_Cuerpo", visual.transform, meshes.rock, mats.stoneMid,
                new Vector3(0f, 0.45f, 0f), new Vector3(0f, 20f, 0f), new Vector3(1.02f, 0.78f, 0.92f));
            AddMeshPart("Roca_Musgo_Tapa", visual.transform, meshes.rock, mats.mossBright,
                new Vector3(-0.08f, 0.90f, 0.06f), new Vector3(8f, 40f, 0f), new Vector3(0.68f, 0.24f, 0.62f));

            return SaveAsPrefab(root, $"{PrefabFolder}/LP3_Roca_Musgo.prefab");
        }

        private static GameObject BuildBushPrefab(L3Meshes meshes, L3Palette mats)
        {
            GameObject root = new GameObject("LP3_Arbusto");
            SphereCollider col = root.AddComponent<SphereCollider>();
            col.center = new Vector3(0f, 0.50f, 0f);
            col.radius = 0.72f;

            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);
            AddMeshPart("Arbusto_Centro", visual.transform, meshes.icosphere, mats.mossBright,
                new Vector3(0f, 0.45f, 0f), Vector3.zero, new Vector3(0.78f, 0.62f, 0.78f));
            AddMeshPart("Arbusto_Lado", visual.transform, meshes.icosphere, mats.vineLeaf,
                new Vector3(0.45f, 0.34f, 0.18f), new Vector3(0f, 50f, 0f), new Vector3(0.55f, 0.46f, 0.55f));

            return SaveAsPrefab(root, $"{PrefabFolder}/LP3_Arbusto.prefab");
        }

        private static GameObject BuildWindSwirlPrefab(L3Meshes meshes, L3Palette mats)
        {
            GameObject root = new GameObject("LP3_Racha_Viento");
            GameObject visual = new GameObject("Visual_Placeholder");
            visual.transform.SetParent(root.transform, false);

            Renderer r1 = AddMeshPart("Estela_1", visual.transform, meshes.windSwirl, mats.windSwirl,
                Vector3.zero, new Vector3(0f, 20f, 0f), Vector3.one);
            Renderer r2 = AddMeshPart("Estela_2", visual.transform, meshes.windSwirl, mats.windSwirl,
                new Vector3(0.4f, 0.45f, 0.85f), new Vector3(0f, 16f, 0f), new Vector3(0.78f, 0.8f, 0.78f));
            r1.shadowCastingMode = ShadowCastingMode.Off;
            r2.shadowCastingMode = ShadowCastingMode.Off;

            return SaveAsPrefab(root, $"{PrefabFolder}/LP3_Racha_Viento.prefab");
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
        // 4. TERRAIN (260x48x260 with Cross Dirt Courtyard + 360 Forested Hills)
        // =====================================================================
        private static Terrain CreateOrUpdateTerrain()
        {
            const float width = 260f;
            const float height = 48f;
            const float length = 260f;
            const float originX = -130f;
            const float originZ = -114f;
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
            TerrainLayer sand = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Project/Materials/Scenario_02/TerrainLayers/TL_S2_Sand.terrainlayer");
            TerrainLayer dirt = AssetDatabase.LoadAssetAtPath<TerrainLayer>("Assets/_Project/Materials/Scenario_02/TerrainLayers/TL_S2_DirtSlope.terrainlayer");
            List<TerrainLayer> layers = new List<TerrainLayer>();
            if (grass != null) layers.Add(grass);
            if (sand != null) layers.Add(sand);
            if (dirt != null) layers.Add(dirt);
            if (layers.Count > 0) data.terrainLayers = layers.ToArray();

            float[,] heights = new float[hmRes, hmRes];
            for (int z = 0; z < hmRes; z++)
            {
                float wz = originZ + ((float)z / (hmRes - 1)) * length;
                for (int x = 0; x < hmRes; x++)
                {
                    float wx = originX + ((float)x / (hmRes - 1)) * width;

                    // Courtyard sits clean & mostly flat inside [-24..24] x [-8..40] around center (0, 16)
                    float edgeX = Mathf.Max(0f, Mathf.Abs(wx) - 24f);
                    float edgeZ = Mathf.Max(0f, Mathf.Abs(wz - 16f) - 24f);
                    float terraceRise = Mathf.Clamp01(Mathf.Sqrt(edgeX * edgeX + edgeZ * edgeZ) / 6f);
                    float gentleFloor = Mathf.PerlinNoise((wx + 90f) * 0.06f, (wz + 90f) * 0.06f) * 0.35f;

                    float outerX = Mathf.Max(0f, Mathf.Abs(wx) - 34f);
                    float outerZ = Mathf.Max(0f, Mathf.Abs(wz - 16f) - 34f);
                    float outerDist = Mathf.Sqrt(outerX * outerX + outerZ * outerZ);
                    float hills = Mathf.Clamp(outerDist * 0.42f * (0.65f + 0.6f * Mathf.PerlinNoise(wx * 0.03f, wz * 0.03f)), 0f, 22f);

                    heights[z, x] = Mathf.Clamp01((0.35f + gentleFloor * terraceRise + hills) / height);
                }
            }
            data.SetHeights(0, 0, heights);

            if (layers.Count >= 2)
            {
                float[,,] alpha = new float[alphaRes, alphaRes, layers.Count];
                for (int z = 0; z < alphaRes; z++)
                {
                    float wz = originZ + ((float)z / (alphaRes - 1)) * length;
                    for (int x = 0; x < alphaRes; x++)
                    {
                        float wx = originX + ((float)x / (alphaRes - 1)) * width;

                        // Cross-shaped dirt courtyard paths intersecting at (0, 16) just like reference diorama
                        float inBox = (Mathf.Abs(wx) <= 23.5f && Mathf.Abs(wz - 16f) <= 23.5f) ? 1f : 0f;
                        float nsPath = Mathf.Clamp01(1f - (Mathf.Abs(wx) - 1.7f) / 1.9f);
                        float ewPath = Mathf.Clamp01(1f - (Mathf.Abs(wz - 16f) - 1.7f) / 1.9f);
                        float centerCircle = Mathf.Clamp01(1f - (Vector2.Distance(new Vector2(wx, wz), new Vector2(0f, 16f)) - 3.6f) / 2.4f);
                        float binPad = Mathf.Clamp01(1f - (Vector2.Distance(new Vector2(wx, wz), new Vector2(-7.2f, 27.5f)) - 1.8f) / 2.2f);

                        float pathWeight = Mathf.Max(Mathf.Max(nsPath, ewPath), Mathf.Max(centerCircle, binPad)) * inBox;
                        float sandW = pathWeight * 0.85f;
                        float grassW = Mathf.Max(0.05f, 1f - sandW);
                        float sum = grassW + sandW;

                        alpha[z, x, 0] = grassW / sum;
                        alpha[z, x, 1] = sandW / sum;
                        if (layers.Count >= 3) alpha[z, x, 2] = 0f;
                    }
                }
                data.SetAlphamaps(0, 0, alpha);
            }

            EditorUtility.SetDirty(data);

            GameObject terrainGo = Terrain.CreateTerrainGameObject(data);
            terrainGo.name = "Terreno_Invernadero";
            terrainGo.transform.position = new Vector3(originX, 0f, originZ);
            Terrain t = terrainGo.GetComponent<Terrain>();
            t.drawInstanced = true;
            return t;
        }

        // =====================================================================
        // 5. POPULATE RUINED COURTYARD, LOGS, CRYSTALS, TREES & 12 WASTE
        // =====================================================================
        private static void PopulateRuinsAndLogs(Terrain terrain, L3Prefabs prefabs, Transform parent)
        {
            // 4 Cardinal Overgrown Stone Arches (fly-through entrances!)
            SpawnItem(prefabs.stoneArch, "Arco_Sur", terrain, 0f, 0.5f, 0f, 1f, parent);
            SpawnItem(prefabs.stoneArch, "Arco_Norte", terrain, 0f, 31.5f, 0f, 1f, parent);
            SpawnItem(prefabs.stoneArch, "Arco_Oeste", terrain, -15.5f, 16f, 90f, 1f, parent);
            SpawnItem(prefabs.stoneArch, "Arco_Este", terrain, 15.5f, 16f, 90f, 1f, parent);

            // Central Low Stone Maze Walls (4 quadrants around cross paths, low ~2.1m so EcoDron flies between OR over them)
            SpawnItem(prefabs.cornerWallL, "Muro_L_SO", terrain, -4.5f, 11.5f, 180f, 1f, parent);
            SpawnItem(prefabs.cornerWallL, "Muro_L_NE", terrain, 4.5f, 20.5f, 0f, 1f, parent);
            SpawnItem(prefabs.lowWall, "Muro_Bajo_NO", terrain, -6.5f, 21.0f, 18f, 1f, parent);
            SpawnItem(prefabs.lowWall, "Muro_Bajo_SE", terrain, 6.8f, 11.0f, -18f, 1f, parent);
            SpawnItem(prefabs.lowWall, "Muro_Exterior_Oeste", terrain, -12.8f, 8.2f, 85f, 0.9f, parent);
            SpawnItem(prefabs.lowWall, "Muro_Exterior_Este", terrain, 12.8f, 23.8f, 95f, 0.9f, parent);

            // Broken Mossy Columns near the central paths
            SpawnItem(prefabs.brokenColumn, "Columna_01", terrain, -3.6f, 4.2f, 0f, 1.0f, parent);
            SpawnItem(prefabs.brokenColumn, "Columna_02", terrain, 3.6f, 4.2f, 35f, 0.85f, parent);
            SpawnItem(prefabs.brokenColumn, "Columna_03", terrain, 3.8f, 27.2f, 15f, 1.05f, parent);
            SpawnItem(prefabs.brokenColumn, "Columna_04", terrain, -10.8f, 13.0f, -25f, 0.9f, parent);

            // 3 Thick Hollow Fallen Logs (exact match to reference diorama!)
            SpawnItem(prefabs.hollowLog, "Tronco_Hueco_Norte", terrain, 1.2f, 25.0f, -16f, 1.0f, parent);
            SpawnItem(prefabs.hollowLog, "Tronco_Hueco_Oeste", terrain, -9.8f, 11.2f, 68f, 0.92f, parent);
            SpawnItem(prefabs.hollowLog, "Tronco_Hueco_Este", terrain, 9.6f, 19.2f, -52f, 0.96f, parent);

            // Rustic Wooden Fences framing outer corners
            SpawnItem(prefabs.woodFence, "Cerca_Sur_Izq", terrain, -10.2f, -3.2f, 12f, 1f, parent);
            SpawnItem(prefabs.woodFence, "Cerca_Sur_Der", terrain, 10.2f, -3.2f, -12f, 1f, parent);
            SpawnItem(prefabs.woodFence, "Cerca_Norte_Der", terrain, 10.5f, 34.8f, 15f, 1f, parent);
            SpawnItem(prefabs.woodFence, "Cerca_Norte_Izq", terrain, -10.5f, 34.8f, -15f, 1f, parent);
        }

        private static void PopulateCrystalsAndProps(Terrain terrain, L3Prefabs prefabs, Transform parent)
        {
            // Vibrant Cyan / Violet / Amber Crystal Clusters at corners & arch accents
            SpawnItem(prefabs.crystalCyan, "Cristal_Cian_SO", terrain, -7.8f, 1.4f, 15f, 1.25f, parent);
            SpawnItem(prefabs.crystalAmber, "Cristal_Ambar_SE", terrain, 7.8f, 1.6f, -20f, 1.20f, parent);
            SpawnItem(prefabs.crystalViolet, "Cristal_Violeta_NE", terrain, 15.8f, 21.8f, 40f, 1.30f, parent);
            SpawnItem(prefabs.crystalCyan, "Cristal_Cian_NO", terrain, -15.6f, 22.0f, -35f, 1.20f, parent);
            SpawnItem(prefabs.crystalAmber, "Cristal_Ambar_N", terrain, 5.2f, 31.8f, 25f, 1.15f, parent);
            SpawnItem(prefabs.crystalViolet, "Cristal_Violeta_S", terrain, -14.8f, 9.6f, 70f, 1.18f, parent);
            SpawnItem(prefabs.crystalAmber, "Cristal_Ambar_E", terrain, 14.8f, 9.2f, -65f, 1.15f, parent);

            // Mossy Boulders & Bushes
            Vector2[] rocks =
            {
                new Vector2(-13.0f, 1.5f), new Vector2(13.2f, 1.8f), new Vector2(-18.2f, 12.2f),
                new Vector2(18.0f, 12.5f), new Vector2(-14.5f, 28.5f), new Vector2(14.2f, 29.2f),
                new Vector2(-2.2f, 7.2f), new Vector2(8.4f, 24.8f)
            };
            for (int i = 0; i < rocks.Length; i++)
            {
                SpawnItem(prefabs.mossyRock, $"Roca_Musgo_{i + 1:00}", terrain, rocks[i].x, rocks[i].y, i * 47f, 0.9f + (i % 3) * 0.25f, parent);
            }

            Vector2[] bushes =
            {
                new Vector2(-5.5f, 1.0f), new Vector2(5.8f, 1.2f), new Vector2(-11.8f, 19.6f),
                new Vector2(11.6f, 12.4f), new Vector2(-1.8f, 22.4f), new Vector2(2.4f, 10.2f),
                new Vector2(-12.5f, 31.0f), new Vector2(12.2f, 31.2f)
            };
            for (int i = 0; i < bushes.Length; i++)
            {
                SpawnItem(prefabs.bush, $"Arbusto_Jardin_{i + 1:00}", terrain, bushes[i].x, bushes[i].y, i * 62f, 0.95f + (i % 2) * 0.25f, parent);
            }
        }

        private static List<Transform> PopulateGardenTreesAndChimes(Terrain terrain, L3Prefabs prefabs, Transform parent)
        {
            List<Transform> chimes = new List<Transform>();

            // Vibrant Spring Green + Autumn Orange + Emerald Pine Trees framing the sanctuary (outside the playable ruin plaza!)
            (Vector2 xz, int kind, float scale)[] ringTrees =
            {
                // Corners & sides framing the courtyard just like the diorama image
                (new Vector2(-17.8f, 1.5f),  0, 1.08f), (new Vector2(-21.2f, 6.8f),  1, 0.92f),
                (new Vector2( 18.0f, 1.8f),  0, 1.06f), (new Vector2( 21.5f, 6.5f),  1, 0.94f),
                (new Vector2(-21.8f, 24.5f), 0, 1.10f), (new Vector2(-18.5f, 30.8f), 1, 0.96f),
                (new Vector2( 21.8f, 24.2f), 0, 1.05f), (new Vector2( 18.8f, 30.5f), 2, 1.05f),
                (new Vector2(-12.2f, 36.2f), 2, 1.08f), (new Vector2( 11.8f, 36.5f), 1, 0.95f),
                (new Vector2(-23.0f, 15.8f), 2, 1.00f), (new Vector2( 23.2f, 15.8f), 0, 1.05f),
                (new Vector2(-16.5f, -5.2f), 1, 0.90f), (new Vector2( 16.5f, -5.0f), 2, 0.98f),
                (new Vector2(-3.8f,  37.2f), 0, 1.12f), (new Vector2(  4.2f, 37.5f), 2, 1.10f)
            };

            System.Random rng = new System.Random(202623);
            for (int i = 0; i < ringTrees.Length; i++)
            {
                var t = ringTrees[i];
                GameObject p = t.kind == 0 ? prefabs.greenTree : (t.kind == 1 ? prefabs.orangeTree : prefabs.pineTree);
                SpawnItem(p, $"{p.name}_{i + 1:00}", terrain, t.xz.x, t.xz.y, (float)rng.NextDouble() * 360f, t.scale, parent);
            }

            // 3 Hanging Wind Chimes swaying during gusts
            Vector2[] chimeCoords =
            {
                new Vector2(-14.5f, 4.2f),
                new Vector2(14.8f, 4.4f),
                new Vector2(14.5f, 28.0f)
            };
            for (int i = 0; i < chimeCoords.Length; i++)
            {
                GameObject ch = SpawnItem(prefabs.windChime, $"Campana_Viento_{i + 1:00}", terrain, chimeCoords[i].x, chimeCoords[i].y, i * 45f - 25f, 1f, parent);
                Transform pivot = ch.transform.Find("Visual_Placeholder/Pivot_Campana");
                if (pivot != null) chimes.Add(pivot);
            }

            return chimes;
        }

        private static void PopulatePerimeterForest(Terrain terrain, L3Prefabs prefabs, Transform parent)
        {
            System.Random rng = new System.Random(992323);
            int idx = 0;

            for (float x = -46f; x <= 46f; x += 13f)
            {
                SpawnPerim(terrain, prefabs, parent, rng, ++idx, x, 46.5f + Jitter(rng, 2f));
                SpawnPerim(terrain, prefabs, parent, rng, ++idx, x, -15.5f + Jitter(rng, 2f));
            }
            for (float z = -6f; z <= 38f; z += 13f)
            {
                SpawnPerim(terrain, prefabs, parent, rng, ++idx, -34.5f + Jitter(rng, 2f), z);
                SpawnPerim(terrain, prefabs, parent, rng, ++idx, 34.5f + Jitter(rng, 2f), z);
            }
        }

        private static void SpawnPerim(Terrain terrain, L3Prefabs prefabs, Transform parent, System.Random rng, int idx, float x, float z)
        {
            GameObject p = (idx % 3 == 0) ? prefabs.pineTree : ((idx % 2 == 0) ? prefabs.greenTree : prefabs.orangeTree);
            GameObject go = SpawnItem(p, $"Perimetro_{p.name}_{idx:00}", terrain, x, z, (float)rng.NextDouble() * 360f, 1.25f + (float)rng.NextDouble() * 0.35f, parent);
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static List<Transform> SpawnWindSwirls(Terrain terrain, L3Prefabs prefabs, Transform parent)
        {
            List<Transform> list = new List<Transform>();
            Vector3[] coords =
            {
                new Vector3(-5f, 3.2f, 10f),
                new Vector3( 2f, 4.0f, 16f),
                new Vector3( 6f, 3.4f, 22f),
                new Vector3(-2f, 4.8f, 27f)
            };
            for (int i = 0; i < coords.Length; i++)
            {
                Vector3 ground = SampleTerrainPoint(terrain, coords[i].x, coords[i].z);
                GameObject swirl = (GameObject)PrefabUtility.InstantiatePrefab(prefabs.windSwirl, parent);
                swirl.name = $"Racha_Viento_{i + 1:00}";
                swirl.transform.position = ground + new Vector3(0f, coords[i].y, 0f);
                list.Add(swirl.transform);
            }
            return list;
        }

        private static TrashBinZone PlaceTrashBin(Vector3 binGround, L3Palette mats)
        {
            GameObject binPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BinPrefabPath);
            GameObject binGo = binPrefab != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(binPrefab)
                : new GameObject("Prop_TachoParque_Acopio");
            binGo.name = "Prop_TachoParque_Acopio";
            binGo.transform.position = binGround;
            binGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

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
                GameObject zObj = new GameObject("DepositZone_Center");
                zObj.transform.SetParent(binGo.transform, false);
                zObj.transform.localPosition = new Vector3(0f, 0.65f, 0f);
                BoxCollider bc = zObj.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = new Vector3(1.6f, 1.4f, 1.3f);
                zone = zObj.AddComponent<TrashBinZone>();
            }

            SerializedObject zSo = new SerializedObject(zone);
            zSo.FindProperty("indicatorRenderer").objectReferenceValue = beaconRend;
            zSo.ApplyModifiedPropertiesWithoutUndo();
            return zone;
        }

        private static void PlaceTwelveWasteItems(Terrain terrain, Transform wasteRoot)
        {
            GameObject[] wastePrefabs = new GameObject[WastePrefabPaths.Length];
            for (int i = 0; i < WastePrefabPaths.Length; i++)
            {
                wastePrefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(WastePrefabPaths[i]);
            }

            // 12 Waste items distributed around the 4 quadrants, hollow logs, arches & crystals
            (Vector2 xz, int idx, float yaw)[] spots =
            {
                (new Vector2(-2.2f,  2.2f), 1,  20f), // Just inside South Arch
                (new Vector2( 2.8f,  5.5f), 3, -35f), // Near SE Column
                (new Vector2(-7.8f,  7.4f), 0,  45f), // SW quadrant beside hollow log
                (new Vector2( 7.6f,  7.2f), 2,  15f), // SE quadrant beside ruined wall
                (new Vector2(-12.2f, 15.8f), 1, 90f), // West Arch corridor
                (new Vector2( 12.2f, 16.0f), 3, -70f),// East Arch corridor
                (new Vector2(-1.4f, 15.6f), 2,  35f), // Central Wind Crossroad
                (new Vector2( 3.2f, 18.2f), 0, -15f), // Central NE pocket
                (new Vector2(-8.8f, 22.8f), 3,  65f), // NW ruined wall pocket
                (new Vector2( 8.6f, 23.4f), 1, -45f), // NE hollow log pocket
                (new Vector2( 1.2f, 27.6f), 2,  10f), // North courtyard beside North log
                (new Vector2( 6.8f, 30.2f), 0, 120f)  // Near NE Amber crystal & North arch
            };

            for (int i = 0; i < spots.Length; i++)
            {
                GameObject prefab = wastePrefabs[spots[i].idx % wastePrefabs.Length];
                if (prefab == null) continue;
                GameObject item = (GameObject)PrefabUtility.InstantiatePrefab(prefab, wasteRoot);
                item.name = $"{prefab.name}_{i + 1:00}";
                item.transform.position = SampleTerrainPoint(terrain, spots[i].xz.x, spots[i].xz.y) + new Vector3(0f, 0.35f, 0f);
                item.transform.rotation = Quaternion.Euler(0f, spots[i].yaw, 0f);

                Rigidbody rb = item.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.constraints = RigidbodyConstraints.None;
                    rb.useGravity = true;
                    rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
                }
            }
        }

        private static void BuildPlayAreaBoundaries()
        {
            GameObject root = new GameObject("Limites_Mapa");
            CreateBoundary("Limite_Norte", root.transform, new Vector3(0f, 10f, 41f), new Vector3(68f, 22f, 2f));
            CreateBoundary("Limite_Sur", root.transform, new Vector3(0f, 10f, -11f), new Vector3(68f, 22f, 2f));
            CreateBoundary("Limite_Oeste", root.transform, new Vector3(-29f, 10f, 15f), new Vector3(2f, 22f, 54f));
            CreateBoundary("Limite_Este", root.transform, new Vector3(29f, 10f, 15f), new Vector3(2f, 22f, 54f));
            CreateBoundary("Limite_Techo", root.transform, new Vector3(0f, 16.5f, 15f), new Vector3(68f, 2f, 54f));
        }

        private static void CreateBoundary(string name, Transform parent, Vector3 pos, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        // =====================================================================
        // 6. DRONE, CAMERA, SESSION, HUD & WIND CONTROLLER
        // =====================================================================
        private static GameObject ConfigureOrSpawnEcoDron(Scene scene, Vector3 spawnPos)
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
            ctrlSo.FindProperty("cargoInertiaMultiplier").floatValue = 0.55f;
            ctrlSo.FindProperty("cargoGravitySagSpeed").floatValue = 1.7f;
            ctrlSo.FindProperty("cargoWeightTiltAngle").floatValue = 9f;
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

            GameObject altGo = new GameObject("HUD_Altimeter");
            altGo.AddComponent<DroneAltimeterHUD>();

            return drone;
        }

        private static void ConfigureCourtyardCamera(Transform droneTarget)
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            GameObject camGo = cam.gameObject;
            Camera25D old25D = camGo.GetComponent<Camera25D>();
            if (old25D != null) Object.DestroyImmediate(old25D);

            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 52f;
            camGo.transform.position = droneTarget.position + new Vector3(0f, 14.0f, -11.5f);
            camGo.transform.rotation = Quaternion.Euler(50f, 0f, 0f);

            DynamicCameraDirector director = camGo.GetComponent<DynamicCameraDirector>() ?? camGo.AddComponent<DynamicCameraDirector>();
            SerializedObject dirSo = new SerializedObject(director);
            dirSo.FindProperty("target").objectReferenceValue = droneTarget;
            dirSo.FindProperty("positionSmoothTime").floatValue = 0.24f;
            dirSo.FindProperty("rotationSmoothSpeed").floatValue = 4.0f;
            dirSo.FindProperty("fovSmoothSpeed").floatValue = 4.0f;
            dirSo.FindProperty("allowManualCycleWithC").boolValue = true;
            dirSo.FindProperty("showCameraModeHud").boolValue = true;

            SerializedProperty fallback = dirSo.FindProperty("fallbackPreset");
            fallback.FindPropertyRelative("zoneLabel").stringValue = "DIORAMA 50° // SANTUARIO DEL VIENTO";
            fallback.FindPropertyRelative("mode").enumValueIndex = (int)CameraPerspectiveMode.IsometricDiorama;
            fallback.FindPropertyRelative("followOffset").vector3Value = new Vector3(0f, 14.0f, -11.5f);
            fallback.FindPropertyRelative("useFixedRotation").boolValue = true;
            fallback.FindPropertyRelative("fixedEulerAngles").vector3Value = new Vector3(50f, 0f, 0f);
            fallback.FindPropertyRelative("fieldOfView").floatValue = 52f;
            fallback.FindPropertyRelative("panOffsetScale").vector3Value = new Vector3(0.08f, 0.04f, 0.06f);
            fallback.FindPropertyRelative("maxPanOffset").floatValue = 2.4f;
            dirSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject zonesRoot = new GameObject("Camera_Zones");
            CreateCamZone(zonesRoot.transform, "Zona_Camara_ClaroTacho", new Vector3(-7.2f, 4f, 27.5f),
                new CameraViewPreset
                {
                    zoneLabel = "ZONA DE ACOPIO // ARCO NORTE",
                    mode = CameraPerspectiveMode.IsometricDiorama,
                    followOffset = new Vector3(2.8f, 12.5f, -10.5f),
                    useFixedRotation = true,
                    fixedEulerAngles = new Vector3(49f, -12f, 0f),
                    fieldOfView = 52f
                },
                new Color(0.2f, 0.95f, 0.55f, 0.35f), 5.5f, 9.5f);

            CreateCamZone(zonesRoot.transform, "Zona_Camara_CentroRuinas", new Vector3(0f, 4f, 16f),
                new CameraViewPreset
                {
                    zoneLabel = "CRUCE CENTRAL // RÁFAGAS",
                    mode = CameraPerspectiveMode.IsometricDiorama,
                    followOffset = new Vector3(-3.0f, 14.2f, -11.5f),
                    useFixedRotation = true,
                    fixedEulerAngles = new Vector3(50f, 10f, 0f),
                    fieldOfView = 54f
                },
                new Color(0.25f, 0.85f, 1.0f, 0.35f), 6.0f, 10.5f);
        }

        private static void CreateCamZone(Transform parent, string name, Vector3 pos, CameraViewPreset preset, Color color, float inner, float blend)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            CameraTransitionZone z = go.AddComponent<CameraTransitionZone>();
            z.Configure(preset, color, inner, blend);
        }

        private static void ConfigureAtmosphereAndSun()
        {
            RenderSettings.fog = false;
            LevelDataSO level = AssetDatabase.LoadAssetAtPath<LevelDataSO>(LevelAssetPath);
            if (level != null && level.skyboxMaterial != null)
            {
                RenderSettings.skybox = level.skyboxMaterial;
            }
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = level != null ? level.ambientIntensity : 0.9f;

            Light sun = null;
            foreach (Light l in Object.FindObjectsByType<Light>())
            {
                if (l != null && l.type == LightType.Directional) { sun = l; break; }
            }
            if (sun == null)
            {
                sun = new GameObject("Directional Light").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.color = level != null ? level.directionalLightColor : new Color(0.76f, 0.84f, 0.94f, 1f);
            sun.intensity = level != null ? level.directionalLightIntensity : 0.85f;
            sun.transform.rotation = Quaternion.Euler(level != null ? level.directionalLightEuler : new Vector3(42f, -15f, 0f));
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
        }

        private static LevelSessionController ConfigureLevelSession()
        {
            LevelSessionController session = Object.FindAnyObjectByType<LevelSessionController>();
            if (session == null)
            {
                session = new GameObject("[LevelSession]").AddComponent<LevelSessionController>();
            }
            CampaignDatabaseSO db = AssetDatabase.LoadAssetAtPath<CampaignDatabaseSO>(CampaignDbPath);
            SerializedObject so = new SerializedObject(session);
            if (db != null) so.FindProperty("campaignDatabase").objectReferenceValue = db;
            so.FindProperty("scenarioId").stringValue = "scenario_02";
            so.FindProperty("levelId").stringValue = "2.3";
            so.FindProperty("showDebugOverlay").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            return session;
        }

        private static void BuildHudAndWindController(
            TrashBinZone binZone,
            LevelSessionController sessionCtrl,
            Transform[] swirlTransforms,
            Transform[] chimeTransforms)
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
            badgeRt.sizeDelta = new Vector2(460f, 64f);
            Image badgeBg = levelBadge.AddComponent<Image>();
            if (frostedDarkSprite != null) { badgeBg.sprite = frostedDarkSprite; badgeBg.type = Image.Type.Sliced; }
            else badgeBg.color = new Color(0.06f, 0.13f, 0.18f, 0.85f);
            badgeBg.raycastTarget = false;
            CreateLabel("Text_LevelBadge", levelBadge.transform, boldFont, "NIVEL 2.3  •  EL INVERNADERO", 21f,
                Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(16f, 4f), new Vector2(-16f, -4f));

            // Top-Left Slim Controls Hint below Badge
            GameObject hintGo = CreateUIObject("Panel_ControlsHint", canvasGo.transform);
            RectTransform hintRt = hintGo.GetComponent<RectTransform>();
            hintRt.anchorMin = new Vector2(0f, 1f);
            hintRt.anchorMax = new Vector2(0f, 1f);
            hintRt.pivot = new Vector2(0f, 1f);
            hintRt.anchoredPosition = new Vector2(28f, -94f);
            hintRt.sizeDelta = new Vector2(460f, 40f);
            Image hintBg = hintGo.AddComponent<Image>();
            if (frostedDarkSprite != null) { hintBg.sprite = frostedDarkSprite; hintBg.type = Image.Type.Sliced; }
            else hintBg.color = new Color(0.05f, 0.11f, 0.16f, 0.82f);
            hintBg.raycastTarget = false;
            CreateLabel("Text_ControlsHint", hintGo.transform, regularFont,
                "<b>[WASD]</b> Volar  •  <b>[Espacio/Q]</b> Altura  •  <b>[Click/F]</b> Garra  •  <b>[C]</b> Cámara",
                14f, new Color(0.86f, 0.94f, 0.98f, 1f), TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f));

            // Top-Center Wind Gust Gauge
            GameObject windBadge = CreateUIObject("Badge_Wind", canvasGo.transform);
            RectTransform windRt = windBadge.GetComponent<RectTransform>();
            windRt.anchorMin = new Vector2(0.5f, 1f);
            windRt.anchorMax = new Vector2(0.5f, 1f);
            windRt.pivot = new Vector2(0.5f, 1f);
            windRt.anchoredPosition = new Vector2(-30f, -24f);
            windRt.sizeDelta = new Vector2(360f, 64f);
            Image windBg = windBadge.AddComponent<Image>();
            if (frostedDarkSprite != null) { windBg.sprite = frostedDarkSprite; windBg.type = Image.Type.Sliced; }
            else windBg.color = new Color(0.06f, 0.13f, 0.18f, 0.85f);
            windBg.raycastTarget = false;

            TextMeshProUGUI windText = CreateLabel("Text_Wind", windBadge.transform, boldFont, "BRISA EN CALMA", 18f,
                Color.white, TextAlignmentOptions.Center, new Vector2(0f, 0.35f), Vector2.one, new Vector2(14f, 0f), new Vector2(-14f, -4f));

            GameObject barBgGo = CreateUIObject("Wind_BarBg", windBadge.transform);
            RectTransform barBgRt = barBgGo.GetComponent<RectTransform>();
            barBgRt.anchorMin = new Vector2(0.08f, 0.14f);
            barBgRt.anchorMax = new Vector2(0.92f, 0.28f);
            barBgRt.offsetMin = Vector2.zero;
            barBgRt.offsetMax = Vector2.zero;
            barBgGo.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.18f);

            GameObject barFillGo = CreateUIObject("Wind_BarFill", barBgGo.transform);
            StretchFull(barFillGo.GetComponent<RectTransform>());
            Image barFillImg = barFillGo.AddComponent<Image>();
            barFillImg.color = new Color(0.32f, 0.88f, 0.56f, 1f);
            barFillImg.type = Image.Type.Filled;
            barFillImg.fillMethod = Image.FillMethod.Horizontal;
            barFillImg.fillAmount = 0.15f;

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
                "OBJETIVO: MUEVE LA BASURA AL TACHO (0 / 12)", 21f, SlateTextColor,
                TextAlignmentOptions.Center, Vector2.zero, Vector2.one, new Vector2(18f, 4f), new Vector2(-18f, -4f));

            // Victory Popup
            GameObject overlay = CreateUIObject("Popup_Victory", canvasGo.transform);
            StretchFull(overlay.GetComponent<RectTransform>());
            overlay.AddComponent<Image>().color = new Color32(10, 24, 32, 175);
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

            TextMeshProUGUI titleTmp = CreateLabel("Text_Title", card.transform, boldFont, "¡VIENTO DOMINADO!", 44f,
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
                "¡Has recuperado los 12 residuos pese a las ráfagas del santuario!", 24f,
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
            objSo.FindProperty("targetTrashCountOverride").intValue = 12;
            objSo.FindProperty("objectiveHudText").objectReferenceValue = objTmp;
            objSo.FindProperty("victoryPopup").objectReferenceValue = victoryPopup;
            objSo.FindProperty("victoryTitleText").objectReferenceValue = titleTmp;
            objSo.FindProperty("victoryMessageText").objectReferenceValue = msgTmp;
            objSo.FindProperty("nextButton").objectReferenceValue = nextBtn;
            objSo.FindProperty("retryButton").objectReferenceValue = retryBtn;
            objSo.FindProperty("routeButton").objectReferenceValue = routeBtn;
            objSo.ApplyModifiedPropertiesWithoutUndo();

            // Keep Canvas hidden in EditMode Scene View; ParkWindGustController.Start() enables it on Play
            canvas.enabled = false;

            // Periodic Wind Gust Controller
            GameObject ctrlRoot = new GameObject("[Wind_Controller]");
            ParkWindGustController windCtrl = ctrlRoot.AddComponent<ParkWindGustController>();
            SerializedObject wSo = new SerializedObject(windCtrl);
            wSo.FindProperty("hudCanvas").objectReferenceValue = canvas;
            wSo.FindProperty("windHudText").objectReferenceValue = windText;
            wSo.FindProperty("windBarFill").objectReferenceValue = barFillImg;

            SerializedProperty swirlArr = wSo.FindProperty("windSwirlVisuals");
            swirlArr.arraySize = swirlTransforms.Length;
            for (int i = 0; i < swirlTransforms.Length; i++)
                swirlArr.GetArrayElementAtIndex(i).objectReferenceValue = swirlTransforms[i];

            SerializedProperty chimeArr = wSo.FindProperty("swayChimeVisuals");
            chimeArr.arraySize = chimeTransforms.Length;
            for (int i = 0; i < chimeTransforms.Length; i++)
                chimeArr.GetArrayElementAtIndex(i).objectReferenceValue = chimeTransforms[i];

            wSo.ApplyModifiedPropertiesWithoutUndo();

            int uiLayer = LayerMask.NameToLayer("UI");
            if (uiLayer >= 0) SetLayerRecursively(canvasGo, uiLayer);
            Tools.visibleLayers &= ~(1 << 5);
            SceneVisibilityManager.instance.Hide(canvasGo, true);
        }

        // =====================================================================
        // 7. HELPERS
        // =====================================================================
        private static GameObject SpawnItem(
            GameObject prefab,
            string name,
            Terrain terrain,
            float x,
            float z,
            float yaw,
            float scale,
            Transform parent)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.position = SampleTerrainPoint(terrain, x, z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        private static void CleanupExistingBuildObjects(Scene scene)
        {
            string[] names =
            {
                "Terreno_Invernadero", "Entorno_Santuario", "Basura_Viento",
                "Prop_TachoParque_Acopio", "Limites_Mapa", "HUD_Altimeter",
                "Camera_Zones", "Canvas_LevelHUD", "[Wind_Controller]"
            };
            HashSet<string> set = new HashSet<string>(names);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (set.Contains(root.name)) Object.DestroyImmediate(root);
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
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{cur}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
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
            foreach (Transform c in root.transform) SetLayerRecursively(c.gameObject, layer);
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static TextMeshProUGUI CreateLabel(
            string name, Transform parent, TMP_FontAsset font, string text, float size, Color color,
            TextAlignmentOptions align, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax;
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreatePopupButton(string name, Transform parent, Sprite bg, Color txtColor, TMP_FontAsset font, string label, float width)
        {
            GameObject go = CreateUIObject(name, parent);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(width, 68f);
            Image img = go.AddComponent<Image>();
            img.sprite = bg;
            img.type = Image.Type.Sliced;
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            go.AddComponent<UIButtonFX>();
            CreateLabel("Label", go.transform, font, label, 23f, txtColor, TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(10f, 4f), new Vector2(-10f, 0f));
            return btn;
        }
    }
}
