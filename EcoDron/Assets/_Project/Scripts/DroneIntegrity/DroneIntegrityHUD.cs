using EcoDron.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace EcoDron.Drone
{
    // Let the altimeter select its own overlay in Start before creating ours.
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent, RequireComponent(typeof(DroneIntegrityController))]
    public sealed class DroneIntegrityHUD : MonoBehaviour
    {
        [SerializeField] private Sprite roundedBackground;
        [SerializeField] private LevelObjectiveController levelObjective;
        [SerializeField] private GameObject levelPanel;
        [SerializeField] private TMP_Text levelTitle;

        private const float Margin = 28f;
        private const float ExpandedHeight = 132f;
        private static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);
        private static readonly Color PanelColor = new Color32(8, 26, 38, 222);
        private static readonly Color Accent = new Color32(114, 232, 225, 255);
        private static readonly Color Green = new Color32(51, 235, 144, 255);
        private static readonly Color Amber = new Color32(255, 185, 54, 255);
        private static readonly Color Red = new Color32(255, 83, 89, 255);

        private DroneIntegrityController controller;
        private Canvas hud;
        private RectTransform safeArea;
        private Rect lastSafeArea;
        private Vector2Int lastScreenSize;
        private Image fill;
        private TMP_Text percentage, status;
        private RectTransform objectiveCard;
        private TMP_Text objectiveText, counter;
        private string objectiveLabel;
        private int objectiveCurrent, objectiveTarget;
        private bool customObjective, restoreLevelPanel;
        private Image controls;
        private GameObject shortcuts;

        private void Start()
        {
            controller = GetComponent<DroneIntegrityController>();
            hud = new GameObject("Canvas_DroneIntegrity").AddComponent<Canvas>();
            hud.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = hud.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            safeArea = CreateRect(hud.transform, "SafeArea", Vector2.zero, 0, 0, 0, 0);
            BuildObjective();
            BuildIntegrity();
            BuildControls();
            ShowHud();
        }

        private void OnEnable()
        {
            if (hud) ShowHud();
        }

        private void ShowHud()
        {
            hud.gameObject.SetActive(true);
            // Run after CanvasScaler, including the first frame of a resolution change.
            Canvas.preWillRenderCanvases += UpdateSafeArea;
            controller.OnIntegrityChanged += UpdateDisplay;
            UpdateDisplay(controller.NormalizedIntegrity);
            RefreshObjective();
            restoreLevelPanel = levelPanel && levelPanel.activeSelf;
            if (restoreLevelPanel) levelPanel.SetActive(false);
        }

        private void OnDisable()
        {
            Canvas.preWillRenderCanvases -= UpdateSafeArea;
            if (controller) controller.OnIntegrityChanged -= UpdateDisplay;
            if (hud) hud.gameObject.SetActive(false);
            if (restoreLevelPanel && levelPanel) levelPanel.SetActive(true);
        }

        private void OnDestroy()
        {
            if (hud) Destroy(hud.gameObject);
        }

        private void Update()
        {
            if (!customObjective && levelObjective &&
                (objectiveCurrent != levelObjective.DepositedCount || objectiveTarget != levelObjective.TotalTrashCount))
                RefreshObjective();

#if ENABLE_INPUT_SYSTEM
            bool pressed = Keyboard.current != null && Keyboard.current.iKey.wasPressedThisFrame;
#else
            bool pressed = Input.GetKeyDown(KeyCode.I);
#endif
            if (pressed) SetControlsExpanded(!shortcuts.activeSelf);
        }

        private void UpdateSafeArea()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            var area = Screen.safeArea;
            if (size.x <= 0 || size.y <= 0) return;
            if (size == lastScreenSize && area == lastSafeArea) return;
            lastScreenSize = size;
            lastSafeArea = area;
            safeArea.anchorMin = area.min / (Vector2)size;
            safeArea.anchorMax = area.max / (Vector2)size;
            if (shortcuts.activeSelf) SetControlsExpanded(true);
        }

        private void BuildObjective()
        {
            objectiveCard = Panel("Objective", Vector2.up, Margin, -Margin, 432, 80).rectTransform;
            objectiveText = Label(objectiveCard, "Label", Vector2.up, 20, -14, 310, 52, 20, Color.white);
            objectiveText.textWrappingMode = TextWrappingModes.Normal;
            objectiveText.maxVisibleLines = 2;
            objectiveText.enableAutoSizing = true;
            objectiveText.fontSizeMin = 16;
            objectiveText.fontSizeMax = 20;
            objectiveText.lineSpacing = 6f;
            if (!customObjective && levelObjective)
            {
                objectiveLabel = levelTitle
                    ? $"<size=16><color=#BED7E0>{levelTitle.text}</color></size>\nBasura en el tacho"
                    : "Basura en el tacho";
            }
            counter = Label(objectiveCard, "Counter", Vector2.one, -20, -10, 76, 60, 25, Accent);
            counter.alignment = TextAlignmentOptions.Right;
            counter.enableAutoSizing = true;
            counter.fontSizeMin = 14;
            counter.fontSizeMax = 25;
        }

        public void SetObjective(string label, int current, int target)
        {
            // A level may assign its objective before this component's Start.
            customObjective = true;
            objectiveLabel = label;
            objectiveCurrent = current;
            objectiveTarget = target;
            if (objectiveCard) RefreshObjective();
        }

        private void RefreshObjective()
        {
            if (!customObjective && levelObjective)
            {
                objectiveCurrent = levelObjective.DepositedCount;
                objectiveTarget = levelObjective.TotalTrashCount;
            }

            bool visible = !string.IsNullOrWhiteSpace(objectiveLabel) && objectiveTarget > 0;
            objectiveCard.gameObject.SetActive(visible);
            if (!visible) return;
            objectiveText.richText = !customObjective;
            objectiveText.text = objectiveLabel.Trim();
            counter.text = $"{Mathf.Clamp(objectiveCurrent, 0, objectiveTarget)}/{objectiveTarget}";
        }

        private void BuildIntegrity()
        {
            var card = Panel("Integrity", Vector2.zero, Margin, Margin, 320, 114).rectTransform;
            Label(card, "Title", Vector2.up, 20, -12, 180, 32, 19, Color.white).text = "INTEGRIDAD";
            percentage = Label(card, "Percentage", Vector2.one, -20, -12, 96, 32, 26, Green);
            percentage.alignment = TextAlignmentOptions.Right;

            var track = CreateRect(card, "Track", Vector2.up, 20, -53, 280, 10);
            Background(track, new Color32(57, 79, 92, 255));
            fill = Background(CreateRect(track, "Fill", Vector2.zero, 0, 0, 0, 0), Green);
            status = Label(card, "Status", Vector2.zero, 20, 13, 280, 28, 17, Green);
        }

        private void UpdateDisplay(float value)
        {
            float fraction = Mathf.Clamp01(value);
            int percent = fraction > 0f ? Mathf.Max(1, Mathf.RoundToInt(fraction * 100f)) : 0;
            Color tint = fraction < 0.5f
                ? Color.Lerp(Red, Amber, Mathf.InverseLerp(0.2f, 0.5f, fraction))
                : Color.Lerp(Amber, Green, Mathf.InverseLerp(0.5f, 0.8f, fraction));

            percentage.SetText("{0}%", percent);
            fill.rectTransform.anchorMax = new Vector2(fraction, 1f);
            fill.color = percentage.color = status.color = tint;
            status.text = percent >= 80 ? "ÓPTIMO" :
                          percent >= 50 ? "DESGASTE LEVE" :
                          percent > 20 ? "DAÑO MODERADO" : "CRÍTICO";
        }

        private void BuildControls()
        {
            controls = Panel("Controls", Vector2.right, -Margin, Margin, 160, 48);
            var caption = Label(controls.transform, "Toggle", Vector2.up, 0, 0, 0, 48, 19, Color.white);
            caption.rectTransform.anchorMax = Vector2.one;
            caption.alignment = TextAlignmentOptions.Center;
            caption.text = "[I] Controles";

            var body = CreateRect(controls.transform, "Shortcuts", Vector2.zero, 20, 12, 252, 76);
            shortcuts = body.gameObject;
            var keys = Label(body, "Keys", Vector2.up, 0, 0, 114, 76, 18, Accent);
            var actions = Label(body, "Actions", Vector2.one, 0, 0, 122, 76, 18, Color.white);
            keys.lineSpacing = actions.lineSpacing = 5f;
            keys.text = "WASD\nEspacio / Q\nClic / F";
            actions.alignment = TextAlignmentOptions.Right;
            actions.text = "Mover dron\nSubir / bajar\nGarra";
            SetControlsExpanded(false);
        }

        private void SetControlsExpanded(bool expanded)
        {
            shortcuts.SetActive(expanded);
            controls.rectTransform.sizeDelta = expanded ? new Vector2(292, ExpandedHeight) : new Vector2(160, 48);
            controls.pixelsPerUnitMultiplier = expanded ? 2f : 1f;
            controls.rectTransform.localScale = Vector3.one;
            if (!expanded) return;

            // Reserve the middle half of the reference height for the existing altimeter.
            float belowCenter = (lastScreenSize.y * 0.5f - lastSafeArea.yMin) / hud.scaleFactor;
            float available = belowCenter - ReferenceResolution.y * 0.25f - Margin;
            controls.rectTransform.localScale = Vector3.one * Mathf.Clamp(available / ExpandedHeight, 0.6f, 1f);
        }

        private Image Panel(string name, Vector2 corner, float x, float y, float width, float height)
        {
            var image = Background(CreateRect(safeArea, name, corner, x, y, width, height), PanelColor);
            image.sprite = roundedBackground;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2f;
            return image;
        }

        private static Image Background(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            return image;
        }

        private static TMP_Text Label(Transform parent, string name, Vector2 corner, float x, float y,
            float width, float height, int size, Color color)
        {
            var rect = CreateRect(parent, name, corner, x, y, width, height);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.raycastTarget = false;
            label.richText = false;
            label.fontStyle = FontStyles.Bold;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Left;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Truncate;
            return label;
        }

        private static RectTransform CreateRect(Transform parent, string name, Vector2 corner,
            float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }
    }
}
