#if UNITY_EDITOR
using System.Collections.Generic;
using EcoDron.Core;
using EcoDron.Drone;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoDron.EditorTools
{
    /// <summary>
    /// Expands Scenario 2 Level 1 terrain with 360-degree horizon hills and outer trees,
    /// configures 3D map boundaries (including ceiling), enables full 3D drone flight,
    /// and sets up DynamicCameraDirector with multi-angle CameraTransitionZones.
    /// </summary>
    public static class Scenario2FlightAndTerrainSetup
    {
        private const string ScenePath = "Assets/_Project/Scenes/Scenarios/Scenario_02_Jardines/Level_2_1.unity";
        private const string MaterialsFolder = "Assets/_Project/Materials/Scenario_02";

        [MenuItem("EcoDron/10. Setup Scenario 2-1 Terrain Horizon, 3D Flight & Cameras", false, 25)]
        public static void ApplyTerrainFlightAndCameras()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            ExpandTerrainAndSculptHorizonHills();
            RepaintExpandedTerrain();
            BuildOuterHillsForest();
            ConfigureDrone3DFlight();
            ConfigureMapLimits();
            ConfigureMultiCameraDirector();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("<b><color=#4CD964>[Scenario2FlightAndTerrainSetup]</color></b> Terreno ampliado con colinas 360, limites 3D con techo, vuelo libre 3D y DynamicCameraDirector configurados en Level_2_1.");
        }

        private static void ExpandTerrainAndSculptHorizonHills()
        {
            Terrain terrain = Object.FindAnyObjectByType<Terrain>();
            if (terrain == null || terrain.terrainData == null)
            {
                Debug.LogWarning("[Scenario2FlightAndTerrainSetup] No se encontro Terrain en Level_2_1.");
                return;
            }

            TerrainData td = terrain.terrainData;
            int hRes = td.heightmapResolution;

            // Preserve original 100x30x110 terrain heights centered around the park on first expansion
            Vector3 oldPos = terrain.transform.position;
            Vector3 oldSize = td.size;
            float[,] oldHeights = td.GetHeights(0, 0, hRes, hRes);

            Vector3 newPos = new Vector3(-130f, 0f, -110f);
            Vector3 newSize = new Vector3(260f, 48f, 260f);

            bool firstExpansion = oldSize.x < 200f;
            float[,] newHeights = new float[hRes, hRes];

            for (int z = 0; z < hRes; z++)
            {
                float normZ = (float)z / (hRes - 1);
                float worldZ = newPos.z + normZ * newSize.z;

                for (int x = 0; x < hRes; x++)
                {
                    float normX = (float)x / (hRes - 1);
                    float worldX = newPos.x + normX * newSize.x;

                    // 1. Sample base world height (in meters) from existing terrain
                    float baseWorldY = 0f;
                    if (firstExpansion)
                    {
                        float ox = Mathf.Clamp01((worldX - oldPos.x) / oldSize.x);
                        float oz = Mathf.Clamp01((worldZ - oldPos.z) / oldSize.z);
                        baseWorldY = SampleBilinearHeight(oldHeights, ox, oz) * oldSize.y;
                    }
                    else
                    {
                        baseWorldY = oldHeights[z, x] * oldSize.y;
                    }

                    // 2. Sculpt rolling perimeter hills on Left, Right, Front, and Back outside the playable park core
                    // Playable park flat/gentle core: X in [-41, 41], Z in [-18, 43]
                    float dx = 0f;
                    if (worldX < -41f) dx = -41f - worldX;
                    else if (worldX > 41f) dx = worldX - 41f;

                    float dzFront = worldZ < -22f ? (-22f - worldZ) : 0f;
                    float dzBack = worldZ > 43f ? (worldZ - 43f) : 0f;
                    float dz = Mathf.Max(dzFront, dzBack);

                    float edgeDist = Mathf.Sqrt(dx * dx + dz * dz);
                    float hillFactor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f, 52f, edgeDist));

                    if (hillFactor > 0.001f)
                    {
                        float n1 = Mathf.PerlinNoise((worldX + 240f) * 0.024f, (worldZ + 180f) * 0.024f);
                        float n2 = Mathf.PerlinNoise((worldX + 510f) * 0.055f, (worldZ + 390f) * 0.055f) * 0.35f;
                        float ridge = (0.45f + 0.55f * n1 + 0.25f * n2);
                        float proceduralHillY = hillFactor * (14f + 22f * ridge);

                        // Keep front hills slightly gentler near camera entry while still hiding horizon
                        if (dzFront > dzBack && dx < 25f)
                        {
                            proceduralHillY *= 0.72f;
                        }

                        baseWorldY = Mathf.Max(baseWorldY, proceduralHillY);
                    }

                    newHeights[z, x] = Mathf.Clamp01(baseWorldY / newSize.y);
                }
            }

            if (firstExpansion)
            {
                terrain.transform.position = newPos;
                td.size = newSize;
            }
            td.SetHeights(0, 0, newHeights);
            EditorUtility.SetDirty(td);
        }

        private static float SampleBilinearHeight(float[,] grid, float u, float v)
        {
            int h = grid.GetLength(0);
            int w = grid.GetLength(1);
            float fx = Mathf.Clamp(u * (w - 1), 0f, w - 1);
            float fz = Mathf.Clamp(v * (h - 1), 0f, h - 1);
            int x0 = Mathf.FloorToInt(fx);
            int z0 = Mathf.FloorToInt(fz);
            int x1 = Mathf.Min(x0 + 1, w - 1);
            int z1 = Mathf.Min(z0 + 1, h - 1);
            float tx = fx - x0;
            float tz = fz - z0;

            float a = Mathf.Lerp(grid[z0, x0], grid[z0, x1], tx);
            float b = Mathf.Lerp(grid[z1, x0], grid[z1, x1], tx);
            return Mathf.Lerp(a, b, tz);
        }

        private static void RepaintExpandedTerrain()
        {
            Terrain terrain = Object.FindAnyObjectByType<Terrain>();
            if (terrain == null || terrain.terrainData == null) return;

            TerrainData td = terrain.terrainData;
            if (td.terrainLayers == null || td.terrainLayers.Length < 4) return;

            int res = td.alphamapResolution;
            float[,,] alphamaps = new float[res, res, td.terrainLayers.Length];
            Vector3 terrainPos = terrain.transform.position;
            Vector3 terrainSize = td.size;

            List<Vector2> sandCenters = new List<Vector2>();
            List<Vector2> benchCenters = new List<Vector2>();
            GameObject envGameplay = GameObject.Find("Environment_Gameplay");
            if (envGameplay != null)
            {
                foreach (Transform child in envGameplay.transform)
                {
                    Vector2 xz = new Vector2(child.position.x, child.position.z);
                    if (child.name.Contains("Arenero") || child.name.Contains("Columpios") || child.name.Contains("Resbalin"))
                    {
                        sandCenters.Add(xz);
                    }
                    else if (child.name.Contains("BancaParque"))
                    {
                        benchCenters.Add(xz);
                    }
                }
            }

            Vector2[] pathPoints =
            {
                new Vector2(-28f, 9f),
                new Vector2(-13f, 9.5f),
                new Vector2(0f, 9.6f),
                new Vector2(14f, 9.2f),
                new Vector2(29f, 6.5f),
            };
            Vector2[] crossPathPoints =
            {
                new Vector2(0f, -8f),
                new Vector2(0f, 9.6f),
                new Vector2(0f, 22f),
                new Vector2(6f, 29f),
            };

            for (int y = 0; y < res; y++)
            {
                float normZ = (float)y / (res - 1);
                float worldZ = terrainPos.z + normZ * terrainSize.z;

                for (int x = 0; x < res; x++)
                {
                    float normX = (float)x / (res - 1);
                    float worldX = terrainPos.x + normX * terrainSize.x;
                    Vector2 p = new Vector2(worldX, worldZ);

                    float steepness = td.GetSteepness(normX, normZ);
                    float dirtWeight = Mathf.InverseLerp(9f, 24f, steepness) * 0.85f;

                    float sandWeight = 0f;
                    foreach (Vector2 sc in sandCenters)
                    {
                        float w = SmoothFalloff(2.1f, 4.2f, Vector2.Distance(p, sc));
                        if (w > sandWeight) sandWeight = w;
                    }

                    float pathWeight = SmoothFalloff(4.0f, 5.8f, Vector2.Distance(p, new Vector2(0f, 9.6f)));
                    pathWeight = Mathf.Max(pathWeight, SmoothFalloff(2.8f, 4.2f, Vector2.Distance(p, new Vector2(30.5f, 6.0f))));
                    pathWeight = Mathf.Max(pathWeight, SmoothFalloff(1.6f, 2.8f, Vector2.Distance(p, new Vector2(-7.5f, 3.2f))));

                    for (int i = 0; i < pathPoints.Length - 1; i++)
                    {
                        pathWeight = Mathf.Max(pathWeight, SmoothFalloff(1.4f, 2.6f, DistanceToSegment(p, pathPoints[i], pathPoints[i + 1])));
                    }
                    for (int i = 0; i < crossPathPoints.Length - 1; i++)
                    {
                        pathWeight = Mathf.Max(pathWeight, SmoothFalloff(1.3f, 2.4f, DistanceToSegment(p, crossPathPoints[i], crossPathPoints[i + 1])));
                    }
                    foreach (Vector2 bc in benchCenters)
                    {
                        pathWeight = Mathf.Max(pathWeight, SmoothFalloff(1.2f, 2.2f, Vector2.Distance(p, bc)) * 0.92f);
                    }

                    pathWeight *= 1f - Mathf.InverseLerp(8f, 16f, steepness);
                    sandWeight *= 1f - pathWeight * 0.65f;

                    float maxOverlay = Mathf.Clamp01(Mathf.Max(dirtWeight, Mathf.Max(sandWeight, pathWeight)));
                    float grassWeight = 1f - maxOverlay;
                    float sum = grassWeight + pathWeight + sandWeight + dirtWeight;
                    if (sum < 0.0001f)
                    {
                        grassWeight = 1f;
                        sum = 1f;
                    }

                    alphamaps[y, x, 0] = grassWeight / sum;
                    alphamaps[y, x, 1] = pathWeight / sum;
                    alphamaps[y, x, 2] = sandWeight / sum;
                    alphamaps[y, x, 3] = dirtWeight / sum;
                }
            }

            td.SetAlphamaps(0, 0, alphamaps);
            EditorUtility.SetDirty(td);
        }

        private static void BuildOuterHillsForest()
        {
            GameObject decorRoot = GameObject.Find("Environment_Decor");
            if (decorRoot == null) decorRoot = new GameObject("Environment_Decor");

            Transform oldOuter = decorRoot.transform.Find("[Outer_Hills_Forest]");
            if (oldOuter != null) Object.DestroyImmediate(oldOuter.gameObject);

            GameObject outerRoot = new GameObject("[Outer_Hills_Forest]");
            outerRoot.transform.SetParent(decorRoot.transform, false);

            Material barkMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/M_S2_Corteza.mat");
            Material foliageDark = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/M_S2_Follaje_Verde.mat");
            Material foliageLight = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/M_S2_Follaje_Claro.mat");
            Material leavesMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/M_S2_Hojas_Arbol.mat");
            Material rockMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/M_S2_Roca.mat");
            Mesh treeLeavesMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{MaterialsFolder}/Meshes/TreeLeavesCluster.asset");

            if (barkMat == null || foliageDark == null || leavesMat == null || treeLeavesMesh == null) return;

            var outerTrees = new (float x, float z, float scale, bool light)[]
            {
                // Left hills ridge
                (-48f, -12f, 1.8f, false),
                (-54f, 4f, 2.0f, true),
                (-50f, 20f, 1.9f, false),
                (-58f, 36f, 2.2f, true),
                (-49f, 52f, 2.0f, false),
                (-66f, 14f, 2.3f, true),
                (-68f, -2f, 2.1f, false),
                (-65f, 44f, 2.4f, false),

                // Right hills ridge
                (48f, -10f, 1.8f, true),
                (54f, 6f, 2.1f, false),
                (51f, 22f, 1.9f, true),
                (57f, 38f, 2.2f, false),
                (49f, 54f, 2.0f, true),
                (66f, 16f, 2.3f, false),
                (68f, 0f, 2.1f, true),
                (65f, 46f, 2.4f, false),

                // Far back hills ridge
                (-34f, 64f, 2.2f, true),
                (-16f, 70f, 2.4f, false),
                (2f, 68f, 2.3f, true),
                (20f, 72f, 2.4f, false),
                (38f, 64f, 2.1f, true),

                // Front perimeter (behind camera)
                (-42f, -34f, 1.9f, false),
                (-24f, -42f, 2.1f, true),
                (0f, -46f, 2.0f, false),
                (24f, -42f, 2.1f, true),
                (42f, -34f, 1.9f, false),
            };

            Terrain terrain = Object.FindAnyObjectByType<Terrain>();
            for (int i = 0; i < outerTrees.Length; i++)
            {
                var ot = outerTrees[i];
                float y = terrain != null ? terrain.SampleHeight(new Vector3(ot.x, 0f, ot.z)) + terrain.transform.position.y : 0f;
                SpawnOuterTree($"Arbol_Colina_{i + 1:00}", new Vector3(ot.x, y - 0.15f, ot.z), ot.scale, i * 37f,
                    barkMat, ot.light && foliageLight != null ? foliageLight : foliageDark, leavesMat, treeLeavesMesh, outerRoot.transform);
            }

            if (rockMat != null)
            {
                Vector2[] boulderCoords =
                {
                    new Vector2(-46f, 12f), new Vector2(-52f, 28f), new Vector2(47f, 14f),
                    new Vector2(53f, 30f), new Vector2(-20f, 58f), new Vector2(22f, 60f)
                };
                for (int i = 0; i < boulderCoords.Length; i++)
                {
                    Vector2 bc = boulderCoords[i];
                    float y = terrain != null ? terrain.SampleHeight(new Vector3(bc.x, 0f, bc.y)) + terrain.transform.position.y : 0f;
                    GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    rock.name = $"Roca_Colina_{i + 1:00}";
                    rock.transform.SetParent(outerRoot.transform, false);
                    rock.transform.position = new Vector3(bc.x, y + 0.55f, bc.y);
                    rock.transform.rotation = Quaternion.Euler(10f, i * 52f, 6f);
                    rock.transform.localScale = new Vector3(3.4f, 2.0f, 2.8f);
                    rock.GetComponent<MeshRenderer>().sharedMaterial = rockMat;
                }
            }
        }

        private static void SpawnOuterTree(
            string name, Vector3 pos, float scale, float yaw,
            Material barkMat, Material foliageCoreMat, Material leavesMat, Mesh leavesMesh, Transform parent)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            root.transform.localScale = Vector3.one * scale;

            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Tronco";
            trunk.transform.SetParent(root.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            trunk.transform.localScale = new Vector3(0.48f, 1.65f, 0.48f);
            trunk.GetComponent<MeshRenderer>().sharedMaterial = barkMat;

            CreatePrimitiveSphere("Copa_Nuc_A", new Vector3(0f, 3.85f, 0f), new Vector3(2.2f, 1.8f, 2.2f), foliageCoreMat, root.transform);
            CreatePrimitiveSphere("Copa_Nuc_B", new Vector3(-0.75f, 3.5f, 0.4f), new Vector3(1.5f, 1.3f, 1.5f), foliageCoreMat, root.transform);
            CreatePrimitiveSphere("Copa_Nuc_C", new Vector3(0.75f, 3.6f, -0.4f), new Vector3(1.45f, 1.25f, 1.45f), foliageCoreMat, root.transform);

            GameObject leaves = new GameObject("Copa_Hojas_1K");
            leaves.transform.SetParent(root.transform, false);
            leaves.AddComponent<MeshFilter>().sharedMesh = leavesMesh;
            leaves.AddComponent<MeshRenderer>().sharedMaterial = leavesMat;
        }

        private static void CreatePrimitiveSphere(string name, Vector3 localPos, Vector3 scale, Material mat, Transform parent)
        {
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = name;
            s.transform.SetParent(parent, false);
            s.transform.localPosition = localPos;
            s.transform.localScale = scale;
            s.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void ConfigureDrone3DFlight()
        {
            DroneController droneCtrl = Object.FindAnyObjectByType<DroneController>();
            if (droneCtrl == null)
            {
                Debug.LogWarning("[Scenario2FlightAndTerrainSetup] No se encontro DroneController en la escena.");
                return;
            }

            GameObject drone = droneCtrl.gameObject;
            drone.transform.position = new Vector3(0f, 3.6f, -3.5f);
            drone.transform.rotation = Quaternion.Euler(270f, 0f, 0f);

            Rigidbody rb = drone.GetComponent<Rigidbody>();
            if (rb == null) rb = drone.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.constraints = RigidbodyConstraints.FreezeRotation;

            BoxCollider col = drone.GetComponent<BoxCollider>();
            if (col == null) col = drone.AddComponent<BoxCollider>();
            col.center = Vector3.zero;
            col.size = new Vector3(2.0f, 2.0f, 0.6f);

            SerializedObject ctrlSo = new SerializedObject(droneCtrl);
            ctrlSo.FindProperty("full3DFlight").boolValue = true;
            ctrlSo.FindProperty("lockZPosition").boolValue = false;
            ctrlSo.FindProperty("maxVerticalSpeed").floatValue = 10f;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            if (drone.GetComponent<DroneHook>() == null)
            {
                drone.AddComponent<DroneHook>();
            }
        }

        private static void ConfigureMapLimits()
        {
            GameObject limitsRoot = GameObject.Find("Limites_Mapa");
            if (limitsRoot == null)
            {
                limitsRoot = new GameObject("Limites_Mapa");
            }
            limitsRoot.transform.position = Vector3.zero;

            EnsureBoundaryWall(limitsRoot.transform, "Limite_Izquierda", new Vector3(-41.5f, 15f, 15f), new Vector3(2f, 36f, 68f));
            EnsureBoundaryWall(limitsRoot.transform, "Limite_Derecha", new Vector3(41.5f, 15f, 15f), new Vector3(2f, 36f, 68f));
            EnsureBoundaryWall(limitsRoot.transform, "Limite_Frente", new Vector3(0f, 15f, -15f), new Vector3(85f, 36f, 2f));
            EnsureBoundaryWall(limitsRoot.transform, "Limite_Fondo", new Vector3(0f, 15f, 44f), new Vector3(85f, 36f, 2f));
            EnsureBoundaryWall(limitsRoot.transform, "Limite_Techo", new Vector3(0f, 28.0f, 15f), new Vector3(85f, 2f, 68f));
        }

        private static void EnsureBoundaryWall(Transform parent, string name, Vector3 worldPos, Vector3 colliderSize)
        {
            Transform existing = parent.Find(name);
            GameObject wall = existing != null ? existing.gameObject : new GameObject(name);
            wall.transform.SetParent(parent, false);
            wall.transform.position = worldPos;
            wall.transform.rotation = Quaternion.identity;
            wall.transform.localScale = Vector3.one;

            MeshRenderer mr = wall.GetComponent<MeshRenderer>();
            if (mr != null) Object.DestroyImmediate(mr);
            MeshFilter mf = wall.GetComponent<MeshFilter>();
            if (mf != null) Object.DestroyImmediate(mf);

            BoxCollider bc = wall.GetComponent<BoxCollider>();
            if (bc == null) bc = wall.AddComponent<BoxCollider>();
            bc.isTrigger = false;
            bc.center = Vector3.zero;
            bc.size = colliderSize;
        }

        private static void ConfigureMultiCameraDirector()
        {
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                Debug.LogWarning("[Scenario2FlightAndTerrainSetup] No se encontro Main Camera.");
                return;
            }

            GameObject camObj = mainCam.gameObject;
            Camera25D legacyCam = camObj.GetComponent<Camera25D>();
            if (legacyCam != null)
            {
                Object.DestroyImmediate(legacyCam);
            }

            DynamicCameraDirector director = camObj.GetComponent<DynamicCameraDirector>();
            if (director == null)
            {
                director = camObj.AddComponent<DynamicCameraDirector>();
            }

            DroneController droneCtrl = Object.FindAnyObjectByType<DroneController>();
            Transform droneTr = droneCtrl != null ? droneCtrl.transform : null;

            CameraViewPreset fallback = CameraViewPreset.CreateDefault(CameraPerspectiveMode.ThirdPersonChase, "PARQUE // VISTA GENERAL");
            fallback.followOffset = new Vector3(0f, 4.5f, -10.8f);
            fallback.useFixedRotation = true;
            fallback.fixedEulerAngles = new Vector3(14f, 0f, 0f);
            fallback.fieldOfView = 58f;

            SerializedObject dirSo = new SerializedObject(director);
            dirSo.FindProperty("target").objectReferenceValue = droneTr;
            dirSo.FindProperty("positionSmoothTime").floatValue = 0.72f;
            dirSo.FindProperty("rotationSmoothSpeed").floatValue = 2.4f;
            dirSo.FindProperty("fovSmoothSpeed").floatValue = 2.4f;
            dirSo.FindProperty("allowManualCycleWithC").boolValue = true;
            dirSo.FindProperty("showCameraModeHud").boolValue = true;

            SerializedProperty fbProp = dirSo.FindProperty("fallbackPreset");
            if (fbProp != null)
            {
                fbProp.FindPropertyRelative("zoneLabel").stringValue = fallback.zoneLabel;
                fbProp.FindPropertyRelative("mode").enumValueIndex = (int)fallback.mode;
                fbProp.FindPropertyRelative("followOffset").vector3Value = fallback.followOffset;
                fbProp.FindPropertyRelative("useFixedRotation").boolValue = fallback.useFixedRotation;
                fbProp.FindPropertyRelative("fixedEulerAngles").vector3Value = fallback.fixedEulerAngles;
                fbProp.FindPropertyRelative("fieldOfView").floatValue = fallback.fieldOfView;
            }
            dirSo.ApplyModifiedPropertiesWithoutUndo();

            camObj.transform.position = new Vector3(0f, 8.1f, -14.3f);
            camObj.transform.rotation = Quaternion.Euler(14f, 0f, 0f);

            // Rebuild [Camera_Zones] cleanly
            GameObject oldZones = GameObject.Find("[Camera_Zones]");
            if (oldZones != null) Object.DestroyImmediate(oldZones);

            GameObject zonesRoot = new GameObject("[Camera_Zones]");

            CreateCameraZone(
                "CamZone_01_Entrada_Plaza",
                new Vector3(0f, 3f, -2f),
                6.0f, 14.0f,
                fallback,
                new Color(0.20f, 0.90f, 0.45f, 0.22f),
                zonesRoot.transform);

            var carouselIso = CameraViewPreset.CreateDefault(CameraPerspectiveMode.IsometricDiorama, "ISOMÉTRICA // CARRUSEL CENTRAL");
            carouselIso.followOffset = new Vector3(-9.5f, 8.5f, -10.5f);
            carouselIso.fixedEulerAngles = new Vector3(32f, 36f, 0f);
            carouselIso.fieldOfView = 50f;
            CreateCameraZone(
                "CamZone_02_Carrusel_Central",
                new Vector3(0f, 3f, 10f),
                5.5f, 13.0f,
                carouselIso,
                new Color(0.20f, 0.75f, 1.0f, 0.22f),
                zonesRoot.transform);

            var leftSlides = CameraViewPreset.CreateDefault(CameraPerspectiveMode.ThirdPersonChase, "3RA PERSONA // RESBALINES OESTE");
            leftSlides.followOffset = new Vector3(10.0f, 4.8f, -9.5f);
            leftSlides.fixedEulerAngles = new Vector3(18f, -42f, 0f);
            leftSlides.fieldOfView = 54f;
            CreateCameraZone(
                "CamZone_03_Resbalines_Oeste",
                new Vector3(-30f, 3f, 9f),
                6.0f, 15.0f,
                leftSlides,
                new Color(1.0f, 0.75f, 0.20f, 0.22f),
                zonesRoot.transform);

            var rightSlides = CameraViewPreset.CreateDefault(CameraPerspectiveMode.ThirdPersonChase, "3RA PERSONA // RESBALINES ESTE");
            rightSlides.followOffset = new Vector3(-10.0f, 4.8f, -9.5f);
            rightSlides.fixedEulerAngles = new Vector3(18f, 42f, 0f);
            rightSlides.fieldOfView = 54f;
            CreateCameraZone(
                "CamZone_04_Resbalines_Este",
                new Vector3(14.5f, 3f, 9f),
                6.0f, 14.0f,
                rightSlides,
                new Color(1.0f, 0.55f, 0.20f, 0.22f),
                zonesRoot.transform);

            var backSwings = CameraViewPreset.CreateDefault(CameraPerspectiveMode.LowAngleHero, "ÁNGULO BAJO // COLUMPIOS Y ARENEROS");
            backSwings.followOffset = new Vector3(0f, 3.8f, -11.0f);
            backSwings.fixedEulerAngles = new Vector3(13f, 0f, 0f);
            backSwings.fieldOfView = 56f;
            CreateCameraZone(
                "CamZone_05_Columpios_Fondo",
                new Vector3(4f, 3f, 33f),
                8.0f, 17.0f,
                backSwings,
                new Color(0.74f, 0.36f, 1.0f, 0.22f),
                zonesRoot.transform);

            var eastCarousel = CameraViewPreset.CreateDefault(CameraPerspectiveMode.TopDownCenital, "CENITAL // CARRUSEL ESTE");
            eastCarousel.followOffset = new Vector3(0f, 15.0f, -3.2f);
            eastCarousel.fixedEulerAngles = new Vector3(76f, 0f, 0f);
            eastCarousel.fieldOfView = 52f;
            CreateCameraZone(
                "CamZone_06_Carrusel_Este",
                new Vector3(30f, 4f, 6f),
                6.0f, 14.0f,
                eastCarousel,
                new Color(0.15f, 0.90f, 0.95f, 0.22f),
                zonesRoot.transform);
        }

        private static void CreateCameraZone(
            string name,
            Vector3 center,
            float innerRadius,
            float blendRadius,
            CameraViewPreset preset,
            Color gizmoColor,
            Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            CameraTransitionZone zone = go.AddComponent<CameraTransitionZone>();
            zone.Configure(preset, gizmoColor, innerRadius, blendRadius);
        }

        private static float SmoothFalloff(float innerRadius, float outerRadius, float dist)
        {
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(innerRadius, outerRadius, dist));
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + t * ab);
        }
    }
}
#endif
