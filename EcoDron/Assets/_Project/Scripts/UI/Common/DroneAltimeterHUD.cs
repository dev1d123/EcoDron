using EcoDron.Drone;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EcoDron.UI.Common
{
    /// <summary>
    /// Sleek vertical Altimeter bar UI that displays the EcoDron's real-time height
    /// above the ground/water surface via downward raycast. Auto-builds its uGUI elements
    /// so it works seamlessly in every playable scene.
    /// </summary>
    public class DroneAltimeterHUD : MonoBehaviour
    {
        [Header("Altitude Range")]
        [SerializeField] private float maxDisplayAltitude = 14f;
        [SerializeField] private float smoothSpeed = 10f;

        [Header("Color Thresholds")]
        [SerializeField] private Color lowAltitudeColor = new Color(0.18f, 0.92f, 0.48f, 1f);
        [SerializeField] private Color midAltitudeColor = new Color(0.16f, 0.86f, 0.98f, 1f);
        [SerializeField] private Color highAltitudeColor = new Color(1.00f, 0.76f, 0.20f, 1f);

        private Transform _droneTransform;
        private DroneHook _droneHook;

        private RectTransform _fillRect;
        private Image _fillImage;
        private RectTransform _markerRect;
        private Image _markerImage;
        private TextMeshProUGUI _altitudeValueText;

        private float _displayedAltitude;
        private float _barTrackHeight = 250f;
        private bool _uiBuilt;

        private void Start()
        {
            FindDroneIfMissing();
            BuildAltimeterUI();
        }

        private void Update()
        {
            if (!_uiBuilt) return;
            FindDroneIfMissing();
            if (_droneTransform == null) return;

            float rawAltitude = MeasureGroundAltitude();
            _displayedAltitude = Mathf.Lerp(_displayedAltitude, rawAltitude, 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime));

            float normalized = Mathf.Clamp01(_displayedAltitude / Mathf.Max(1f, maxDisplayAltitude));
            Color barColor = EvaluateAltitudeColor(_displayedAltitude);

            if (_fillRect != null)
            {
                _fillRect.sizeDelta = new Vector2(_fillRect.sizeDelta.x, normalized * _barTrackHeight);
            }

            if (_fillImage != null)
            {
                _fillImage.color = barColor;
            }

            if (_markerRect != null)
            {
                _markerRect.anchoredPosition = new Vector2(0f, normalized * _barTrackHeight);
            }

            if (_markerImage != null)
            {
                _markerImage.color = barColor;
            }

            if (_altitudeValueText != null)
            {
                _altitudeValueText.text = $"{_displayedAltitude:0.0}m";
                _altitudeValueText.color = barColor;
            }
        }

        private float MeasureGroundAltitude()
        {
            Vector3 origin = _droneTransform.position;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, maxDisplayAltitude + 25f, ~0, QueryTriggerInteraction.Ignore);

            float closestDist = float.MaxValue;
            Transform attachedRoot = (_droneHook != null && _droneHook.AttachedCargo != null)
                ? _droneHook.AttachedCargo.transform
                : null;

            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitT = hits[i].transform;
                if (hitT == null) continue;
                if (hitT.IsChildOf(_droneTransform) || hitT == _droneTransform) continue;
                if (attachedRoot != null && (hitT.IsChildOf(attachedRoot) || hitT == attachedRoot)) continue;

                if (hits[i].distance < closestDist)
                {
                    closestDist = hits[i].distance;
                }
            }

            if (closestDist < float.MaxValue)
            {
                return Mathf.Max(0f, closestDist);
            }

            return Mathf.Max(0f, origin.y);
        }

        private Color EvaluateAltitudeColor(float altitude)
        {
            if (altitude < 2.8f) return lowAltitudeColor;
            if (altitude < 7.5f) return midAltitudeColor;
            return highAltitudeColor;
        }

        private void FindDroneIfMissing()
        {
            if (_droneTransform == null)
            {
                DroneController ctrl = GetComponent<DroneController>() ?? FindAnyObjectByType<DroneController>();
                if (ctrl != null)
                {
                    _droneTransform = ctrl.transform;
                    _droneHook = ctrl.GetComponent<DroneHook>();
                }
            }
        }

        private void BuildAltimeterUI()
        {
            if (_uiBuilt) return;
            _uiBuilt = true;

            // Attach to existing ScreenSpaceOverlay Canvas or create a dedicated HUD canvas
            Canvas targetCanvas = null;
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].renderMode == RenderMode.ScreenSpaceOverlay && canvases[i].isRootCanvas)
                {
                    targetCanvas = canvases[i];
                    break;
                }
            }

            if (targetCanvas == null)
            {
                GameObject canvasGo = new GameObject("Canvas_DroneAltimeter");
                targetCanvas = canvasGo.AddComponent<Canvas>();
                targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                targetCanvas.sortingOrder = 10;
                CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
            }

            // Outer Frosted Dark Panel anchored on Right-Center
            GameObject panelGo = CreateUIObject("HUD_Altimeter", targetCanvas.transform);
            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(1f, 0.5f);
            panelRt.anchorMax = new Vector2(1f, 0.5f);
            panelRt.pivot = new Vector2(1f, 0.5f);
            panelRt.anchoredPosition = new Vector2(-28f, -15f);
            panelRt.sizeDelta = new Vector2(82f, 344f);

            Image panelBg = panelGo.AddComponent<Image>();
            panelBg.color = new Color(0.05f, 0.11f, 0.16f, 0.82f);
            panelBg.raycastTarget = false;

            // Title "ALT"
            CreateTmpLabel("Label_Title", panelGo.transform, "ALT", 15f, new Color(0.75f, 0.88f, 0.94f, 0.9f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(74f, 24f));

            // Vertical Track Background
            GameObject trackGo = CreateUIObject("Bar_Track", panelGo.transform);
            RectTransform trackRt = trackGo.GetComponent<RectTransform>();
            trackRt.anchorMin = new Vector2(0.5f, 0.5f);
            trackRt.anchorMax = new Vector2(0.5f, 0.5f);
            trackRt.pivot = new Vector2(0.5f, 0.5f);
            trackRt.anchoredPosition = new Vector2(-8f, 2f);
            trackRt.sizeDelta = new Vector2(14f, _barTrackHeight);
            Image trackImg = trackGo.AddComponent<Image>();
            trackImg.color = new Color(1f, 1f, 1f, 0.14f);
            trackImg.raycastTarget = false;

            // Fill Bar anchored to bottom of track
            GameObject fillGo = CreateUIObject("Bar_Fill", trackGo.transform);
            _fillRect = fillGo.GetComponent<RectTransform>();
            _fillRect.anchorMin = new Vector2(0.5f, 0f);
            _fillRect.anchorMax = new Vector2(0.5f, 0f);
            _fillRect.pivot = new Vector2(0.5f, 0f);
            _fillRect.anchoredPosition = Vector2.zero;
            _fillRect.sizeDelta = new Vector2(14f, 40f);
            _fillImage = fillGo.AddComponent<Image>();
            _fillImage.color = lowAltitudeColor;
            _fillImage.raycastTarget = false;

            // Tick Marks along the right side of the bar (0m to max)
            int tickCount = 7;
            for (int i = 0; i <= tickCount; i++)
            {
                float frac = (float)i / tickCount;
                GameObject tickGo = CreateUIObject($"Tick_{i}", trackGo.transform);
                RectTransform tickRt = tickGo.GetComponent<RectTransform>();
                tickRt.anchorMin = new Vector2(1f, 0f);
                tickRt.anchorMax = new Vector2(1f, 0f);
                tickRt.pivot = new Vector2(0f, 0.5f);
                tickRt.anchoredPosition = new Vector2(5f, frac * _barTrackHeight);
                tickRt.sizeDelta = new Vector2(i % 2 == 0 ? 12f : 7f, 2f);
                Image tickImg = tickGo.AddComponent<Image>();
                tickImg.color = new Color(0.85f, 0.95f, 1f, i % 2 == 0 ? 0.65f : 0.35f);
                tickImg.raycastTarget = false;
            }

            // Moving Needle Marker
            GameObject markerGo = CreateUIObject("Bar_Marker", trackGo.transform);
            _markerRect = markerGo.GetComponent<RectTransform>();
            _markerRect.anchorMin = new Vector2(0.5f, 0f);
            _markerRect.anchorMax = new Vector2(0.5f, 0f);
            _markerRect.pivot = new Vector2(0.5f, 0.5f);
            _markerRect.anchoredPosition = new Vector2(0f, 40f);
            _markerRect.sizeDelta = new Vector2(26f, 6f);
            _markerImage = markerGo.AddComponent<Image>();
            _markerImage.color = Color.white;
            _markerImage.raycastTarget = false;

            // Bottom Live Numeric Readout ("2.4m")
            _altitudeValueText = CreateTmpLabel("Label_Value", panelGo.transform, "0.0m", 17f, lowAltitudeColor,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(76f, 28f));
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static TextMeshProUGUI CreateTmpLabel(
            string name,
            Transform parent,
            string text,
            float fontSize,
            Color color,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 anchoredPos,
            Vector2 sizeDelta)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
