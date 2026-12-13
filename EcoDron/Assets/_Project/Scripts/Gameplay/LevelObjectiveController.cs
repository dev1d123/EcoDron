using System;
using System.Collections.Generic;
using EcoDron.Core;
using EcoDron.Interaction;
using EcoDron.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EcoDron.Gameplay
{
    /// <summary>
    /// Tracks trash-to-bin objective progress and shows the Victory Alert when all trash is deposited.
    /// </summary>
    public class LevelObjectiveController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TrashBinZone trashBin;
        [SerializeField] private List<TrashBinZone> additionalTrashBins = new List<TrashBinZone>();
        [SerializeField] private LevelSessionController sessionController;

        [Header("Objective Settings")]
        [Tooltip("If > 0, overrides automatic count of GrabbableObjects in the scene.")]
        [SerializeField] private int targetTrashCountOverride = 0;
        [Tooltip("Objective text shown by the standard level HUD.")]
        [SerializeField] private string objectiveLabel = "Lleva la basura al tacho";

        [Header("HUD Objective")]
        [SerializeField] private TextMeshProUGUI objectiveHudText;

        [Header("Victory Alert Popup")]
        [SerializeField] private UIPopupWindow victoryPopup;
        [SerializeField] private TextMeshProUGUI victoryTitleText;
        [SerializeField] private TextMeshProUGUI victoryMessageText;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button routeButton;

        private readonly List<TrashBinZone> _registeredBins = new List<TrashBinZone>();
        private readonly HashSet<GrabbableObject> _depositedItems = new HashSet<GrabbableObject>();
        private int _totalTrashCount;
        private int _depositedCount;
        private bool _victoryTriggered;

        public int TotalTrashCount => _totalTrashCount;
        public int DepositedCount => _depositedCount;
        public bool IsVictoryTriggered => _victoryTriggered;
        public int RegisteredBinCount => _registeredBins.Count;
        public string ObjectiveLabel => objectiveLabel;

        /// <summary>Raised whenever the deposited/total counters change (deposited, total).</summary>
        public event Action<int, int> OnProgressChanged;

        private void Awake()
        {
            if (sessionController == null)
            {
                sessionController = FindFirstObjectByType<LevelSessionController>();
            }

            CollectTrashBins();

            if (victoryPopup != null)
            {
                victoryPopup.InitializeClosed();
            }

            if (nextButton != null) nextButton.onClick.AddListener(HandleNextClicked);
            if (retryButton != null) retryButton.onClick.AddListener(HandleRetryClicked);
            if (routeButton != null) routeButton.onClick.AddListener(HandleRouteClicked);
        }

        public void CollectTrashBins()
        {
            _registeredBins.Clear();
            if (trashBin != null && !_registeredBins.Contains(trashBin))
            {
                _registeredBins.Add(trashBin);
            }

            if (additionalTrashBins != null)
            {
                for (int i = 0; i < additionalTrashBins.Count; i++)
                {
                    if (additionalTrashBins[i] != null && !_registeredBins.Contains(additionalTrashBins[i]))
                    {
                        _registeredBins.Add(additionalTrashBins[i]);
                    }
                }
            }

            // Auto-discover any other TrashBinZones in the scene
            TrashBinZone[] sceneBins = FindObjectsByType<TrashBinZone>(FindObjectsSortMode.None);
            for (int i = 0; i < sceneBins.Length; i++)
            {
                if (sceneBins[i] != null && !_registeredBins.Contains(sceneBins[i]))
                {
                    _registeredBins.Add(sceneBins[i]);
                }
            }
        }

        public void SetTargetTrashCount(int count)
        {
            targetTrashCountOverride = Mathf.Max(1, count);
            _totalTrashCount = targetTrashCountOverride;
            UpdateObjectiveHud();
        }

        private void OnEnable()
        {
            if (_registeredBins.Count == 0) CollectTrashBins();
            for (int i = 0; i < _registeredBins.Count; i++)
            {
                if (_registeredBins[i] != null)
                {
                    _registeredBins[i].OnTrashDeposited -= HandleTrashDeposited;
                    _registeredBins[i].OnTrashDeposited += HandleTrashDeposited;
                }
            }
        }

        private void OnDisable()
        {
            for (int i = 0; i < _registeredBins.Count; i++)
            {
                if (_registeredBins[i] != null)
                {
                    _registeredBins[i].OnTrashDeposited -= HandleTrashDeposited;
                }
            }
        }

        private void OnDestroy()
        {
            if (nextButton != null) nextButton.onClick.RemoveListener(HandleNextClicked);
            if (retryButton != null) retryButton.onClick.RemoveListener(HandleRetryClicked);
            if (routeButton != null) routeButton.onClick.RemoveListener(HandleRouteClicked);
        }

        private void Start()
        {
            if (targetTrashCountOverride > 0)
            {
                _totalTrashCount = targetTrashCountOverride;
            }
            else
            {
                GrabbableObject[] items = FindObjectsByType<GrabbableObject>(FindObjectsSortMode.None);
                _totalTrashCount = Mathf.Max(1, items.Length);
            }

            _depositedCount = _depositedItems.Count;
            UpdateObjectiveHud();

            Debug.Log($"<b><color=#00E5FF>[LevelObjective]</color></b> Objetivo iniciado: depositar <b>{_totalTrashCount}</b> basura(s) en <b>{_registeredBins.Count}</b> tacho(s).");
        }

        public void HandleTrashDeposited(GrabbableObject item, int currentBinCount)
        {
            if (item != null)
            {
                if (!_depositedItems.Add(item)) return;
                _depositedCount = _depositedItems.Count;
            }
            else
            {
                _depositedCount = Mathf.Max(_depositedCount + 1, currentBinCount);
            }

            UpdateObjectiveHud();

            if (!_victoryTriggered && _depositedCount >= _totalTrashCount)
            {
                TriggerVictory();
            }
        }

        public void TriggerVictory()
        {
            if (_victoryTriggered) return;
            _victoryTriggered = true;

            for (int i = 0; i < _registeredBins.Count; i++)
            {
                if (_registeredBins[i] != null)
                {
                    _registeredBins[i].SetCompletedVisual(true);
                }
            }

            if (LevelRunManager.Instance != null)
            {
                // Stars, score and leftover fuel are computed and saved by the run manager; the standard HUD shows the result.
                LevelRunManager.Instance.CompleteLevel();
            }
            else if (sessionController != null)
            {
                sessionController.MarkLevelCompletedWithoutTransition(3);
            }
            else
            {
                CampaignProgress.SetLevelStars(CampaignProgress.SelectedLevelId, 3);
            }

            UpdateObjectiveHud();

            if (victoryTitleText != null)
            {
                victoryTitleText.text = "¡VICTORIA!";
            }

            if (victoryMessageText != null)
            {
                string levelLabel = sessionController != null ? sessionController.CurrentLevelDisplayLabel : "Nivel 1.1";
                victoryMessageText.text =
                    $"¡Has depositado toda la basura en el tacho!\n\n" +
                    $"<b>{levelLabel}</b> completado con <b>3 / 3 estrellas</b>.\n" +
                    $"Progreso guardado en SaveManager.";
            }

            if (victoryPopup != null)
            {
                victoryPopup.Open();
            }

            Debug.Log($"<b><color=#00FF7F>[VICTORIA]</color></b> ¡Nivel completado! Basura en el tacho: {_depositedCount}/{_totalTrashCount}. Alert de victoria mostrado.");
        }

        private void UpdateObjectiveHud()
        {
            OnProgressChanged?.Invoke(_depositedCount, _totalTrashCount);

            if (objectiveHudText != null)
            {
                objectiveHudText.text = _victoryTriggered
                    ? $"OBJETIVO COMPLETADO: {_depositedCount} / {_totalTrashCount} EN EL TACHO"
                    : $"OBJETIVO: MUEVE LA BASURA AL TACHO ({_depositedCount} / {_totalTrashCount})";
            }
        }

        private void HandleNextClicked()
        {
            if (sessionController != null)
            {
                sessionController.AdvanceAfterCompletion();
            }
        }

        private void HandleRetryClicked()
        {
            if (sessionController != null)
            {
                sessionController.ReloadCurrentLevel();
            }
        }

        private void HandleRouteClicked()
        {
            if (sessionController != null)
            {
                sessionController.ReturnToLevelRoute();
            }
        }
    }
}
