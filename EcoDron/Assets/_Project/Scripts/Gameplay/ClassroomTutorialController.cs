using EcoDron.Drone;
using EcoDron.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EcoDron.Gameplay
{
    /// <summary>
    /// Interactive 4-step classroom tutorial for Level 1.1 (2.5D sideview).
    /// Teaches flight controls, claw grabbing, cargo weight handling, and depositing
    /// two trash items (desk + shelf) into the classroom trash bin.
    /// </summary>
    public class ClassroomTutorialController : MonoBehaviour
    {
        private enum TutorialStep
        {
            MoveDrone = 0,
            GrabDeskTrash = 1,
            DepositFirstTrash = 2,
            GrabAndDepositShelfTrash = 3,
            Completed = 4
        }

        [Header("Scene References")]
        [SerializeField] private DroneController droneController;
        [SerializeField] private DroneHook droneHook;
        [SerializeField] private TrashBinZone trashBin;
        [SerializeField] private GrabbableObject deskTrash;
        [SerializeField] private GrabbableObject shelfTrash;
        [SerializeField] private Transform binWaypointAnchor;

        [Header("Tutorial UI")]
        [SerializeField] private GameObject tutorialPanel;
        [SerializeField] private TextMeshProUGUI stepBadgeText;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI instructionText;
        [SerializeField] private Image accentBarImage;

        [Header("World Waypoint Indicator")]
        [SerializeField] private Transform waypointMarker;
        [SerializeField] private Renderer waypointRenderer;
        [SerializeField] private float markerHeightOffset = 1.45f;
        [SerializeField] private float markerBobAmplitude = 0.18f;
        [SerializeField] private float markerBobFrequency = 3.2f;

        [Header("Thresholds")]
        [SerializeField] private float moveDistanceToAdvance = 2.4f;
        [SerializeField] private float nearDeskDistance = 3.4f;

        private static readonly Color StepMoveColor = new Color(0.16f, 0.82f, 0.96f, 1f);
        private static readonly Color StepGrabColor = new Color(0.18f, 0.92f, 0.48f, 1f);
        private static readonly Color StepDepositColor = new Color(1.00f, 0.78f, 0.18f, 1f);
        private static readonly Color StepShelfColor = new Color(0.56f, 0.88f, 0.24f, 1f);

        private TutorialStep _currentStep = TutorialStep.MoveDrone;
        private Vector3 _droneStartPos;
        private float _accumulatedMoveDistance;
        private Vector3 _lastDronePos;
        private bool _deskDeposited;
        private bool _shelfDeposited;
        private Material _markerMat;

        private void Awake()
        {
            if (droneController == null) droneController = FindAnyObjectByType<DroneController>();
            if (droneHook == null) droneHook = FindAnyObjectByType<DroneHook>();
            if (trashBin == null) trashBin = FindAnyObjectByType<TrashBinZone>();

            if (waypointRenderer != null)
            {
                _markerMat = waypointRenderer.material;
            }
        }

        private void OnEnable()
        {
            if (trashBin != null)
            {
                trashBin.OnTrashDeposited += HandleTrashDeposited;
            }
        }

        private void OnDisable()
        {
            if (trashBin != null)
            {
                trashBin.OnTrashDeposited -= HandleTrashDeposited;
            }
        }

        private void Start()
        {
            if (droneController != null)
            {
                _droneStartPos = droneController.transform.position;
                _lastDronePos = _droneStartPos;
            }

            SetStep(TutorialStep.MoveDrone);
        }

        private void Update()
        {
            if (_currentStep == TutorialStep.Completed)
            {
                return;
            }

            EvaluateStepProgression();
            UpdateWorldWaypointMarker();
        }

        private void HandleTrashDeposited(GrabbableObject item, int totalCount)
        {
            if (item == deskTrash) _deskDeposited = true;
            if (item == shelfTrash) _shelfDeposited = true;

            if (totalCount >= 2)
            {
                SetStep(TutorialStep.Completed);
            }
            else if (_currentStep < TutorialStep.GrabAndDepositShelfTrash)
            {
                SetStep(TutorialStep.GrabAndDepositShelfTrash);
            }
        }

        private void EvaluateStepProgression()
        {
            int deposited = trashBin != null ? trashBin.DepositedCount : 0;
            if (deposited >= 2)
            {
                SetStep(TutorialStep.Completed);
                return;
            }

            bool isHolding = droneHook != null && droneHook.IsHoldingCargo;

            if (droneController != null)
            {
                Vector3 currentPos = droneController.transform.position;
                _accumulatedMoveDistance += Vector3.Distance(currentPos, _lastDronePos);
                _lastDronePos = currentPos;
            }

            switch (_currentStep)
            {
                case TutorialStep.MoveDrone:
                    bool movedEnough = _accumulatedMoveDistance >= moveDistanceToAdvance;
                    bool closeToDesk = droneController != null && deskTrash != null &&
                                       Vector3.Distance(droneController.transform.position, deskTrash.transform.position) <= nearDeskDistance;

                    if (isHolding)
                    {
                        SetStep(TutorialStep.DepositFirstTrash);
                    }
                    else if (movedEnough || closeToDesk)
                    {
                        SetStep(TutorialStep.GrabDeskTrash);
                    }
                    break;

                case TutorialStep.GrabDeskTrash:
                    if (deposited >= 1)
                    {
                        SetStep(TutorialStep.GrabAndDepositShelfTrash);
                    }
                    else if (isHolding)
                    {
                        SetStep(TutorialStep.DepositFirstTrash);
                    }
                    break;

                case TutorialStep.DepositFirstTrash:
                    if (deposited >= 1)
                    {
                        SetStep(TutorialStep.GrabAndDepositShelfTrash);
                    }
                    else if (!isHolding)
                    {
                        // If the player dropped it before reaching the bin, remind them cleanly to grab it again
                        SetStep(TutorialStep.GrabDeskTrash);
                    }
                    break;

                case TutorialStep.GrabAndDepositShelfTrash:
                    // Dynamically refine prompt text depending on whether player is holding the remaining item
                    if (instructionText != null)
                    {
                        string remainingTarget = !_shelfDeposited ? "el <b>estante</b> a la derecha" : "la <b>mesa</b>";
                        if (isHolding)
                        {
                            instructionText.text =
                                "Lleva el último residuo hacia el <b>tacho verde</b> (izquierda) y pulsa <b>Click Izq. / Espacio</b> para soltarlo.";
                        }
                        else
                        {
                            instructionText.text =
                                $"¡Bien hecho! Vuela alto hacia {remainingTarget}, agarra el segundo residuo y deposítalo en el <b>tacho</b>.";
                        }
                    }
                    break;
            }
        }

        private void SetStep(TutorialStep nextStep)
        {
            _currentStep = nextStep;

            if (tutorialPanel != null)
            {
                tutorialPanel.SetActive(_currentStep != TutorialStep.Completed);
            }

            if (waypointMarker != null && _currentStep == TutorialStep.Completed)
            {
                waypointMarker.gameObject.SetActive(false);
            }

            switch (_currentStep)
            {
                case TutorialStep.MoveDrone:
                    ApplyPrompt(
                        "TUTORIAL  1 / 4",
                        "CONTROL DE VUELO (2.5D)",
                        "Usa <b>[W A S D]</b> para volar por el aula. Acércate a la <b>mesa escolar</b> a la derecha.",
                        StepMoveColor
                    );
                    break;

                case TutorialStep.GrabDeskTrash:
                    ApplyPrompt(
                        "TUTORIAL  2 / 4",
                        "AGARRAR CON LA GARRA",
                        "Apunta con el <b>Mouse</b> al residuo sobre la <b>mesa</b>. Cuando brille en verde, haz <b>Click Izq.</b> (o <b>Espacio</b>) para agarrarlo.",
                        StepGrabColor
                    );
                    break;

                case TutorialStep.DepositFirstTrash:
                    ApplyPrompt(
                        "TUTORIAL  3 / 4",
                        "TRANSPORTAR Y SOLTAR",
                        "La carga pesa: mantén <b>[W]</b> para no bajar. Lleva el residuo sobre el <b>tacho verde</b> (izquierda) y pulsa <b>Click Izq. / Espacio</b> para soltarlo.",
                        StepDepositColor
                    );
                    break;

                case TutorialStep.GrabAndDepositShelfTrash:
                    ApplyPrompt(
                        "TUTORIAL  4 / 4",
                        "RESIDUO EN EL ESTANTE",
                        "¡Excelente! Ahora sube hacia el <b>estante</b> a la derecha, agarra el segundo residuo y deposítalo en el <b>tacho</b>.",
                        StepShelfColor
                    );
                    break;
            }
        }

        private void ApplyPrompt(string badge, string title, string body, Color accentColor)
        {
            if (stepBadgeText != null)
            {
                stepBadgeText.text = badge;
                stepBadgeText.color = accentColor;
            }

            if (titleText != null)
            {
                titleText.text = title;
            }

            if (instructionText != null)
            {
                instructionText.text = body;
            }

            if (accentBarImage != null)
            {
                accentBarImage.color = accentColor;
            }
        }

        private void UpdateWorldWaypointMarker()
        {
            if (waypointMarker == null) return;

            bool isHolding = droneHook != null && droneHook.IsHoldingCargo;
            Transform focusTarget = null;
            Color markerColor = StepGrabColor;

            if (isHolding)
            {
                focusTarget = binWaypointAnchor != null ? binWaypointAnchor : (trashBin != null ? trashBin.transform : null);
                markerColor = StepDepositColor;
            }
            else if (!_deskDeposited && deskTrash != null)
            {
                focusTarget = deskTrash.transform;
                markerColor = _currentStep == TutorialStep.MoveDrone ? StepMoveColor : StepGrabColor;
            }
            else if (!_shelfDeposited && shelfTrash != null)
            {
                focusTarget = shelfTrash.transform;
                markerColor = StepShelfColor;
            }

            if (focusTarget == null)
            {
                waypointMarker.gameObject.SetActive(false);
                return;
            }

            waypointMarker.gameObject.SetActive(true);
            float bob = Mathf.Sin(Time.time * markerBobFrequency) * markerBobAmplitude;
            Vector3 targetPos = focusTarget.position + Vector3.up * (markerHeightOffset + bob);
            targetPos.z = 0f;

            waypointMarker.position = Vector3.Lerp(waypointMarker.position, targetPos, Time.deltaTime * 10f);
            waypointMarker.Rotate(Vector3.up, 95f * Time.deltaTime, Space.World);

            if (_markerMat != null)
            {
                if (_markerMat.HasProperty("_BaseColor")) _markerMat.SetColor("_BaseColor", markerColor);
                else if (_markerMat.HasProperty("_Color")) _markerMat.color = markerColor;

                if (_markerMat.HasProperty("_EmissionColor"))
                {
                    _markerMat.EnableKeyword("_EMISSION");
                    _markerMat.SetColor("_EmissionColor", markerColor * 1.15f);
                }
            }
        }
    }
}
