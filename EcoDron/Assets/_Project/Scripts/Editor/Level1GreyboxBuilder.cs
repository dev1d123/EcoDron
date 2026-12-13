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
    /// Builds Level 1.1 (El Colegio - El Aula de Clases) as a spacious, authentic Peruvian school
    /// classroom greybox designed strictly for 2.5D sideview, serving as the movement & grabbing tutorial.
    /// Objective: move 2 trash items (1 on a school desk, 1 on a classroom shelf) into the trash bin.
    /// </summary>
    public static class Level1GreyboxBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Scenarios/Scenario_01_Colegio/Level_1_1.unity";
        private const string DatabasePath = "Assets/_Project/Data/CampaignDatabase.asset";
        private const string LevelDataPath = "Assets/_Project/Data/Levels/Level_1_1.asset";
        private const string DroneModelPath = "Assets/_Project/Models/Dron/EcoDron.fbx";
        private const string MaterialsFolder = "Assets/_Project/Materials/ClassroomGreybox";
        private const string BoldFontSdfPath = "Assets/_Project/Fonts/TrebuchetMS_Bold SDF.asset";
        private const string RegularFontSdfPath = "Assets/_Project/Fonts/TrebuchetMS_Regular SDF.asset";
        private const string AmbientClassroomAudioPath = "Assets/_Project/Audio/SFX/Capitulo_1/fondo_salon_de_clases.ogg";

        private static readonly Color SlateTextColor = new Color32(22, 50, 59, 255);

        private const float DroneScale = 0.55f;

        private struct ClassroomMaterials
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
            public Material boardGreen;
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
            public Material bookRed;
            public Material bookBlue;
            public Material bookTeal;
            public Material binGreen;
            public Material binDark;
            public Material binIndicator;
            public Material zonePad;
            public Material trashBottle;
            public Material trashCarton;
            public Material trashHandle;
            public Material waypointMat;
        }

        [MenuItem("EcoDron/6. Build Level 1-1 Classroom 2.5D Tutorial Greybox", false, 21)]
        public static void BuildLevel1GreyboxScene()
        {
            CampaignDatabaseSO database = AssetDatabase.LoadAssetAtPath<CampaignDatabaseSO>(DatabasePath);
            LevelDataSO level1Data = AssetDatabase.LoadAssetAtPath<LevelDataSO>(LevelDataPath);
            GameObject droneModel = AssetDatabase.LoadAssetAtPath<GameObject>(DroneModelPath);

            if (database == null || droneModel == null)
            {
                Debug.LogError("[Level1GreyboxBuilder] Faltan CampaignDatabase.asset o EcoDron.fbx.");
                return;
            }

            EnsureFolder(MaterialsFolder);
            ClassroomMaterials mats = CreateClassroomMaterials();

            // Sync Level 1.1 metadata so Route UI matches the real 2-item classroom tutorial
            if (level1Data != null)
            {
                level1Data.displayName = "El Aula de Clases";
                level1Data.wasteCount = 2;
                level1Data.timeLimitSeconds = 90;
                EditorUtility.SetDirty(level1Data);
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Reload ScriptableObject/Font assets after NewScene so Unity doesn't unload references
            database = AssetDatabase.LoadAssetAtPath<CampaignDatabaseSO>(DatabasePath);
            level1Data = AssetDatabase.LoadAssetAtPath<LevelDataSO>(LevelDataPath);
            droneModel = AssetDatabase.LoadAssetAtPath<GameObject>(DroneModelPath);
            TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontSdfPath);
            TMP_FontAsset regularFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontSdfPath);

            // 1. Spacious Peruvian Classroom Architecture Shell (36m wide x 9.6m tall x 8.2m deep)
            GameObject roomRoot = new GameObject("[Aula_Peru_25D_Greybox]");
            BuildClassroomShell(roomRoot.transform, mats);
            BuildClassroomLighting(roomRoot.transform);
            BuildPeruvianBackWallProps(roomRoot.transform, mats);
            BuildBackgroundDesks(roomRoot.transform, mats);
            BuildExteriorCourtyardBackdrop(roomRoot.transform, mats);

            // 2. Playable Plane (Z = 0) Stations: Trash Bin (left), School Desk (center-right), Classroom Shelf (far-right)
            GameObject gameplayRoot = new GameObject("[Gameplay_Plane_Z0]");
            TrashBinZone binZone = BuildTrashBin(new Vector3(-11.8f, 0f, 0f), mats, gameplayRoot.transform, out Transform binAnchor);
            BuildPlayableSchoolDesk(new Vector3(2.8f, 0f, 0f), mats, gameplayRoot.transform);
            BuildPlayableClassroomShelf(new Vector3(11.4f, 0f, 0f), mats, gameplayRoot.transform);

            // 3. Compact Agile EcoDron (scale 0.55x, strictly 2.5D locked to Z = 0)
            GameObject drone = SpawnEcoDron25D(droneModel, scene, new Vector3(-4.2f, 3.6f, 0f));
            DroneController droneCtrl = drone.GetComponent<DroneController>();
            DroneHook droneHook = drone.GetComponent<DroneHook>();

            // 4. Two Tutorial Trash Items (1 on Desk, 1 on Shelf)
            GameObject trashRoot = new GameObject("[Residuos_Tutorial_2]");
            GrabbableObject deskTrash = BuildDeskTrashBottle(
                "Basura_1_Mesa",
                new Vector3(2.8f, 1.16f, 0f),
                mats.trashBottle,
                mats.trashHandle,
                trashRoot.transform
            );

            GrabbableObject shelfTrash = BuildShelfTrashCarton(
                "Basura_2_Estante",
                new Vector3(11.4f, 3.82f, 0f),
                mats.trashCarton,
                mats.trashHandle,
                trashRoot.transform
            );

            // 5. Floating 3D Waypoint Marker for the Tutorial
            GameObject markerObj = BuildWaypointMarker(mats.waypointMat);

            // 6. Pure 2.5D Sideview Camera with Room Clamping
            ConfigureSideviewCamera(drone.transform);

            // 7. EventSystem
            GameObject eventGo = new GameObject("EventSystem");
            eventGo.AddComponent<EventSystem>();
            InputSystemUIInputModule inputModule = eventGo.AddComponent<InputSystemUIInputModule>();
            inputModule.AssignDefaultActions();

            // 8. LevelSessionController (Debug overlay hidden by default; toggleable with L)
            GameObject sessionGo = new GameObject("[LevelSession]");
            LevelSessionController sessionCtrl = sessionGo.AddComponent<LevelSessionController>();
            SerializedObject sessionSo = new SerializedObject(sessionCtrl);
            sessionSo.FindProperty("campaignDatabase").objectReferenceValue = database;
            sessionSo.FindProperty("scenarioId").stringValue = "scenario_01";
            sessionSo.FindProperty("levelId").stringValue = "1.1";
            sessionSo.FindProperty("scenarioSelectSceneName").stringValue = "02_ScenarioSelect";
            sessionSo.FindProperty("levelRouteSceneName").stringValue = "03_LevelRoute";
            sessionSo.FindProperty("showDebugOverlay").boolValue = false;
            sessionSo.ApplyModifiedPropertiesWithoutUndo();

            // 9. HUD + Tutorial Panel + Victory Popup
            BuildLevelHudAndTutorialUI(
                binZone,
                sessionCtrl,
                droneCtrl,
                droneHook,
                deskTrash,
                shelfTrash,
                binAnchor,
                markerObj.transform,
                markerObj.GetComponentInChildren<Renderer>(),
                boldFont,
                regularFont
            );

            // 10. Apply Level 1.1 Morning Sunrise Skybox (visible through the 3 classroom windows!)
            if (level1Data != null)
            {
                LevelSkyboxAssigner.ApplyAtmosphereToCurrentScene(level1Data);
            }

            // 11. Ambient 2D Audio (Classroom background)
            BuildAmbientAudio(AmbientClassroomAudioPath, 0.25f);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"<b><color=#00FF7F>[Level1GreyboxBuilder]</color></b> Aula peruana amplia 2.5D (Dron {DroneScale:F2}x, 36m x 9.6m) construida en: {ScenePath}");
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

        // =====================================================================
        // 1. ARCHITECTURAL SHELL (SPACIOUS 36m x 9.6m x 8.2m PERUVIAN CLASSROOM)
        // =====================================================================
        private static void BuildClassroomShell(Transform parent, ClassroomMaterials m)
        {
            Transform arch = new GameObject("Arquitectura_Aula").transform;
            arch.SetParent(parent, false);

            // Floor: Loseta veneciana escolar (thick cutaway slab from Z = -2.6 to Z = +5.8)
            CreateCube("Piso_Base", new Vector3(0f, -1.75f, 1.6f), new Vector3(38.0f, 3.5f, 8.6f), m.floorBase, arch);
            CreateCube("Borde_Corte_Piso", new Vector3(0f, -0.07f, -2.71f), new Vector3(38.0f, 0.16f, 0.05f), m.steelFrame, arch, false);

            // Tile rhythm strips across the floor
            for (int i = -17; i <= 17; i += 2)
            {
                CreateCube($"Loseta_Franja_{i}", new Vector3(i, 0.006f, 1.5f), new Vector3(0.96f, 0.012f, 8.0f), m.floorTileAlt, arch, false);
            }

            // High spacious ceiling slab (interior height = 9.6m) + 6 concrete columns & cross-beams (5 bays)
            CreateCube("Techo_Losa", new Vector3(0f, 11.6f, 1.6f), new Vector3(38.0f, 4.0f, 8.8f), m.ceiling, arch);

            float[] columnXs = { -17.6f, -10.6f, -3.5f, 3.5f, 10.6f, 17.6f };
            for (int i = 0; i < columnXs.Length; i++)
            {
                float cx = columnXs[i];
                CreateCube($"Columna_{i + 1}", new Vector3(cx, 4.8f, 5.42f), new Vector3(0.54f, 9.6f, 0.50f), m.concreteBeam, arch, false);
                CreateCube($"Viga_Techo_{i + 1}", new Vector3(cx, 9.32f, 1.6f), new Vector3(0.46f, 0.56f, 8.4f), m.concreteBeam, arch, false);
            }

            // Left & Right Side Walls (X = ±18.2)
            CreateCube("Pared_Izquierda", new Vector3(-18.3f, 4.8f, 1.6f), new Vector3(1.2f, 15.0f, 8.8f), m.wallUpper, arch);
            CreateCube("Pared_Izquierda_Zocalo", new Vector3(-17.66f, 0.90f, 1.6f), new Vector3(0.10f, 1.80f, 8.2f), m.zocaloBlue, arch, false);

            CreateCube("Pared_Derecha", new Vector3(18.3f, 4.8f, 1.6f), new Vector3(1.2f, 15.0f, 8.8f), m.wallUpper, arch);
            CreateCube("Pared_Derecha_Zocalo", new Vector3(17.66f, 0.90f, 1.6f), new Vector3(0.10f, 1.80f, 8.2f), m.zocaloBlue, arch, false);

            // Invisible ceiling play-plane collider slightly below fluorescent lamps (Y = 8.95m)
            GameObject ceilingCollider = new GameObject("Limite_Techo_Dron");
            ceilingCollider.transform.SetParent(arch, false);
            ceilingCollider.transform.localPosition = new Vector3(0f, 8.95f, 0f);
            BoxCollider ceilCol = ceilingCollider.AddComponent<BoxCollider>();
            ceilCol.size = new Vector3(36f, 0.4f, 2.5f);

            // BACK WALL WITH 3 LARGE REAL WINDOW OPENINGS (Z = +5.65)
            // Windows occupy X = [-2.3, +9.3], Y = [2.4, 6.6] across Bays 3 & 4:
            //   Window 1: [-2.3, +0.5]  (center -0.9, w=2.8)
            //   Window 2: [+1.1, +5.9] -> split around column at +3.5:
            //     Actually place Window 1 in Bay 3 left [-2.6, -0.1] (c=-1.35, w=2.5),
            //     Window 2 in Bay 3 right [+0.3, +2.8] (c=+1.55, w=2.5),
            //     Window 3 in Bay 4 left [+4.3, +6.8] (c=+5.55, w=2.5),
            //     Window 4 in Bay 4 right [+7.2, +9.7] (c=+8.45, w=2.5)
            //   4 bright tall Peruvian classroom windows cleanly framed inside Bays 3 & 4!
            Transform backWall = new GameObject("Pared_Fondo").transform;
            backWall.SetParent(arch, false);

            // Continuous lower zócalo (Peruvian slate-blue wainscot from Y = 0 to Y = 1.80)
            CreateCube("Zocalo_Fondo", new Vector3(0f, 0.90f, 5.65f), new Vector3(36.4f, 1.80f, 0.40f), m.zocaloBlue, backWall, false);
            CreateCube("Zocalo_Moldura", new Vector3(0f, 1.82f, 5.44f), new Vector3(36.4f, 0.09f, 0.09f), m.woodDark, backWall, false);

            // Left solid wall (X = -18.2 to -2.6 -> width 15.6, center -10.4)
            CreateCube("Muro_Izq_Pizarra", new Vector3(-10.4f, 5.7f, 5.65f), new Vector3(15.6f, 7.8f, 0.40f), m.wallUpper, backWall, false);
            // Right solid wall (X = +9.7 to +18.2 -> width 8.5, center +13.95)
            CreateCube("Muro_Der_Mural", new Vector3(13.95f, 5.7f, 5.65f), new Vector3(8.5f, 7.8f, 0.40f), m.wallUpper, backWall, false);

            // Under-window wall strip (X = -2.6 to +9.7 -> width 12.3, center +3.55, Y = 1.80 to 2.50 -> h=0.70, cY=2.15)
            CreateCube("Muro_Bajo_Ventanas", new Vector3(3.55f, 2.15f, 5.65f), new Vector3(12.3f, 0.70f, 0.40f), m.wallUpper, backWall, false);
            // Over-window lintel (X = -2.6 to +9.7 -> width 12.3, center +3.55, Y = 6.70 to 9.60 -> h=2.90, cY=8.15)
            CreateCube("Muro_Sobre_Ventanas", new Vector3(3.55f, 8.15f, 5.65f), new Vector3(12.3f, 2.90f, 0.40f), m.wallUpper, backWall, false);

            // Mullion wall piers between the 4 windows (Y = 2.50 to 6.70 -> h=4.20, cY=4.60)
            CreateCube("Pilar_Ventana_12", new Vector3(0.10f, 4.60f, 5.65f), new Vector3(0.40f, 4.20f, 0.40f), m.wallUpper, backWall, false);
            CreateCube("Pilar_Ventana_23", new Vector3(3.55f, 4.60f, 5.65f), new Vector3(1.50f, 4.20f, 0.40f), m.wallUpper, backWall, false);
            CreateCube("Pilar_Ventana_34", new Vector3(7.00f, 4.60f, 5.65f), new Vector3(0.40f, 4.20f, 0.40f), m.wallUpper, backWall, false);

            // Build 4 tall Peruvian school metal-framed windows + curtains
            BuildSchoolWindow("Ventana_Escolar_1", new Vector3(-1.35f, 4.60f, 5.62f), 2.5f, 4.2f, m, backWall);
            BuildSchoolWindow("Ventana_Escolar_2", new Vector3(1.55f, 4.60f, 5.62f), 2.5f, 4.2f, m, backWall);
            BuildSchoolWindow("Ventana_Escolar_3", new Vector3(5.55f, 4.60f, 5.62f), 2.5f, 4.2f, m, backWall);
            BuildSchoolWindow("Ventana_Escolar_4", new Vector3(8.45f, 4.60f, 5.62f), 2.5f, 4.2f, m, backWall);

            // 5 Suspended Peruvian school fluorescent lamp fixtures centered inside each of the 5 structural bays
            float[] lampXs = { -14.1f, -7.05f, 0.0f, 7.05f, 14.1f };
            for (int i = 0; i < lampXs.Length; i++)
            {
                BuildFluorescentFixture($"Fluorescente_{i + 1}", new Vector3(lampXs[i], 8.95f, 1.4f), m, arch);
            }
        }

        private static void BuildSchoolWindow(string name, Vector3 pos, float width, float height, ClassroomMaterials m, Transform parent)
        {
            Transform win = new GameObject(name).transform;
            win.SetParent(parent, false);
            win.localPosition = pos;

            float t = 0.09f;
            CreateCube("Marco_Arriba", new Vector3(0f, height * 0.5f, 0f), new Vector3(width + t, t, 0.28f), m.steelFrame, win, false);
            CreateCube("Marco_Abajo_Alfeizar", new Vector3(0f, -height * 0.5f, -0.05f), new Vector3(width + 0.24f, 0.14f, 0.42f), m.concreteBeam, win, false);
            CreateCube("Marco_Izq", new Vector3(-width * 0.5f, 0f, 0f), new Vector3(t, height, 0.28f), m.steelFrame, win, false);
            CreateCube("Marco_Der", new Vector3(width * 0.5f, 0f, 0f), new Vector3(t, height, 0.28f), m.steelFrame, win, false);

            // Classic school metal grid mullions (vertical center + upper tragaluz + mid bars)
            CreateCube("Division_Vert", new Vector3(0f, 0f, 0f), new Vector3(0.05f, height, 0.16f), m.steelFrame, win, false);
            CreateCube("Division_Horiz_Tragaluz", new Vector3(0f, height * 0.28f, 0f), new Vector3(width, 0.07f, 0.16f), m.steelFrame, win, false);
            CreateCube("Division_Horiz_Media", new Vector3(0f, -height * 0.08f, 0f), new Vector3(width, 0.05f, 0.16f), m.steelFrame, win, false);

            // Curtain rod + soft curtains
            CreateCube("Barra_Cortina", new Vector3(0f, height * 0.5f + 0.16f, -0.20f), new Vector3(width + 0.36f, 0.05f, 0.05f), m.aluminumTrim, win, false);
            CreateCube("Cortina_Izq", new Vector3(-width * 0.5f + 0.16f, 0.04f, -0.20f), new Vector3(0.32f, height + 0.18f, 0.06f), m.curtainSoft, win, false);
            CreateCube("Cortina_Der", new Vector3(width * 0.5f - 0.16f, 0.04f, -0.20f), new Vector3(0.32f, height + 0.18f, 0.06f), m.curtainSoft, win, false);
        }

        private static void BuildFluorescentFixture(string name, Vector3 pos, ClassroomMaterials m, Transform parent)
        {
            Transform fix = new GameObject(name).transform;
            fix.SetParent(parent, false);
            fix.localPosition = pos;

            CreateCube("Varilla_Izq", new Vector3(-1.1f, 0.34f, 0f), new Vector3(0.04f, 0.68f, 0.04f), m.steelFrame, fix, false);
            CreateCube("Varilla_Der", new Vector3(1.1f, 0.34f, 0f), new Vector3(0.04f, 0.68f, 0.04f), m.steelFrame, fix, false);
            CreateCube("Base_Luminaria", new Vector3(0f, 0.04f, 0f), new Vector3(2.8f, 0.09f, 0.42f), m.aluminumTrim, fix, false);
            CreateCube("Tubo_1", new Vector3(0f, -0.03f, -0.10f), new Vector3(2.64f, 0.05f, 0.05f), m.fluorescentGlow, fix, false);
            CreateCube("Tubo_2", new Vector3(0f, -0.03f, 0.10f), new Vector3(2.64f, 0.05f, 0.05f), m.fluorescentGlow, fix, false);
        }

        private static void BuildClassroomLighting(Transform parent)
        {
            Transform lightsRoot = new GameObject("Iluminacion_Interior").transform;
            lightsRoot.SetParent(parent, false);

            // Soft interior fill lights aligned with the 5 classroom bays
            float[] lightXs = { -14.1f, -7.05f, 0.0f, 7.05f, 14.1f };
            for (int i = 0; i < lightXs.Length; i++)
            {
                GameObject lGo = new GameObject($"Luz_Aula_{i + 1}");
                lGo.transform.SetParent(lightsRoot, false);
                lGo.transform.localPosition = new Vector3(lightXs[i], 7.8f, 1.0f);
                Light pt = lGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.0f, 0.97f, 0.90f);
                pt.intensity = 12f;
                pt.range = 20f;
                pt.shadows = LightShadows.None;
            }
        }

        // =====================================================================
        // 2. AUTHENTIC PERUVIAN CLASSROOM BACK-WALL PROPS (Z = +5.44)
        // =====================================================================
        private static void BuildPeruvianBackWallProps(Transform parent, ClassroomMaterials m)
        {
            Transform props = new GameObject("Decoracion_Pared_Peru").transform;
            props.SetParent(parent, false);

            // A) Classroom Wooden Door with upper transom (tragaluz) in Bay 1 (X = -14.8)
            Transform door = new GameObject("Puerta_Aula").transform;
            door.SetParent(props, false);
            door.localPosition = new Vector3(-14.8f, 0f, 5.42f);
            CreateCube("Marco_Puerta_Izq", new Vector3(-0.92f, 2.35f, 0f), new Vector3(0.14f, 4.7f, 0.18f), m.woodDark, door, false);
            CreateCube("Marco_Puerta_Der", new Vector3(0.92f, 2.35f, 0f), new Vector3(0.14f, 4.7f, 0.18f), m.woodDark, door, false);
            CreateCube("Marco_Puerta_Sup", new Vector3(0f, 4.74f, 0f), new Vector3(1.98f, 0.14f, 0.18f), m.woodDark, door, false);
            CreateCube("Hoja_Puerta", new Vector3(0f, 1.85f, 0.02f), new Vector3(1.70f, 3.7f, 0.09f), m.doorWood, door, false);
            CreateCube("Tragaluz_Puerta", new Vector3(0f, 4.18f, 0.02f), new Vector3(1.70f, 0.86f, 0.06f), m.windowGlass, door, false);
            CreateCube("Manija_Puerta", new Vector3(0.64f, 1.65f, -0.05f), new Vector3(0.16f, 0.07f, 0.09f), m.aluminumTrim, door, false);
            CreateCube("Placa_Aula", new Vector3(0f, 5.10f, -0.02f), new Vector3(0.90f, 0.30f, 0.04f), m.zocaloBlue, door, false);

            // B) Wall Clock & Classroom Rules Poster in Bay 1 right (X = -12.1)
            Transform clock = new GameObject("Reloj_Pared").transform;
            clock.SetParent(props, false);
            clock.localPosition = new Vector3(-12.1f, 5.60f, 5.42f);
            GameObject clockDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            clockDisc.name = "Disco_Reloj";
            clockDisc.transform.SetParent(clock, false);
            clockDisc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            clockDisc.transform.localScale = new Vector3(0.78f, 0.06f, 0.78f);
            clockDisc.GetComponent<MeshRenderer>().sharedMaterial = m.peruWhite;
            Object.DestroyImmediate(clockDisc.GetComponent<Collider>());
            CreateCube("Manecilla_H", new Vector3(0f, 0.11f, -0.05f), new Vector3(0.05f, 0.22f, 0.02f), m.steelFrame, clock, false);
            CreateCube("Manecilla_M", new Vector3(0.10f, 0f, -0.05f), new Vector3(0.22f, 0.04f, 0.02f), m.peruRed, clock, false);

            // "Normas de Convivencia" poster below clock
            CreateCube("Cartel_Normas_Marco", new Vector3(-12.1f, 3.65f, 5.43f), new Vector3(1.45f, 1.75f, 0.04f), m.woodDark, props, false);
            CreateCube("Cartel_Normas_Hoja", new Vector3(-12.1f, 3.65f, 5.40f), new Vector3(1.32f, 1.62f, 0.03f), m.paperYellow, props, false);
            CreateCube("Cartel_Normas_Cabecera", new Vector3(-12.1f, 4.24f, 5.38f), new Vector3(1.16f, 0.24f, 0.02f), m.zocaloBlue, props, false);

            // C) Large Classic Peruvian Dark-Green Blackboard centered cleanly in Bay 2 (X = -7.05)
            Transform board = new GameObject("Pizarra_Escolar").transform;
            board.SetParent(props, false);
            board.localPosition = new Vector3(-7.05f, 3.35f, 5.42f);
            CreateCube("Superficie_Pizarra", Vector3.zero, new Vector3(5.8f, 2.20f, 0.07f), m.boardGreen, board, false);
            CreateCube("Marco_Sup", new Vector3(0f, 1.14f, -0.02f), new Vector3(5.98f, 0.11f, 0.12f), m.aluminumTrim, board, false);
            CreateCube("Marco_Inf_Portatizas", new Vector3(0f, -1.15f, -0.09f), new Vector3(5.98f, 0.12f, 0.26f), m.aluminumTrim, board, false);
            CreateCube("Marco_Izq", new Vector3(-2.95f, 0f, -0.02f), new Vector3(0.11f, 2.38f, 0.12f), m.aluminumTrim, board, false);
            CreateCube("Marco_Der", new Vector3(2.95f, 0f, -0.02f), new Vector3(0.11f, 2.38f, 0.12f), m.aluminumTrim, board, false);
            // Chalk & eraser
            CreateCube("Mota_Borrador", new Vector3(-1.4f, -1.04f, -0.11f), new Vector3(0.28f, 0.10f, 0.12f), m.woodWarm, board, false);
            CreateCube("Tiza_1", new Vector3(-0.85f, -1.06f, -0.11f), new Vector3(0.16f, 0.045f, 0.045f), m.peruWhite, board, false);
            CreateCube("Tiza_2", new Vector3(-0.58f, -1.06f, -0.11f), new Vector3(0.14f, 0.045f, 0.045f), m.paperYellow, board, false);

            // D) Peruvian Flag & National Shield Emblem centered above the blackboard
            Transform emblem = new GameObject("Simbolos_Patrios_Peru").transform;
            emblem.SetParent(props, false);
            emblem.localPosition = new Vector3(-7.05f, 5.65f, 5.42f);
            CreateCube("Bandera_Rojo_Izq", new Vector3(-0.62f, 0f, 0f), new Vector3(0.62f, 0.94f, 0.05f), m.peruRed, emblem, false);
            CreateCube("Bandera_Blanco_Centro", new Vector3(0f, 0f, 0f), new Vector3(0.62f, 0.94f, 0.05f), m.peruWhite, emblem, false);
            CreateCube("Bandera_Rojo_Der", new Vector3(0.62f, 0f, 0f), new Vector3(0.62f, 0.94f, 0.05f), m.peruRed, emblem, false);
            CreateCube("Escudo_Centro", new Vector3(0f, 0f, -0.03f), new Vector3(0.28f, 0.36f, 0.035f), m.peruGold, emblem, false);
            CreateCube("Marco_Bandera", new Vector3(0f, 0f, 0.025f), new Vector3(2.02f, 1.08f, 0.035f), m.woodDark, emblem, false);

            // E) Large Classic Peruvian "Periódico Mural" cleanly centered in Bay 5 (X = +14.6, unobstructed right of the shelf!)
            Transform mural = new GameObject("Periodico_Mural_Peru").transform;
            mural.SetParent(props, false);
            mural.localPosition = new Vector3(14.5f, 3.85f, 5.42f);
            CreateCube("Marco_Mural", new Vector3(0f, 0f, 0.025f), new Vector3(4.2f, 2.50f, 0.08f), m.woodDark, mural, false);
            CreateCube("Fondo_Corcho", Vector3.zero, new Vector3(3.98f, 2.28f, 0.07f), m.corkBoard, mural, false);
            CreateCube("Cabecera_Mural_Roja", new Vector3(0f, 0.88f, -0.045f), new Vector3(3.5f, 0.30f, 0.035f), m.peruRed, mural, false);
            CreateCube("Papelote_1", new Vector3(-1.25f, 0.12f, -0.045f), new Vector3(0.96f, 0.88f, 0.03f), m.paperYellow, mural, false);
            CreateCube("Papelote_2", new Vector3(-0.04f, 0.16f, -0.045f), new Vector3(1.06f, 0.82f, 0.03f), m.peruWhite, mural, false);
            CreateCube("Papelote_3", new Vector3(1.22f, 0.10f, -0.045f), new Vector3(0.96f, 0.92f, 0.03f), m.paperGreen, mural, false);
            CreateCube("Papelote_4", new Vector3(-0.68f, -0.70f, -0.045f), new Vector3(1.18f, 0.46f, 0.03f), m.paperBlue, mural, false);
            CreateCube("Papelote_5", new Vector3(0.68f, -0.70f, -0.045f), new Vector3(1.14f, 0.46f, 0.03f), m.paperYellow, mural, false);
        }

        private static void BuildBackgroundDesks(Transform parent, ClassroomMaterials m)
        {
            // Two neat depth rows behind the playable plane (Z = +2.4 and Z = +4.1) for rich spacious classroom depth
            Transform bg = new GameObject("Mobiliario_Fondo").transform;
            bg.SetParent(parent, false);

            // Teacher's desk near the blackboard (X = -8.2, Z = +3.3)
            Transform teacher = new GameObject("Escritorio_Docente_Fondo").transform;
            teacher.SetParent(bg, false);
            teacher.localPosition = new Vector3(-8.2f, 0f, 3.3f);
            CreateCube("Tablero", new Vector3(0f, 0.96f, 0f), new Vector3(2.2f, 0.09f, 1.0f), m.woodDark, teacher, false);
            CreateCube("Cajonera", new Vector3(0.68f, 0.46f, 0f), new Vector3(0.68f, 0.92f, 0.92f), m.woodWarm, teacher, false);
            CreateCube("Pata_Izq", new Vector3(-0.98f, 0.46f, 0f), new Vector3(0.09f, 0.92f, 0.92f), m.steelFrame, teacher, false);
            CreateCube("Libro_Docente_1", new Vector3(-0.40f, 1.04f, 0.05f), new Vector3(0.46f, 0.08f, 0.34f), m.bookBlue, teacher, false);
            CreateCube("Libro_Docente_2", new Vector3(-0.36f, 1.12f, 0.04f), new Vector3(0.40f, 0.07f, 0.30f), m.bookRed, teacher, false);

            // Back row of classic Peruvian bipersonal student desks (Z = +4.05)
            float[] backRowXs = { -3.4f, 0.6f, 4.6f, 8.6f };
            for (int i = 0; i < backRowXs.Length; i++)
            {
                BuildMiniStudentDesk($"Carpeta_FilaAtras_{i + 1}", new Vector3(backRowXs[i], 0f, 4.05f), m, bg);
            }

            // Mid row of student desks (Z = +2.25)
            float[] midRowXs = { -2.2f, 5.8f };
            for (int i = 0; i < midRowXs.Length; i++)
            {
                BuildMiniStudentDesk($"Carpeta_FilaMedia_{i + 1}", new Vector3(midRowXs[i], 0f, 2.25f), m, bg);
            }
        }

        private static void BuildMiniStudentDesk(string name, Vector3 pos, ClassroomMaterials m, Transform parent)
        {
            Transform desk = new GameObject(name).transform;
            desk.SetParent(parent, false);
            desk.localPosition = pos;

            CreateCube("Tablero", new Vector3(0f, 0.88f, 0f), new Vector3(1.85f, 0.08f, 0.78f), m.woodWarm, desk, false);
            CreateCube("Bandeja_Libros", new Vector3(0f, 0.66f, 0f), new Vector3(1.66f, 0.045f, 0.62f), m.steelFrame, desk, false);
            CreateCube("Pata_FL", new Vector3(-0.82f, 0.43f, -0.30f), new Vector3(0.065f, 0.86f, 0.065f), m.steelFrame, desk, false);
            CreateCube("Pata_FR", new Vector3(0.82f, 0.43f, -0.30f), new Vector3(0.065f, 0.86f, 0.065f), m.steelFrame, desk, false);
            CreateCube("Pata_BL", new Vector3(-0.82f, 0.43f, 0.30f), new Vector3(0.065f, 0.86f, 0.065f), m.steelFrame, desk, false);
            CreateCube("Pata_BR", new Vector3(0.82f, 0.43f, 0.30f), new Vector3(0.065f, 0.86f, 0.065f), m.steelFrame, desk, false);
            CreateCube("Silla_Asiento", new Vector3(0f, 0.48f, 0.54f), new Vector3(1.52f, 0.065f, 0.46f), m.woodWarm, desk, false);
            CreateCube("Silla_Respaldo", new Vector3(0f, 0.86f, 0.74f), new Vector3(1.52f, 0.28f, 0.055f), m.woodWarm, desk, false);
        }

        private static void BuildExteriorCourtyardBackdrop(Transform parent, ClassroomMaterials m)
        {
            // Bright Peruvian school courtyard visible through all 4 big windows (Z = +12 to +20)
            Transform ext = new GameObject("Exterior_Patio_Escolar").transform;
            ext.SetParent(parent, false);

            CreateCube("Patio_Suelo", new Vector3(3.5f, 0.2f, 15.0f), new Vector3(28f, 0.4f, 18f), m.concreteBeam, ext, false);
            CreateCube("Pabellon_Opuesto_Base", new Vector3(3.6f, 3.0f, 20.5f), new Vector3(26f, 5.2f, 1.4f), m.wallUpper, ext, false);
            CreateCube("Pabellon_Opuesto_Zocalo", new Vector3(3.6f, 1.1f, 19.7f), new Vector3(26f, 1.6f, 0.2f), m.zocaloBlue, ext, false);
            CreateCube("Pabellon_Techo", new Vector3(3.6f, 5.8f, 20.3f), new Vector3(26.8f, 0.42f, 2.0f), m.peruRed, ext, false);

            // Three courtyard trees visible across the 4 windows
            float[] treeXs = { -1.6f, 3.5f, 8.8f };
            for (int i = 0; i < treeXs.Length; i++)
            {
                float tx = treeXs[i];
                CreateCube($"Arbol_{i + 1}_Tronco", new Vector3(tx, 2.1f, 13.5f + (i % 2) * 1.2f), new Vector3(0.42f, 3.6f, 0.42f), m.woodDark, ext, false);
                CreateCube($"Arbol_{i + 1}_Copa", new Vector3(tx, 4.3f, 13.5f + (i % 2) * 1.2f), new Vector3(2.6f, 2.3f, 2.4f), i % 2 == 0 ? m.binGreen : m.paperGreen, ext, false);
            }
        }

        // =====================================================================
        // 3. PLAYABLE PLANE (Z = 0) STATIONS: BIN, DESK, SHELF
        // =====================================================================
        private static TrashBinZone BuildTrashBin(Vector3 position, ClassroomMaterials m, Transform parent, out Transform waypointAnchor)
        {
            GameObject binRoot = new GameObject("Tacho_Basura_Aula");
            binRoot.transform.SetParent(parent, false);
            binRoot.transform.position = position;

            // Floor marking pad beneath the bin
            CreateCube("Pad_Tacho", new Vector3(0f, 0.015f, 0f), new Vector3(3.1f, 0.03f, 2.2f), m.zonePad, binRoot.transform, false);

            // Hollow open-top classroom recycling bin (scaled naturally to the spacious room & compact drone)
            CreateCube("Bin_Bottom", new Vector3(0f, 0.10f, 0f), new Vector3(2.4f, 0.20f, 1.9f), m.binDark, binRoot.transform);
            CreateCube("Bin_Wall_Left", new Vector3(-1.12f, 0.78f, 0f), new Vector3(0.16f, 1.36f, 1.9f), m.binGreen, binRoot.transform);
            CreateCube("Bin_Wall_Right", new Vector3(1.12f, 0.78f, 0f), new Vector3(0.16f, 1.36f, 1.9f), m.binGreen, binRoot.transform);
            CreateCube("Bin_Wall_Back", new Vector3(0f, 0.78f, 0.87f), new Vector3(2.08f, 1.36f, 0.16f), m.binGreen, binRoot.transform);
            CreateCube("Bin_Wall_FrontLip", new Vector3(0f, 0.38f, -0.87f), new Vector3(2.08f, 0.56f, 0.16f), m.binGreen, binRoot.transform);

            // Recycling stripe on front lip
            CreateCube("Bin_Stripe_Front", new Vector3(0f, 0.38f, -0.96f), new Vector3(1.05f, 0.20f, 0.03f), m.peruWhite, binRoot.transform, false);

            // Glowing top rim indicator
            GameObject indicatorGo = CreateCube("Bin_Indicator", new Vector3(0f, 1.54f, 0.87f), new Vector3(2.24f, 0.14f, 0.22f), m.binIndicator, binRoot.transform, false);

            // Waypoint anchor above bin opening
            GameObject anchorGo = new GameObject("Bin_WaypointAnchor");
            anchorGo.transform.SetParent(binRoot.transform, false);
            anchorGo.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            waypointAnchor = anchorGo.transform;

            // Trigger zone inside the bin cavity
            GameObject zoneGo = new GameObject("DepositZone");
            zoneGo.transform.SetParent(binRoot.transform, false);
            zoneGo.transform.localPosition = new Vector3(0f, 0.78f, 0f);
            BoxCollider triggerCol = zoneGo.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.size = new Vector3(2.0f, 1.25f, 1.6f);

            TrashBinZone binZone = zoneGo.AddComponent<TrashBinZone>();
            SerializedObject zoneSo = new SerializedObject(binZone);
            zoneSo.FindProperty("indicatorRenderer").objectReferenceValue = indicatorGo.GetComponent<Renderer>();
            zoneSo.ApplyModifiedPropertiesWithoutUndo();

            return binZone;
        }

        private static void BuildPlayableSchoolDesk(Vector3 position, ClassroomMaterials m, Transform parent)
        {
            // Authentic Peruvian school desk on Z = 0 with solid tabletop at Y = 1.15m
            GameObject deskRoot = new GameObject("Mesa_Escolar_Tutorial");
            deskRoot.transform.SetParent(parent, false);
            deskRoot.transform.position = position;

            CreateCube("Pad_Mesa", new Vector3(0f, 0.012f, 0f), new Vector3(3.1f, 0.024f, 1.8f), m.zonePad, deskRoot.transform, false);

            // Solid tabletop (top surface at Y = 1.15m)
            CreateCube("Mesa_Tablero", new Vector3(0f, 1.09f, 0f), new Vector3(2.5f, 0.12f, 1.15f), m.woodWarm, deskRoot.transform, true);
            CreateCube("Mesa_Bandeja", new Vector3(0f, 0.82f, 0f), new Vector3(2.16f, 0.06f, 0.88f), m.steelFrame, deskRoot.transform, false);

            // Four tubular steel legs
            CreateCube("Pata_FL", new Vector3(-1.12f, 0.52f, -0.46f), new Vector3(0.09f, 1.04f, 0.09f), m.steelFrame, deskRoot.transform, false);
            CreateCube("Pata_FR", new Vector3(1.12f, 0.52f, -0.46f), new Vector3(0.09f, 1.04f, 0.09f), m.steelFrame, deskRoot.transform, false);
            CreateCube("Pata_BL", new Vector3(-1.12f, 0.52f, 0.46f), new Vector3(0.09f, 1.04f, 0.09f), m.steelFrame, deskRoot.transform, false);
            CreateCube("Pata_BR", new Vector3(1.12f, 0.52f, 0.46f), new Vector3(0.09f, 1.04f, 0.09f), m.steelFrame, deskRoot.transform, false);

            // Decorative notebook on far-left of desk
            CreateCube("Cuaderno_Decorativo", new Vector3(-0.86f, 1.175f, 0.12f), new Vector3(0.44f, 0.05f, 0.34f), m.bookBlue, deskRoot.transform, false);

            // Companion school chair tucked cleanly behind at Z = +0.84
            Transform chair = new GameObject("Silla_Escolar").transform;
            chair.SetParent(deskRoot.transform, false);
            chair.localPosition = new Vector3(0f, 0f, 0.84f);
            CreateCube("Asiento", new Vector3(0f, 0.62f, 0f), new Vector3(0.84f, 0.07f, 0.64f), m.woodWarm, chair, false);
            CreateCube("Respaldo", new Vector3(0f, 1.08f, 0.28f), new Vector3(0.84f, 0.34f, 0.06f), m.woodWarm, chair, false);
            CreateCube("Pata_Silla_L", new Vector3(-0.37f, 0.52f, 0.28f), new Vector3(0.06f, 1.04f, 0.06f), m.steelFrame, chair, false);
            CreateCube("Pata_Silla_R", new Vector3(0.37f, 0.52f, 0.28f), new Vector3(0.06f, 1.04f, 0.06f), m.steelFrame, chair, false);
            CreateCube("Pata_Silla_FL", new Vector3(-0.37f, 0.30f, -0.26f), new Vector3(0.06f, 0.60f, 0.06f), m.steelFrame, chair, false);
            CreateCube("Pata_Silla_FR", new Vector3(0.37f, 0.30f, -0.26f), new Vector3(0.06f, 0.60f, 0.06f), m.steelFrame, chair, false);
        }

        private static void BuildPlayableClassroomShelf(Vector3 position, ClassroomMaterials m, Transform parent)
        {
            // Tall Peruvian classroom bookcase / estante on Z = 0 with top shelf at Y = 3.80m (5.1m headroom above!)
            GameObject shelfRoot = new GameObject("Estante_Escolar_Tutorial");
            shelfRoot.transform.SetParent(parent, false);
            shelfRoot.transform.position = position;

            CreateCube("Pad_Estante", new Vector3(0f, 0.012f, 0f), new Vector3(3.4f, 0.024f, 1.9f), m.zonePad, shelfRoot.transform, false);

            // Frame (height 3.74m)
            CreateCube("Estante_Lateral_Izq", new Vector3(-1.36f, 1.87f, 0f), new Vector3(0.13f, 3.74f, 1.20f), m.woodDark, shelfRoot.transform, true);
            CreateCube("Estante_Lateral_Der", new Vector3(1.36f, 1.87f, 0f), new Vector3(0.13f, 3.74f, 1.20f), m.woodDark, shelfRoot.transform, true);
            CreateCube("Estante_Fondo", new Vector3(0f, 1.87f, 0.56f), new Vector3(2.85f, 3.74f, 0.09f), m.woodDark, shelfRoot.transform, false);

            // 4 interior shelves + Top Platform at Y = 3.74 (top surface = 3.80m!)
            CreateCube("Repisa_Base", new Vector3(0f, 0.11f, 0f), new Vector3(2.60f, 0.22f, 1.14f), m.woodWarm, shelfRoot.transform, true);
            CreateCube("Repisa_1", new Vector3(0f, 0.98f, 0f), new Vector3(2.60f, 0.09f, 1.12f), m.woodWarm, shelfRoot.transform, false);
            CreateCube("Repisa_2", new Vector3(0f, 1.90f, 0f), new Vector3(2.60f, 0.09f, 1.12f), m.woodWarm, shelfRoot.transform, false);
            CreateCube("Repisa_3", new Vector3(0f, 2.82f, 0f), new Vector3(2.60f, 0.09f, 1.12f), m.woodWarm, shelfRoot.transform, false);
            CreateCube("Repisa_Superior", new Vector3(0f, 3.74f, 0f), new Vector3(2.90f, 0.12f, 1.28f), m.woodWarm, shelfRoot.transform, true);

            // Books & classroom binders on lower shelves
            BuildBookRow(shelfRoot.transform, 1.03f, m);
            BuildBookRow(shelfRoot.transform, 1.95f, m);
            BuildBindersRow(shelfRoot.transform, 2.87f, m);

            // Small decorative book stack on far-right edge of top shelf
            CreateCube("Libro_Tope_1", new Vector3(1.02f, 3.84f, 0.18f), new Vector3(0.46f, 0.08f, 0.34f), m.bookTeal, shelfRoot.transform, false);
            CreateCube("Libro_Tope_2", new Vector3(1.04f, 3.92f, 0.16f), new Vector3(0.38f, 0.07f, 0.30f), m.bookRed, shelfRoot.transform, false);
        }

        private static void BuildBookRow(Transform shelfParent, float shelfTopY, ClassroomMaterials m)
        {
            Material[] palette = { m.bookBlue, m.bookRed, m.bookTeal, m.paperYellow, m.bookBlue, m.bookRed };
            float startX = -1.04f;
            for (int i = 0; i < palette.Length; i++)
            {
                float h = 0.50f + (i % 3) * 0.09f;
                CreateCube(
                    $"Libro_{shelfTopY:F1}_{i}",
                    new Vector3(startX + i * 0.23f, shelfTopY + h * 0.5f, 0.14f),
                    new Vector3(0.17f, h, 0.48f),
                    palette[i],
                    shelfParent,
                    false
                );
            }
            CreateCube($"Caja_Material_{shelfTopY:F1}", new Vector3(0.78f, shelfTopY + 0.27f, 0.10f), new Vector3(0.74f, 0.54f, 0.64f), m.curtainSoft, shelfParent, false);
        }

        private static void BuildBindersRow(Transform shelfParent, float shelfTopY, ClassroomMaterials m)
        {
            CreateCube("Archivador_1", new Vector3(-0.94f, shelfTopY + 0.32f, 0.12f), new Vector3(0.25f, 0.64f, 0.56f), m.bookBlue, shelfParent, false);
            CreateCube("Archivador_2", new Vector3(-0.62f, shelfTopY + 0.32f, 0.12f), new Vector3(0.25f, 0.64f, 0.56f), m.bookRed, shelfParent, false);
            CreateCube("Archivador_3", new Vector3(-0.30f, shelfTopY + 0.32f, 0.12f), new Vector3(0.25f, 0.64f, 0.56f), m.bookTeal, shelfParent, false);
            CreateCube("Pila_Cuadernos", new Vector3(0.60f, shelfTopY + 0.20f, 0.10f), new Vector3(0.84f, 0.40f, 0.56f), m.paperYellow, shelfParent, false);
        }

        // =====================================================================
        // 4. COMPACT DRONE, TRASH ITEMS & WAYPOINT MARKER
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

        private static GrabbableObject BuildDeskTrashBottle(string name, Vector3 position, Material matBody, Material matHandle, Transform parent)
        {
            // Proportionally sized Bottle / Beverage Container on the school desk
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "Body_Botella";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            body.transform.localScale = new Vector3(0.42f, 0.28f, 0.42f);
            body.GetComponent<MeshRenderer>().sharedMaterial = matBody;
            Object.DestroyImmediate(body.GetComponent<Collider>());

            GameObject neck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            neck.name = "Cuello_Botella";
            neck.transform.SetParent(root.transform, false);
            neck.transform.localPosition = new Vector3(0f, 0.61f, 0f);
            neck.transform.localScale = new Vector3(0.22f, 0.06f, 0.22f);
            neck.GetComponent<MeshRenderer>().sharedMaterial = matHandle;
            Object.DestroyImmediate(neck.GetComponent<Collider>());

            return FinalizeGrabbable(root, body.GetComponent<Renderer>(), "Botella (Mesa)", new Vector3(0f, 0.33f, 0f), new Vector3(0.48f, 0.66f, 0.48f), new Vector3(0f, 0.63f, 0f), new Color(0.18f, 0.64f, 0.90f), 1.1f);
        }

        private static GrabbableObject BuildShelfTrashCarton(string name, Vector3 position, Material matBody, Material matHandle, Transform parent)
        {
            // Proportionally sized Crushed Carton / Waste Box on the classroom shelf
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = position;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body_Caja";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.29f, 0f);
            body.transform.localScale = new Vector3(0.64f, 0.58f, 0.56f);
            body.GetComponent<MeshRenderer>().sharedMaterial = matBody;
            Object.DestroyImmediate(body.GetComponent<Collider>());

            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            handle.name = "GrabHandle";
            handle.transform.SetParent(root.transform, false);
            handle.transform.localPosition = new Vector3(0f, 0.63f, 0f);
            handle.transform.localScale = new Vector3(0.24f, 0.06f, 0.24f);
            handle.GetComponent<MeshRenderer>().sharedMaterial = matHandle;
            Object.DestroyImmediate(handle.GetComponent<Collider>());

            return FinalizeGrabbable(root, body.GetComponent<Renderer>(), "Residuo (Estante)", new Vector3(0f, 0.33f, 0f), new Vector3(0.64f, 0.66f, 0.56f), new Vector3(0f, 0.65f, 0f), new Color(0.82f, 0.48f, 0.18f), 1.3f);
        }

        private static GrabbableObject FinalizeGrabbable(
            GameObject root,
            Renderer mainRenderer,
            string cargoName,
            Vector3 colCenter,
            Vector3 colSize,
            Vector3 attachLocalPos,
            Color normalColor,
            float mass)
        {
            GameObject attachPoint = new GameObject("AttachPoint");
            attachPoint.transform.SetParent(root.transform, false);
            attachPoint.transform.localPosition = attachLocalPos;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = colCenter;
            col.size = colSize;

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.6f;
            rb.angularDamping = 1.2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY;

            GrabbableObject grabbable = root.AddComponent<GrabbableObject>();
            SerializedObject gSo = new SerializedObject(grabbable);
            gSo.FindProperty("cargoName").stringValue = cargoName;
            gSo.FindProperty("mass").floatValue = mass;
            gSo.FindProperty("attachPoint").objectReferenceValue = attachPoint.transform;
            gSo.FindProperty("mainRenderer").objectReferenceValue = mainRenderer;
            gSo.FindProperty("normalColor").colorValue = normalColor;
            gSo.FindProperty("fallThresholdY").floatValue = -5f;
            gSo.ApplyModifiedPropertiesWithoutUndo();

            return grabbable;
        }

        private static GameObject BuildWaypointMarker(Material markerMat)
        {
            GameObject markerRoot = new GameObject("Tutorial_WaypointMarker");
            markerRoot.transform.position = new Vector3(2.8f, 2.35f, 0f);

            GameObject diamond = GameObject.CreatePrimitive(PrimitiveType.Cube);
            diamond.name = "Beacon_Diamond";
            diamond.transform.SetParent(markerRoot.transform, false);
            diamond.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
            diamond.transform.localScale = new Vector3(0.32f, 0.32f, 0.32f);
            diamond.GetComponent<MeshRenderer>().sharedMaterial = markerMat;
            Object.DestroyImmediate(diamond.GetComponent<Collider>());

            return markerRoot;
        }

        private static void ConfigureSideviewCamera(Transform droneTarget)
        {
            Camera mainCam = Camera.main;
            if (mainCam == null) return;

            GameObject camObj = mainCam.gameObject;
            DynamicCameraDirector oldDirector = camObj.GetComponent<DynamicCameraDirector>();
            if (oldDirector != null) Object.DestroyImmediate(oldDirector);

            mainCam.fieldOfView = 42f;
            mainCam.clearFlags = CameraClearFlags.Skybox;

            camObj.transform.position = new Vector3(-4.2f, 4.4f, -9.2f);
            camObj.transform.rotation = Quaternion.Euler(3.5f, 0f, 0f);

            Camera25D cam25D = camObj.GetComponent<Camera25D>();
            if (cam25D == null) cam25D = camObj.AddComponent<Camera25D>();

            SerializedObject camSo = new SerializedObject(cam25D);
            camSo.FindProperty("target").objectReferenceValue = droneTarget;
            camSo.FindProperty("followTarget").boolValue = true;
            camSo.FindProperty("offset").vector3Value = new Vector3(0f, 0.8f, -9.2f);
            camSo.FindProperty("tiltAngle").floatValue = 3.5f;
            camSo.FindProperty("smoothTime").floatValue = 0.20f;
            camSo.FindProperty("lockZDepth").boolValue = true;
            camSo.FindProperty("enableLookAhead").boolValue = true;
            camSo.FindProperty("lookAheadDistance").floatValue = 1.0f;
            camSo.FindProperty("enableBounds").boolValue = true;
            camSo.FindProperty("minBounds").vector2Value = new Vector2(-7.6f, 3.0f);
            camSo.FindProperty("maxBounds").vector2Value = new Vector2(7.6f, 6.2f);
            camSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // =====================================================================
        // 5. HUD, INTERACTIVE TUTORIAL CARD & VICTORY POPUP
        // =====================================================================
        private static void BuildLevelHudAndTutorialUI(
            TrashBinZone binZone,
            LevelSessionController sessionCtrl,
            DroneController droneCtrl,
            DroneHook droneHook,
            GrabbableObject deskTrash,
            GrabbableObject shelfTrash,
            Transform binAnchor,
            Transform waypointMarker,
            Renderer waypointRenderer,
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
            ClassroomTutorialController tutorialCtrl = canvasGo.AddComponent<ClassroomTutorialController>();

            // Top-Left Level Identity Badge
            GameObject levelBadge = CreateUIObject("Badge_LevelInfo", canvasGo.transform);
            RectTransform badgeRt = levelBadge.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0f, 1f);
            badgeRt.anchorMax = new Vector2(0f, 1f);
            badgeRt.pivot = new Vector2(0f, 1f);
            badgeRt.anchoredPosition = new Vector2(28f, -24f);
            badgeRt.sizeDelta = new Vector2(460f, 64f);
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
                "NIVEL 1.1  •  EL AULA DE CLASES",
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

            TextMeshProUGUI objTmp = CreateLabel(
                "Text_Objective",
                objPill.transform,
                boldFont,
                "OBJETIVO: MUEVE LA BASURA AL TACHO (0 / 2)",
                22f,
                SlateTextColor,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(20f, 4f),
                new Vector2(-20f, -4f)
            );

            // Bottom-Center Interactive Tutorial Guide Card
            GameObject tutPanel = CreateUIObject("Panel_TutorialGuide", canvasGo.transform);
            RectTransform tutRt = tutPanel.GetComponent<RectTransform>();
            tutRt.anchorMin = new Vector2(0.5f, 0f);
            tutRt.anchorMax = new Vector2(0.5f, 0f);
            tutRt.pivot = new Vector2(0.5f, 0f);
            tutRt.anchoredPosition = new Vector2(0f, 24f);
            tutRt.sizeDelta = new Vector2(880f, 132f);
            Image tutBg = tutPanel.AddComponent<Image>();
            if (frostedDarkSprite != null)
            {
                tutBg.sprite = frostedDarkSprite;
                tutBg.type = Image.Type.Sliced;
            }
            else
            {
                tutBg.color = new Color(0.05f, 0.11f, 0.16f, 0.88f);
            }
            tutBg.raycastTarget = false;

            // Left colored accent bar
            GameObject accentGo = CreateUIObject("AccentBar", tutPanel.transform);
            RectTransform accentRt = accentGo.GetComponent<RectTransform>();
            accentRt.anchorMin = new Vector2(0f, 0f);
            accentRt.anchorMax = new Vector2(0f, 1f);
            accentRt.pivot = new Vector2(0f, 0.5f);
            accentRt.offsetMin = new Vector2(14f, 16f);
            accentRt.offsetMax = new Vector2(24f, -16f);
            Image accentImg = accentGo.AddComponent<Image>();
            accentImg.color = new Color(0.16f, 0.82f, 0.96f, 1f);
            accentImg.raycastTarget = false;

            TextMeshProUGUI stepBadgeTmp = CreateLabel(
                "Text_StepBadge",
                tutPanel.transform,
                boldFont,
                "TUTORIAL  1 / 4",
                17f,
                new Color(0.16f, 0.82f, 0.96f, 1f),
                TextAlignmentOptions.Left,
                new Vector2(0f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(40f, -38f),
                new Vector2(0f, -14f)
            );

            TextMeshProUGUI tutTitleTmp = CreateLabel(
                "Text_TutorialTitle",
                tutPanel.transform,
                boldFont,
                "CONTROL DE VUELO (2.5D)",
                23f,
                Color.white,
                TextAlignmentOptions.Left,
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(40f, -68f),
                new Vector2(-28f, -38f)
            );

            TextMeshProUGUI tutBodyTmp = CreateLabel(
                "Text_TutorialBody",
                tutPanel.transform,
                regularFont,
                "Usa <b>[W A S D]</b> para volar por el aula. Acércate a la <b>mesa escolar</b> a la derecha.",
                20f,
                new Color(0.86f, 0.94f, 0.98f, 1f),
                TextAlignmentOptions.Left,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                new Vector2(40f, 12f),
                new Vector2(-28f, -68f)
            );

            // Wire ClassroomTutorialController
            SerializedObject tutSo = new SerializedObject(tutorialCtrl);
            tutSo.FindProperty("droneController").objectReferenceValue = droneCtrl;
            tutSo.FindProperty("droneHook").objectReferenceValue = droneHook;
            tutSo.FindProperty("trashBin").objectReferenceValue = binZone;
            tutSo.FindProperty("deskTrash").objectReferenceValue = deskTrash;
            tutSo.FindProperty("shelfTrash").objectReferenceValue = shelfTrash;
            tutSo.FindProperty("binWaypointAnchor").objectReferenceValue = binAnchor;
            tutSo.FindProperty("tutorialPanel").objectReferenceValue = tutPanel;
            tutSo.FindProperty("stepBadgeText").objectReferenceValue = stepBadgeTmp;
            tutSo.FindProperty("titleText").objectReferenceValue = tutTitleTmp;
            tutSo.FindProperty("instructionText").objectReferenceValue = tutBodyTmp;
            tutSo.FindProperty("accentBarImage").objectReferenceValue = accentImg;
            tutSo.FindProperty("waypointMarker").objectReferenceValue = waypointMarker;
            tutSo.FindProperty("waypointRenderer").objectReferenceValue = waypointRenderer;
            tutSo.FindProperty("markerHeightOffset").floatValue = 1.25f;
            tutSo.FindProperty("moveDistanceToAdvance").floatValue = 3.2f;
            tutSo.FindProperty("nearDeskDistance").floatValue = 4.2f;
            tutSo.ApplyModifiedPropertiesWithoutUndo();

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
                "¡Has limpiado el aula depositando ambos residuos en el tacho!",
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

        // =====================================================================
        // 6. MATERIALS & UTILITY HELPERS
        // =====================================================================
        private static ClassroomMaterials CreateClassroomMaterials()
        {
            ClassroomMaterials m = new ClassroomMaterials
            {
                floorBase = GetOrCreateMaterial("M_Aula_FloorBase", new Color(0.76f, 0.74f, 0.68f), 0.35f),
                floorTileAlt = GetOrCreateMaterial("M_Aula_FloorTileAlt", new Color(0.70f, 0.68f, 0.62f), 0.38f),
                wallUpper = GetOrCreateMaterial("M_Aula_WallIvory", new Color(0.92f, 0.90f, 0.84f), 0.12f),
                zocaloBlue = GetOrCreateMaterial("M_Aula_ZocaloBlue", new Color(0.30f, 0.44f, 0.53f), 0.35f),
                concreteBeam = GetOrCreateMaterial("M_Aula_Concrete", new Color(0.74f, 0.75f, 0.76f), 0.15f),
                ceiling = GetOrCreateMaterial("M_Aula_Ceiling", new Color(0.88f, 0.89f, 0.90f), 0.10f),
                fluorescentGlow = GetOrCreateEmissiveMaterial("M_Aula_Fluorescent", new Color(0.96f, 0.99f, 1.0f), new Color(0.95f, 0.98f, 1.0f) * 1.4f, 0.9f),
                woodWarm = GetOrCreateMaterial("M_Aula_WoodWarm", new Color(0.72f, 0.52f, 0.30f), 0.32f),
                woodDark = GetOrCreateMaterial("M_Aula_WoodDark", new Color(0.45f, 0.30f, 0.18f), 0.28f),
                steelFrame = GetOrCreateMaterial("M_Aula_SteelFrame", new Color(0.26f, 0.30f, 0.34f), 0.55f),
                boardGreen = GetOrCreateMaterial("M_Aula_Blackboard", new Color(0.11f, 0.28f, 0.20f), 0.25f),
                aluminumTrim = GetOrCreateMaterial("M_Aula_Aluminum", new Color(0.74f, 0.77f, 0.80f), 0.75f),
                windowGlass = GetOrCreateMaterial("M_Aula_Glass", new Color(0.68f, 0.86f, 0.95f), 0.90f),
                curtainSoft = GetOrCreateMaterial("M_Aula_Curtain", new Color(0.76f, 0.85f, 0.90f), 0.12f),
                doorWood = GetOrCreateMaterial("M_Aula_DoorWood", new Color(0.56f, 0.36f, 0.20f), 0.30f),
                peruRed = GetOrCreateMaterial("M_Aula_PeruRed", new Color(0.80f, 0.14f, 0.16f), 0.20f),
                peruWhite = GetOrCreateMaterial("M_Aula_PeruWhite", new Color(0.96f, 0.96f, 0.96f), 0.20f),
                peruGold = GetOrCreateMaterial("M_Aula_PeruGold", new Color(0.92f, 0.74f, 0.18f), 0.65f),
                corkBoard = GetOrCreateMaterial("M_Aula_Cork", new Color(0.66f, 0.49f, 0.32f), 0.15f),
                paperYellow = GetOrCreateMaterial("M_Aula_PaperYellow", new Color(0.98f, 0.88f, 0.42f), 0.15f),
                paperBlue = GetOrCreateMaterial("M_Aula_PaperBlue", new Color(0.46f, 0.76f, 0.94f), 0.15f),
                paperGreen = GetOrCreateMaterial("M_Aula_PaperGreen", new Color(0.48f, 0.84f, 0.56f), 0.15f),
                bookRed = GetOrCreateMaterial("M_Aula_BookRed", new Color(0.76f, 0.24f, 0.24f), 0.25f),
                bookBlue = GetOrCreateMaterial("M_Aula_BookBlue", new Color(0.22f, 0.44f, 0.74f), 0.25f),
                bookTeal = GetOrCreateMaterial("M_Aula_BookTeal", new Color(0.18f, 0.58f, 0.56f), 0.25f),
                binGreen = GetOrCreateMaterial("M_Aula_BinGreen", new Color(0.12f, 0.58f, 0.34f), 0.45f),
                binDark = GetOrCreateMaterial("M_Aula_BinDark", new Color(0.08f, 0.34f, 0.20f), 0.30f),
                binIndicator = GetOrCreateMaterial("M_Aula_BinIndicator", new Color(0.96f, 0.74f, 0.16f), 0.75f),
                zonePad = GetOrCreateMaterial("M_Aula_ZonePad", new Color(0.56f, 0.60f, 0.62f), 0.25f),
                trashBottle = GetOrCreateMaterial("M_Aula_TrashBottle", new Color(0.18f, 0.64f, 0.90f), 0.65f),
                trashCarton = GetOrCreateMaterial("M_Aula_TrashCarton", new Color(0.82f, 0.48f, 0.18f), 0.30f),
                trashHandle = GetOrCreateMaterial("M_Aula_TrashHandle", new Color(1.00f, 0.86f, 0.14f), 0.80f),
                waypointMat = GetOrCreateEmissiveMaterial("M_Aula_Waypoint", new Color(0.18f, 0.92f, 0.56f), new Color(0.18f, 0.92f, 0.56f) * 1.2f, 0.85f)
            };
            return m;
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

        private static Material GetOrCreateMaterial(string name, Color color, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                mat.name = name;
                AssetDatabase.CreateAsset(mat, path);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateEmissiveMaterial(string name, Color color, Color emission, float smoothness)
        {
            Material mat = GetOrCreateMaterial(name, color, smoothness);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
#endif
