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
    /// Builds Level 1.3 (El Colegio - El Patio Escolar) as a full 3D spacious exterior courtyard &
    /// multi-use Peruvian school sports court greybox closing Chapter 1 (El Colegio) at sunset.
    /// Proportioned for EcoDron at 1.0x scale (~2m wingspan) with DynamicCameraDirector,
    /// DroneAltimeterHUD, 2 parabolic ball launchers, 2 clearly readable wind zones, and 5 waste items.
    /// </summary>
    public static class Level1_3CourtyardBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Scenarios/Scenario_01_Colegio/Level_1_3.unity";
        private const string DatabasePath = "Assets/_Project/Data/CampaignDatabase.asset";
        private const string LevelDataPath = "Assets/_Project/Data/Levels/Level_1_3.asset";
        private const string DroneModelPath = "Assets/_Project/Models/Dron/EcoDron.fbx";
        private const string MaterialsFolder = "Assets/_Project/Materials/ClassroomGreybox";
        private const string BoldFontSdfPath = "Assets/_Project/Fonts/TrebuchetMS_Bold SDF.asset";
        private const string RegularFontSdfPath = "Assets/_Project/Fonts/TrebuchetMS_Regular SDF.asset";

        private const string TrashBottlePrefabPath = "Assets/_Project/Prefabs/Waste/Trash_Botella.prefab";
        private const string TrashCartonPrefabPath = "Assets/_Project/Prefabs/Waste/Trash_CajaCarton.prefab";
        private const string TrashCanPrefabPath = "Assets/_Project/Prefabs/Waste/Trash_Lata.prefab";
        private const string TrashBagPrefabPath = "Assets/_Project/Prefabs/Waste/Trash_BolsaBasura.prefab";

        private const string AmbientCourtyardAudioPath = "Assets/_Project/Audio/SFX/Capitulo_1/fondo_patio.ogg";
        private const string BallKickAudioPath = "Assets/_Project/Audio/SFX/Capitulo_1/sonido_pateo_pelota.ogg";
        private const string ExteriorWindAudioPath = "Assets/_Project/Audio/SFX/Capitulo_1/sonido_viento_exterior.ogg";

        private static readonly Color SlateTextColor = new Color32(22, 50, 59, 255);

        private struct CourtyardMaterials
        {
            public Material concrete;
            public Material courtBlue;
            public Material wallIvory;
            public Material zocaloBlue;
            public Material peruRed;
            public Material peruWhite;
            public Material peruGold;
            public Material woodWarm;
            public Material woodDark;
            public Material steelFrame;
            public Material aluminumTrim;
            public Material windowGlass;
            public Material doorWood;
            public Material binGreen;
            public Material binDark;
            public Material binIndicator;
            public Material zonePad;
            public Material foliageLight;
            public Material hazardYellow;
            public Material fluorescentGlow;
            public Material airflowCone;
            public Material airflowArrow;
            public Material ballOrange;
            public Material netWhite;
        }

        [MenuItem("EcoDron/6c. Build Level 1-3 School Courtyard 3D Greybox", false, 23)]
        public static void BuildLevel1_3CourtyardScene()
        {
            CampaignDatabaseSO database = AssetDatabase.LoadAssetAtPath<CampaignDatabaseSO>(DatabasePath);
            LevelDataSO levelData = AssetDatabase.LoadAssetAtPath<LevelDataSO>(LevelDataPath);
            GameObject droneModel = AssetDatabase.LoadAssetAtPath<GameObject>(DroneModelPath);

            if (database == null || droneModel == null)
            {
                Debug.LogError("[Level1_3CourtyardBuilder] Faltan CampaignDatabase.asset o EcoDron.fbx.");
                return;
            }

            EnsureFolder(MaterialsFolder);
            CourtyardMaterials mats = LoadOrCreateCourtyardMaterials();

            // Sync Level 1.3 ScriptableObject metadata
            if (levelData != null)
            {
                levelData.displayName = "El Patio Escolar";
                levelData.wasteCount = 5;
                levelData.timeLimitSeconds = 110;
                EditorUtility.SetDirty(levelData);
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Reload references cleanly after NewScene
            database = AssetDatabase.LoadAssetAtPath<CampaignDatabaseSO>(DatabasePath);
            levelData = AssetDatabase.LoadAssetAtPath<LevelDataSO>(LevelDataPath);
            droneModel = AssetDatabase.LoadAssetAtPath<GameObject>(DroneModelPath);
            TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontSdfPath);
            TMP_FontAsset regularFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontSdfPath);

            // 1. Spacious Exterior Peruvian School Courtyard & Multi-Use Sports Court (80m x 64m)
            GameObject courtyardRoot = new GameObject("[Patio_Escolar_3D_Greybox]");
            BuildCourtyardGroundAndCourt(courtyardRoot.transform, mats);
            BuildSchoolPavilionBackdrop(courtyardRoot.transform, mats);
            BuildSchoolKiosk(new Vector3(33.0f, 0f, 3.5f), mats, courtyardRoot.transform);
            BuildBenchesPlantersAndWalls(courtyardRoot.transform, mats);
            Transform netAnchor = BuildVolleyballNet(new Vector3(1.5f, 0f, -3.0f), mats, courtyardRoot.transform);

            // 2. Invisible 3D Play-Area Boundaries
            BuildPlayAreaBoundaries();

            // 3. Recycling Delivery Station (Scenario 1 green bin with Bin_Indicator)
            GameObject gameplayRoot = new GameObject("[Gameplay_Patio_3D]");
            TrashBinZone binZone = BuildTrashBin(new Vector3(30.5f, 0f, 19.5f), mats, gameplayRoot.transform);

            // 4. Moving & Environmental Obstacles (2 Parabolic Ball Launchers + Lateral Crosswind)
            GameObject obstaclesRoot = new GameObject("[Obstaculos_Patio]");
            BuildParabolicBallLauncher(
                "Lanzador_Pelota_Voley",
                new Vector3(-15.5f, 1.3f, -4.5f),
                new Vector3(34.0f, 0f, 0f),
                5.6f,
                6.8f,
                2.9f,
                1.0f,
                0.0f,
                mats.ballOrange,
                mats,
                obstaclesRoot.transform
            );
            BuildParabolicBallLauncher(
                "Lanzador_Pelota_Futbol",
                new Vector3(18.5f, 1.0f, -14.2f),
                new Vector3(-34.0f, 0f, 2.2f),
                4.6f,
                7.4f,
                2.8f,
                1.0f,
                0.5f,
                mats.peruWhite,
                mats,
                obstaclesRoot.transform
            );
            // Noticeable lateral crosswind across north-central return lane with animated directional arrows (+X)
            BuildLateralWindZone(new Vector3(1.5f, 5.2f, 13.5f), mats, obstaclesRoot.transform);

            // 5. Full 3D EcoDron (scale 1.0, full3DFlight = true, lockZPosition = false, DroneAltimeterHUD)
            GameObject drone = SpawnEcoDron3D(droneModel, scene, new Vector3(-24.0f, 3.8f, 21.5f));

            // 6. Exactly 5 Waste Items from Assets/_Project/Prefabs/Waste/ (3D constraints = 0)
            GameObject wasteRoot = new GameObject("[Residuos_Patio_5]");
            SpawnWaste3D(TrashBottlePrefabPath, "Residuo_1_Botella", new Vector3(-27.5f, 1.32f, -7.5f), 15f, wasteRoot.transform);
            SpawnWaste3D(TrashCanPrefabPath, "Residuo_2_Lata", new Vector3(-5.0f, 0.14f, -18.6f), -30f, wasteRoot.transform);
            SpawnWaste3D(TrashCartonPrefabPath, "Residuo_3_CajaCarton_Kiosco", new Vector3(33.0f, 6.32f, 3.5f), 12f, wasteRoot.transform);
            SpawnEntangledNetWaste(TrashBagPrefabPath, "Residuo_4_BolsaBasura_Red", new Vector3(1.5f, 4.08f, 4.6f), netAnchor, mats, wasteRoot.transform);
            SpawnWaste3D(TrashBottlePrefabPath, "Residuo_5_Botella_Jardinera", new Vector3(-25.2f, 1.02f, 12.2f), 40f, wasteRoot.transform);

            // 7. DynamicCameraDirector + 2 CameraTransitionZones proportioned for the spacious courtyard
            ConfigureCourtyardCamera(drone.transform);

            // 8. EventSystem with InputSystemUIInputModule
            GameObject eventGo = new GameObject("EventSystem");
            eventGo.AddComponent<EventSystem>();
            InputSystemUIInputModule inputModule = eventGo.AddComponent<InputSystemUIInputModule>();
            inputModule.AssignDefaultActions();

            // 9. LevelSessionController linked to CampaignDatabase + Level 1.3
            GameObject sessionGo = new GameObject("[LevelSession]");
            LevelSessionController sessionCtrl = sessionGo.AddComponent<LevelSessionController>();
            SerializedObject sessionSo = new SerializedObject(sessionCtrl);
            sessionSo.FindProperty("campaignDatabase").objectReferenceValue = database;
            sessionSo.FindProperty("scenarioId").stringValue = "scenario_01";
            sessionSo.FindProperty("levelId").stringValue = "1.3";
            sessionSo.FindProperty("scenarioSelectSceneName").stringValue = "02_ScenarioSelect";
            sessionSo.FindProperty("levelRouteSceneName").stringValue = "03_LevelRoute";
            sessionSo.FindProperty("showDebugOverlay").boolValue = false;
            sessionSo.ApplyModifiedPropertiesWithoutUndo();

            // 10. Canvas_LevelHUD (1920x1080, match = 0.5) + LevelObjectiveController + Popup_Victory
            BuildLevelHud(binZone, sessionCtrl, boldFont, regularFont);

            // 11. Apply Level 1.3 Sunset Skybox & Warm Afternoon Light
            RenderSettings.fog = false;
            if (levelData != null)
            {
                LevelSkyboxAssigner.ApplyAtmosphereToCurrentScene(levelData);
            }

            // 12. Ambient 2D Audio (Courtyard background)
            BuildAmbientAudio(AmbientCourtyardAudioPath, 0.25f);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"<b><color=#00FF7F>[Level1_3CourtyardBuilder]</color></b> Patio Escolar 3D amplio (80x64m, kiosco 9.2x8.2x6.2m, árboles 9.5m, viento lateral perceptible + corriente ascendente reubicada) construido en: {ScenePath}");
        }

        // =====================================================================
        // 1. SPACIOUS EXTERIOR COURTYARD, MULTI-USE COURT, PAVILION & KIOSK
        // =====================================================================
        private static void BuildCourtyardGroundAndCourt(Transform parent, CourtyardMaterials m)
        {
            Transform ground = new GameObject("Suelo_Y_LosaDeportiva").transform;
            ground.SetParent(parent, false);

            // Broad concrete schoolyard slab (88m x 72m, Y top = 0)
            CreateCube("Piso_Patio_Concreto", new Vector3(0f, -0.5f, 4.0f), new Vector3(88f, 1.0f, 72f), m.concrete, ground, true);

            // Larger Multi-use sports court surface (43m x 30m: X -20..+23 center +1.5; Z -18..+12 center -3.0)
            CreateCube("Losa_Superficie_Azul", new Vector3(1.5f, 0.02f, -3.0f), new Vector3(43.0f, 0.04f, 30.0f), m.courtBlue, ground, false);

            // Crisp white painted court lines
            CreateCube("Linea_Norte", new Vector3(1.5f, 0.046f, 11.7f), new Vector3(42.4f, 0.018f, 0.26f), m.peruWhite, ground, false);
            CreateCube("Linea_Sur", new Vector3(1.5f, 0.046f, -17.7f), new Vector3(42.4f, 0.018f, 0.26f), m.peruWhite, ground, false);
            CreateCube("Linea_Oeste", new Vector3(-19.7f, 0.046f, -3.0f), new Vector3(0.26f, 0.018f, 29.6f), m.peruWhite, ground, false);
            CreateCube("Linea_Este", new Vector3(22.7f, 0.046f, -3.0f), new Vector3(0.26f, 0.018f, 29.6f), m.peruWhite, ground, false);
            CreateCube("Linea_Central", new Vector3(1.5f, 0.046f, -3.0f), new Vector3(0.26f, 0.018f, 29.4f), m.peruWhite, ground, false);

            // Center mark & penalty areas
            CreateCube("Marca_Centro", new Vector3(1.5f, 0.048f, -3.0f), new Vector3(1.9f, 0.018f, 1.9f), m.peruWhite, ground, false);
            CreateCube("Area_Oeste_Frente", new Vector3(-13.7f, 0.046f, -3.0f), new Vector3(0.22f, 0.018f, 13.0f), m.peruWhite, ground, false);
            CreateCube("Area_Oeste_N", new Vector3(-16.7f, 0.046f, 3.5f), new Vector3(6.0f, 0.018f, 0.22f), m.peruWhite, ground, false);
            CreateCube("Area_Oeste_S", new Vector3(-16.7f, 0.046f, -9.5f), new Vector3(6.0f, 0.018f, 0.22f), m.peruWhite, ground, false);

            CreateCube("Area_Este_Frente", new Vector3(16.7f, 0.046f, -3.0f), new Vector3(0.22f, 0.018f, 13.0f), m.peruWhite, ground, false);
            CreateCube("Area_Este_N", new Vector3(19.7f, 0.046f, 3.5f), new Vector3(6.0f, 0.018f, 0.22f), m.peruWhite, ground, false);
            CreateCube("Area_Este_S", new Vector3(19.7f, 0.046f, -9.5f), new Vector3(6.0f, 0.018f, 0.22f), m.peruWhite, ground, false);

            // Scaled Multi-Use Futsal Goals + Overhead Basketball Backboards
            BuildFutsalBasketGoal("Arco_Multiuso_Oeste", new Vector3(-19.7f, 0f, -3.0f), 1f, m, ground);
            BuildFutsalBasketGoal("Arco_Multiuso_Este", new Vector3(22.7f, 0f, -3.0f), -1f, m, ground);
        }

        private static void BuildFutsalBasketGoal(string name, Vector3 pos, float facingSignX, CourtyardMaterials m, Transform parent)
        {
            Transform g = new GameObject(name).transform;
            g.SetParent(parent, false);
            g.localPosition = pos;

            // Spacious futsal goal (6.2m wide along Z, 3.4m tall)
            CreateCube("Poste_Norte", new Vector3(0f, 1.70f, 3.1f), new Vector3(0.24f, 3.40f, 0.24f), m.peruWhite, g, true);
            CreateCube("Poste_Sur", new Vector3(0f, 1.70f, -3.1f), new Vector3(0.24f, 3.40f, 0.24f), m.peruWhite, g, true);
            CreateCube("Travesano", new Vector3(0f, 3.42f, 0f), new Vector3(0.24f, 0.24f, 6.44f), m.peruWhite, g, true);
            CreateCube("Soporte_Fondo_N", new Vector3(-facingSignX * 1.15f, 1.65f, 3.1f), new Vector3(2.3f, 0.14f, 0.14f), m.aluminumTrim, g, false);
            CreateCube("Soporte_Fondo_S", new Vector3(-facingSignX * 1.15f, 1.65f, -3.1f), new Vector3(2.3f, 0.14f, 0.14f), m.aluminumTrim, g, false);
            CreateCube("Red_Fondo", new Vector3(-facingSignX * 2.25f, 1.70f, 0f), new Vector3(0.08f, 3.35f, 6.10f), m.netWhite, g, false);

            // Tall overhead basketball post, backboard (Y = 6.8m) & red hoop
            CreateCube("Mastil_Basquet", new Vector3(-facingSignX * 1.0f, 3.55f, 0f), new Vector3(0.32f, 7.10f, 0.32f), m.steelFrame, g, true);
            CreateCube("Brazo_Basquet", new Vector3(-facingSignX * 0.28f, 6.75f, 0f), new Vector3(1.50f, 0.26f, 0.26f), m.steelFrame, g, false);
            CreateCube("Tablero_Basquet", new Vector3(facingSignX * 0.44f, 6.85f, 0f), new Vector3(0.16f, 1.95f, 3.05f), m.peruWhite, g, true);
            CreateCube("Marco_Tablero", new Vector3(facingSignX * 0.53f, 6.62f, 0f), new Vector3(0.04f, 0.80f, 1.12f), m.peruRed, g, false);
            CreateCube("Aro_Basquet", new Vector3(facingSignX * 1.02f, 6.12f, 0f), new Vector3(0.86f, 0.10f, 0.86f), m.peruRed, g, false);
        }

        private static Transform BuildVolleyballNet(Vector3 centerPos, CourtyardMaterials m, Transform parent)
        {
            Transform netRoot = new GameObject("Red_Voley_Central").transform;
            netRoot.SetParent(parent, false);
            netRoot.localPosition = centerPos;

            // Two solid metallic volleyball posts spaced 21m apart (Z = -10.5 .. +10.5 relative to center -3 -> world -13.5 .. +7.5)
            CreateCube("Poste_Voley_Sur", new Vector3(0f, 2.10f, -10.5f), new Vector3(0.24f, 4.20f, 0.24f), m.steelFrame, netRoot, true);
            CreateCube("Poste_Voley_Norte", new Vector3(0f, 2.10f, 10.5f), new Vector3(0.24f, 4.20f, 0.24f), m.steelFrame, netRoot, true);

            // Net mesh & tapes WITHOUT colliders so EcoDron can smoothly grab and pull the entangled bag from any angle!
            CreateCube("Cinta_Superior_Red", new Vector3(0f, 3.85f, 0f), new Vector3(0.10f, 0.16f, 20.8f), m.peruWhite, netRoot, false);
            CreateCube("Cinta_Inferior_Red", new Vector3(0f, 2.35f, 0f), new Vector3(0.08f, 0.12f, 20.8f), m.peruWhite, netRoot, false);
            CreateCube("Malla_Red_Voley", new Vector3(0f, 3.10f, 0f), new Vector3(0.06f, 1.44f, 20.65f), m.netWhite, netRoot, false);

            for (int z = -9; z <= 9; z += 2)
            {
                CreateCube($"Hilo_Red_{z}", new Vector3(0f, 3.10f, z), new Vector3(0.07f, 1.48f, 0.05f), m.peruWhite, netRoot, false);
            }

            // Anchor on northern top rim of the net (world (1.5, 3.88, 4.6)) for EntangledGrabbable
            GameObject anchor = new GameObject("Anchor_Red_Voley");
            anchor.transform.SetParent(netRoot, false);
            anchor.transform.localPosition = new Vector3(0f, 3.88f, 7.6f);
            return anchor.transform;
        }

        private static void BuildSchoolPavilionBackdrop(Transform parent, CourtyardMaterials m)
        {
            Transform pav = new GameObject("Pabellon_Escolar_Fondo").transform;
            pav.SetParent(parent, false);

            // Grand two-story Peruvian school facade (76m wide x 15.5m tall along north Z = +27.5..+34.5)
            CreateCube("Pabellon_Cuerpo", new Vector3(0f, 7.75f, 31.0f), new Vector3(76f, 15.5f, 7.0f), m.wallIvory, pav, true);
            CreateCube("Pabellon_Zocalo", new Vector3(0f, 1.40f, 27.44f), new Vector3(76f, 2.80f, 0.22f), m.zocaloBlue, pav, false);
            CreateCube("Pabellon_Entrepiso", new Vector3(0f, 7.60f, 27.25f), new Vector3(76.6f, 0.65f, 0.85f), m.concrete, pav, false);
            CreateCube("Pabellon_Cornisa_Techo", new Vector3(0f, 15.85f, 30.4f), new Vector3(77.8f, 0.90f, 8.6f), m.peruRed, pav, false);

            // Structural facade columns every 11m
            for (int x = -33; x <= 33; x += 11)
            {
                CreateCube($"Columna_Pabellon_{x}", new Vector3(x, 7.75f, 27.38f), new Vector3(0.90f, 15.5f, 0.72f), m.concrete, pav, false);
            }

            // Generous 1st & 2nd floor classroom windows
            float[] winXs = { -16.5f, -11.0f, -5.5f, 0.0f, 5.5f, 11.0f, 16.5f, 22.0f, 27.5f };
            for (int i = 0; i < winXs.Length; i++)
            {
                float wx = winXs[i];
                CreateCube($"Ventana_P2_{i}", new Vector3(wx, 11.5f, 27.42f), new Vector3(3.8f, 3.4f, 0.18f), m.windowGlass, pav, false);
                CreateCube($"Marco_P2_{i}", new Vector3(wx, 11.5f, 27.36f), new Vector3(4.0f, 0.15f, 0.24f), m.steelFrame, pav, false);

                if (wx > -18f)
                {
                    CreateCube($"Ventana_P1_{i}", new Vector3(wx, 4.9f, 27.42f), new Vector3(3.8f, 3.0f, 0.18f), m.windowGlass, pav, false);
                    CreateCube($"Marco_P1_{i}", new Vector3(wx, 4.9f, 27.36f), new Vector3(4.0f, 0.15f, 0.24f), m.steelFrame, pav, false);
                }
            }

            // Hallway 1.2 Exit Portico at NW facade (X = -24.0, Z = +27.0) connecting visually to Level 1.2
            Transform portico = new GameObject("Portico_Salida_Pasadizo_1_2").transform;
            portico.SetParent(pav, false);
            portico.localPosition = new Vector3(-24.0f, 0f, 27.0f);
            CreateCube("Abertura_Pasadizo", new Vector3(0f, 3.2f, 0.35f), new Vector3(7.2f, 6.4f, 0.50f), m.steelFrame, portico, false);
            CreateCube("Marco_Portico_Izq", new Vector3(-3.9f, 3.2f, -0.15f), new Vector3(0.70f, 6.6f, 1.0f), m.concrete, portico, false);
            CreateCube("Marco_Portico_Der", new Vector3(3.9f, 3.2f, -0.15f), new Vector3(0.70f, 6.6f, 1.0f), m.concrete, portico, false);
            CreateCube("Dintel_Portico", new Vector3(0f, 6.85f, -0.22f), new Vector3(8.8f, 1.0f, 1.3f), m.zocaloBlue, portico, false);
            CreateCube("Cartel_Salida_Verde", new Vector3(0f, 6.85f, -0.92f), new Vector3(5.0f, 0.64f, 0.12f), m.binGreen, portico, false);
            CreateCube("Cartel_Salida_Luz", new Vector3(0f, 6.85f, -1.00f), new Vector3(4.1f, 0.34f, 0.06f), m.fluorescentGlow, portico, false);

            // Tall Ceremonial Peruvian Flagpole in front of the school pavilion
            Transform flag = new GameObject("Asta_Bandera_Peru").transform;
            flag.SetParent(pav, false);
            flag.localPosition = new Vector3(-2.0f, 0f, 22.8f);
            CreateCube("Pedestal_Base", new Vector3(0f, 0.45f, 0f), new Vector3(2.8f, 0.90f, 2.8f), m.concrete, flag, true);
            CreateCube("Asta_Metal", new Vector3(0f, 7.25f, 0f), new Vector3(0.20f, 14.2f, 0.20f), m.aluminumTrim, flag, true);
            CreateCube("Bandera_Rojo_1", new Vector3(0.75f, 13.1f, 0f), new Vector3(1.35f, 2.0f, 0.08f), m.peruRed, flag, false);
            CreateCube("Bandera_Blanco", new Vector3(2.10f, 13.1f, 0f), new Vector3(1.35f, 2.0f, 0.08f), m.peruWhite, flag, false);
            CreateCube("Bandera_Rojo_2", new Vector3(3.45f, 13.1f, 0f), new Vector3(1.35f, 2.0f, 0.08f), m.peruRed, flag, false);
            CreateCube("Escudo_Bandera", new Vector3(2.10f, 13.1f, -0.06f), new Vector3(0.48f, 0.64f, 0.06f), m.peruGold, flag, false);
        }

        private static void BuildSchoolKiosk(Vector3 pos, CourtyardMaterials m, Transform parent)
        {
            // Full-scale Peruvian school kiosk (9.2m x 8.2m x 6.2m) so EcoDron feels nimble & properly scaled!
            Transform kiosk = new GameObject("Kiosco_Escolar").transform;
            kiosk.SetParent(parent, false);
            kiosk.localPosition = pos;

            CreateCube("Base_Kiosco", new Vector3(0f, 3.0f, 0f), new Vector3(9.2f, 6.0f, 8.2f), m.wallIvory, kiosk, true);
            CreateCube("Zocalo_Kiosco", new Vector3(0f, 1.0f, 0f), new Vector3(9.34f, 2.0f, 8.34f), m.zocaloBlue, kiosk, false);
            CreateCube("Techo_Plano_Kiosco", new Vector3(0f, 6.12f, 0f), new Vector3(10.2f, 0.36f, 9.2f), m.concrete, kiosk, true);
            CreateCube("Borde_Techo_Rojo", new Vector3(0f, 6.22f, 0f), new Vector3(10.4f, 0.22f, 9.4f), m.peruRed, kiosk, false);

            // Wide front service window & counter facing West toward the sports court (completely unobstructed!)
            CreateCube("Ventana_Atencion", new Vector3(-4.64f, 3.35f, 0f), new Vector3(0.16f, 2.25f, 5.2f), m.steelFrame, kiosk, false);
            CreateCube("Mostrador_Kiosco", new Vector3(-5.10f, 2.15f, 0f), new Vector3(1.10f, 0.22f, 5.6f), m.woodWarm, kiosk, true);

            // Striped red/white Peruvian school kiosk awning
            for (int i = -3; i <= 3; i++)
            {
                GameObject stripe = CreateCube(
                    $"Toldo_Franja_{i + 4}",
                    new Vector3(-5.45f, 4.95f, i * 0.84f),
                    new Vector3(2.15f, 0.14f, 0.80f),
                    (i % 2 == 0) ? m.peruRed : m.peruWhite,
                    kiosk,
                    false
                );
                stripe.transform.localRotation = Quaternion.Euler(0f, 0f, 22f);
            }
        }

        private static void BuildBenchesPlantersAndWalls(Transform parent, CourtyardMaterials m)
        {
            Transform decor = new GameObject("Bancas_Jardineras_Muros").transform;
            decor.SetParent(parent, false);

            // Properly scaled schoolyard benches (4.6m long, top Y = 1.26m)
            BuildCourtyardBench("Banca_Oeste_1", new Vector3(-27.5f, 0f, -7.5f), 90f, m, decor);
            BuildCourtyardBench("Banca_Oeste_2", new Vector3(-27.5f, 0f, 2.5f), 90f, m, decor);
            BuildCourtyardBench("Banca_Este_1", new Vector3(33.5f, 0f, -10.5f), 90f, m, decor);

            // Full-scale planter beds with tall shade trees (~9.5m tall, visual canopies without colliders)
            BuildPlanterTree("Jardinera_Noroeste", new Vector3(-27.5f, 0f, 13.0f), m, decor);
            BuildPlanterTree("Jardinera_Suroeste", new Vector3(-29.5f, 0f, -18.0f), m, decor);
            BuildPlanterTree("Jardinera_Sureste", new Vector3(32.0f, 0f, -18.5f), m, decor);

            // Schoolyard perimeter walls (low curb on South so elevated camera stays unobstructed)
            CreateCube("Muro_Oeste", new Vector3(-39.5f, 1.8f, 3.0f), new Vector3(1.0f, 3.6f, 56.0f), m.wallIvory, decor, true);
            CreateCube("Muro_Oeste_Zocalo", new Vector3(-38.94f, 0.90f, 3.0f), new Vector3(0.18f, 1.8f, 55.6f), m.zocaloBlue, decor, false);

            CreateCube("Muro_Este", new Vector3(39.5f, 1.8f, 3.0f), new Vector3(1.0f, 3.6f, 56.0f), m.wallIvory, decor, true);
            CreateCube("Muro_Este_Zocalo", new Vector3(38.94f, 0.90f, 3.0f), new Vector3(0.18f, 1.8f, 55.6f), m.zocaloBlue, decor, false);

            CreateCube("Sardinel_Sur", new Vector3(0f, 0.35f, -25.2f), new Vector3(80.0f, 0.70f, 1.0f), m.concrete, decor, true);
        }

        private static void BuildCourtyardBench(string name, Vector3 pos, float yawDeg, CourtyardMaterials m, Transform parent)
        {
            Transform b = new GameObject(name).transform;
            b.SetParent(parent, false);
            b.localPosition = pos;
            b.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            // Seat top at Y = 1.26m
            CreateCube("Asiento", new Vector3(0f, 1.18f, 0f), new Vector3(4.6f, 0.16f, 1.75f), m.woodWarm, b, true);
            CreateCube("Pata_L", new Vector3(-1.75f, 0.55f, 0f), new Vector3(0.24f, 1.10f, 1.45f), m.steelFrame, b, true);
            CreateCube("Pata_R", new Vector3(1.75f, 0.55f, 0f), new Vector3(0.24f, 1.10f, 1.45f), m.steelFrame, b, true);
        }

        private static void BuildPlanterTree(string name, Vector3 pos, CourtyardMaterials m, Transform parent)
        {
            Transform p = new GameObject(name).transform;
            p.SetParent(parent, false);
            p.localPosition = pos;

            // Spacious concrete planter box (top Y = 0.96m)
            CreateCube("Jardinera_Base", new Vector3(0f, 0.48f, 0f), new Vector3(7.2f, 0.96f, 6.2f), m.concrete, p, true);
            CreateCube("Jardinera_Tierra", new Vector3(0f, 0.94f, 0f), new Vector3(6.4f, 0.10f, 5.4f), m.woodDark, p, false);

            // Tall ~9.5m courtyard shade tree (solid trunk, visual-only canopies so drone flies cleanly nearby)
            CreateCube("Arbol_Tronco", new Vector3(-1.0f, 3.4f, 0.3f), new Vector3(0.88f, 5.2f, 0.88f), m.woodDark, p, true);
            CreateCube("Arbol_Copa_Base", new Vector3(-1.0f, 6.8f, 0.3f), new Vector3(6.2f, 3.4f, 5.8f), m.binGreen, p, false);
            CreateCube("Arbol_Copa_Top", new Vector3(-0.7f, 8.7f, 0.1f), new Vector3(4.2f, 2.3f, 4.0f), m.foliageLight, p, false);
        }

        private static void BuildPlayAreaBoundaries()
        {
            GameObject root = new GameObject("Limites_Mapa");
            CreateBoundaryBox("Limite_Norte", root.transform, new Vector3(0f, 11f, 26.8f), new Vector3(82f, 24f, 2f));
            CreateBoundaryBox("Limite_Sur", root.transform, new Vector3(0f, 11f, -24.8f), new Vector3(82f, 24f, 2f));
            CreateBoundaryBox("Limite_Oeste", root.transform, new Vector3(-38.8f, 11f, 1.0f), new Vector3(2f, 24f, 56f));
            CreateBoundaryBox("Limite_Este", root.transform, new Vector3(38.8f, 11f, 1.0f), new Vector3(2f, 24f, 56f));
            CreateBoundaryBox("Limite_Techo", root.transform, new Vector3(0f, 22.5f, 1.0f), new Vector3(82f, 2f, 56f));
        }

        private static void CreateBoundaryBox(string name, Transform parent, Vector3 pos, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        // =====================================================================
        // 2. RECYCLING STATION & OBSTACLES (BALL LAUNCHERS + WIND ZONES)
        // =====================================================================
        private static TrashBinZone BuildTrashBin(Vector3 position, CourtyardMaterials m, Transform parent)
        {
            // Scenario 1 green recycling station sized comfortably for 1.0x drone 3D drops
            GameObject binRoot = new GameObject("Tacho_Reciclaje_Patio");
            binRoot.transform.SetParent(parent, false);
            binRoot.transform.position = position;

            CreateCube("Pad_Tacho", new Vector3(0f, 0.025f, 0f), new Vector3(5.2f, 0.05f, 4.6f), m.zonePad, binRoot.transform, false);
            CreateCube("Bin_Bottom", new Vector3(0f, 0.14f, 0f), new Vector3(3.8f, 0.28f, 3.4f), m.binDark, binRoot.transform, true);
            CreateCube("Bin_Wall_Left", new Vector3(-1.79f, 1.00f, 0f), new Vector3(0.22f, 1.72f, 3.4f), m.binGreen, binRoot.transform, true);
            CreateCube("Bin_Wall_Right", new Vector3(1.79f, 1.00f, 0f), new Vector3(0.22f, 1.72f, 3.4f), m.binGreen, binRoot.transform, true);
            CreateCube("Bin_Wall_Back", new Vector3(0f, 1.00f, 1.59f), new Vector3(3.38f, 1.72f, 0.22f), m.binGreen, binRoot.transform, true);
            CreateCube("Bin_Wall_Front", new Vector3(0f, 0.65f, -1.59f), new Vector3(3.38f, 1.02f, 0.22f), m.binGreen, binRoot.transform, true);

            CreateCube("Bin_Stripe_Front", new Vector3(0f, 0.65f, -1.72f), new Vector3(1.75f, 0.30f, 0.05f), m.peruWhite, binRoot.transform, false);
            GameObject indicatorGo = CreateCube("Bin_Indicator", new Vector3(0f, 1.96f, 1.59f), new Vector3(3.60f, 0.22f, 0.34f), m.binIndicator, binRoot.transform, false);

            GameObject zoneGo = new GameObject("DepositZone");
            zoneGo.transform.SetParent(binRoot.transform, false);
            zoneGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            BoxCollider triggerCol = zoneGo.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.size = new Vector3(3.4f, 1.85f, 3.0f);

            TrashBinZone binZone = zoneGo.AddComponent<TrashBinZone>();
            SerializedObject zoneSo = new SerializedObject(binZone);
            zoneSo.FindProperty("indicatorRenderer").objectReferenceValue = indicatorGo.GetComponent<Renderer>();
            zoneSo.ApplyModifiedPropertiesWithoutUndo();

            return binZone;
        }

        private static void BuildParabolicBallLauncher(
            string name,
            Vector3 originPos,
            Vector3 endOffset,
            float arcHeight,
            float launchInterval,
            float flightDuration,
            float warningDuration,
            float phaseOffset,
            Material ballMat,
            CourtyardMaterials m,
            Transform parent)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = originPos;

            CreateCube("Base_Lanzador", new Vector3(0f, -originPos.y + 0.18f, 0f), new Vector3(1.4f, 0.36f, 1.4f), m.steelFrame, root.transform, false);
            GameObject warnBeacon = CreateCube("Indicador_Lanzamiento", new Vector3(0f, -originPos.y + 0.44f, 0f), new Vector3(0.88f, 0.18f, 0.88f), m.hazardYellow, root.transform, false);
            CreateCube("Marca_Destino", new Vector3(endOffset.x, -originPos.y + 0.05f, endOffset.z), new Vector3(1.5f, 0.06f, 1.5f), m.zonePad, root.transform, false);

            // Sports ball sized cleanly for the spacious 36m court (1.05m diameter)
            GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "Pelota_Proyectil";
            ball.transform.SetParent(root.transform, false);
            ball.transform.localPosition = endOffset * 0.5f + Vector3.up * arcHeight;
            ball.transform.localScale = Vector3.one * 1.05f;
            ball.GetComponent<MeshRenderer>().sharedMaterial = ballMat;
            Object.DestroyImmediate(ball.GetComponent<Collider>());

            ParabolicBallLauncher launcher = root.AddComponent<ParabolicBallLauncher>();
            AudioSource kickAudio = Configure3DAudioSource(root, BallKickAudioPath, false, false, 0.80f, 16f, 55f);
            SerializedObject so = new SerializedObject(launcher);
            so.FindProperty("startOffset").vector3Value = Vector3.zero;
            so.FindProperty("endOffset").vector3Value = endOffset;
            so.FindProperty("arcHeight").floatValue = arcHeight;
            so.FindProperty("launchInterval").floatValue = launchInterval;
            so.FindProperty("flightDuration").floatValue = flightDuration;
            so.FindProperty("warningDuration").floatValue = warningDuration;
            so.FindProperty("phaseOffset").floatValue = phaseOffset;
            so.FindProperty("impactRadius").floatValue = 1.15f;
            so.FindProperty("knockbackSpeed").floatValue = 7.2f;
            so.FindProperty("knockbackDuration").floatValue = 0.28f;
            so.FindProperty("dropCargoOnHit").boolValue = true;
            so.FindProperty("ballTransform").objectReferenceValue = ball.transform;
            so.FindProperty("warningMarkerRenderer").objectReferenceValue = warnBeacon.GetComponent<Renderer>();
            so.FindProperty("showArcPreviewLine").boolValue = true;
            so.FindProperty("launchAudioSource").objectReferenceValue = kickAudio;
            so.FindProperty("launchClip").objectReferenceValue = kickAudio.clip;
            so.FindProperty("launchPitchRange").vector2Value = new Vector2(0.95f, 1.05f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildLateralWindZone(Vector3 pos, CourtyardMaterials m, Transform parent)
        {
            // Clearly perceptible cyclic lateral gust (+X) crossing the north return corridor (28m x 9.5m x 9.5m)
            // Uses animated chevron/ribbon wind streaks so direction (+X) is unmistakable while staying controllable!
            GameObject go = new GameObject("Zona_Viento_Lateral_Cancha");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            BoxCollider col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(32.0f, 9.5f, 9.0f);

            // Translucent ground wind corridor strip so player reads the wind zone footprint from diorama view
            CreateCube("Zona_Viento_Suelo", new Vector3(0f, -pos.y + 0.05f, 0f), new Vector3(31.5f, 0.04f, 8.4f), m.airflowCone, go.transform, false);

            // 6 animated directional arrow-ribbons streaming continuously from left to right (+X)
            Transform[] streaks = new Transform[6];
            Vector3[] baseOffsets =
            {
                new Vector3(0f, -3.2f, -2.8f),
                new Vector3(0f, -1.6f,  2.6f),
                new Vector3(0f, -0.2f, -1.0f),
                new Vector3(0f,  1.2f,  2.2f),
                new Vector3(0f,  2.4f, -2.4f),
                new Vector3(0f, -2.2f,  0.4f)
            };

            for (int i = 0; i < streaks.Length; i++)
            {
                GameObject arrowRoot = new GameObject($"Flecha_Viento_Lateral_{i + 1}");
                arrowRoot.transform.SetParent(go.transform, false);
                arrowRoot.transform.localPosition = baseOffsets[i];

                // Elongated cyan stream shaft + crisp ">" arrowhead pointing +X
                CreateCube("Estela", new Vector3(-1.4f, 0f, 0f), new Vector3(4.2f, 0.24f, 0.34f), m.airflowArrow, arrowRoot.transform, false);
                GameObject headTop = CreateCube("Punta_Sup", new Vector3(0.85f, 0f, 0.38f), new Vector3(1.15f, 0.24f, 0.24f), m.airflowArrow, arrowRoot.transform, false);
                headTop.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
                GameObject headBot = CreateCube("Punta_Inf", new Vector3(0.85f, 0f, -0.38f), new Vector3(1.15f, 0.24f, 0.24f), m.airflowArrow, arrowRoot.transform, false);
                headBot.transform.localRotation = Quaternion.Euler(0f, -35f, 0f);

                streaks[i] = arrowRoot.transform;
            }

            WindGustZone wind = go.AddComponent<WindGustZone>();
            AudioSource windAudio = Configure3DAudioSource(go, ExteriorWindAudioPath, false, true, 0.24f, 20f, 48f);
            SerializedObject so = new SerializedObject(wind);
            so.FindProperty("windDirection").vector3Value = Vector3.right;
            so.FindProperty("baseWindSpeed").floatValue = 2.2f;
            so.FindProperty("gustPeakSpeed").floatValue = 5.4f;
            so.FindProperty("gustCycleDuration").floatValue = 5.8f;
            so.FindProperty("cargoWindMultiplier").floatValue = 0.22f;
            so.FindProperty("affectFreeCargo").boolValue = true;
            so.FindProperty("useIntermittentCycle").boolValue = false;
            so.FindProperty("streakTravelSpan").floatValue = 28.0f;
            so.FindProperty("streakSpeedMultiplier").floatValue = 2.2f;
            so.FindProperty("windAudioSource").objectReferenceValue = windAudio;
            so.FindProperty("activeAudioVolume").floatValue = 0.55f;
            so.FindProperty("warningAudioVolume").floatValue = 0.24f;
            so.FindProperty("idleAudioVolume").floatValue = 0.24f;
            so.FindProperty("minAudioPitch").floatValue = 0.94f;
            so.FindProperty("maxAudioPitch").floatValue = 1.06f;
            so.FindProperty("audioFadeSpeed").floatValue = 3.5f;

            SerializedProperty streakProp = so.FindProperty("windStreakVisuals");
            streakProp.arraySize = streaks.Length;
            for (int i = 0; i < streaks.Length; i++)
            {
                streakProp.GetArrayElementAtIndex(i).objectReferenceValue = streaks[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // =====================================================================
        // 3. FULL 3D ECODRON, 5 WASTE ITEMS (1 ENTANGLED) & DYNAMIC CAMERA
        // =====================================================================
        private static GameObject SpawnEcoDron3D(GameObject droneModel, Scene scene, Vector3 spawnPos)
        {
            GameObject drone = (GameObject)PrefabUtility.InstantiatePrefab(droneModel, scene);
            drone.name = "EcoDron";
            drone.transform.position = spawnPos;
            drone.transform.rotation = Quaternion.Euler(270f, 0f, 0f);
            drone.transform.localScale = Vector3.one;

            Rigidbody rb = drone.GetComponent<Rigidbody>();
            if (rb == null) rb = drone.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.constraints = RigidbodyConstraints.FreezeRotation;

            BoxCollider bc = drone.GetComponent<BoxCollider>();
            if (bc == null) bc = drone.AddComponent<BoxCollider>();
            bc.center = Vector3.zero;
            bc.size = new Vector3(2.0f, 2.0f, 0.6f);

            DroneController ctrl = drone.GetComponent<DroneController>();
            if (ctrl == null) ctrl = drone.AddComponent<DroneController>();
            SerializedObject ctrlSo = new SerializedObject(ctrl);
            ctrlSo.FindProperty("maxHorizontalSpeed").floatValue = 11.5f;
            ctrlSo.FindProperty("maxVerticalSpeed").floatValue = 9.5f;
            ctrlSo.FindProperty("full3DFlight").boolValue = true;
            ctrlSo.FindProperty("lockZPosition").boolValue = false;
            ctrlSo.FindProperty("cargoInertiaMultiplier").floatValue = 0.50f;
            ctrlSo.FindProperty("cargoGravitySagSpeed").floatValue = 1.6f;
            ctrlSo.FindProperty("cargoWeightTiltAngle").floatValue = 9f;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            DroneHook hook = drone.GetComponent<DroneHook>();
            if (hook == null) hook = drone.AddComponent<DroneHook>();
            SerializedObject hookSo = new SerializedObject(hook);
            hookSo.FindProperty("maxReach").floatValue = 1.3f;
            hookSo.FindProperty("minReach").floatValue = 0.35f;
            hookSo.FindProperty("grabRadius").floatValue = 1.85f;
            hookSo.FindProperty("clawScale").floatValue = 2.2f;
            hookSo.FindProperty("fingerScale").floatValue = 1.15f;
            hookSo.FindProperty("holdPositionStiffness").floatValue = 65f;
            hookSo.FindProperty("holdVelocityDamping").floatValue = 50f;
            hookSo.FindProperty("maxCargoSwingTilt").floatValue = 8f;
            hookSo.FindProperty("showAimingLaser").boolValue = true;
            hookSo.ApplyModifiedPropertiesWithoutUndo();

            if (drone.GetComponent<DroneAltimeterHUD>() == null)
            {
                drone.AddComponent<DroneAltimeterHUD>();
            }

            return drone;
        }

        private static GameObject SpawnWaste3D(string prefabPath, string instanceName, Vector3 position, float yawDeg, Transform parent)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[Level1_3CourtyardBuilder] No se encontró prefab de basura: {prefabPath}");
                return null;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.name = instanceName;
            instance.transform.position = position;
            instance.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            Rigidbody rb = instance.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.useGravity = true;
                rb.constraints = RigidbodyConstraints.None;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                EditorUtility.SetDirty(rb);
            }

            GrabbableObject grabbable = instance.GetComponent<GrabbableObject>();
            if (grabbable != null)
            {
                grabbable.enabled = true;
                SerializedObject gSo = new SerializedObject(grabbable);
                gSo.FindProperty("fallThresholdY").floatValue = -8f;
                gSo.ApplyModifiedPropertiesWithoutUndo();
            }

            return instance;
        }

        private static void SpawnEntangledNetWaste(
            string prefabPath,
            string instanceName,
            Vector3 position,
            Transform netAnchor,
            CourtyardMaterials m,
            Transform parent)
        {
            GameObject instance = SpawnWaste3D(prefabPath, instanceName, position, 0f, parent);
            if (instance == null) return;

            GameObject tangleVisual = new GameObject("Enredo_Red_Visual");
            tangleVisual.transform.SetParent(instance.transform, false);
            GameObject cord1 = CreateCube("Cordon_1", new Vector3(0f, 0.25f, 0f), new Vector3(0.76f, 0.06f, 0.06f), m.peruWhite, tangleVisual.transform, false);
            cord1.transform.localRotation = Quaternion.Euler(0f, 25f, 32f);
            GameObject cord2 = CreateCube("Cordon_2", new Vector3(0f, 0.30f, 0f), new Vector3(0.06f, 0.06f, 0.76f), m.peruWhite, tangleVisual.transform, false);
            cord2.transform.localRotation = Quaternion.Euler(28f, -15f, 0f);

            EntangledGrabbable entangled = instance.AddComponent<EntangledGrabbable>();
            SerializedObject eSo = new SerializedObject(entangled);
            eSo.FindProperty("startEntangled").boolValue = true;
            eSo.FindProperty("anchorTransform").objectReferenceValue = netAnchor;
            eSo.FindProperty("breakPullDistance").floatValue = 1.15f;
            eSo.FindProperty("sustainedTugDuration").floatValue = 0.25f;
            eSo.FindProperty("tetherStiffness").floatValue = 12f;
            eSo.FindProperty("vineVisualRoot").objectReferenceValue = tangleVisual;
            eSo.FindProperty("drawTetherLine").boolValue = true;
            eSo.ApplyModifiedPropertiesWithoutUndo();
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
            camGo.transform.position = droneTarget.position + new Vector3(0f, 13.4f, -12.8f);
            camGo.transform.rotation = Quaternion.Euler(44f, 0f, 0f);

            DynamicCameraDirector director = camGo.GetComponent<DynamicCameraDirector>();
            if (director == null) director = camGo.AddComponent<DynamicCameraDirector>();

            SerializedObject dirSo = new SerializedObject(director);
            dirSo.FindProperty("target").objectReferenceValue = droneTarget;
            dirSo.FindProperty("positionSmoothTime").floatValue = 0.26f;
            dirSo.FindProperty("rotationSmoothSpeed").floatValue = 3.8f;
            dirSo.FindProperty("fovSmoothSpeed").floatValue = 3.8f;
            dirSo.FindProperty("allowManualCycleWithC").boolValue = true;
            dirSo.FindProperty("showCameraModeHud").boolValue = true;

            SerializedProperty fallback = dirSo.FindProperty("fallbackPreset");
            fallback.FindPropertyRelative("zoneLabel").stringValue = "DIORAMA 44° // PATIO ESCOLAR";
            fallback.FindPropertyRelative("mode").enumValueIndex = (int)CameraPerspectiveMode.IsometricDiorama;
            fallback.FindPropertyRelative("followOffset").vector3Value = new Vector3(0f, 13.4f, -12.8f);
            fallback.FindPropertyRelative("useFixedRotation").boolValue = true;
            fallback.FindPropertyRelative("fixedEulerAngles").vector3Value = new Vector3(44f, 0f, 0f);
            fallback.FindPropertyRelative("fieldOfView").floatValue = 52f;
            fallback.FindPropertyRelative("panOffsetScale").vector3Value = new Vector3(0.08f, 0.04f, 0.06f);
            fallback.FindPropertyRelative("maxPanOffset").floatValue = 2.6f;
            dirSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject zonesRoot = new GameObject("Camera_Zones");
            CreateCamZone(
                zonesRoot.transform,
                "Zona_Camara_LosaDeportiva",
                new Vector3(1.5f, 4.5f, -3.0f),
                new CameraViewPreset
                {
                    zoneLabel = "LOSA DEPORTIVA // RED Y PELOTAS",
                    mode = CameraPerspectiveMode.IsometricDiorama,
                    followOffset = new Vector3(-3.6f, 14.2f, -13.4f),
                    useFixedRotation = true,
                    fixedEulerAngles = new Vector3(45f, 11f, 0f),
                    fieldOfView = 53f
                },
                new Color(0.25f, 0.85f, 1.0f, 0.35f),
                12.5f,
                17.5f
            );

            CreateCamZone(
                zonesRoot.transform,
                "Zona_Camara_KioscoTacho",
                new Vector3(30.0f, 4.5f, 11.0f),
                new CameraViewPreset
                {
                    zoneLabel = "KIOSCO Y ACOPIO // ENTREGA",
                    mode = CameraPerspectiveMode.IsometricDiorama,
                    followOffset = new Vector3(3.4f, 11.8f, -11.4f),
                    useFixedRotation = true,
                    fixedEulerAngles = new Vector3(42f, -13f, 0f),
                    fieldOfView = 50f
                },
                new Color(0.20f, 0.95f, 0.55f, 0.35f),
                9.0f,
                14.0f
            );
        }

        private static void CreateCamZone(Transform parent, string name, Vector3 pos, CameraViewPreset preset, Color color, float inner, float blend)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            CameraTransitionZone z = go.AddComponent<CameraTransitionZone>();
            z.Configure(preset, color, inner, blend);
        }

        // =====================================================================
        // 4. CANVAS LEVEL HUD (1920x1080, match = 0.5) & VICTORY POPUP
        // =====================================================================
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
                "NIVEL 1.3  •  EL PATIO ESCOLAR",
                21f,
                Color.white,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(16f, 4f),
                new Vector2(-16f, -4f)
            );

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
                "OBJETIVO: MUEVE LA BASURA AL TACHO (0 / 5)",
                21f,
                SlateTextColor,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(22f, 4f),
                new Vector2(-22f, -4f)
            );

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
                "¡Has limpiado todo el patio escolar y completado El Colegio!",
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
            objSo.FindProperty("targetTrashCountOverride").intValue = 5;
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
        // 5. MATERIALS & HELPERS
        // =====================================================================
        private static CourtyardMaterials LoadOrCreateCourtyardMaterials()
        {
            return new CourtyardMaterials
            {
                concrete = LoadOrCreateMaterial("M_Aula_Concrete", new Color(0.74f, 0.75f, 0.76f), 0.15f),
                courtBlue = LoadOrCreateMaterial("M_Aula_CourtBlue", new Color(0.22f, 0.39f, 0.56f), 0.25f),
                wallIvory = LoadOrCreateMaterial("M_Aula_WallIvory", new Color(0.92f, 0.90f, 0.84f), 0.12f),
                zocaloBlue = LoadOrCreateMaterial("M_Aula_ZocaloBlue", new Color(0.30f, 0.44f, 0.53f), 0.35f),
                peruRed = LoadOrCreateMaterial("M_Aula_PeruRed", new Color(0.80f, 0.14f, 0.16f), 0.20f),
                peruWhite = LoadOrCreateMaterial("M_Aula_PeruWhite", new Color(0.96f, 0.96f, 0.96f), 0.20f),
                peruGold = LoadOrCreateMaterial("M_Aula_PeruGold", new Color(0.92f, 0.74f, 0.18f), 0.65f),
                woodWarm = LoadOrCreateMaterial("M_Aula_WoodWarm", new Color(0.72f, 0.52f, 0.30f), 0.32f),
                woodDark = LoadOrCreateMaterial("M_Aula_WoodDark", new Color(0.45f, 0.30f, 0.18f), 0.28f),
                steelFrame = LoadOrCreateMaterial("M_Aula_SteelFrame", new Color(0.26f, 0.30f, 0.34f), 0.55f),
                aluminumTrim = LoadOrCreateMaterial("M_Aula_Aluminum", new Color(0.74f, 0.77f, 0.80f), 0.75f),
                windowGlass = LoadOrCreateMaterial("M_Aula_Glass", new Color(0.68f, 0.86f, 0.95f), 0.90f),
                doorWood = LoadOrCreateMaterial("M_Aula_DoorWood", new Color(0.56f, 0.36f, 0.20f), 0.30f),
                binGreen = LoadOrCreateMaterial("M_Aula_BinGreen", new Color(0.12f, 0.58f, 0.34f), 0.45f),
                binDark = LoadOrCreateMaterial("M_Aula_BinDark", new Color(0.08f, 0.34f, 0.20f), 0.30f),
                binIndicator = LoadOrCreateMaterial("M_Aula_BinIndicator", new Color(0.96f, 0.74f, 0.16f), 0.75f),
                zonePad = LoadOrCreateMaterial("M_Aula_ZonePad", new Color(0.56f, 0.60f, 0.62f), 0.25f),
                foliageLight = LoadOrCreateMaterial("M_Aula_PaperGreen", new Color(0.48f, 0.84f, 0.56f), 0.15f),
                hazardYellow = LoadOrCreateMaterial("M_Aula_HazardYellow", new Color(0.96f, 0.74f, 0.14f), 0.45f),
                fluorescentGlow = LoadOrCreateEmissiveMaterial("M_Aula_Fluorescent", new Color(0.96f, 0.99f, 1.0f), new Color(0.95f, 0.98f, 1.0f) * 1.4f, 0.9f),
                airflowCone = LoadOrCreateTransparentMaterial("M_Aula_AirflowCone", new Color(0.20f, 0.86f, 1.0f, 0.22f)),
                airflowArrow = LoadOrCreateTransparentMaterial("M_Aula_AirflowArrow", new Color(0.45f, 0.96f, 1.0f, 0.72f)),
                ballOrange = LoadOrCreateMaterial("M_Aula_BallOrange", new Color(0.96f, 0.44f, 0.12f), 0.50f),
                netWhite = LoadOrCreateTransparentMaterial("M_Aula_NetWhite", new Color(0.95f, 0.97f, 1.0f, 0.38f))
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

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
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
