using System.Collections.Generic;
using System.Text;
using EcoDron.Drone;
using EcoDron.Gameplay;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EcoDron.EditorTools
{
    /// <summary>
    /// Removes each level's hand-made HUD pieces so every level uses the standard runtime LevelHUD,
    /// assigns the HUD fonts/star sprites, turns off the debug overlay, and moves level-specific gauges
    /// (sunlight, wind) to the bottom-left context slot.
    /// </summary>
    public static class LevelHUDStandardizer
    {
        private const string ScenariosFolder = "Assets/_Project/Scenes/Scenarios";
        private const string BoldFontPath = "Assets/_Project/Fonts/TrebuchetMS_Bold SDF.asset";
        private const string RegularFontPath = "Assets/_Project/Fonts/TrebuchetMS_Regular SDF.asset";
        private const string StarFilledPath = "Assets/_Project/Textures/UI/Icons/Star_Filled.png";
        private const string StarEmptyPath = "Assets/_Project/Textures/UI/Icons/Star_Empty.png";

        // Legacy per-scene HUD pieces now provided by LevelHUD.
        private static readonly HashSet<string> LegacyObjects = new HashSet<string>
        {
            "Badge_LevelInfo", "Objective_Banner", "Panel_ControlsHint", "Popup_Victory", "Panel_Nivel", "Victoria"
        };

        // Level-specific gauges kept, moved to the bottom-left slot.
        private static readonly HashSet<string> ContextBadges = new HashSet<string> { "Badge_Sunlight", "Badge_Wind" };

        // Canvases that only held legacy pieces and can go once empty.
        private static readonly HashSet<string> RemovableEmptyCanvases = new HashSet<string> { "HUD_Cocha" };

        [MenuItem("EcoDron/HUD/Estandarizar HUD de niveles")]
        public static void StandardizeAllLevels()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Debug.Log(Run());
        }

        public static string Run()
        {
            string originalScene = SceneManager.GetActiveScene().path;
            var report = new StringBuilder("[LevelHUDStandardizer]\n");

            var fontBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
            var fontRegular = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontPath);
            var starOn = AssetDatabase.LoadAssetAtPath<Sprite>(StarFilledPath);
            var starOff = AssetDatabase.LoadAssetAtPath<Sprite>(StarEmptyPath);

            string[] guids = AssetDatabase.FindAssets("t:Scene Level_", new[] { ScenariosFolder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var changes = new List<string>();

                var toDelete = new List<GameObject>();
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (LegacyObjects.Contains(t.name)) toDelete.Add(t.gameObject);

                        if (ContextBadges.Contains(t.name) && t is RectTransform badge)
                        {
                            badge.anchorMin = Vector2.zero;
                            badge.anchorMax = Vector2.zero;
                            badge.pivot = Vector2.zero;
                            badge.anchoredPosition = new Vector2(32f, 32f);
                            changes.Add($"movido {t.name}");
                        }
                    }
                }

                foreach (GameObject go in toDelete)
                {
                    if (go == null) continue;
                    changes.Add($"borrado {go.name}");
                    Object.DestroyImmediate(go);
                }

                foreach (DroneIntegrityHUD integrityHud in Object.FindObjectsByType<DroneIntegrityHUD>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    Object.DestroyImmediate(integrityHud);
                    changes.Add("quitado DroneIntegrityHUD");
                }

                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
                    {
                        if (canvas != null && RemovableEmptyCanvases.Contains(canvas.name) && canvas.transform.childCount == 0)
                        {
                            changes.Add($"borrado canvas vacío {canvas.name}");
                            Object.DestroyImmediate(canvas.gameObject);
                        }
                    }
                }

                foreach (LevelSessionController session in Object.FindObjectsByType<LevelSessionController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var so = new SerializedObject(session);
                    so.FindProperty("hudBoldFont").objectReferenceValue = fontBold;
                    so.FindProperty("hudRegularFont").objectReferenceValue = fontRegular;
                    so.FindProperty("hudStarFilled").objectReferenceValue = starOn;
                    so.FindProperty("hudStarEmpty").objectReferenceValue = starOff;
                    so.FindProperty("showDebugOverlay").boolValue = false;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    changes.Add("LevelSession configurado");
                }

                // Debug camera banner (bottom-center) would cover the standard controls hint.
                foreach (EcoDron.Core.DynamicCameraDirector director in Object.FindObjectsByType<EcoDron.Core.DynamicCameraDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var so = new SerializedObject(director);
                    SerializedProperty showHud = so.FindProperty("showCameraModeHud");
                    if (showHud != null && showHud.boolValue)
                    {
                        showHud.boolValue = false;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        changes.Add("ocultado banner CAM");
                    }
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                report.AppendLine($"{scene.name}: {string.Join(", ", changes)}");
            }

            if (!string.IsNullOrEmpty(originalScene))
            {
                EditorSceneManager.OpenScene(originalScene, OpenSceneMode.Single);
            }

            return report.ToString();
        }
    }
}
