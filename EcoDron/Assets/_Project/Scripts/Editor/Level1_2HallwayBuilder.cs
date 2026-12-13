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
    /// Builds Level 1.2 (El Colegio - El Pasadizo Escolar) as a playable 2.5D sideview greybox
    /// in Z = 0, transitioning from the classroom corridor toward the bright sunlit school courtyard
    /// (foreshadowing Level 1.3). Respects all Scenario 1 conventions from Level1GreyboxBuilder.
    /// </summary>
    public static class Level1_2HallwayBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Scenarios/Scenario_01_Colegio/Level_1_2.unity";
        private const string DatabasePath = "Assets/_Project/Data/CampaignDatabase.asset";
        private const string LevelDataPath = "Assets/_Project/Data/Levels/Level_1_2.asset";
        private const string DroneModelPath = "Assets/_Project/Models/Dron/EcoDron.fbx";
        private const string MaterialsFolder = "Assets/_Project/Materials/ClassroomGreybox";
        private const string BoldFontSdfPath = "Assets/_Project/Fonts/TrebuchetMS_Bold SDF.asset";
        private const string RegularFontSdfPath = "Assets/_Project/Fonts/TrebuchetMS_Regular SDF.asset";

        private const string TrashBottlePrefabPath = "Assets/_Project/Prefabs/Waste/Trash_Botella.prefab";
        private const string TrashCartonPrefabPath = "Assets/_Project/Prefabs/Waste/Trash_CajaCarton.prefab";
        private const string TrashCanPrefabPath = "Assets/_Project/Prefabs/Waste/Trash_Lata.prefab";

        private const string AmbientHallwayAudioPath = "Assets/_Project/Audio/SFX/Capitulo_1/fondo_pasillo.ogg";
        private const string CartAudioPath = "Assets/_Project/Audio/SFX/Capitulo_1/sonido_carrito.ogg";
        private const string FanAudioPath = "Assets/_Project/Audio/SFX/Capitulo_1/sonido_ventilador.ogg";
        private const string FluorescentAudioPath = "Assets/_Project/Audio/SFX/Capitulo_1/sonido_foco_fluorescente.ogg";

        private static readonly Color SlateTextColor = new Color32(22, 50, 59, 255);
        private const float DroneScale = 0.55f;

        private struct HallwayMaterials
        {
            public Material floorBase;
            public Material floorTileAlt;
            public Material wallUpper;
            public Material zocaloBlue;
            public Material concreteBeam;
            public Material ceiling;
            public Material fluorescentGlow;
            public Material woodWarm;
            public Material woodDark;
            public Material steelFrame;
            public Material aluminumTrim;
            public Material windowGlass;
            public Material curtainSoft;
            public Material doorWood;
            public Material peruRed;
            public Material peruWhite;
            public Material peruGold;
            public Material corkBoard;
            public Material paperYellow;
            public Material paperBlue;
            public Material paperGreen;
            public Material bookBlue;
            public Material bookRed;
            public Material bookTeal;
            public Material binGreen;
            public Material binDark;
            public Material binIndicator;
            public Material zonePad;
            public Material hazardYellow;
            public Material sunlightGlow;
            public Material airflowCone;
        }

        [MenuItem("EcoDron/6b. Build Level 1-2 School Hallway 2.5D Greybox", false, 22)]
        public static void BuildLevel1_2HallwayScene()
        {
            CampaignDatabaseSO database = AssetDatabase.LoadAssetAtPath<CampaignDatabaseSO>(DatabasePath);
            LevelDataSO levelData = AssetDatabase.LoadAssetAtPath<LevelDataSO>(LevelDataPath);
            GameObject droneModel = AssetDatabase.LoadAssetAtPath<GameObject>(DroneModelPath);

            if (database == null || droneModel == null)
            {
                Debug.LogError("[Level1_2HallwayBuilder] Faltan CampaignDatabase.asset o EcoDron.fbx.");
                return;
            }

            EnsureFolder(MaterialsFolder);
            HallwayMaterials mats = LoadOrCreateHallwayMaterials();

            // Sync Level 1.2 metadata with the 3-item hallway level
            if (levelData != null)
            {
                levelData.displayName = "El Pasadizo Escolar";
                levelData.wasteCount = 3;
                levelData.timeLimitSeconds = 100;
                EditorUtility.SetDirty(levelData);
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Reload references cleanly after NewScene
            database = AssetDatabase.LoadAssetAtPath<CampaignDatabaseSO>(DatabasePath);
            levelData = AssetDatabase.LoadAssetAtPath<LevelDataSO>(LevelDataPath);
            droneModel = AssetDatabase.LoadAssetAtPath<GameObject>(DroneModelPath);
            TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontSdfPath);
            TMP_FontAsset regularFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontSdfPath);

            // 1. Peruvian School Hallway Architecture & Sunlit Courtyard Exit (X: -24 to +32, Y: 0 to 8.6)
            GameObject hallwayRoot = new GameObject("[Pasadizo_Peru_25D_Greybox]");
            BuildHallwayShell(hallwayRoot.transform, mats);
            BuildHallwayBackWallAndWindows(hallwayRoot.transform, mats);
            BuildHallwayLighting(hallwayRoot.transform);
            BuildHallwayBackgroundProps(hallwayRoot.transform, mats);
            BuildSunlitCourtyardExit(hallwayRoot.transform, mats);

            // 2. Playable Plane (Z = 0) Stations & Delivery Bin
            GameObject gameplayRoot = new GameObject("[Gameplay_Plane_Z0]");
            BuildPlayableBench(new Vector3(-14.2f, 0f, 0f), mats, gameplayRoot.transform);
            BuildPlayableLockerShelf(new Vector3(-0.2f, 0f, 0f), mats, gameplayRoot.transform);
            BuildPlayableDisplayCase(new Vector3(10.2f, 0f, 0f), mats, gameplayRoot.transform);
            TrashBinZone binZone = BuildTrashBin(new Vector3(23.0f, 0f, 0f), mats, gameplayRoot.transform);

            // 3. Periodic Obstacles (Z = 0, Peruvian hallway props with generous cargo clearance)
            GameObject obstaclesRoot = new GameObject("[Obstaculos_Moviles]");
            BuildCleaningCartObstacle(new Vector3(-6.5f, 0f, 0f), mats, obstaclesRoot.transform);
            BuildHallwayFanObstacle(new Vector3(5.2f, 8.25f, 0f), mats, obstaclesRoot.transform);
            BuildDetachedFluorescentObstacle(new Vector3(15.6f, 8.20f, 0f), mats, obstaclesRoot.transform);

            // 4. Compact EcoDron 2.5D (scale 0.55, Z = 0, rotation 270,0,0)
            GameObject drone = SpawnEcoDron25D(droneModel, scene, new Vector3(-19.8f, 3.6f, 0f));

            // 5. Three Waste Items reusing Prefabs/Waste/ with 2.5D Rigidbody constraints = 56
            GameObject wasteRoot = new GameObject("[Residuos_Pasadizo_3]");
            SpawnWaste25D(TrashBottlePrefabPath, "Residuo_1_Botella", new Vector3(-14.2f, 1.04f, 0f), wasteRoot.transform);
            SpawnWaste25D(TrashCartonPrefabPath, "Residuo_2_CajaCarton", new Vector3(-0.2f, 2.44f, 0f), wasteRoot.transform);
            SpawnWaste25D(TrashCanPrefabPath, "Residuo_3_Lata", new Vector3(10.2f, 3.24f, 0f), wasteRoot.transform);

            // 6. Camera25D configured for hallway bounds
            ConfigureHallwayCamera(drone.transform);

            // 7. EventSystem with InputSystemUIInputModule
            GameObject eventGo = new GameObject("EventSystem");
            eventGo.AddComponent<EventSystem>();
            InputSystemUIInputModule inputModule = eventGo.AddComponent<InputSystemUIInputModule>();
            inputModule.AssignDefaultActions();

            // 8. LevelSessionController linked to CampaignDatabase + Level 1.2
            GameObject sessionGo = new GameObject("[LevelSession]");
            LevelSessionController sessionCtrl = sessionGo.AddComponent<LevelSessionController>();
            SerializedObject sessionSo = new SerializedObject(sessionCtrl);
            sessionSo.FindProperty("campaignDatabase").objectReferenceValue = database;
            sessionSo.FindProperty("scenarioId").stringValue = "scenario_01";
            sessionSo.FindProperty("levelId").stringValue = "1.2";
            sessionSo.FindProperty("scenarioSelectSceneName").stringValue = "02_ScenarioSelect";
            sessionSo.FindProperty("levelRouteSceneName").stringValue = "03_LevelRoute";
            sessionSo.FindProperty("showDebugOverlay").boolValue = false;
            sessionSo.ApplyModifiedPropertiesWithoutUndo();

            // 9. Canvas_LevelHUD (1920x1080, match = 0.5) + LevelObjectiveController + Popup_Victory
            BuildLevelHud(binZone, sessionCtrl, boldFont, regularFont);

            // 10. Apply Level 1.2 Midday Skybox & Directional Sun
            if (levelData != null)
            {
                LevelSkyboxAssigner.ApplyAtmosphereToCurrentScene(levelData);
            }

            // 11. Ambient 2D Audio (Hallway background)
            BuildAmbientAudio(AmbientHallwayAudioPath, 0.24f);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"<b><color=#00FF7F>[Level1_2HallwayBuilder]</color></b> Pasadizo Escolar 2.5D (Dron {DroneScale:F2}x, 3 residuos, 3 obstáculos móviles, salida luminosa al patio) construido en: {ScenePath}");
        }

        // =====================================================================
        // 1. ARCHITECTURAL SHELL (HALLWAY X: -24..+19, COURTYARD EXIT +19..+32)
        // =====================================================================
        private static void BuildHallwayShell(Transform parent, HallwayMaterials m)
        {
            Transform arch = new GameObject("Arquitectura_Pasadizo").transform;
            arch.SetParent(parent, false);

            // Interior Hallway Floor (X: -24.5 to +19.2 -> width 43.7, center -2.65)
            CreateCube("Piso_Pasadizo", new Vector3(-2.65f, -1.75f, 1.6f), new Vector3(43.7f, 3.5f, 8.6f), m.floorBase, arch, true);
            CreateCube("Borde_Corte_Piso", new Vector3(-2.65f, -0.07f, -2.71f), new Vector3(43.7f, 0.16f, 0.05f), m.steelFrame, arch, false);

            // Venetian floor tile rhythm strips along interior hallway
            for (int x = -23; x <= 17; x += 2)
            {
                CreateCube($"Loseta_Franja_{x}", new Vector3(x, 0.006f, 1.5f), new Vector3(0.96f, 0.012f, 8.0f), m.floorTileAlt, arch, false);
            }

            // Exterior Courtyard Sidewalk / Threshold (X: +19.2 to +32.0 -> width 12.8, center +25.6)
            CreateCube("Vereda_Salida_Patio", new Vector3(25.6f, -1.75f, 1.6f), new Vector3(12.8f, 3.5f, 8.6f), m.concreteBeam, arch, true);
            CreateCube("Umbral_Transicion", new Vector3(19.2f, 0.012f, 1.6f), new Vector3(0.75f, 0.024f, 8.2f), m.steelFrame, arch, false);

            // Roof Slab covering interior hallway only (X: -24.5 to +19.5 -> width 44.0, center -2.5; interior ceiling at Y = 8.6)
            CreateCube("Techo_Losa", new Vector3(-2.5f, 10.6f, 1.6f), new Vector3(44.0f, 4.0f, 8.8f), m.ceiling, arch, true);

            // Structural Concrete Columns & Roof Beams (7 bays across X = -23.6 .. +19.0)
            float[] columnXs = { -23.6f, -16.5f, -9.4f, -2.3f, 4.8f, 11.9f, 19.0f };
            for (int i = 0; i < columnXs.Length; i++)
            {
                float cx = columnXs[i];
                CreateCube($"Columna_{i + 1}", new Vector3(cx, 4.3f, 5.42f), new Vector3(0.54f, 8.6f, 0.50f), m.concreteBeam, arch, false);
                CreateCube($"Viga_Techo_{i + 1}", new Vector3(cx, 8.32f, 1.6f), new Vector3(0.46f, 0.56f, 8.4f), m.concreteBeam, arch, false);
            }

            // Left End Wall (exit from Level 1.1 Classroom at X = -24.2)
            CreateCube("Pared_Izquierda", new Vector3(-24.4f, 4.3f, 1.6f), new Vector3(1.2f, 14.0f, 8.8f), m.wallUpper, arch, true);
            CreateCube("Pared_Izquierda_Zocalo", new Vector3(-23.76f, 0.90f, 1.6f), new Vector3(0.10f, 1.80f, 8.2f), m.zocaloBlue, arch, false);
            // Classroom 1.1 door detail on left wall (visual)
            CreateCube("Puerta_Origen_Aula", new Vector3(-23.72f, 2.0f, 2.1f), new Vector3(0.08f, 4.0f, 2.2f), m.doorWood, arch, false);
            CreateCube("Marco_Origen_Aula", new Vector3(-23.74f, 4.10f, 2.1f), new Vector3(0.12f, 0.16f, 2.4f), m.woodDark, arch, false);

            // Invisible upper ceiling collider for EcoDron across full hallway + courtyard exit (Y = 8.15)
            GameObject ceilingLimit = new GameObject("Limite_Techo_Dron");
            ceilingLimit.transform.SetParent(arch, false);
            ceilingLimit.transform.localPosition = new Vector3(2.0f, 8.35f, 0f);
            BoxCollider ceilCol = ceilingLimit.AddComponent<BoxCollider>();
            ceilCol.size = new Vector3(54.0f, 0.4f, 2.8f);

            // Invisible right boundary so EcoDron stays inside the playable exit threshold while seeing open courtyard
            GameObject rightLimit = new GameObject("Limite_Derecho_Dron");
            rightLimit.transform.SetParent(arch, false);
            rightLimit.transform.localPosition = new Vector3(27.8f, 4.3f, 0f);
            BoxCollider rightCol = rightLimit.AddComponent<BoxCollider>();
            rightCol.size = new Vector3(0.6f, 10.0f, 3.0f);

            // 5 Suspended Peruvian Fluorescent Lamps in Bays 1-5 (Bay 6 at X=+15.45 is replaced by the detached pendulum lamp!)
            float[] lampXs = { -20.05f, -12.95f, -5.85f, 1.25f, 8.35f };
            for (int i = 0; i < lampXs.Length; i++)
            {
                BuildFluorescentFixture($"Fluorescente_{i + 1}", new Vector3(lampXs[i], 8.00f, 1.4f), m, arch);
            }
        }

        private static void BuildHallwayBackWallAndWindows(Transform parent, HallwayMaterials m)
        {
            Transform backWall = new GameObject("Pared_Fondo_Ventanas").transform;
            backWall.SetParent(parent, false);

            // Continuous lower slate-blue zócalo along the interior hallway (X: -24.2 .. +19.2, width 43.4, center -2.5)
            CreateCube("Zocalo_Fondo", new Vector3(-2.5f, 0.90f, 5.65f), new Vector3(43.4f, 1.80f, 0.40f), m.zocaloBlue, backWall, false);
            CreateCube("Zocalo_Moldura", new Vector3(-2.5f, 1.82f, 5.44f), new Vector3(43.4f, 0.09f, 0.09f), m.woodDark, backWall, false);

            // Under-window strip & over-window lintel across the entire hallway so real window openings face the courtyard
            CreateCube("Muro_Bajo_Ventanas", new Vector3(-2.5f, 2.20f, 5.65f), new Vector3(43.4f, 0.80f, 0.40f), m.wallUpper, backWall, false);
            CreateCube("Muro_Sobre_Ventanas", new Vector3(-2.5f, 7.60f, 5.65f), new Vector3(43.4f, 2.00f, 0.40f), m.wallUpper, backWall, false);

            // Solid wall segments alternating with wide courtyard window bays:
            // Bay 1 (-23.6..-16.5): solid classroom wall with Door 1°A + bulletin board
            CreateCube("Muro_Bay1", new Vector3(-20.05f, 4.60f, 5.65f), new Vector3(7.1f, 4.0f, 0.40f), m.wallUpper, backWall, false);
            BuildClassroomDoor("Puerta_Aula_1B", new Vector3(-20.4f, 0f, 5.42f), m, backWall);

            // Bay 2 (-16.5..-9.4): 2 large courtyard windows
            CreateCube("Pilar_Bay2_Centro", new Vector3(-12.95f, 4.60f, 5.65f), new Vector3(0.50f, 4.0f, 0.40f), m.wallUpper, backWall, false);
            BuildSchoolWindow("Ventana_Pasadizo_1", new Vector3(-14.75f, 4.60f, 5.62f), 2.95f, 4.0f, m, backWall);
            BuildSchoolWindow("Ventana_Pasadizo_2", new Vector3(-11.15f, 4.60f, 5.62f), 2.95f, 4.0f, m, backWall);

            // Bay 3 (-9.4..-2.3): solid pier + mural + 1 window
            CreateCube("Muro_Bay3_Izq", new Vector3(-7.45f, 4.60f, 5.65f), new Vector3(3.9f, 4.0f, 0.40f), m.wallUpper, backWall, false);
            BuildHallwayMural("Periodico_Mural_Pasadizo", new Vector3(-7.45f, 3.85f, 5.42f), m, backWall);
            BuildSchoolWindow("Ventana_Pasadizo_3", new Vector3(-3.90f, 4.60f, 5.62f), 3.1f, 4.0f, m, backWall);

            // Bay 4 (-2.3..+4.8): 2 large courtyard windows
            CreateCube("Pilar_Bay4_Centro", new Vector3(1.25f, 4.60f, 5.65f), new Vector3(0.50f, 4.0f, 0.40f), m.wallUpper, backWall, false);
            BuildSchoolWindow("Ventana_Pasadizo_4", new Vector3(-0.55f, 4.60f, 5.62f), 2.95f, 4.0f, m, backWall);
            BuildSchoolWindow("Ventana_Pasadizo_5", new Vector3(3.05f, 4.60f, 5.62f), 2.95f, 4.0f, m, backWall);

            // Bay 5 (+4.8..+11.9): solid pier with Door 2°A + 1 window
            CreateCube("Muro_Bay5_Izq", new Vector3(6.65f, 4.60f, 5.65f), new Vector3(3.7f, 4.0f, 0.40f), m.wallUpper, backWall, false);
            BuildClassroomDoor("Puerta_Aula_2A", new Vector3(6.75f, 0f, 5.42f), m, backWall);
            BuildSchoolWindow("Ventana_Pasadizo_6", new Vector3(10.20f, 4.60f, 5.62f), 3.3f, 4.0f, m, backWall);

            // Bay 6 (+11.9..+19.0): wide sunlit double window leading into the exterior portal
            CreateCube("Pilar_Bay6_Centro", new Vector3(15.45f, 4.60f, 5.65f), new Vector3(0.45f, 4.0f, 0.40f), m.wallUpper, backWall, false);
            BuildSchoolWindow("Ventana_Pasadizo_7", new Vector3(13.65f, 4.60f, 5.62f), 3.05f, 4.0f, m, backWall);
            BuildSchoolWindow("Ventana_Pasadizo_8", new Vector3(17.25f, 4.60f, 5.62f), 3.05f, 4.0f, m, backWall);
        }

        private static void BuildSunlitCourtyardExit(Transform parent, HallwayMaterials m)
        {
            Transform exitRoot = new GameObject("Salida_Luminosa_Patio").transform;
            exitRoot.SetParent(parent, false);

            // Architectural Exit Archway / Portico at X = +19.0 (cutaway open on front Z for unobstructed 2.5D sightline)
            CreateCube("Portico_Pilar_Fondo", new Vector3(19.0f, 4.3f, 5.42f), new Vector3(0.75f, 8.6f, 0.75f), m.concreteBeam, exitRoot, false);
            CreateCube("Portico_Dintel_Sup", new Vector3(19.2f, 8.10f, 1.5f), new Vector3(0.80f, 1.0f, 8.6f), m.zocaloBlue, exitRoot, false);
            CreateCube("Portico_Cornisa_Roja", new Vector3(19.45f, 8.68f, 1.5f), new Vector3(1.15f, 0.24f, 8.9f), m.peruRed, exitRoot, false);

            // Luminous "SALIDA AL PATIO" sign plate mounted high on the archway (Y = 7.85, well above drone clearance)
            CreateCube("Cartel_Salida_Base", new Vector3(18.78f, 7.85f, 1.5f), new Vector3(0.08f, 0.56f, 3.2f), m.binGreen, exitRoot, false);
            CreateCube("Cartel_Salida_Brillo", new Vector3(18.72f, 7.85f, 1.5f), new Vector3(0.04f, 0.34f, 2.7f), m.fluorescentGlow, exitRoot, false);

            // Stylized Sunlight Shafts pouring diagonally through the open archway into the hallway (visual only, no colliders)
            for (int i = 0; i < 3; i++)
            {
                GameObject beam = CreateCube(
                    $"Haz_Luz_Solar_{i + 1}",
                    new Vector3(19.4f + i * 1.45f, 3.8f, 2.6f + i * 0.65f),
                    new Vector3(1.30f, 8.0f, 0.30f),
                    m.sunlightGlow,
                    exitRoot,
                    false
                );
                beam.transform.localRotation = Quaternion.Euler(0f, 0f, 24f);
            }

            // Balanced warm sunlit fill lights around the exit archway (bright without blowing out the exterior sidewalk)
            CreatePointLight("Luz_Portal_Sol_1", new Vector3(19.6f, 6.4f, 1.5f), new Color(1.0f, 0.93f, 0.72f), 9.0f, 18f, exitRoot);
            CreatePointLight("Luz_Portal_Sol_2", new Vector3(24.0f, 5.8f, 1.2f), new Color(1.0f, 0.95f, 0.80f), 6.0f, 16f, exitRoot);

            // Low courtyard parapet wall along back of exterior walkway (Z = +5.65, X = +19.4..+32) so sky & courtyard stay open
            CreateCube("Baranda_Patio_Base", new Vector3(25.7f, 0.65f, 5.65f), new Vector3(12.6f, 1.30f, 0.36f), m.wallUpper, exitRoot, false);
            CreateCube("Baranda_Patio_Remate", new Vector3(25.7f, 1.34f, 5.65f), new Vector3(12.6f, 0.12f, 0.44f), m.concreteBeam, exitRoot, false);

            // Exterior Peruvian School Courtyard & Sports Court Backdrop (visible through all windows + open right exit!)
            Transform courtyard = new GameObject("Exterior_Patio_Canchas").transform;
            courtyard.SetParent(exitRoot, false);

            CreateCube("Patio_Suelo", new Vector3(10.0f, -0.25f, 16.5f), new Vector3(76f, 0.5f, 22f), m.concreteBeam, courtyard, false);
            // Painted sports court lines foreshadowing Level 1.3
            CreateCube("Cancha_Superficie", new Vector3(24.0f, 0.02f, 13.5f), new Vector3(26f, 0.04f, 12f), m.zocaloBlue, courtyard, false);
            CreateCube("Cancha_Linea_Centro", new Vector3(24.0f, 0.05f, 13.5f), new Vector3(0.24f, 0.02f, 11.4f), m.peruWhite, courtyard, false);
            CreateCube("Cancha_Linea_Norte", new Vector3(24.0f, 0.05f, 19.2f), new Vector3(25.4f, 0.02f, 0.24f), m.peruWhite, courtyard, false);
            CreateCube("Cancha_Linea_Sur", new Vector3(24.0f, 0.05f, 7.8f), new Vector3(25.4f, 0.02f, 0.24f), m.peruWhite, courtyard, false);

            // Distant school pavilion across the courtyard
            CreateCube("Pabellon_Opuesto_Base", new Vector3(6.0f, 3.2f, 24.5f), new Vector3(64f, 6.4f, 1.6f), m.wallUpper, courtyard, false);
            CreateCube("Pabellon_Opuesto_Zocalo", new Vector3(6.0f, 1.0f, 23.65f), new Vector3(64f, 2.0f, 0.2f), m.zocaloBlue, courtyard, false);
            CreateCube("Pabellon_Opuesto_Techo", new Vector3(6.0f, 6.6f, 24.3f), new Vector3(65f, 0.48f, 2.4f), m.peruRed, courtyard, false);

            // Sports goal silhouette at right side of courtyard (Level 1.3 tease)
            CreateCube("Arco_Poste_Izq", new Vector3(33.5f, 1.5f, 11.2f), new Vector3(0.16f, 3.0f, 0.16f), m.peruWhite, courtyard, false);
            CreateCube("Arco_Poste_Der", new Vector3(33.5f, 1.5f, 15.8f), new Vector3(0.16f, 3.0f, 0.16f), m.peruWhite, courtyard, false);
            CreateCube("Arco_Travesano", new Vector3(33.5f, 3.0f, 13.5f), new Vector3(0.16f, 0.16f, 4.76f), m.peruWhite, courtyard, false);

            // Courtyard trees visible through windows and at the sunny exit
            float[] treeXs = { -13.5f, -4.2f, 2.6f, 10.5f, 17.5f, 29.5f, 36.5f };
            for (int i = 0; i < treeXs.Length; i++)
            {
                float tx = treeXs[i];
                float tz = (i >= 5) ? 6.5f + (i - 5) * 4.2f : 12.8f + (i % 2) * 1.8f;
                CreateCube($"Arbol_Patio_{i + 1}_Tronco", new Vector3(tx, 2.2f, tz), new Vector3(0.44f, 4.0f, 0.44f), m.woodDark, courtyard, false);
                CreateCube($"Arbol_Patio_{i + 1}_Copa", new Vector3(tx, 4.6f, tz), new Vector3(2.8f, 2.5f, 2.6f), i % 2 == 0 ? m.binGreen : m.paperGreen, courtyard, false);
            }
        }

        private static void BuildHallwayLighting(Transform parent)
        {
            Transform lightsRoot = new GameObject("Iluminacion_Interior").transform;
            lightsRoot.SetParent(parent, false);

            float[] lightXs = { -20.0f, -12.9f, -5.8f, 1.25f, 8.35f, 15.45f };
            for (int i = 0; i < lightXs.Length; i++)
            {
                CreatePointLight($"Luz_Pasadizo_{i + 1}", new Vector3(lightXs[i], 7.1f, 1.1f), new Color(1.0f, 0.97f, 0.90f), 11.5f, 19f, lightsRoot);
            }
        }

        private static void BuildHallwayBackgroundProps(Transform parent, HallwayMaterials m)
        {
            Transform bg = new GameObject("Mobiliario_Fondo").transform;
            bg.SetParent(parent, false);

            // Background school lockers against back wall (Z = +4.8, no colliders)
            float[] lockerXs = { -17.6f, -4.8f, 4.2f, 12.6f };
            for (int i = 0; i < lockerXs.Length; i++)
            {
                Transform lck = new GameObject($"Casilleros_Fondo_{i + 1}").transform;
                lck.SetParent(bg, false);
                lck.localPosition = new Vector3(lockerXs[i], 0f, 4.85f);
                CreateCube("Cuerpo", new Vector3(0f, 1.15f, 0f), new Vector3(2.0f, 2.30f, 0.65f), m.zocaloBlue, lck, false);
                CreateCube("Division_1", new Vector3(-0.33f, 1.15f, -0.34f), new Vector3(0.04f, 2.18f, 0.02f), m.steelFrame, lck, false);
                CreateCube("Division_2", new Vector3(0.33f, 1.15f, -0.34f), new Vector3(0.04f, 2.18f, 0.02f), m.steelFrame, lck, false);
            }

            // Background hallway benches (Z = +4.2)
            float[] benchXs = { -11.5f, 1.4f, 14.5f };
            for (int i = 0; i < benchXs.Length; i++)
            {
                Transform b = new GameObject($"Banca_Fondo_{i + 1}").transform;
                b.SetParent(bg, false);
                b.localPosition = new Vector3(benchXs[i], 0f, 4.2f);
                CreateCube("Asiento", new Vector3(0f, 0.56f, 0f), new Vector3(2.4f, 0.09f, 0.65f), m.woodWarm, b, false);
                CreateCube("Pata_L", new Vector3(-1.0f, 0.28f, 0f), new Vector3(0.10f, 0.56f, 0.55f), m.steelFrame, b, false);
                CreateCube("Pata_R", new Vector3(1.0f, 0.28f, 0f), new Vector3(0.10f, 0.56f, 0.55f), m.steelFrame, b, false);
            }

            // Potted school planters flanking the sunlit exit (Z = +4.4)
            float[] planterXs = { 19.6f, 26.2f };
            for (int i = 0; i < planterXs.Length; i++)
            {
                Transform p = new GameObject($"Maceta_Salida_{i + 1}").transform;
                p.SetParent(bg, false);
                p.localPosition = new Vector3(planterXs[i], 0f, 4.3f);
                CreateCube("Maceta", new Vector3(0f, 0.42f, 0f), new Vector3(0.85f, 0.84f, 0.85f), m.concreteBeam, p, false);
                CreateCube("Planta", new Vector3(0f, 1.18f, 0f), new Vector3(0.95f, 0.85f, 0.95f), m.binGreen, p, false);
            }
        }

        // =====================================================================
        // 2. PLAYABLE PLANE (Z = 0) STATIONS & TRASH BIN
        // =====================================================================
        private static void BuildPlayableBench(Vector3 position, HallwayMaterials m, Transform parent)
        {
            // Low hallway bench/table in Z = 0, top surface at Y = 1.00m
            GameObject root = new GameObject("Banca_Pasadizo_1");
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            CreateCube("Pad_Banca", new Vector3(0f, 0.012f, 0f), new Vector3(2.6f, 0.024f, 1.6f), m.zonePad, root.transform, false);
            CreateCube("Tablero_Banca", new Vector3(0f, 0.94f, 0f), new Vector3(2.2f, 0.12f, 1.10f), m.woodWarm, root.transform, true);
            CreateCube("Pata_Izq", new Vector3(-0.92f, 0.44f, 0f), new Vector3(0.12f, 0.88f, 0.96f), m.steelFrame, root.transform, true);
            CreateCube("Pata_Der", new Vector3(0.92f, 0.44f, 0f), new Vector3(0.12f, 0.88f, 0.96f), m.steelFrame, root.transform, true);
        }

        private static void BuildPlayableLockerShelf(Vector3 position, HallwayMaterials m, Transform parent)
        {
            // Mid-height school locker unit in Z = 0, top surface at Y = 2.40m
            GameObject root = new GameObject("Casillero_Medio");
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            CreateCube("Pad_Casillero", new Vector3(0f, 0.012f, 0f), new Vector3(2.8f, 0.024f, 1.7f), m.zonePad, root.transform, false);
            CreateCube("Cuerpo_Casillero", new Vector3(0f, 1.16f, 0f), new Vector3(2.3f, 2.32f, 1.10f), m.zocaloBlue, root.transform, true);
            CreateCube("Tope_Madera", new Vector3(0f, 2.35f, 0f), new Vector3(2.40f, 0.10f, 1.18f), m.woodWarm, root.transform, true);
            // Decorative door seams on front face
            CreateCube("Puerta_Linea_1", new Vector3(-0.38f, 1.16f, -0.56f), new Vector3(0.04f, 2.10f, 0.02f), m.steelFrame, root.transform, false);
            CreateCube("Puerta_Linea_2", new Vector3(0.38f, 1.16f, -0.56f), new Vector3(0.04f, 2.10f, 0.02f), m.steelFrame, root.transform, false);
        }

        private static void BuildPlayableDisplayCase(Vector3 position, HallwayMaterials m, Transform parent)
        {
            // Elevated school trophy/display shelf in Z = 0, top surface at Y = 3.20m
            GameObject root = new GameObject("Vitrina_Elevada");
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            CreateCube("Pad_Vitrina", new Vector3(0f, 0.012f, 0f), new Vector3(2.8f, 0.024f, 1.7f), m.zonePad, root.transform, false);
            CreateCube("Base_Vitrina", new Vector3(0f, 0.70f, 0f), new Vector3(2.26f, 1.40f, 1.08f), m.woodDark, root.transform, true);
            CreateCube("Lateral_Izq", new Vector3(-1.08f, 2.26f, 0f), new Vector3(0.12f, 1.72f, 1.08f), m.woodDark, root.transform, true);
            CreateCube("Lateral_Der", new Vector3(1.08f, 2.26f, 0f), new Vector3(0.12f, 1.72f, 1.08f), m.woodDark, root.transform, true);
            CreateCube("Repisa_Media", new Vector3(0f, 2.26f, 0f), new Vector3(2.04f, 0.08f, 0.96f), m.woodWarm, root.transform, false);
            CreateCube("Tope_Vitrina", new Vector3(0f, 3.14f, 0f), new Vector3(2.40f, 0.12f, 1.18f), m.woodWarm, root.transform, true);

            // Decorative trophies / books inside showcase
            CreateCube("Trofeo_1", new Vector3(-0.48f, 1.66f, 0.08f), new Vector3(0.28f, 0.50f, 0.28f), m.peruGold, root.transform, false);
            CreateCube("Trofeo_2", new Vector3(0.15f, 1.60f, 0.08f), new Vector3(0.24f, 0.38f, 0.24f), m.aluminumTrim, root.transform, false);
            CreateCube("Libro_Vitrina_1", new Vector3(-0.42f, 2.52f, 0.08f), new Vector3(0.22f, 0.44f, 0.42f), m.bookBlue, root.transform, false);
            CreateCube("Libro_Vitrina_2", new Vector3(-0.14f, 2.50f, 0.08f), new Vector3(0.22f, 0.40f, 0.42f), m.bookRed, root.transform, false);
            CreateCube("Libro_Vitrina_3", new Vector3(0.14f, 2.54f, 0.08f), new Vector3(0.22f, 0.48f, 0.42f), m.bookTeal, root.transform, false);
        }

        private static TrashBinZone BuildTrashBin(Vector3 position, HallwayMaterials m, Transform parent)
        {
            // Mirrors Level 1.1 bin architecture & materials, placed at the sunlit courtyard exit
            GameObject binRoot = new GameObject("Tacho_Salida_Patio");
            binRoot.transform.SetParent(parent, false);
            binRoot.transform.position = position;

            CreateCube("Pad_Tacho", new Vector3(0f, 0.015f, 0f), new Vector3(3.4f, 0.03f, 2.3f), m.zonePad, binRoot.transform, false);
            CreateCube("Bin_Bottom", new Vector3(0f, 0.10f, 0f), new Vector3(2.6f, 0.20f, 1.9f), m.binDark, binRoot.transform, true);
            CreateCube("Bin_Wall_Left", new Vector3(-1.22f, 0.78f, 0f), new Vector3(0.16f, 1.36f, 1.9f), m.binGreen, binRoot.transform, true);
            CreateCube("Bin_Wall_Right", new Vector3(1.22f, 0.78f, 0f), new Vector3(0.16f, 1.36f, 1.9f), m.binGreen, binRoot.transform, true);
            CreateCube("Bin_Wall_Back", new Vector3(0f, 0.78f, 0.87f), new Vector3(2.28f, 1.36f, 0.16f), m.binGreen, binRoot.transform, true);
            CreateCube("Bin_Wall_FrontLip", new Vector3(0f, 0.38f, -0.87f), new Vector3(2.28f, 0.56f, 0.16f), m.binGreen, binRoot.transform, true);

            CreateCube("Bin_Stripe_Front", new Vector3(0f, 0.38f, -0.96f), new Vector3(1.15f, 0.20f, 0.03f), m.peruWhite, binRoot.transform, false);
            GameObject indicatorGo = CreateCube("Bin_Indicator", new Vector3(0f, 1.54f, 0.87f), new Vector3(2.44f, 0.14f, 0.22f), m.binIndicator, binRoot.transform, false);

            GameObject zoneGo = new GameObject("DepositZone");
            zoneGo.transform.SetParent(binRoot.transform, false);
            zoneGo.transform.localPosition = new Vector3(0f, 0.82f, 0f);
            BoxCollider triggerCol = zoneGo.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.size = new Vector3(2.2f, 1.35f, 1.6f);

            TrashBinZone binZone = zoneGo.AddComponent<TrashBinZone>();
            SerializedObject zoneSo = new SerializedObject(binZone);
            zoneSo.FindProperty("indicatorRenderer").objectReferenceValue = indicatorGo.GetComponent<Renderer>();
            zoneSo.ApplyModifiedPropertiesWithoutUndo();

            return binZone;
        }

        // =====================================================================
        // 3. PERIODIC MOVING OBSTACLES (CLEAR TIMING & GENEROUS CARGO CLEARANCE)
        // =====================================================================
        private static void BuildCleaningCartObstacle(Vector3 originPos, HallwayMaterials m, Transform parent)
        {
            // Patrols X = [-9.5 .. -3.5] (outer edges -10.4 .. -2.6), leaving 2.7m clear margin from Bench 1 (-13.1)
            // Height = 1.55m -> leaves 6.6m clear vertical headroom above for drone + hanging cargo!
            GameObject root = new GameObject("Obstaculo_CarritoLimpieza");
            root.transform.SetParent(parent, false);
            root.transform.position = originPos;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.78f, 0f);
            col.size = new Vector3(1.80f, 1.55f, 1.15f);

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            PeriodicMovingObstacle mover = root.AddComponent<PeriodicMovingObstacle>();
            AudioSource cartAudio = Configure3DAudioSource(root, CartAudioPath, false, true, 0f, 10f, 22f);
            SerializedObject so = new SerializedObject(mover);
            so.FindProperty("motionMode").enumValueIndex = (int)ObstacleMotionMode.LinearPingPong;
            so.FindProperty("pointAOffset").vector3Value = new Vector3(-3.0f, 0f, 0f);
            so.FindProperty("pointBOffset").vector3Value = new Vector3(3.0f, 0f, 0f);
            so.FindProperty("endPauseSeconds").floatValue = 0.65f;
            so.FindProperty("cycleDuration").floatValue = 6.4f;
            so.FindProperty("phaseOffset").floatValue = 0.0f;
            so.FindProperty("movementAudioSource").objectReferenceValue = cartAudio;
            so.FindProperty("modulateVolumeBySpeed").boolValue = true;
            so.FindProperty("maxAudioVolume").floatValue = 0.55f;
            so.FindProperty("idleAudioVolume").floatValue = 0f;
            so.FindProperty("audioFadeSpeed").floatValue = 5.0f;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Visual cleaning cart geometry (children without extra colliders)
            CreateCube("Chasis_Base", new Vector3(0f, 0.24f, 0f), new Vector3(1.76f, 0.16f, 1.04f), m.steelFrame, root.transform, false);
            CreateCube("Cuerpo_Carrito", new Vector3(-0.15f, 0.86f, 0f), new Vector3(1.30f, 1.08f, 0.94f), m.hazardYellow, root.transform, false);
            CreateCube("Franja_Seguridad", new Vector3(-0.15f, 0.86f, -0.48f), new Vector3(1.24f, 0.22f, 0.04f), m.steelFrame, root.transform, false);
            CreateCube("Balde_Agua", new Vector3(0.62f, 0.66f, 0f), new Vector3(0.46f, 0.68f, 0.62f), m.paperBlue, root.transform, false);
            CreateCube("Manija_Empuje", new Vector3(-0.84f, 1.24f, 0f), new Vector3(0.08f, 0.56f, 0.86f), m.aluminumTrim, root.transform, false);
            CreateCube("Rueda_FL", new Vector3(-0.62f, 0.11f, -0.42f), new Vector3(0.22f, 0.22f, 0.12f), m.steelFrame, root.transform, false);
            CreateCube("Rueda_FR", new Vector3(0.62f, 0.11f, -0.42f), new Vector3(0.22f, 0.22f, 0.12f), m.steelFrame, root.transform, false);
            CreateCube("Rueda_BL", new Vector3(-0.62f, 0.11f, 0.42f), new Vector3(0.22f, 0.22f, 0.12f), m.steelFrame, root.transform, false);
            CreateCube("Rueda_BR", new Vector3(0.62f, 0.11f, 0.42f), new Vector3(0.22f, 0.22f, 0.12f), m.steelFrame, root.transform, false);

            // Subtle floor patrol track visual (static sibling so player reads the exact patrol span)
            CreateCube("Riel_Carrito_Visual", new Vector3(originPos.x, 0.009f, 0f), new Vector3(7.8f, 0.018f, 0.24f), m.zonePad, parent, false);
        }

        private static void BuildHallwayFanObstacle(Vector3 mountPos, HallwayMaterials m, Transform parent)
        {
            // School hallway ceiling fan at X = +5.2 that cycles ON (3.0s) / OFF (3.8s, last 0.8s amber warning).
            // When OFF, the entire 7.3m vertical corridor below is 100% open & calm for crossing with cargo.
            // When ON, a visible cyan airflow cone pushes downward via WindGustZone -> DroneController.AddExternalVelocityOffset.
            GameObject root = new GameObject("Obstaculo_VentiladorPasadizo");
            root.transform.SetParent(parent, false);
            root.transform.position = mountPos;

            // Physical housing collider only high near the ceiling (Y = 7.55..8.35)
            BoxCollider housingCol = root.AddComponent<BoxCollider>();
            housingCol.center = new Vector3(0f, -0.35f, 0f);
            housingCol.size = new Vector3(1.65f, 0.75f, 1.35f);

            // Ceiling mount, downrod, industrial motor casing & safety cage ring
            CreateCube("Base_Techo", new Vector3(0f, 0.16f, 0f), new Vector3(0.76f, 0.14f, 0.76f), m.steelFrame, root.transform, false);
            CreateCube("Tubo_Soporte", new Vector3(0f, -0.14f, 0f), new Vector3(0.14f, 0.50f, 0.14f), m.steelFrame, root.transform, false);
            CreateCube("Carcasa_Motor", new Vector3(0f, -0.44f, 0f), new Vector3(0.82f, 0.34f, 0.82f), m.zocaloBlue, root.transform, false);
            CreateCube("Aro_Protector_Frente", new Vector3(0f, -0.58f, -0.56f), new Vector3(2.10f, 0.12f, 0.08f), m.steelFrame, root.transform, false);
            CreateCube("Aro_Protector_Fondo", new Vector3(0f, -0.58f, 0.56f), new Vector3(2.10f, 0.12f, 0.08f), m.steelFrame, root.transform, false);
            CreateCube("Aro_Protector_Izq", new Vector3(-1.02f, -0.58f, 0f), new Vector3(0.08f, 0.12f, 1.18f), m.steelFrame, root.transform, false);
            CreateCube("Aro_Protector_Der", new Vector3(1.02f, -0.58f, 0f), new Vector3(0.08f, 0.12f, 1.18f), m.steelFrame, root.transform, false);

            // Status LED bar on the front of the fan motor (cyan = blowing, amber = warning, dark = off)
            GameObject indicatorGo = CreateCube("Indicador_Estado_Ventilador", new Vector3(0f, -0.42f, -0.43f), new Vector3(0.64f, 0.14f, 0.06f), m.binIndicator, root.transform, false);

            // Spinning 3-blade rotor pivot
            GameObject bladesPivot = new GameObject("Aspas_Pivot");
            bladesPivot.transform.SetParent(root.transform, false);
            bladesPivot.transform.localPosition = new Vector3(0f, -0.60f, 0f);
            CreateCube("Eje_Central", Vector3.zero, new Vector3(0.30f, 0.14f, 0.30f), m.aluminumTrim, bladesPivot.transform, false);
            for (int i = 0; i < 3; i++)
            {
                GameObject bladeHolder = new GameObject($"Aspa_Holder_{i + 1}");
                bladeHolder.transform.SetParent(bladesPivot.transform, false);
                bladeHolder.transform.localRotation = Quaternion.Euler(0f, i * 120f, 0f);
                CreateCube($"Aspa_{i + 1}", new Vector3(0.54f, 0f, 0f), new Vector3(0.92f, 0.04f, 0.24f), m.aluminumTrim, bladeHolder.transform, false);
            }

            // Airflow visual cone & downward wind ribbons (shown ONLY while WindGustZone is active!)
            GameObject airflowVisual = new GameObject("Visual_Cono_Aire");
            airflowVisual.transform.SetParent(root.transform, false);
            airflowVisual.transform.localPosition = new Vector3(0f, -0.75f, 0f);

            // Stepped translucent cone widening subtly from fan blades down toward floor
            CreateCube("Cono_Capa_Alta", new Vector3(0f, -1.15f, 0f), new Vector3(2.05f, 2.30f, 1.25f), m.airflowCone, airflowVisual.transform, false);
            CreateCube("Cono_Capa_Media", new Vector3(0f, -3.55f, 0f), new Vector3(2.45f, 2.50f, 1.40f), m.airflowCone, airflowVisual.transform, false);
            CreateCube("Cono_Capa_Baja", new Vector3(0f, -6.00f, 0f), new Vector3(2.85f, 2.40f, 1.55f), m.airflowCone, airflowVisual.transform, false);

            // Crisp translucent vertical air-stream streaks so direction reads instantaneously in 2.5D
            float[] streakXs = { -0.82f, -0.28f, 0.28f, 0.82f };
            for (int i = 0; i < streakXs.Length; i++)
            {
                CreateCube($"Linea_Aire_{i + 1}", new Vector3(streakXs[i], -3.65f, -0.72f), new Vector3(0.08f, 6.80f, 0.04f), m.airflowCone, airflowVisual.transform, false);
            }

            // Trigger volume using WindGustZone in intermittent ON/OFF mode
            GameObject windZoneGo = new GameObject("Zona_Corriente_Aire");
            windZoneGo.transform.SetParent(root.transform, false);
            windZoneGo.transform.localPosition = new Vector3(0f, -4.45f, 0f);
            BoxCollider windCol = windZoneGo.AddComponent<BoxCollider>();
            windCol.isTrigger = true;
            windCol.size = new Vector3(2.85f, 7.40f, 2.20f);

            WindGustZone windZone = windZoneGo.AddComponent<WindGustZone>();
            AudioSource fanAudio = Configure3DAudioSource(root, FanAudioPath, false, true, 0f, 10f, 24f);
            SerializedObject wzSo = new SerializedObject(windZone);
            wzSo.FindProperty("windDirection").vector3Value = Vector3.down;
            wzSo.FindProperty("baseWindSpeed").floatValue = 4.6f;
            wzSo.FindProperty("gustPeakSpeed").floatValue = 4.6f;
            wzSo.FindProperty("cargoWindMultiplier").floatValue = 0.22f;
            wzSo.FindProperty("affectFreeCargo").boolValue = true;
            wzSo.FindProperty("freeCargoAccelFactor").floatValue = 1.4f;
            wzSo.FindProperty("useIntermittentCycle").boolValue = true;
            wzSo.FindProperty("activeDuration").floatValue = 3.0f;
            wzSo.FindProperty("inactiveDuration").floatValue = 3.8f;
            wzSo.FindProperty("warningDuration").floatValue = 0.8f;
            wzSo.FindProperty("phaseOffset").floatValue = 0.0f;
            wzSo.FindProperty("airflowVisualRoot").objectReferenceValue = airflowVisual;
            wzSo.FindProperty("fanBladesPivot").objectReferenceValue = bladesPivot.transform;
            wzSo.FindProperty("fanBladesSpinAxis").vector3Value = Vector3.up;
            wzSo.FindProperty("fanActiveSpinSpeed").floatValue = 960f;
            wzSo.FindProperty("statusIndicatorRenderer").objectReferenceValue = indicatorGo.GetComponent<Renderer>();
            wzSo.FindProperty("windAudioSource").objectReferenceValue = fanAudio;
            wzSo.FindProperty("activeAudioVolume").floatValue = 0.55f;
            wzSo.FindProperty("warningAudioVolume").floatValue = 0.22f;
            wzSo.FindProperty("idleAudioVolume").floatValue = 0f;
            wzSo.FindProperty("minAudioPitch").floatValue = 0.82f;
            wzSo.FindProperty("maxAudioPitch").floatValue = 1.0f;
            wzSo.FindProperty("audioFadeSpeed").floatValue = 4.5f;
            wzSo.ApplyModifiedPropertiesWithoutUndo();

            // Subtle floor air-zone marking directly underneath the fan so player spots the airflow footprint early
            CreateCube("Marca_Piso_Ventilador", new Vector3(mountPos.x, 0.010f, 0f), new Vector3(2.90f, 0.020f, 1.50f), m.zonePad, parent, false);
        }

        private static void BuildDetachedFluorescentObstacle(Vector3 pivotPos, HallwayMaterials m, Transform parent)
        {
            // Detached Peruvian school fluorescent lamp hanging from one ceiling rod and swinging like a pendulum.
            // Lowest tip sits at Y = 5.18m -> guarantees > 5.1m completely clear lower corridor for flying with cargo!
            GameObject root = new GameObject("Obstaculo_FluorescentePendular");
            root.transform.SetParent(parent, false);
            root.transform.position = pivotPos;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, -1.88f, 0f);
            col.size = new Vector3(0.46f, 2.30f, 0.52f);

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            PeriodicMovingObstacle mover = root.AddComponent<PeriodicMovingObstacle>();
            Configure3DAudioSource(root, FluorescentAudioPath, true, true, 0.42f, 9.5f, 20f);
            SerializedObject so = new SerializedObject(mover);
            so.FindProperty("motionMode").enumValueIndex = (int)ObstacleMotionMode.PendulumSwing;
            so.FindProperty("maxSwingAngle").floatValue = 32f;
            so.FindProperty("swingAxis").vector3Value = Vector3.forward;
            so.FindProperty("cycleDuration").floatValue = 5.0f;
            so.FindProperty("phaseOffset").floatValue = 0.35f;
            so.FindProperty("modulateVolumeBySpeed").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Intact left-end ceiling rod (pivot) + hanging aluminum fixture + 2 glowing fluorescent tubes + dangling broken rod
            CreateCube("Anclaje_Pivote", Vector3.zero, new Vector3(0.24f, 0.16f, 0.36f), m.steelFrame, root.transform, false);
            CreateCube("Varilla_Sujeta", new Vector3(0f, -0.38f, 0f), new Vector3(0.05f, 0.76f, 0.05f), m.steelFrame, root.transform, false);
            CreateCube("Base_Luminaria_Colgante", new Vector3(0f, -1.88f, 0f), new Vector3(0.14f, 2.32f, 0.44f), m.aluminumTrim, root.transform, false);
            CreateCube("Tapa_Superior", new Vector3(0f, -0.72f, 0f), new Vector3(0.22f, 0.08f, 0.48f), m.steelFrame, root.transform, false);
            CreateCube("Tapa_Inferior", new Vector3(0f, -3.02f, 0f), new Vector3(0.22f, 0.08f, 0.48f), m.steelFrame, root.transform, false);
            CreateCube("Tubo_Fluorescente_1", new Vector3(-0.08f, -1.88f, -0.11f), new Vector3(0.06f, 2.18f, 0.06f), m.fluorescentGlow, root.transform, false);
            CreateCube("Tubo_Fluorescente_2", new Vector3(-0.08f, -1.88f, 0.11f), new Vector3(0.06f, 2.18f, 0.06f), m.fluorescentGlow, root.transform, false);
            CreateCube("Tubo_Fluorescente_Frente", new Vector3(0.08f, -1.88f, 0f), new Vector3(0.06f, 2.18f, 0.06f), m.fluorescentGlow, root.transform, false);

            // Loose detached steel rod & dangling wire hanging from the unfastened bottom end
            GameObject brokenRod = CreateCube("Varilla_Desprendida", new Vector3(0.18f, -3.18f, 0f), new Vector3(0.04f, 0.52f, 0.04f), m.steelFrame, root.transform, false);
            brokenRod.transform.localRotation = Quaternion.Euler(0f, 0f, 38f);

            // Static empty ceiling bracket to the right where the detached end broke free (visual storytelling)
            CreateCube("Soporte_Roto_Techo", new Vector3(pivotPos.x + 2.15f, 8.48f, 0f), new Vector3(0.22f, 0.14f, 0.34f), m.steelFrame, parent, false);
            GameObject looseCeilingStub = CreateCube("Varilla_Rota_Techo", new Vector3(pivotPos.x + 2.15f, 8.26f, 0f), new Vector3(0.04f, 0.34f, 0.04f), m.steelFrame, parent, false);
            looseCeilingStub.transform.localRotation = Quaternion.Euler(0f, 0f, -22f);
        }

        // =====================================================================
        // 4. ECODRON 2.5D & WASTE PREFABS (Z = 0, CONSTRAINTS = 56)
        // =====================================================================
        private static GameObject SpawnEcoDron25D(GameObject droneModel, Scene scene, Vector3 spawnPos)
        {
            GameObject drone = (GameObject)PrefabUtility.InstantiatePrefab(droneModel, scene);
            drone.name = "EcoDron";
            drone.transform.position = spawnPos;
            drone.transform.rotation = Quaternion.Euler(270f, 0f, 0f);
            drone.transform.localScale = Vector3.one * DroneScale;

            Rigidbody droneRb = drone.GetComponent<Rigidbody>();
            if (droneRb == null) droneRb = drone.AddComponent<Rigidbody>();
            droneRb.useGravity = false;
            droneRb.interpolation = RigidbodyInterpolation.Interpolate;
            droneRb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            droneRb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionZ;

            BoxCollider droneCol = drone.GetComponent<BoxCollider>();
            if (droneCol == null) droneCol = drone.AddComponent<BoxCollider>();
            droneCol.center = Vector3.zero;
            droneCol.size = new Vector3(2.0f, 2.0f, 0.6f);

            DroneController droneCtrl = drone.GetComponent<DroneController>();
            if (droneCtrl == null) droneCtrl = drone.AddComponent<DroneController>();
            SerializedObject ctrlSo = new SerializedObject(droneCtrl);
            ctrlSo.FindProperty("full3DFlight").boolValue = false;
            ctrlSo.FindProperty("lockZPosition").boolValue = true;
            ctrlSo.FindProperty("targetZ").floatValue = 0f;
            ctrlSo.FindProperty("maxHorizontalSpeed").floatValue = 6.8f;
            ctrlSo.FindProperty("maxVerticalSpeed").floatValue = 5.4f;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            DroneHook hook = drone.GetComponent<DroneHook>();
            if (hook == null) hook = drone.AddComponent<DroneHook>();
            SerializedObject hookSo = new SerializedObject(hook);
            hookSo.FindProperty("grabRadius").floatValue = 1.35f;
            hookSo.ApplyModifiedPropertiesWithoutUndo();

            return drone;
        }

        private static GrabbableObject SpawnWaste25D(string prefabPath, string instanceName, Vector3 position, Transform parent)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[Level1_2HallwayBuilder] No se encontró prefab de basura: {prefabPath}");
                return null;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = instanceName;
            instance.transform.position = position;
            instance.transform.rotation = Quaternion.identity;

            Rigidbody rb = instance.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.useGravity = true;
                rb.linearDamping = 0.6f;
                rb.angularDamping = 1.2f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY;
                EditorUtility.SetDirty(rb);
            }

            GrabbableObject grabbable = instance.GetComponent<GrabbableObject>();
            if (grabbable != null)
            {
                grabbable.enabled = true;
                SerializedObject gSo = new SerializedObject(grabbable);
                gSo.FindProperty("fallThresholdY").floatValue = -5f;
                gSo.ApplyModifiedPropertiesWithoutUndo();
            }

            return grabbable;
        }

        // =====================================================================
        // 5. CAMERA 2.5D & LEVEL HUD (1920x1080, match = 0.5)
        // =====================================================================
        private static void ConfigureHallwayCamera(Transform droneTarget)
        {
            Camera mainCam = Camera.main;
            if (mainCam == null) return;

            GameObject camObj = mainCam.gameObject;
            DynamicCameraDirector oldDirector = camObj.GetComponent<DynamicCameraDirector>();
            if (oldDirector != null) Object.DestroyImmediate(oldDirector);

            mainCam.fieldOfView = 42f;
            mainCam.clearFlags = CameraClearFlags.Skybox;

            camObj.transform.position = new Vector3(-16.8f, 4.45f, -9.8f);
            camObj.transform.rotation = Quaternion.Euler(3.5f, 0f, 0f);

            Camera25D cam25D = camObj.GetComponent<Camera25D>();
            if (cam25D == null) cam25D = camObj.AddComponent<Camera25D>();

            SerializedObject camSo = new SerializedObject(cam25D);
            camSo.FindProperty("target").objectReferenceValue = droneTarget;
            camSo.FindProperty("followTarget").boolValue = true;
            camSo.FindProperty("offset").vector3Value = new Vector3(0f, 0.85f, -9.8f);
            camSo.FindProperty("tiltAngle").floatValue = 3.5f;
            camSo.FindProperty("smoothTime").floatValue = 0.20f;
            camSo.FindProperty("lockZDepth").boolValue = true;
            camSo.FindProperty("enableLookAhead").boolValue = true;
            camSo.FindProperty("lookAheadDistance").floatValue = 1.2f;
            camSo.FindProperty("enableBounds").boolValue = true;
            camSo.FindProperty("minBounds").vector2Value = new Vector2(-16.8f, 3.2f);
            camSo.FindProperty("maxBounds").vector2Value = new Vector2(21.5f, 4.9f);
            camSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildLevelHud(
            TrashBinZone binZone,
            LevelSessionController sessionCtrl,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont)
        {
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
            if (frostedDarkSprite != null)
            {
                badgeBg.sprite = frostedDarkSprite;
                badgeBg.type = Image.Type.Sliced;
            }
            else
            {
                badgeBg.color = new Color(0.06f, 0.13f, 0.18f, 0.85f);
            }
            badgeBg.raycastTarget = false;

            CreateLabel(
                "Text_LevelBadge",
                levelBadge.transform,
                boldFont,
                "NIVEL 1.2  •  EL PASADIZO ESCOLAR",
                21f,
                Color.white,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(16f, 4f),
                new Vector2(-16f, -4f)
            );

            // Top-Right Objective Banner
            GameObject objPill = CreateUIObject("Objective_Banner", canvasGo.transform);
            RectTransform objRt = objPill.GetComponent<RectTransform>();
            objRt.anchorMin = new Vector2(1f, 1f);
            objRt.anchorMax = new Vector2(1f, 1f);
            objRt.pivot = new Vector2(1f, 1f);
            objRt.anchoredPosition = new Vector2(-28f, -24f);
            objRt.sizeDelta = new Vector2(650f, 64f);
            Image objBg = objPill.AddComponent<Image>();
            objBg.sprite = whitePillSprite;
            objBg.type = Image.Type.Sliced;
            objBg.raycastTarget = false;

            TextMeshProUGUI objTmp = CreateLabel(
                "Text_Objective",
                objPill.transform,
                boldFont,
                "OBJETIVO: MUEVE LA BASURA AL TACHO (0 / 3)",
                21f,
                SlateTextColor,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(22f, 4f),
                new Vector2(-22f, -4f)
            );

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
                "¡Has limpiado el pasadizo escolar y llegado al patio!",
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
            objSo.FindProperty("targetTrashCountOverride").intValue = 3;
            objSo.FindProperty("objectiveHudText").objectReferenceValue = objTmp;
            objSo.FindProperty("victoryPopup").objectReferenceValue = victoryPopup;
            objSo.FindProperty("victoryTitleText").objectReferenceValue = titleTmp;
            objSo.FindProperty("victoryMessageText").objectReferenceValue = msgTmp;
            objSo.FindProperty("nextButton").objectReferenceValue = nextBtn;
            objSo.FindProperty("retryButton").objectReferenceValue = retryBtn;
            objSo.FindProperty("routeButton").objectReferenceValue = routeBtn;
            objSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // =====================================================================
        // 6. ARCHITECTURAL DETAIL HELPERS & MATERIALS
        // =====================================================================
        private static void BuildSchoolWindow(string name, Vector3 pos, float width, float height, HallwayMaterials m, Transform parent)
        {
            Transform win = new GameObject(name).transform;
            win.SetParent(parent, false);
            win.localPosition = pos;

            float t = 0.09f;
            CreateCube("Marco_Arriba", new Vector3(0f, height * 0.5f, 0f), new Vector3(width + t, t, 0.28f), m.steelFrame, win, false);
            CreateCube("Marco_Abajo_Alfeizar", new Vector3(0f, -height * 0.5f, -0.05f), new Vector3(width + 0.24f, 0.14f, 0.42f), m.concreteBeam, win, false);
            CreateCube("Marco_Izq", new Vector3(-width * 0.5f, 0f, 0f), new Vector3(t, height, 0.28f), m.steelFrame, win, false);
            CreateCube("Marco_Der", new Vector3(width * 0.5f, 0f, 0f), new Vector3(t, height, 0.28f), m.steelFrame, win, false);

            CreateCube("Division_Vert", new Vector3(0f, 0f, 0f), new Vector3(0.05f, height, 0.16f), m.steelFrame, win, false);
            CreateCube("Division_Horiz_Tragaluz", new Vector3(0f, height * 0.28f, 0f), new Vector3(width, 0.07f, 0.16f), m.steelFrame, win, false);
            CreateCube("Division_Horiz_Media", new Vector3(0f, -height * 0.08f, 0f), new Vector3(width, 0.05f, 0.16f), m.steelFrame, win, false);
        }

        private static void BuildClassroomDoor(string name, Vector3 pos, HallwayMaterials m, Transform parent)
        {
            Transform door = new GameObject(name).transform;
            door.SetParent(parent, false);
            door.localPosition = pos;

            CreateCube("Marco_Izq", new Vector3(-0.92f, 2.35f, 0f), new Vector3(0.14f, 4.7f, 0.18f), m.woodDark, door, false);
            CreateCube("Marco_Der", new Vector3(0.92f, 2.35f, 0f), new Vector3(0.14f, 4.7f, 0.18f), m.woodDark, door, false);
            CreateCube("Marco_Sup", new Vector3(0f, 4.74f, 0f), new Vector3(1.98f, 0.14f, 0.18f), m.woodDark, door, false);
            CreateCube("Hoja_Puerta", new Vector3(0f, 1.85f, 0.02f), new Vector3(1.70f, 3.7f, 0.09f), m.doorWood, door, false);
            CreateCube("Tragaluz_Puerta", new Vector3(0f, 4.18f, 0.02f), new Vector3(1.70f, 0.86f, 0.06f), m.windowGlass, door, false);
            CreateCube("Manija_Puerta", new Vector3(0.64f, 1.65f, -0.05f), new Vector3(0.16f, 0.07f, 0.09f), m.aluminumTrim, door, false);
            CreateCube("Placa_Aula", new Vector3(0f, 5.10f, -0.02f), new Vector3(0.95f, 0.30f, 0.04f), m.zocaloBlue, door, false);
        }

        private static void BuildHallwayMural(string name, Vector3 pos, HallwayMaterials m, Transform parent)
        {
            Transform mural = new GameObject(name).transform;
            mural.SetParent(parent, false);
            mural.localPosition = pos;

            CreateCube("Marco_Mural", new Vector3(0f, 0f, 0.025f), new Vector3(3.2f, 2.20f, 0.08f), m.woodDark, mural, false);
            CreateCube("Fondo_Corcho", Vector3.zero, new Vector3(3.0f, 2.00f, 0.07f), m.corkBoard, mural, false);
            CreateCube("Cabecera_Roja", new Vector3(0f, 0.78f, -0.045f), new Vector3(2.6f, 0.26f, 0.035f), m.peruRed, mural, false);
            CreateCube("Papelote_1", new Vector3(-0.85f, 0.05f, -0.045f), new Vector3(0.92f, 0.82f, 0.03f), m.paperYellow, mural, false);
            CreateCube("Papelote_2", new Vector3(0.15f, 0.12f, -0.045f), new Vector3(0.86f, 0.76f, 0.03f), m.paperGreen, mural, false);
            CreateCube("Papelote_3", new Vector3(0.85f, -0.52f, -0.045f), new Vector3(0.96f, 0.54f, 0.03f), m.paperBlue, mural, false);
        }

        private static void BuildFluorescentFixture(string name, Vector3 pos, HallwayMaterials m, Transform parent)
        {
            Transform fix = new GameObject(name).transform;
            fix.SetParent(parent, false);
            fix.localPosition = pos;

            CreateCube("Varilla_Izq", new Vector3(-1.1f, 0.30f, 0f), new Vector3(0.04f, 0.60f, 0.04f), m.steelFrame, fix, false);
            CreateCube("Varilla_Der", new Vector3(1.1f, 0.30f, 0f), new Vector3(0.04f, 0.60f, 0.04f), m.steelFrame, fix, false);
            CreateCube("Base_Luminaria", new Vector3(0f, 0.04f, 0f), new Vector3(2.8f, 0.09f, 0.42f), m.aluminumTrim, fix, false);
            CreateCube("Tubo_1", new Vector3(0f, -0.03f, -0.10f), new Vector3(2.64f, 0.05f, 0.05f), m.fluorescentGlow, fix, false);
            CreateCube("Tubo_2", new Vector3(0f, -0.03f, 0.10f), new Vector3(2.64f, 0.05f, 0.05f), m.fluorescentGlow, fix, false);
        }

        private static void CreatePointLight(string name, Vector3 pos, Color color, float intensity, float range, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            Light pt = go.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = color;
            pt.intensity = intensity;
            pt.range = range;
            pt.shadows = LightShadows.None;
        }

        private static HallwayMaterials LoadOrCreateHallwayMaterials()
        {
            return new HallwayMaterials
            {
                floorBase = LoadOrCreateMaterial("M_Aula_FloorBase", new Color(0.76f, 0.74f, 0.68f), 0.35f),
                floorTileAlt = LoadOrCreateMaterial("M_Aula_FloorTileAlt", new Color(0.70f, 0.68f, 0.62f), 0.38f),
                wallUpper = LoadOrCreateMaterial("M_Aula_WallIvory", new Color(0.92f, 0.90f, 0.84f), 0.12f),
                zocaloBlue = LoadOrCreateMaterial("M_Aula_ZocaloBlue", new Color(0.30f, 0.44f, 0.53f), 0.35f),
                concreteBeam = LoadOrCreateMaterial("M_Aula_Concrete", new Color(0.74f, 0.75f, 0.76f), 0.15f),
                ceiling = LoadOrCreateMaterial("M_Aula_Ceiling", new Color(0.88f, 0.89f, 0.90f), 0.10f),
                fluorescentGlow = LoadOrCreateEmissiveMaterial("M_Aula_Fluorescent", new Color(0.96f, 0.99f, 1.0f), new Color(0.95f, 0.98f, 1.0f) * 1.4f, 0.9f),
                woodWarm = LoadOrCreateMaterial("M_Aula_WoodWarm", new Color(0.72f, 0.52f, 0.30f), 0.32f),
                woodDark = LoadOrCreateMaterial("M_Aula_WoodDark", new Color(0.45f, 0.30f, 0.18f), 0.28f),
                steelFrame = LoadOrCreateMaterial("M_Aula_SteelFrame", new Color(0.26f, 0.30f, 0.34f), 0.55f),
                aluminumTrim = LoadOrCreateMaterial("M_Aula_Aluminum", new Color(0.74f, 0.77f, 0.80f), 0.75f),
                windowGlass = LoadOrCreateMaterial("M_Aula_Glass", new Color(0.68f, 0.86f, 0.95f), 0.90f),
                curtainSoft = LoadOrCreateMaterial("M_Aula_Curtain", new Color(0.76f, 0.85f, 0.90f), 0.12f),
                doorWood = LoadOrCreateMaterial("M_Aula_DoorWood", new Color(0.56f, 0.36f, 0.20f), 0.30f),
                peruRed = LoadOrCreateMaterial("M_Aula_PeruRed", new Color(0.80f, 0.14f, 0.16f), 0.20f),
                peruWhite = LoadOrCreateMaterial("M_Aula_PeruWhite", new Color(0.96f, 0.96f, 0.96f), 0.20f),
                peruGold = LoadOrCreateMaterial("M_Aula_PeruGold", new Color(0.92f, 0.74f, 0.18f), 0.65f),
                corkBoard = LoadOrCreateMaterial("M_Aula_Cork", new Color(0.66f, 0.49f, 0.32f), 0.15f),
                paperYellow = LoadOrCreateMaterial("M_Aula_PaperYellow", new Color(0.98f, 0.88f, 0.42f), 0.15f),
                paperBlue = LoadOrCreateMaterial("M_Aula_PaperBlue", new Color(0.46f, 0.76f, 0.94f), 0.15f),
                paperGreen = LoadOrCreateMaterial("M_Aula_PaperGreen", new Color(0.48f, 0.84f, 0.56f), 0.15f),
                bookBlue = LoadOrCreateMaterial("M_Aula_BookBlue", new Color(0.22f, 0.44f, 0.74f), 0.25f),
                bookRed = LoadOrCreateMaterial("M_Aula_BookRed", new Color(0.76f, 0.24f, 0.24f), 0.25f),
                bookTeal = LoadOrCreateMaterial("M_Aula_BookTeal", new Color(0.18f, 0.58f, 0.56f), 0.25f),
                binGreen = LoadOrCreateMaterial("M_Aula_BinGreen", new Color(0.12f, 0.58f, 0.34f), 0.45f),
                binDark = LoadOrCreateMaterial("M_Aula_BinDark", new Color(0.08f, 0.34f, 0.20f), 0.30f),
                binIndicator = LoadOrCreateMaterial("M_Aula_BinIndicator", new Color(0.96f, 0.74f, 0.16f), 0.75f),
                zonePad = LoadOrCreateMaterial("M_Aula_ZonePad", new Color(0.56f, 0.60f, 0.62f), 0.25f),
                hazardYellow = LoadOrCreateMaterial("M_Aula_HazardYellow", new Color(0.96f, 0.74f, 0.14f), 0.45f),
                sunlightGlow = LoadOrCreateTransparentMaterial("M_Aula_SunlightGlow", new Color(1.0f, 0.95f, 0.72f, 0.22f)),
                airflowCone = LoadOrCreateTransparentMaterial("M_Aula_AirflowCone", new Color(0.20f, 0.86f, 1.0f, 0.24f))
            };
        }

        private static Material LoadOrCreateMaterial(string name, Color color, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material LoadOrCreateEmissiveMaterial(string name, Color color, Color emission, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            mat = LoadOrCreateMaterial(name, color, smoothness);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material LoadOrCreateTransparentMaterial(string name, Color color)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);     // Alpha
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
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

        private static GameObject CreateCube(string name, Vector3 localPos, Vector3 scale, Material mat, Transform parent, bool keepCollider = true)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = scale;
            if (mat != null) obj.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!keepCollider)
            {
                Collider c = obj.GetComponent<Collider>();
                if (c != null) Object.DestroyImmediate(c);
            }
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

        private static void BuildAmbientAudio(string clipAssetPath, float volume)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipAssetPath);
            GameObject audioGo = new GameObject("[Audio_Ambiente]");
            AudioSource source = audioGo.AddComponent<AudioSource>();
            source.clip = clip;
            source.playOnAwake = true;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = volume;
            source.dopplerLevel = 0f;
            source.priority = 160;
        }

        private static AudioSource Configure3DAudioSource(
            GameObject target,
            string clipAssetPath,
            bool playOnAwake,
            bool loop,
            float volume,
            float minDistance,
            float maxDistance)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipAssetPath);
            AudioSource source = target.GetComponent<AudioSource>();
            if (source == null) source = target.AddComponent<AudioSource>();
            source.clip = clip;
            source.playOnAwake = playOnAwake;
            source.loop = loop;
            source.volume = volume;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            return source;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = System.IO.Path.GetDirectoryName(assetPath)?.Replace("\\", "/");
            string name = System.IO.Path.GetFileName(assetPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            if (!string.IsNullOrEmpty(parent))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }
    }
}
#endif
