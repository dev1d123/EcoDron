using EcoDron.Drone;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EcoDron.Gameplay.Scenario02
{
    /// <summary>
    /// Gradually darkens the forest scenario from daylight through golden dusk to deep night
    /// while smoothly activating EcoDron's mounted spotlight flashlight (Escenario 2 - Nivel 2).
    /// </summary>
    public class ParkDarkeningController : MonoBehaviour
    {
        [Header("Scene Lighting References")]
        [SerializeField] private Light directionalLight;
        [SerializeField] private Light droneFlashlight;

        [Header("Darkening Timeline (Seconds)")]
        [SerializeField] private float startDelaySeconds = 8f;
        [SerializeField] private float darkenDurationSeconds = 95f;

        [Header("Sun Color & Intensity")]
        [SerializeField] private Color dayLightColor = new Color(0.98f, 0.99f, 0.94f, 1f);
        [SerializeField] private Color duskLightColor = new Color(0.95f, 0.56f, 0.34f, 1f);
        [SerializeField] private Color nightLightColor = new Color(0.22f, 0.30f, 0.54f, 1f);
        [SerializeField] private float dayLightIntensity = 1.25f;
        [SerializeField] private float nightLightIntensity = 0.09f;

        [Header("Ambient & Drone Flashlight")]
        [SerializeField] private float dayAmbientIntensity = 1.1f;
        [SerializeField] private float nightAmbientIntensity = 0.16f;
        [SerializeField] private float maxFlashlightIntensity = 42f;
        [Range(0f, 0.8f)]
        [SerializeField] private float flashlightRampStart = 0.15f;

        [Header("Optional HUD")]
        [SerializeField] private Canvas hudCanvas;
        [SerializeField] private TextMeshProUGUI darknessHudText;
        [SerializeField] private Image darknessBarFill;

        [Header("Debug / Preview")]
        [Range(0f, 1f)]
        [SerializeField] private float normalizedDarkness;
        public float NormalizedDarkness => normalizedDarkness;

        private float _elapsed;

        private void Start()
        {
            if (hudCanvas == null && darknessHudText != null)
            {
                hudCanvas = darknessHudText.GetComponentInParent<Canvas>(true);
            }
            if (hudCanvas != null)
            {
                hudCanvas.enabled = true;
            }
            ResolveReferences();
            ApplyDarkness(0f);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float effectiveTime = Mathf.Max(0f, _elapsed - startDelaySeconds);
            float duration = Mathf.Max(1f, darkenDurationSeconds);
            normalizedDarkness = Mathf.Clamp01(effectiveTime / duration);

            ApplyDarkness(normalizedDarkness);
        }

        private void OnDestroy()
        {
            RenderSettings.ambientIntensity = dayAmbientIntensity;
        }

        private void ResolveReferences()
        {
            if (directionalLight == null)
            {
                directionalLight = RenderSettings.sun;
                if (directionalLight == null)
                {
                    Light[] lights = FindObjectsByType<Light>();
                    for (int i = 0; i < lights.Length; i++)
                    {
                        if (lights[i] != null && lights[i].type == LightType.Directional)
                        {
                            directionalLight = lights[i];
                            break;
                        }
                    }
                }
            }

            if (droneFlashlight == null)
            {
                DroneController drone = FindAnyObjectByType<DroneController>();
                if (drone != null)
                {
                    Light[] childLights = drone.GetComponentsInChildren<Light>(true);
                    for (int i = 0; i < childLights.Length; i++)
                    {
                        if (childLights[i] != null && childLights[i].type == LightType.Spot)
                        {
                            droneFlashlight = childLights[i];
                            break;
                        }
                    }
                }
            }
        }

        private void ApplyDarkness(float t)
        {
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

            Color sunColor = eased < 0.55f
                ? Color.Lerp(dayLightColor, duskLightColor, eased / 0.55f)
                : Color.Lerp(duskLightColor, nightLightColor, (eased - 0.55f) / 0.45f);

            if (directionalLight != null)
            {
                directionalLight.color = sunColor;
                directionalLight.intensity = Mathf.Lerp(dayLightIntensity, nightLightIntensity, eased);
            }

            RenderSettings.ambientIntensity = Mathf.Lerp(dayAmbientIntensity, nightAmbientIntensity, eased);

            if (droneFlashlight != null)
            {
                float spotT = Mathf.InverseLerp(flashlightRampStart, 0.85f, eased);
                float smoothSpot = Mathf.SmoothStep(0f, 1f, spotT);
                droneFlashlight.intensity = Mathf.Lerp(2.5f, maxFlashlightIntensity, smoothSpot);
                droneFlashlight.enabled = droneFlashlight.intensity > 0.1f;
            }

            UpdateHud(eased);
        }

        private void UpdateHud(float eased)
        {
            int daylightPct = Mathf.RoundToInt((1f - eased) * 100f);

            if (darknessBarFill != null)
            {
                darknessBarFill.fillAmount = 1f - eased;
                darknessBarFill.color = eased < 0.45f
                    ? new Color(0.98f, 0.80f, 0.24f, 1f)
                    : (eased < 0.78f
                        ? new Color(0.96f, 0.46f, 0.20f, 1f)
                        : new Color(0.32f, 0.56f, 0.98f, 1f));
            }

            if (darknessHudText != null)
            {
                string phase = eased < 0.25f
                    ? "LUZ DE DÍA"
                    : (eased < 0.72f ? "ATARDECER" : "NOCHE • LINTERNA");
                darknessHudText.text = $"{phase}  ({daylightPct}%)";
            }
        }

        [ContextMenu("Preview Darkness From Slider")]
        private void PreviewInEditor()
        {
            ResolveReferences();
            ApplyDarkness(normalizedDarkness);
        }
    }
}
