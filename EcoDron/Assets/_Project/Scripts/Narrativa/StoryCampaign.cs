using System;
using System.Reflection;
using EcoDron.Core;
using EcoDron.Data;
using EcoDron.Gameplay;
using EcoDron.UI.LevelRoute;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EcoDron.Narrativa
{
    // La ruta entrega el control a OnLaunchLevel. Una entrada directa pasa por sceneLoaded
    // después de Awake (HUD y reglas disponibles) y antes de Start y del primer Update.
    [DefaultExecutionOrder(-1000)]
    internal sealed class StoryCampaign : MonoBehaviour
    {
        LevelSessionController session;
        LevelRunManager run;
        static string pendingScene;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            pendingScene = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            bool fromRoute = pendingScene == scene.name;
            pendingScene = null;

            if (scene.name == "03_LevelRoute")
            {
                BindLaunch(FindAnyObjectByType<LevelPopoverUI>(FindObjectsInactive.Include));
                return;
            }

            if (scene.name == "Level_3_3")
            {
                var owner = FindAnyObjectByType<LevelSessionController>();
                if (!owner || !LevelRunManager.Instance || Recorded(4)) return;
                var ending = owner.gameObject.AddComponent<StoryCampaign>();
                ending.session = owner;
                ending.run = LevelRunManager.Instance;
                ending.run.OnStateChanged += ending.AfterResult;
                return;
            }

            if (!fromRoute) PlayOnce(Introduction(scene.name), null);
        }

        static int Introduction(string scene) => scene switch
        {
            "Level_1_1" => 1,
            "Level_2_1" => 2,
            "Level_3_1" => 3,
            _ => 0
        };

        static void BindLaunch(LevelPopoverUI popover)
        {
            // La tarjeta no expone la selección actual. Conservamos su evento completo
            // (incluido OnLaunchLevel) y consultamos el nivel al pulsar, no al abrir la ruta.
            var launch = popover ? popover.GetComponentInChildren<Button>(true) : null;
            var selection = typeof(LevelPopoverUI).GetField("_currentLevel", BindingFlags.NonPublic | BindingFlags.Instance);
            if (!launch || selection == null)
            {
                Debug.LogWarning("[Narrativa] Tarjeta de nivel no disponible. Se usará la entrada directa.");
                return;
            }

            var original = launch.onClick;
            launch.onClick = new Button.ButtonClickedEvent();
            launch.onClick.AddListener(() =>
            {
                if (EcoDronStoryHUD.IsPlaying || pendingScene != null) return;
                var level = selection.GetValue(popover) as LevelDataSO;
                if (!level || string.IsNullOrEmpty(level.sceneName) || !Application.CanStreamedLevelBeLoaded(level.sceneName))
                {
                    original.Invoke();
                    return;
                }

                PlayOnce(Introduction(level.sceneName), () =>
                {
                    pendingScene = level.sceneName;
                    original.Invoke();
                });
            });
        }

        // El atajo O de LevelSessionController completa y avanza en el mismo Update.
        // En el último nivel, CompleteLevel debe notificar el resultado antes del avance.
        void Update()
        {
            if (!EcoDronStoryHUD.IsPlaying && run.State == LevelRunState.Playing &&
                Keyboard.current != null && Keyboard.current.oKey.wasPressedThisFrame)
                run.CompleteLevel();
        }

        void AfterResult(LevelRunState state)
        {
            if (state != LevelRunState.Won) return;
            run.OnStateChanged -= AfterResult;
            PlayOnce(4, session.AdvanceAfterCompletion);
        }

        void OnDestroy()
        {
            if (run) run.OnStateChanged -= AfterResult;
        }

        // SaveManager conserva registros por identificador y ResetSave los elimina.
        // El espacio de nombres de la novela queda fuera de los IDs de niveles jugables.
        static bool Recorded(int id)
        {
            string prefix = $"story/{id}/";
            return SaveManager.Data.levels.Exists(item =>
                item?.levelId != null && item.levelId.StartsWith(prefix, StringComparison.Ordinal));
        }

        static void PlayOnce(int id, Action resume)
        {
            if (EcoDronStoryHUD.IsPlaying) return;
            if (id == 0 || Recorded(id))
            {
                resume?.Invoke();
                return;
            }

            var events = EventSystem.current;
            if (!events) events = new GameObject("EventSystem").AddComponent<EventSystem>();
            if (!events.GetComponent<InputSystemUIInputModule>())
                events.gameObject.AddComponent<InputSystemUIInputModule>();

            var save = SaveManager.Data;
            if (EcoDronStoryHUD.TryPlay(id, skipped =>
            {
                if (save == SaveManager.Data)
                {
                    string outcome = skipped ? "skipped" : "read";
                    save.levels.Add(new LevelSaveData { levelId = $"story/{id}/{outcome}" });
                    SaveManager.Save($"Narrativa {id} - {outcome}");
                }
                resume?.Invoke();
            })) return;

            Debug.LogError($"[Narrativa] No se pudo abrir la secuencia {id}. Revisa EventSystem y EcoDronStoryCatalog.");
            resume?.Invoke();
        }
    }
}
