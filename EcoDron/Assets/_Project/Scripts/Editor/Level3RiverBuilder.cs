#if UNITY_EDITOR
using EcoDron.Core;
using EcoDron.Data;
using EcoDron.Drone;
using EcoDron.Gameplay;
using EcoDron.Interaction;
using EcoDron.UI.Common;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoDron.EditorTools
{
    /// <summary>
    /// Builds Level 3.1 (El Río - La Orilla Norte) as a complete 3D greybox river valley
    /// with 5 grabbable trash items to deposit in the recycling bin and 6 dynamic camera
    /// transition zones (2.5D -> Cenital -> 3ra Persona -> Contrapicado -> Isométrica -> Panorámica).
    /// </summary>
    public static class Level3RiverBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Scenarios/Scenario_03_Rio/Level_3_1.unity";
        private const string DatabasePath = "Assets/_Project/Data/CampaignDatabase.asset";
        private const string LevelDataPath = "Assets/_Project/Data/Levels/Level_3_1.asset";
        private const string DroneModelPath = "Assets/_Project/Models/Dron/EcoDron.fbx";
        private const string MaterialsFolder = "Assets/_Project/Materials/RiverGreybox";
        private const string BoldFontSdfPath = "Assets/_Project/Fonts/TrebuchetMS_Bold SDF.asset";
        private const string RegularFontSdfPath = "Assets/_Project/Fonts/TrebuchetMS_Regular SDF.asset";

        private static readonly Color SlateTextColor = new Color32(22, 50, 59, 255);

        [MenuItem("EcoDron/8. Build Level 3-1 River 3D Greybox", false, 23)]
        public static void BuildLevel3RiverScene()
        {
            CampaignDatabaseSO database = AssetDatabase.LoadAssetAtPath<CampaignDatabaseSO>(DatabasePath);
            LevelDataSO levelData = AssetDatabase.LoadAssetAtPath<LevelDataSO>(LevelDataPath);
            GameObject droneModel = AssetDatabase.LoadAssetAtPath<GameObject>(DroneModelPath);
            TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontSdfPath);
            TMP_FontAsset regularFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontSdfPath);

            if (database == null || droneModel == null)
            {
                Debug.LogError("[Level3RiverBuilder] Faltan CampaignDatabase.asset o EcoDron.fbx.");
                return;
            }

            EnsureFolder(MaterialsFolder);

            // Thematic Greybox Materials
            Material matWater = GetOrCreateMaterial("M_River_Water", new Color(0.10f, 0.56f, 0.78f), 0.88f);
            Material matWaterfall = GetOrCreateMaterial("M_River_Waterfall", new Color(0.45f, 0.84f, 0.96f), 0.92f);
            Material matRiverbed = GetOrCreateMaterial("M_River_Bed", new Color(0.14f, 0.24f, 0.30f), 0.2f);
            Material matGrass = GetOrCreateMaterial("M_River_Grass", new Color(0.24f, 0.52f, 0.28f), 0.25f);
            Material matGrassLight = GetOrCreateMaterial("M_River_GrassLight", new Color(0.32f, 0.62f, 0.34f), 0.25f);
            Material matRock = GetOrCreateMaterial("M_River_Rock", new Color(0.42f, 0.44f, 0.48f), 0.2f);
            Material matCliff = GetOrCreateMaterial("M_River_Cliff", new Color(0.34f, 0.36f, 0.40f), 0.15f);
            Material matWood = GetOrCreateMaterial("M_River_Wood", new Color(0.50f, 0.33f, 0.18f), 0.3f);
            Material matConcrete = GetOrCreateMaterial("M_River_Concrete", new Color(0.62f, 0.64f, 0.66f), 0.25f);
            Material matFoliage = GetOrCreateMaterial("M_River_Foliage", new Color(0.16f, 0.46f, 0.22f), 0.2f);
            Material matBoat = GetOrCreateMaterial("M_River_Boat", new Color(0.76f, 0.24f, 0.20f), 0.45f);
            Material matBin = GetOrCreateMaterial("M_River_Bin", new Color(0.10f, 0.60f, 0.36f), 0.45f);
            Material matBinIndicator = GetOrCreateMaterial("M_River_BinIndicator", new Color(0.98f, 0.78f, 0.15f), 0.85f);
            Material matTrash = GetOrCreateMaterial("M_River_Trash", new Color(0.84f, 0.44f, 0.14f), 0.4f);
            Material matHandle = GetOrCreateMaterial("M_River_TrashHandle", new Color(1.0f, 0.88f, 0.12f), 0.85f);
            Material matGate = GetOrCreateMaterial("M_River_CamGate", new Color(0.12f, 0.90f, 0.96f), 0.9f);
            Material matPad = GetOrCreateMaterial("M_River_Pad", new Color(0.18f, 0.78f, 0.56f), 0.6f);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // 1. Full 3D River Valley Environment
            GameObject envRoot = new GameObject("[River_3D_Environment]");
            BuildWaterAndRiverbed(envRoot.transform, matWater, matRiverbed);
            BuildNorthDockZone(envRoot.transform, matGrass, matWood, matRock, matPad);
            BuildRapidsAndIslands(envRoot.transform, matRock, matWood, matGrassLight);
            BuildCanyonAndBridge(envRoot.transform, matCliff, matRock, matConcrete, matWood, matBoat, matFoliage);
            BuildWillowMeander(envRoot.transform, matGrass, matGrassLight, matWood, matRock, matFoliage);
            BuildSouthDamAndWaterfall(envRoot.transform, matConcrete, matCliff, matWaterfall, matRock, matFoliage);

            // 2. Recycling Station / Trash Bin at North Dock
            TrashBinZone binZone = BuildRecyclingStation(new Vector3(-22f, 0.4f, 4.5f), matBin, matBinIndicator);

            // 3. EcoDron configured for Full 3D Flight
            GameObject drone = (GameObject)PrefabUtility.InstantiatePrefab(droneModel, scene);
            drone.name = "EcoDron";
            drone.transform.position = new Vector3(-19f, 2.4f, 0f);
            drone.transform.rotation = Quaternion.Euler(270f, 0f, 0f);

            Rigidbody droneRb = drone.GetComponent<Rigidbody>();
            if (droneRb == null) droneRb = drone.AddComponent<Rigidbody>();
            droneRb.useGravity = false;
            droneRb.interpolation = RigidbodyInterpolation.Interpolate;
            droneRb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            droneRb.constraints = RigidbodyConstraints.FreezeRotation;

            BoxCollider droneCol = drone.GetComponent<BoxCollider>();
            if (droneCol == null) droneCol = drone.AddComponent<BoxCollider>();
            droneCol.center = Vector3.zero;
            droneCol.size = new Vector3(2.0f, 2.0f, 0.6f);

            DroneController droneCtrl = drone.GetComponent<DroneController>();
            if (droneCtrl == null) droneCtrl = drone.AddComponent<DroneController>();
            SerializedObject ctrlSo = new SerializedObject(droneCtrl);
            ctrlSo.FindProperty("full3DFlight").boolValue = true;
            ctrlSo.FindProperty("lockZPosition").boolValue = false;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            if (drone.GetComponent<DroneHook>() == null)
            {
                drone.AddComponent<DroneHook>();
            }

            // 4. 5 Grabbable Trash Objects distributed across the 3D river valley
            GameObject trashRoot = new GameObject("[Trash_Targets_5]");
            BuildTrashObject("Basura_1_Muelle", new Vector3(-10.5f, 0.72f, 2.0f), matTrash, matHandle, trashRoot.transform);
            BuildTrashObject("Basura_2_Islote", new Vector3(6.5f, 0.90f, -3.0f), matTrash, matHandle, trashRoot.transform);
            BuildTrashObject("Basura_3_Bote", new Vector3(17.5f, 0.95f, 22.0f), matTrash, matHandle, trashRoot.transform);
            BuildTrashObject("Basura_4_Pilar", new Vector3(32.5f, 3.65f, 17.0f), matTrash, matHandle, trashRoot.transform);
            BuildTrashObject("Basura_5_Presa", new Vector3(8.0f, 2.25f, -22.5f), matTrash, matHandle, trashRoot.transform);

            // 5. Dynamic Multi-Camera Director + 6 Camera Transition Zones
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                GameObject camObj = mainCam.gameObject;
                Camera25D oldCam = camObj.GetComponent<Camera25D>();
                if (oldCam != null) Object.DestroyImmediate(oldCam);

                DynamicCameraDirector director = camObj.AddComponent<DynamicCameraDirector>();
                director.SetTarget(drone.transform);
                director.SetInitialPreset(CameraViewPreset.CreateDefault(CameraPerspectiveMode.Side25D, "2.5D LATERAL // MUELLE NORTE"));
                camObj.transform.position = drone.transform.position + new Vector3(0f, 3.0f, -12.0f);
                camObj.transform.rotation = Quaternion.Euler(12f, 0f, 0f);
                mainCam.clearFlags = CameraClearFlags.Skybox;
                mainCam.farClipPlane = 450f;
            }

            BuildCameraTransitionZones(matGate);

            // 6. EventSystem
            GameObject eventGo = new GameObject("EventSystem");
            eventGo.AddComponent<EventSystem>();
            InputSystemUIInputModule inputModule = eventGo.AddComponent<InputSystemUIInputModule>();
            inputModule.AssignDefaultActions();

            // 7. LevelSessionController
            GameObject sessionGo = new GameObject("[LevelSession]");
            LevelSessionController sessionCtrl = sessionGo.AddComponent<LevelSessionController>();
            SerializedObject sessionSo = new SerializedObject(sessionCtrl);
            sessionSo.FindProperty("campaignDatabase").objectReferenceValue = database;
            sessionSo.FindProperty("scenarioId").stringValue = "scenario_03";
            sessionSo.FindProperty("levelId").stringValue = "3.1";
            sessionSo.FindProperty("scenarioSelectSceneName").stringValue = "02_ScenarioSelect";
            sessionSo.FindProperty("levelRouteSceneName").stringValue = "03_LevelRoute";
            sessionSo.FindProperty("showDebugOverlay").boolValue = true;
            sessionSo.ApplyModifiedPropertiesWithoutUndo();

            // 8. HUD & Victory Alert Popup
            BuildLevelHudAndVictoryPopup(binZone, sessionCtrl, boldFont, regularFont);

            // 9. Update LevelDataSO wasteCount = 5 and apply FS013_Day skybox + lighting
            if (levelData != null)
            {
                levelData.wasteCount = 5;
                EditorUtility.SetDirty(levelData);
                LevelSkyboxAssigner.ApplyAtmosphereToCurrentScene(levelData);
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"<b><color=#00FF7F>[Level3RiverBuilder]</color></b> Nivel 3.1 (Río 3D completo + 5 residuos + 6 zonas de cámara) guardado en: {ScenePath}");
        }

        private static void BuildWaterAndRiverbed(Transform parent, Material matWater, Material matRiverbed)
        {
            GameObject waterRoot = new GameObject("Water_System");
            waterRoot.transform.SetParent(parent, false);

            // Deep riverbed floor (safety floor so trash never falls infinitely)
            CreateCube("Riverbed_Floor", new Vector3(10f, -2.5f, 4f), new Vector3(110f, 1f, 96f), matRiverbed, waterRoot.transform);

            // Main river water surface (no collider so drone can dip close, trash rests on islands/banks)
            GameObject waterSurface = CreateCube("River_WaterSurface", new Vector3(10f, -0.35f, 4f), new Vector3(106f, 0.2f, 92f), matWater, waterRoot.transform);
            Object.DestroyImmediate(waterSurface.GetComponent<Collider>());
        }

        private static void BuildNorthDockZone(Transform parent, Material matGrass, Material matWood, Material matRock, Material matPad)
        {
            GameObject zone = new GameObject("Zone01_NorthDock");
            zone.transform.SetParent(parent, false);

            // Main north bank terrain
            CreateCube("Bank_NorthMain", new Vector3(-22f, -0.1f, 2f), new Vector3(18f, 1.0f, 22f), matGrass, zone.transform);
            CreateCube("Bank_NorthUpper", new Vector3(-31f, 1.2f, 2f), new Vector3(8f, 3.2f, 28f), matRock, zone.transform);

            // Wooden Dock extending over the river
            CreateCube("Dock_Deck", new Vector3(-12.5f, 0.45f, 1.5f), new Vector3(9.5f, 0.35f, 6.2f), matWood, zone.transform);
            CreateCylinder("Dock_Piling_1", new Vector3(-8.5f, -0.8f, -1.2f), new Vector3(0.45f, 1.5f, 0.45f), matWood, zone.transform);
            CreateCylinder("Dock_Piling_2", new Vector3(-8.5f, -0.8f, 4.2f), new Vector3(0.45f, 1.5f, 0.45f), matWood, zone.transform);
            CreateCylinder("Dock_Piling_3", new Vector3(-13.5f, -0.8f, -1.2f), new Vector3(0.45f, 1.5f, 0.45f), matWood, zone.transform);
            CreateCylinder("Dock_Piling_4", new Vector3(-13.5f, -0.8f, 4.2f), new Vector3(0.45f, 1.5f, 0.45f), matWood, zone.transform);

            // Drone landing pad
            CreateCylinder("Pad_DroneStart", new Vector3(-19f, 0.45f, 0f), new Vector3(3.6f, 0.12f, 3.6f), matPad, zone.transform);

            // Low perimeter fence on the back of the bank (does not block skybox)
            CreateCube("Dock_BackFence", new Vector3(-22f, 1.0f, 12.2f), new Vector3(16f, 1.2f, 0.5f), matWood, zone.transform);
        }

        private static void BuildRapidsAndIslands(Transform parent, Material matRock, Material matWood, Material matGrassLight)
        {
            GameObject zone = new GameObject("Zone02_Rapids");
            zone.transform.SetParent(parent, false);

            // Central rocky island holding Trash #2
            CreateCube("Island_Center_Base", new Vector3(6.5f, -0.1f, -3f), new Vector3(7.5f, 1.4f, 6.5f), matRock, zone.transform);
            CreateCube("Island_Center_Top", new Vector3(6.5f, 0.65f, -3f), new Vector3(5.6f, 0.3f, 4.8f), matGrassLight, zone.transform);

            // Stepping boulders across the rapids
            CreateCube("Boulder_1", new Vector3(-2f, 0.1f, -6f), new Vector3(2.8f, 1.6f, 2.4f), matRock, zone.transform);
            CreateCube("Boulder_2", new Vector3(2f, 0.3f, 6.5f), new Vector3(3.2f, 1.8f, 2.8f), matRock, zone.transform);
            CreateCube("Boulder_3", new Vector3(13f, 0.0f, -8f), new Vector3(3.4f, 1.5f, 3.0f), matRock, zone.transform);
            CreateCube("Boulder_4", new Vector3(15f, 0.4f, 5f), new Vector3(2.6f, 2.0f, 2.6f), matRock, zone.transform);

            // Fallen log bridging two rocks
            GameObject log = CreateCylinder("Fallen_Log", new Vector3(1.5f, 0.9f, -4.5f), new Vector3(0.6f, 4.5f, 0.6f), matWood, zone.transform);
            log.transform.localRotation = Quaternion.Euler(0f, 18f, 88f);
        }

        private static void BuildCanyonAndBridge(
            Transform parent,
            Material matCliff,
            Material matRock,
            Material matConcrete,
            Material matWood,
            Material matBoat,
            Material matFoliage)
        {
            GameObject zone = new GameObject("Zone03_04_CanyonAndBridge");
            zone.transform.SetParent(parent, false);

            // Canyon walls framing the northern river bend
            CreateCube("Canyon_Wall_West", new Vector3(2f, 3.5f, 24f), new Vector3(5f, 9f, 22f), matCliff, zone.transform);
            CreateCube("Canyon_Wall_North", new Vector3(20f, 4.5f, 38f), new Vector3(40f, 11f, 5f), matCliff, zone.transform);
            CreateCube("Canyon_Wall_East", new Vector3(44f, 4.0f, 22f), new Vector3(5f, 10f, 32f), matCliff, zone.transform);

            // Gravel bank for the stranded boat (Trash #3)
            CreateCube("Bank_BoatShore", new Vector3(17.5f, 0.0f, 23f), new Vector3(9.5f, 1.4f, 7.5f), matRock, zone.transform);

            // Stranded greybox boat
            GameObject boatRoot = new GameObject("Stranded_Boat");
            boatRoot.transform.SetParent(zone.transform, false);
            boatRoot.transform.localPosition = new Vector3(15.2f, 0.95f, 24.0f);
            boatRoot.transform.localRotation = Quaternion.Euler(0f, 24f, 6f);
            CreateCube("Boat_Hull", Vector3.zero, new Vector3(3.8f, 0.7f, 1.6f), matBoat, boatRoot.transform);
            CreateCube("Boat_Bench", new Vector3(0f, 0.35f, 0f), new Vector3(0.6f, 0.15f, 1.4f), matWood, boatRoot.transform);

            // Monumental Stone/Concrete Bridge Arch (Low-Angle Hero Zone 4)
            CreateCube("Bridge_Pillar_North", new Vector3(30f, 3.5f, 27f), new Vector3(3.6f, 9.0f, 3.6f), matConcrete, zone.transform);
            CreateCube("Bridge_Pillar_South", new Vector3(30f, 3.5f, 11f), new Vector3(3.6f, 9.0f, 3.6f), matConcrete, zone.transform);
            CreateCube("Bridge_Deck", new Vector3(30f, 8.2f, 19f), new Vector3(5.0f, 1.2f, 22.0f), matConcrete, zone.transform);
            CreateCube("Bridge_Rail_West", new Vector3(27.8f, 9.2f, 19f), new Vector3(0.4f, 1.0f, 22.0f), matRock, zone.transform);
            CreateCube("Bridge_Rail_East", new Vector3(32.2f, 9.2f, 19f), new Vector3(0.4f, 1.0f, 22.0f), matRock, zone.transform);

            // Elevated inspection ledge on East side of pillar holding Trash #4
            CreateCube("Bridge_Ledge_Trash4", new Vector3(32.5f, 3.2f, 17.0f), new Vector3(3.8f, 0.6f, 3.8f), matWood, zone.transform);

            // Stylized canyon trees
            CreateStylizedTree("Tree_Canyon_1", new Vector3(8f, 0.8f, 31f), 1.3f, matWood, matFoliage, zone.transform);
            CreateStylizedTree("Tree_Canyon_2", new Vector3(24f, 0.8f, 32f), 1.5f, matWood, matFoliage, zone.transform);
            CreateStylizedTree("Tree_Canyon_3", new Vector3(38f, 1.2f, 29f), 1.4f, matWood, matFoliage, zone.transform);
        }

        private static void BuildWillowMeander(
            Transform parent,
            Material matGrass,
            Material matGrassLight,
            Material matWood,
            Material matRock,
            Material matFoliage)
        {
            GameObject zone = new GameObject("Zone05_WillowMeander");
            zone.transform.SetParent(parent, false);

            // Stepped green terraces along the east meander (Isometric 3/4 view)
            CreateCube("Terrace_Lower", new Vector3(34f, 0.1f, -6f), new Vector3(14f, 1.4f, 22f), matGrass, zone.transform);
            CreateCube("Terrace_Mid", new Vector3(41f, 1.6f, -6f), new Vector3(8f, 2.2f, 26f), matGrassLight, zone.transform);
            CreateCube("Meander_RockOutcrop", new Vector3(27f, 0.4f, -12f), new Vector3(4f, 1.8f, 4f), matRock, zone.transform);

            // Small fisherman's pier
            CreateCube("Fisherman_Pier", new Vector3(25.5f, 0.6f, -2f), new Vector3(5.0f, 0.3f, 3.2f), matWood, zone.transform);

            // Trees along terraces
            CreateStylizedTree("Tree_Willow_1", new Vector3(36f, 0.8f, 1f), 1.4f, matWood, matFoliage, zone.transform);
            CreateStylizedTree("Tree_Willow_2", new Vector3(37f, 0.8f, -11f), 1.6f, matWood, matFoliage, zone.transform);
            CreateStylizedTree("Tree_Willow_3", new Vector3(42f, 2.7f, -4f), 1.3f, matWood, matFoliage, zone.transform);
        }

        private static void BuildSouthDamAndWaterfall(
            Transform parent,
            Material matConcrete,
            Material matCliff,
            Material matWaterfall,
            Material matRock,
            Material matFoliage)
        {
            GameObject zone = new GameObject("Zone06_SouthDamWaterfall");
            zone.transform.SetParent(parent, false);

            // Dam wall across south edge
            CreateCube("Dam_Wall_Main", new Vector3(8f, 3.5f, -31f), new Vector3(34f, 9f, 4f), matConcrete, zone.transform);
            CreateCube("Dam_Buttress_Left", new Vector3(-4f, 3.5f, -28.5f), new Vector3(3f, 8.5f, 3f), matCliff, zone.transform);
            CreateCube("Dam_Buttress_Right", new Vector3(20f, 3.5f, -28.5f), new Vector3(3f, 8.5f, 3f), matCliff, zone.transform);

            // Stylized Waterfall curtain pouring from dam crest
            GameObject waterfall = CreateCube("Waterfall_Curtain", new Vector3(8f, 3.6f, -28.6f), new Vector3(12f, 8.4f, 0.8f), matWaterfall, zone.transform);
            Object.DestroyImmediate(waterfall.GetComponent<Collider>());

            // Elevated observation platform holding Trash #5
            CreateCube("Dam_Platform_Trash5", new Vector3(8f, 1.8f, -22.5f), new Vector3(6.5f, 0.6f, 5.0f), matConcrete, zone.transform);
            CreateCylinder("Dam_Platform_PillarL", new Vector3(5.5f, 0.0f, -22.5f), new Vector3(0.8f, 2.0f, 0.8f), matRock, zone.transform);
            CreateCylinder("Dam_Platform_PillarR", new Vector3(10.5f, 0.0f, -22.5f), new Vector3(0.8f, 2.0f, 0.8f), matRock, zone.transform);

            // South-West return ridge guiding player back to the North Dock
            CreateCube("SouthWest_Bank", new Vector3(-16f, 0.4f, -20f), new Vector3(16f, 2.0f, 14f), matCliff, zone.transform);
            CreateStylizedTree("Tree_Dam_1", new Vector3(-14f, 1.4f, -18f), 1.4f, matRock, matFoliage, zone.transform);
            CreateStylizedTree("Tree_Dam_2", new Vector3(23f, 1.2f, -24f), 1.5f, matRock, matFoliage, zone.transform);
        }

        private static TrashBinZone BuildRecyclingStation(Vector3 position, Material matBin, Material matIndicator)
        {
            GameObject binRoot = new GameObject("Estacion_Reciclaje_Tacho");
            binRoot.transform.position = position;

            // Generous 3D open-top recycling bin
            CreateCube("Bin_Bottom", new Vector3(0f, 0.15f, 0f), new Vector3(3.8f, 0.3f, 3.8f), matBin, binRoot.transform);
            CreateCube("Bin_Wall_Left", new Vector3(-1.8f, 1.0f, 0f), new Vector3(0.25f, 1.8f, 3.8f), matBin, binRoot.transform);
            CreateCube("Bin_Wall_Right", new Vector3(1.8f, 1.0f, 0f), new Vector3(0.25f, 1.8f, 3.8f), matBin, binRoot.transform);
            CreateCube("Bin_Wall_Back", new Vector3(0f, 1.0f, 1.8f), new Vector3(3.4f, 1.8f, 0.25f), matBin, binRoot.transform);
            CreateCube("Bin_Wall_Front", new Vector3(0f, 0.65f, -1.8f), new Vector3(3.4f, 1.1f, 0.25f), matBin, binRoot.transform);

            // Tall luminous beacon rim so player spots the drop-off from across the valley
            GameObject indicatorGo = CreateCube("Bin_BeaconRim", new Vector3(0f, 2.15f, 1.8f), new Vector3(3.6f, 0.35f, 0.35f), matIndicator, binRoot.transform);

            GameObject zoneGo = new GameObject("DepositZone");
            zoneGo.transform.SetParent(binRoot.transform, false);
            zoneGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            BoxCollider triggerCol = zoneGo.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.size = new Vector3(3.2f, 1.8f, 3.2f);

            TrashBinZone binZone = zoneGo.AddComponent<TrashBinZone>();
            SerializedObject zoneSo = new SerializedObject(binZone);
            zoneSo.FindProperty("indicatorRenderer").objectReferenceValue = indicatorGo.GetComponent<Renderer>();
            zoneSo.ApplyModifiedPropertiesWithoutUndo();

            return binZone;
        }

        private static GrabbableObject BuildTrashObject(string name, Vector3 position, Material matTrash, Material matHandle, Transform parent)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            body.transform.localScale = new Vector3(1.05f, 0.9f, 1.05f);
            body.GetComponent<MeshRenderer>().sharedMaterial = matTrash;
            Object.DestroyImmediate(body.GetComponent<Collider>());

            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            handle.name = "GrabHandle";
            handle.transform.SetParent(root.transform, false);
            handle.transform.localPosition = new Vector3(0f, 0.96f, 0f);
            handle.transform.localScale = new Vector3(0.42f, 0.12f, 0.42f);
            handle.GetComponent<MeshRenderer>().sharedMaterial = matHandle;
            Object.DestroyImmediate(handle.GetComponent<Collider>());

            GameObject attachPoint = new GameObject("AttachPoint");
            attachPoint.transform.SetParent(root.transform, false);
            attachPoint.transform.localPosition = new Vector3(0f, 1.02f, 0f);

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.5f, 0f);
            col.size = new Vector3(1.05f, 1.0f, 1.05f);

            // Full 3D Rigidbody (no FreezePositionZ!)
            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 1.4f;
            rb.linearDamping = 0.55f;
            rb.angularDamping = 1.1f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            rb.constraints = RigidbodyConstraints.None;

            GrabbableObject grabbable = root.AddComponent<GrabbableObject>();
            SerializedObject gSo = new SerializedObject(grabbable);
            gSo.FindProperty("cargoName").stringValue = name;
            gSo.FindProperty("mass").floatValue = 1.4f;
            gSo.FindProperty("attachPoint").objectReferenceValue = attachPoint.transform;
            gSo.FindProperty("mainRenderer").objectReferenceValue = body.GetComponent<Renderer>();
            gSo.FindProperty("normalColor").colorValue = new Color(0.84f, 0.44f, 0.14f);
            gSo.ApplyModifiedPropertiesWithoutUndo();

            return grabbable;
        }

        private static void BuildCameraTransitionZones(Material matGate)
        {
            GameObject camZonesRoot = new GameObject("[Camera_Transition_Zones]");

            // Zone 1: 2.5D Side View at North Dock & Recycling Bin
            CreateCameraZone(
                "CamZone_01_25D_Muelle",
                new Vector3(-16f, 4f, 1f),
                new Vector3(20f, 14f, 18f),
                CameraViewPreset.CreateDefault(CameraPerspectiveMode.Side25D, "2.5D LATERAL // MUELLE NORTE"),
                new Color(0.15f, 0.90f, 1.0f, 0.22f),
                camZonesRoot.transform,
                matGate,
                new Vector3(-6.2f, 0.2f, 1f)
            );

            // Zone 2: Top-Down Cenital over River Rapids & Islands
            CreateCameraZone(
                "CamZone_02_Cenital_Rapidos",
                new Vector3(7f, 4f, -1f),
                new Vector3(24f, 14f, 22f),
                CameraViewPreset.CreateDefault(CameraPerspectiveMode.TopDownCenital, "CENITAL // RÁPIDOS DEL RÍO"),
                new Color(0.20f, 1.0f, 0.45f, 0.22f),
                camZonesRoot.transform,
                matGate,
                new Vector3(12f, 0.2f, 10.5f)
            );

            // Zone 3: Fixed Elevated 3rd-Person Canyon Angle (no spinning)
            CreateCameraZone(
                "CamZone_03_3raPersona_Canon",
                new Vector3(15f, 4.5f, 22f),
                new Vector3(20f, 14f, 20f),
                CameraViewPreset.CreateDefault(CameraPerspectiveMode.ThirdPersonChase, "3RA PERSONA ESTÁTICA // CAÑÓN"),
                new Color(1.0f, 0.78f, 0.15f, 0.22f),
                camZonesRoot.transform,
                matGate,
                new Vector3(25.2f, 0.2f, 19f)
            );

            // Zone 4: Dramatic Low-Angle Hero under/around Bridge Arch
            CreateCameraZone(
                "CamZone_04_Contrapicado_Puente",
                new Vector3(33f, 5f, 19f),
                new Vector3(15f, 15f, 18f),
                CameraViewPreset.CreateDefault(CameraPerspectiveMode.LowAngleHero, "CONTRAPICADO // ARCO DEL PUENTE"),
                new Color(1.0f, 0.38f, 0.20f, 0.22f),
                camZonesRoot.transform,
                matGate,
                new Vector3(31f, 0.2f, 9.5f)
            );

            // Zone 5: Isometric 3/4 Diorama over Willow Meander
            CreateCameraZone(
                "CamZone_05_Isometrica_Meandro",
                new Vector3(31f, 4.5f, -5f),
                new Vector3(20f, 14f, 24f),
                CameraViewPreset.CreateDefault(CameraPerspectiveMode.IsometricDiorama, "ISOMÉTRICA 3/4 // MEANDRO"),
                new Color(0.74f, 0.36f, 1.0f, 0.22f),
                camZonesRoot.transform,
                matGate,
                new Vector3(21f, 0.2f, -16f)
            );

            // Zone 6: Fixed Scenic Vantage framing South Dam & Waterfall
            CameraViewPreset damPreset = CameraViewPreset.CreateDefault(CameraPerspectiveMode.OrbitalScenic, "PANORÁMICA FIJA // CASCADA Y PRESA");
            damPreset.fixedWorldPosition = new Vector3(-5f, 10.5f, -10f);
            damPreset.useFixedRotation = true;
            damPreset.fixedEulerAngles = new Vector3(26f, 145f, 0f);
            CreateCameraZone(
                "CamZone_06_Panoramica_Presa",
                new Vector3(7f, 4.5f, -22f),
                new Vector3(28f, 15f, 18f),
                damPreset,
                new Color(0.10f, 0.72f, 1.0f, 0.22f),
                camZonesRoot.transform,
                matGate,
                null
            );
        }

        private static void CreateCameraZone(
            string name,
            Vector3 center,
            Vector3 size,
            CameraViewPreset preset,
            Color gizmoColor,
            Transform parent,
            Material matGate,
            Vector3? beaconPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;

            // Spatial proximity anchor (no trigger collider — blends continuously by drone position)
            float innerRadius = Mathf.Max(4.5f, Mathf.Min(size.x, size.z) * 0.35f);
            float blendRadius = Mathf.Max(10.0f, Mathf.Max(size.x, size.z) * 0.65f);

            CameraTransitionZone zone = go.AddComponent<CameraTransitionZone>();
            zone.Configure(preset, gizmoColor, innerRadius, blendRadius);

            // Optional sleek floor/water beacon posts showing landmark camera transition areas
            if (beaconPos.HasValue)
            {
                GameObject marker = new GameObject($"{name}_Beacon");
                marker.transform.SetParent(parent, false);
                marker.transform.position = beaconPos.Value;

                GameObject pL = CreateCylinder("Post_L", new Vector3(-1.8f, 1.1f, 0f), new Vector3(0.18f, 1.1f, 0.18f), matGate, marker.transform);
                GameObject pR = CreateCylinder("Post_R", new Vector3(1.8f, 1.1f, 0f), new Vector3(0.18f, 1.1f, 0.18f), matGate, marker.transform);
                Object.DestroyImmediate(pL.GetComponent<Collider>());
                Object.DestroyImmediate(pR.GetComponent<Collider>());
            }
        }

        private static void CreateStylizedTree(string name, Vector3 pos, float scale, Material matTrunk, Material matFoliage, Transform parent)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            root.transform.localScale = Vector3.one * scale;

            CreateCylinder("Trunk", new Vector3(0f, 1.2f, 0f), new Vector3(0.45f, 1.2f, 0.45f), matTrunk, root.transform);
            CreateSphere("Canopy_Main", new Vector3(0f, 3.0f, 0f), new Vector3(2.4f, 2.1f, 2.4f), matFoliage, root.transform);
            CreateSphere("Canopy_Top", new Vector3(0.3f, 4.1f, -0.2f), new Vector3(1.6f, 1.4f, 1.6f), matFoliage, root.transform);
        }

        private static void BuildLevelHudAndVictoryPopup(
            TrashBinZone binZone,
            LevelSessionController sessionCtrl,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont)
        {
            Sprite popupCardSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Textures/UI/Shapes/Popup_Card.png");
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

            // Top-Right Objective Banner
            GameObject objPill = CreateUIObject("Objective_Banner", canvasGo.transform);
            RectTransform objRt = objPill.GetComponent<RectTransform>();
            objRt.anchorMin = new Vector2(1f, 1f);
            objRt.anchorMax = new Vector2(1f, 1f);
            objRt.pivot = new Vector2(1f, 1f);
            objRt.anchoredPosition = new Vector2(-28f, -24f);
            objRt.sizeDelta = new Vector2(680f, 64f);
            Image objBg = objPill.AddComponent<Image>();
            objBg.sprite = whitePillSprite;
            objBg.type = Image.Type.Sliced;

            TextMeshProUGUI objTmp = CreateLabel(
                "Text_Objective",
                objPill.transform,
                boldFont,
                "OBJETIVO: MUEVE LA BASURA AL TACHO (0 / 5)",
                22f,
                SlateTextColor,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(20f, 4f),
                new Vector2(-20f, -4f)
            );

            // Victory Alert Popup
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

            TextMeshProUGUI titleTmp = CreateLabel(
                "Text_Title",
                card.transform,
                boldFont,
                "¡VICTORIA!",
                44f,
                new Color32(28, 146, 62, 255),
                TextAlignmentOptions.Center,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(40f, -96f),
                new Vector2(-40f, -24f)
            );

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

            TextMeshProUGUI msgTmp = CreateLabel(
                "Text_Message",
                card.transform,
                regularFont,
                "¡Has limpiado los 5 residuos del río!",
                24f,
                SlateTextColor,
                TextAlignmentOptions.Center,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                new Vector2(52f, 132f),
                new Vector2(-52f, -176f)
            );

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
            objSo.FindProperty("objectiveHudText").objectReferenceValue = objTmp;
            objSo.FindProperty("victoryPopup").objectReferenceValue = victoryPopup;
            objSo.FindProperty("victoryTitleText").objectReferenceValue = titleTmp;
            objSo.FindProperty("victoryMessageText").objectReferenceValue = msgTmp;
            objSo.FindProperty("nextButton").objectReferenceValue = nextBtn;
            objSo.FindProperty("retryButton").objectReferenceValue = retryBtn;
            objSo.FindProperty("routeButton").objectReferenceValue = routeBtn;
            objSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Button CreatePopupButton(string name, Transform parent, Sprite bgSprite, Color textColor, TMP_FontAsset font, string label, float width)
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

        private static GameObject CreateCube(string name, Vector3 localPos, Vector3 scale, Material mat, Transform parent)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = scale;
            if (mat != null) obj.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return obj;
        }

        private static GameObject CreateCylinder(string name, Vector3 localPos, Vector3 scale, Material mat, Transform parent)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = scale;
            if (mat != null) obj.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return obj;
        }

        private static GameObject CreateSphere(string name, Vector3 localPos, Vector3 scale, Material mat, Transform parent)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = scale;
            if (mat != null) obj.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return obj;
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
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
            float size,
            Color color,
            TextAlignmentOptions align,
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
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string parent = System.IO.Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            string folderName = System.IO.Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(folderName)) AssetDatabase.CreateFolder(parent, folderName);
        }

        private static Material GetOrCreateMaterial(string name, Color color, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
#endif
