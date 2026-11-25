#if UNITY_EDITOR
using System.Collections.Generic;
using EcoDron.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace EcoDron.EditorTools
{
    /// <summary>
    /// Assigns a unique Fantasy Skybox FREE material and matching directional/ambient lighting
    /// to every campaign LevelDataSO and bakes it directly into all 9 level scenes.
    /// </summary>
    public static class LevelSkyboxAssigner
    {
        private const string DatabasePath = "Assets/_Project/Data/CampaignDatabase.asset";

        private struct SkyboxPreset
        {
            public string levelId;
            public string scenePath;
            public string skyboxAssetPath;
            public Color lightColor;
            public float lightIntensity;
            public Vector3 lightEuler;
            public float ambientIntensity;
        }

        private static readonly SkyboxPreset[] Presets =
        {
            // Scenario 1: El Colegio (Morning -> Midday -> Afternoon Sunset)
            new SkyboxPreset
            {
                levelId = "1.1",
                scenePath = "Assets/_Project/Scenes/Scenarios/Scenario_01_Colegio/Level_1_1.unity",
                skyboxAssetPath = "Assets/Fantasy Skybox FREE/Panoramics/FS002/FS002_Sunrise.mat",
                lightColor = new Color(1.00f, 0.88f, 0.72f, 1f),
                lightIntensity = 1.15f,
                lightEuler = new Vector3(28f, -35f, 0f),
                ambientIntensity = 1.05f
            },
            new SkyboxPreset
            {
                levelId = "1.2",
                scenePath = "Assets/_Project/Scenes/Scenarios/Scenario_01_Colegio/Level_1_2.unity",
                skyboxAssetPath = "Assets/Fantasy Skybox FREE/Panoramics/FS002/FS002_Day.mat",
                lightColor = new Color(1.00f, 0.98f, 0.92f, 1f),
                lightIntensity = 1.30f,
                lightEuler = new Vector3(52f, -25f, 0f),
                ambientIntensity = 1.10f
            },
            new SkyboxPreset
            {
                levelId = "1.3",
                scenePath = "Assets/_Project/Scenes/Scenarios/Scenario_01_Colegio/Level_1_3.unity",
                skyboxAssetPath = "Assets/Fantasy Skybox FREE/Panoramics/FS002/FS002_Sunset.mat",
                lightColor = new Color(1.00f, 0.68f, 0.45f, 1f),
                lightIntensity = 1.10f,
                lightEuler = new Vector3(22f, 40f, 0f),
                ambientIntensity = 0.95f
            },

            // Scenario 2: Los Jardines (Fresh Dawn -> Bright Day -> Rainy Greenhouse)
            new SkyboxPreset
            {
                levelId = "2.1",
                scenePath = "Assets/_Project/Scenes/Scenarios/Scenario_02_Jardines/Level_2_1.unity",
                skyboxAssetPath = "Assets/Fantasy Skybox FREE/Panoramics/FS003/FS003_Sunrise.mat",
                lightColor = new Color(1.00f, 0.86f, 0.78f, 1f),
                lightIntensity = 1.12f,
                lightEuler = new Vector3(30f, -45f, 0f),
                ambientIntensity = 1.05f
            },
            new SkyboxPreset
            {
                levelId = "2.2",
                scenePath = "Assets/_Project/Scenes/Scenarios/Scenario_02_Jardines/Level_2_2.unity",
                skyboxAssetPath = "Assets/Fantasy Skybox FREE/Panoramics/FS003/FS003_Day.mat",
                lightColor = new Color(0.98f, 0.99f, 0.94f, 1f),
                lightIntensity = 1.25f,
                lightEuler = new Vector3(55f, -20f, 0f),
                ambientIntensity = 1.10f
            },
            new SkyboxPreset
            {
                levelId = "2.3",
                scenePath = "Assets/_Project/Scenes/Scenarios/Scenario_02_Jardines/Level_2_3.unity",
                skyboxAssetPath = "Assets/Fantasy Skybox FREE/Panoramics/FS003/FS003_Rainy.mat",
                lightColor = new Color(0.76f, 0.84f, 0.94f, 1f),
                lightIntensity = 0.85f,
                lightEuler = new Vector3(42f, -15f, 0f),
                ambientIntensity = 0.90f
            },

            // Scenario 3: El Rio (Clear River Day -> Dramatic Sunset -> Moonlit Night Finale)
            new SkyboxPreset
            {
                levelId = "3.1",
                scenePath = "Assets/_Project/Scenes/Scenarios/Scenario_03_Rio/Level_3_1.unity",
                skyboxAssetPath = "Assets/Fantasy Skybox FREE/Panoramics/FS013/FS013_Day.mat",
                lightColor = new Color(0.96f, 0.98f, 1.00f, 1f),
                lightIntensity = 1.25f,
                lightEuler = new Vector3(48f, -30f, 0f),
                ambientIntensity = 1.10f
            },
            new SkyboxPreset
            {
                levelId = "3.2",
                scenePath = "Assets/_Project/Scenes/Scenarios/Scenario_03_Rio/Level_3_2.unity",
                skyboxAssetPath = "Assets/Fantasy Skybox FREE/Panoramics/FS013/FS013_Sunset.mat",
                lightColor = new Color(1.00f, 0.62f, 0.40f, 1f),
                lightIntensity = 1.05f,
                lightEuler = new Vector3(20f, 48f, 0f),
                ambientIntensity = 0.92f
            },
            new SkyboxPreset
            {
                levelId = "3.3",
                scenePath = "Assets/_Project/Scenes/Scenarios/Scenario_03_Rio/Level_3_3.unity",
                skyboxAssetPath = "Assets/Fantasy Skybox FREE/Panoramics/FS017/FS017_Night.mat",
                lightColor = new Color(0.58f, 0.72f, 1.00f, 1f),
                lightIntensity = 0.70f,
                lightEuler = new Vector3(38f, -40f, 0f),
                ambientIntensity = 0.85f
            }
        };

        [MenuItem("EcoDron/7. Assign Unique Skyboxes to All Levels", false, 22)]
        public static void AssignAllLevelSkyboxes()
        {
            CampaignDatabaseSO database = AssetDatabase.LoadAssetAtPath<CampaignDatabaseSO>(DatabasePath);
            if (database == null)
            {
                Debug.LogError($"[LevelSkyboxAssigner] No se encontró CampaignDatabase en '{DatabasePath}'.");
                return;
            }

            Dictionary<string, LevelDataSO> levelsById = BuildLevelLookup(database);
            string previousScenePath = SceneManager.GetActiveScene().path;

            int updatedAssets = 0;
            int updatedScenes = 0;

            for (int i = 0; i < Presets.Length; i++)
            {
                SkyboxPreset preset = Presets[i];
                Material skyboxMat = AssetDatabase.LoadAssetAtPath<Material>(preset.skyboxAssetPath);
                if (skyboxMat == null)
                {
                    Debug.LogError($"[LevelSkyboxAssigner] No se encontró el material de skybox: '{preset.skyboxAssetPath}'.");
                    continue;
                }

                // 1. Update LevelDataSO
                if (levelsById.TryGetValue(preset.levelId, out LevelDataSO levelData) && levelData != null)
                {
                    levelData.skyboxMaterial = skyboxMat;
                    levelData.directionalLightColor = preset.lightColor;
                    levelData.directionalLightIntensity = preset.lightIntensity;
                    levelData.directionalLightEuler = preset.lightEuler;
                    levelData.ambientIntensity = preset.ambientIntensity;
                    EditorUtility.SetDirty(levelData);
                    updatedAssets++;
                }
                else
                {
                    Debug.LogWarning($"[LevelSkyboxAssigner] No se encontró LevelDataSO para '{preset.levelId}'.");
                }

                // 2. Open and update the level scene directly
                if (!System.IO.File.Exists(preset.scenePath))
                {
                    Debug.LogWarning($"[LevelSkyboxAssigner] Escena no encontrada: '{preset.scenePath}'.");
                    continue;
                }

                Scene scene = EditorSceneManager.OpenScene(preset.scenePath, OpenSceneMode.Single);
                ApplyAtmosphereToCurrentScene(
                    skyboxMat,
                    preset.lightColor,
                    preset.lightIntensity,
                    preset.lightEuler,
                    preset.ambientIntensity
                );

                // In Level 1.1 greybox, lower Wall_Back so it acts as a low school fence and does not block the skybox
                if (preset.levelId == "1.1")
                {
                    LowerBlockingBackWallIfNeeded();
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, preset.scenePath);
                updatedScenes++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (!string.IsNullOrEmpty(previousScenePath) && System.IO.File.Exists(previousScenePath))
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }

            Debug.Log($"<b><color=#00FF7F>[LevelSkyboxAssigner]</color></b> Skyboxes únicos asignados correctamente: {updatedAssets} LevelDataSO y {updatedScenes} escenas actualizadas.");
        }

        public static void ApplyAtmosphereToCurrentScene(LevelDataSO levelData)
        {
            if (levelData == null || levelData.skyboxMaterial == null) return;

            ApplyAtmosphereToCurrentScene(
                levelData.skyboxMaterial,
                levelData.directionalLightColor,
                levelData.directionalLightIntensity,
                levelData.directionalLightEuler,
                levelData.ambientIntensity
            );
        }

        public static void ApplyAtmosphereToCurrentScene(
            Material skyboxMat,
            Color lightColor,
            float lightIntensity,
            Vector3 lightEuler,
            float ambientIntensity)
        {
            if (skyboxMat != null)
            {
                RenderSettings.skybox = skyboxMat;
            }

            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = ambientIntensity;

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.clearFlags = CameraClearFlags.Skybox;
            }

            Light sun = FindDirectionalLight();
            if (sun != null)
            {
                RenderSettings.sun = sun;
                sun.color = lightColor;
                sun.intensity = lightIntensity;
                sun.transform.rotation = Quaternion.Euler(lightEuler);
            }

            DynamicGI.UpdateEnvironment();
        }

        private static void LowerBlockingBackWallIfNeeded()
        {
            GameObject backWall = GameObject.Find("Wall_Back");
            if (backWall != null && backWall.transform.localScale.y > 3.0f)
            {
                backWall.transform.localPosition = new Vector3(0f, 0.75f, 4.5f);
                backWall.transform.localScale = new Vector3(32f, 1.5f, 0.6f);
            }
        }

        private static Light FindDirectionalLight()
        {
            if (RenderSettings.sun != null) return RenderSettings.sun;

            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Directional)
                {
                    return lights[i];
                }
            }
            return null;
        }

        private static Dictionary<string, LevelDataSO> BuildLevelLookup(CampaignDatabaseSO database)
        {
            var dict = new Dictionary<string, LevelDataSO>();
            if (database.scenarios == null) return dict;

            for (int s = 0; s < database.scenarios.Count; s++)
            {
                ScenarioDataSO scen = database.scenarios[s];
                if (scen == null || scen.levels == null) continue;

                for (int l = 0; l < scen.levels.Count; l++)
                {
                    LevelDataSO lvl = scen.levels[l];
                    if (lvl != null && !string.IsNullOrEmpty(lvl.levelId))
                    {
                        dict[lvl.levelId] = lvl;
                    }
                }
            }

            return dict;
        }
    }
}
#endif
