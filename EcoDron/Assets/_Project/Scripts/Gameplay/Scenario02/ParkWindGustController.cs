using System.Collections.Generic;
using EcoDron.Drone;
using EcoDron.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EcoDron.Gameplay.Scenario02
{
    /// <summary>
    /// Drives periodic strong wind gusts across Scenario 2 Level 3:
    /// pushes EcoDron in 3D flight (amplified slightly by attached cargo),
    /// lifts/nudges loose GrabbableObjects, animates visual wind swirls/chimes,
    /// and updates the HUD wind warning gauge.
    /// </summary>
    public class ParkWindGustController : MonoBehaviour
    {
        [Header("Wind Cycle (Seconds)")]
        [SerializeField] private float calmDuration = 6.0f;
        [SerializeField] private float warningDuration = 1.8f;
        [SerializeField] private float gustDuration = 4.2f;

        [Header("Wind Direction & Forces")]
        [SerializeField] private Vector3 gustDirection = new Vector3(0.92f, 0.08f, 0.38f);
        [SerializeField] private float calmBreezeSpeed = 0.65f;
        [SerializeField] private float peakDronePushSpeed = 5.2f;
        [SerializeField] private float cargoWeightDragMultiplier = 0.22f;

        [Header("Loose Waste Lift & Push")]
        [SerializeField] private float wasteHorizontalAccel = 6.2f;
        [SerializeField] private float wasteVerticalLiftAccel = 11.5f;

        [Header("Visual Swirls & Wind Chimes")]
        [SerializeField] private Transform[] windSwirlVisuals;
        [SerializeField] private Transform[] swayChimeVisuals;
        [SerializeField] private float swirlTravelSpan = 26f;

        [Header("HUD References")]
        [SerializeField] private Canvas hudCanvas;
        [SerializeField] private TextMeshProUGUI windHudText;
        [SerializeField] private Image windBarFill;

        private DroneController _drone;
        private DroneHook _droneHook;
        private readonly List<GrabbableObject> _wasteItems = new List<GrabbableObject>();
        private Vector3[] _swirlBasePositions;
        private float _cycleTime;
        private float _currentNormalizedGust;
        public float NormalizedGust => _currentNormalizedGust;
        public bool IsGustWarning => _isWarning;
        private bool _isWarning;

        private void Start()
        {
            if (hudCanvas == null && windHudText != null)
            {
                hudCanvas = windHudText.GetComponentInParent<Canvas>(true);
            }
            if (hudCanvas != null)
            {
                hudCanvas.enabled = true;
            }

            _drone = FindAnyObjectByType<DroneController>();
            if (_drone != null) _droneHook = _drone.GetComponent<DroneHook>();

            GrabbableObject[] allWaste = FindObjectsByType<GrabbableObject>();
            for (int i = 0; i < allWaste.Length; i++)
            {
                if (allWaste[i] != null) _wasteItems.Add(allWaste[i]);
            }

            if (windSwirlVisuals != null && windSwirlVisuals.Length > 0)
            {
                _swirlBasePositions = new Vector3[windSwirlVisuals.Length];
                for (int i = 0; i < windSwirlVisuals.Length; i++)
                {
                    _swirlBasePositions[i] = windSwirlVisuals[i] != null ? windSwirlVisuals[i].localPosition : Vector3.zero;
                }
            }

            UpdateVisualsAndHud(0f, false);
        }

        private void Update()
        {
            float totalCycle = Mathf.Max(2f, calmDuration + warningDuration + gustDuration);
            _cycleTime = (_cycleTime + Time.deltaTime) % totalCycle;

            _isWarning = _cycleTime >= calmDuration && _cycleTime < (calmDuration + warningDuration);

            if (_cycleTime >= calmDuration + warningDuration)
            {
                float gustT = (_cycleTime - calmDuration - warningDuration) / Mathf.Max(0.1f, gustDuration);
                _currentNormalizedGust = Mathf.Sin(Mathf.Clamp01(gustT) * Mathf.PI);
            }
            else
            {
                _currentNormalizedGust = 0f;
            }

            UpdateVisualsAndHud(_currentNormalizedGust, _isWarning);
        }

        private void FixedUpdate()
        {
            Vector3 dir = gustDirection.sqrMagnitude > 0.0001f ? gustDirection.normalized : Vector3.right;
            float speed = Mathf.Lerp(calmBreezeSpeed, peakDronePushSpeed, _currentNormalizedGust);

            if (_drone != null)
            {
                float cargoMass = _droneHook != null ? _droneHook.AttachedCargoMass : 0f;
                float massScale = 1f + Mathf.Max(0f, cargoMass) * cargoWeightDragMultiplier;
                Vector3 horizDir = new Vector3(dir.x, 0f, dir.z).normalized;
                _drone.AddExternalVelocityOffset(horizDir * (speed * massScale));
            }

            if (_currentNormalizedGust > 0.12f)
            {
                Vector3 wasteForceDir = new Vector3(dir.x, 0f, dir.z).normalized;
                for (int i = 0; i < _wasteItems.Count; i++)
                {
                    GrabbableObject item = _wasteItems[i];
                    if (item == null || item.IsGrabbed) continue;
                    Rigidbody rb = item.Rigidbody;
                    if (rb == null || rb.isKinematic) continue;

                    float massFactor = Mathf.Clamp(1.3f / Mathf.Max(0.45f, rb.mass), 0.55f, 1.45f);
                    float liftPulse = _currentNormalizedGust > 0.55f
                        ? Mathf.InverseLerp(0.55f, 1f, _currentNormalizedGust) * wasteVerticalLiftAccel * massFactor
                        : 0f;

                    Vector3 force = wasteForceDir * (wasteHorizontalAccel * _currentNormalizedGust * massFactor)
                                  + Vector3.up * liftPulse;
                    rb.AddForce(force, ForceMode.Acceleration);
                }
            }
        }

        private void UpdateVisualsAndHud(float gust, bool warning)
        {
            Vector3 dir = gustDirection.sqrMagnitude > 0.0001f ? gustDirection.normalized : Vector3.right;
            Vector3 flatDir = new Vector3(dir.x, 0f, dir.z).normalized;

            // Animate floating stylized wind swirl ribbons
            if (windSwirlVisuals != null && _swirlBasePositions != null)
            {
                float swirlActivity = warning ? 0.38f : Mathf.Max(0.14f, gust);
                float travelSpeed = Mathf.Lerp(2.2f, 11.5f, gust);

                for (int i = 0; i < windSwirlVisuals.Length; i++)
                {
                    Transform t = windSwirlVisuals[i];
                    if (t == null) continue;

                    float offset = Mathf.Repeat(Time.time * travelSpeed + i * 7.5f, swirlTravelSpan) - swirlTravelSpan * 0.5f;
                    float bob = Mathf.Sin(Time.time * 3.0f + i * 1.4f) * 0.35f;
                    t.localPosition = _swirlBasePositions[i] + flatDir * offset + Vector3.up * bob;
                    t.localScale = Vector3.one * Mathf.Lerp(0.45f, 1.25f, swirlActivity);
                    t.Rotate(Vector3.up, Mathf.Lerp(25f, 140f, gust) * Time.deltaTime, Space.Self);
                }
            }

            // Sway hanging wind chimes
            if (swayChimeVisuals != null)
            {
                float swayAngle = Mathf.Lerp(4f, 26f, warning ? 0.35f : gust);
                float swayFreq = Mathf.Lerp(2.2f, 7.5f, gust);
                for (int i = 0; i < swayChimeVisuals.Length; i++)
                {
                    Transform chime = swayChimeVisuals[i];
                    if (chime == null) continue;
                    float swing = Mathf.Sin(Time.time * swayFreq + i * 1.7f) * swayAngle;
                    chime.localRotation = Quaternion.Euler(0f, 0f, -swing);
                }
            }

            if (windBarFill != null)
            {
                windBarFill.fillAmount = warning ? 0.45f : Mathf.Clamp01(Mathf.Lerp(0.15f, 1.0f, gust));
                windBarFill.color = gust > 0.15f
                    ? new Color(0.28f, 0.88f, 1.0f, 1f)
                    : (warning ? new Color(1.0f, 0.72f, 0.22f, 1f) : new Color(0.32f, 0.88f, 0.56f, 1f));
            }

            if (windHudText != null)
            {
                if (gust > 0.15f)
                {
                    int pct = Mathf.RoundToInt(gust * 100f);
                    windHudText.text = $"RÁFAGA FUERTE  ({pct}%)";
                }
                else if (warning)
                {
                    windHudText.text = "¡RÁFAGA ENTRANTE!";
                }
                else
                {
                    windHudText.text = "BRISA EN CALMA";
                }
            }
        }
    }
}
