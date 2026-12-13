using EcoDron.Drone;
using EcoDron.Gameplay;
using EcoDron.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

namespace EcoDron.UI.Level
{
    /// <summary>
    /// Standard in-level HUD shared by every level (built at runtime by <see cref="LevelSessionController"/>):
    /// level + objective card (top-left), fuel and score cards (top-right), controls hint (bottom-center),
    /// crash feedback, and the victory / defeat result popup.
    /// Level-specific gauges (altimeter, wind, sunlight) keep their own widgets.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LevelHUD : MonoBehaviour
    {
        private static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);
        private const float Margin = 32f;
        private const float CardHeight = 150f;
        private const float ScoreCardWidth = 340f;
        private const float HintVisibleSeconds = 12f;

        private static readonly Color PanelColor = new Color32(8, 26, 38, 228);
        private static readonly Color TrackColor = new Color32(255, 255, 255, 28);
        private static readonly Color Accent = new Color32(114, 232, 225, 255);
        private static readonly Color Green = new Color32(51, 235, 144, 255);
        private static readonly Color Amber = new Color32(255, 185, 54, 255);
        private static readonly Color Red = new Color32(255, 83, 89, 255);
        private static readonly Color Dim = new Color32(172, 199, 210, 255);
        private static readonly Color Blue = new Color32(59, 130, 246, 255);

        private static Sprite _roundedSprite;
        private static Sprite _circleSprite;

        private LevelSessionController _session;
        private LevelRunManager _run;
        private LevelObjectiveController _objective;
        private TMP_FontAsset _bold;
        private TMP_FontAsset _regular;
        private Sprite _starOn;
        private Sprite _starOff;

        private Canvas _canvas;
        private TextMeshProUGUI _objectiveText;
        private TextMeshProUGUI _objectiveCounter;
        private Image _objectivePill;
        private TextMeshProUGUI _fuelValue;
        private TextMeshProUGUI _fuelCaption;
        private RectTransform _fuelFill;
        private Image _fuelFillImage;
        private RectTransform _scoreCard;
        private TextMeshProUGUI _scoreValue;
        private TextMeshProUGUI _scoreCaption;
        private Image[] _pips;
        private RectTransform _integrityFill;
        private Image _integrityFillImage;
        private RectTransform _integrityGhost;
        private float _integrityShown = 1f;
        private float _ghostValue = 1f;
        private float _ghostHold;
        private TextMeshProUGUI _penaltyText;
        private CanvasGroup _hintGroup;
        private TextMeshProUGUI _hintText;
        private Image _hitFlash;

        private UIPopupWindow _popup;
        private TextMeshProUGUI _popupTitle;
        private TextMeshProUGUI _popupMessage;
        private TextMeshProUGUI _popupStats;
        private GameObject _starsRow;
        private Image[] _popupStars;
        private GameObject _nextButton;

        private float _hintTimer = HintVisibleSeconds;
        private float _flash;
        private float _shake;
        private float _penaltyTimer;
        private float _popupDelay = -1f;
        private Vector2 _scoreCardHome;

        public void Initialize(
            LevelSessionController session,
            LevelRunManager run,
            string scenarioTitle,
            string levelTitle,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont,
            Sprite starFilled,
            Sprite starEmpty)
        {
            _session = session;
            _run = run;
            _bold = boldFont != null ? boldFont : TMP_Settings.defaultFontAsset;
            _regular = regularFont != null ? regularFont : _bold;
            _starOn = starFilled;
            _starOff = starEmpty;

            BuildCanvas();
            EnsureEventSystem();
            BuildLevelCard(scenarioTitle, levelTitle);
            BuildScoreCard();
            BuildFuelCard();
            BuildControlsHint();
            BuildHitFlash();
            BuildResultPopup();

            _run.OnFuelChanged += HandleFuelChanged;
            _run.OnImpact += HandleImpact;
            _run.OnIntegrityChanged += HandleIntegrityChanged;
            _run.OnStateChanged += HandleStateChanged;

            _objective = FindFirstObjectByType<LevelObjectiveController>();
            if (_objective != null)
            {
                _objective.OnProgressChanged += HandleObjectiveProgress;
                _objectiveText.text = _objective.ObjectiveLabel;
                HandleObjectiveProgress(_objective.DepositedCount, Mathf.Max(1, _objective.TotalTrashCount));
            }
            else
            {
                _objectiveText.text = "Explora el nivel y recoge la basura";
                _objectivePill.gameObject.SetActive(false);
            }

            HandleFuelChanged(_run.Fuel, _run.StartFuel);
            HandleIntegrityChanged(_run.Integrity / 100f);
            RefreshCrashes();
        }

        private void OnDestroy()
        {
            if (_run != null)
            {
                _run.OnFuelChanged -= HandleFuelChanged;
                _run.OnImpact -= HandleImpact;
                _run.OnIntegrityChanged -= HandleIntegrityChanged;
                _run.OnStateChanged -= HandleStateChanged;
            }

            if (_objective != null)
            {
                _objective.OnProgressChanged -= HandleObjectiveProgress;
            }
        }

        private void Start()
        {
            DroneController drone = FindFirstObjectByType<DroneController>();
            _hintText.text = drone != null && drone.IsFull3DFlight
                ? "<b>WASD</b> Volar   •   <b>Espacio / E</b> Subir   •   <b>Shift / Q</b> Bajar   •   <b>Clic / F</b> Garra   •   <b>C</b> Cámara   •   <b>H</b> Ayuda   •   <b>ESC</b> Ruta"
                : "<b>WASD</b> Volar   •   <b>Clic / Espacio</b> Garra   •   <b>H</b> Ayuda   •   <b>ESC</b> Ruta";

            // The classroom tutorial already teaches the controls in the same screen area.
            GameObject tutorial = GameObject.Find("Panel_TutorialGuide");
            if (tutorial != null && tutorial.activeInHierarchy)
            {
                _hintTimer = 0f;
                _hintGroup.alpha = 0f;
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (HelpPressed())
            {
                _hintTimer = _hintTimer > 0f ? 0f : HintVisibleSeconds;
            }

            _hintTimer -= dt;
            float hintTarget = _hintTimer > 0f ? 1f : 0f;
            _hintGroup.alpha = Mathf.MoveTowards(_hintGroup.alpha, hintTarget, dt * 2.5f);

            if (_flash > 0f)
            {
                _flash = Mathf.Max(0f, _flash - dt * 1.6f);
                _hitFlash.color = new Color(Red.r, Red.g, Red.b, _flash * 0.32f);
            }

            if (_shake > 0f)
            {
                _shake = Mathf.Max(0f, _shake - dt * 3f);
                _scoreCard.anchoredPosition = _scoreCardHome + Random.insideUnitCircle * (14f * _shake);
            }

            if (_ghostHold > 0f) _ghostHold -= dt;
            else if (_ghostValue > _integrityShown) _ghostValue = Mathf.MoveTowards(_ghostValue, _integrityShown, dt * 0.6f);
            _integrityGhost.anchorMax = new Vector2(_ghostValue, 1f);

            if (_penaltyTimer > 0f)
            {
                _penaltyTimer = Mathf.Max(0f, _penaltyTimer - dt);
                float k = 1f - _penaltyTimer / 1.2f;
                _penaltyText.rectTransform.anchoredPosition = new Vector2(-24f, -CardHeight - 8f - k * 40f);
                _penaltyText.alpha = 1f - k;
            }

            if (_run != null && _run.State == LevelRunState.Playing && _run.Fuel < 2f)
            {
                float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f));
                _fuelValue.color = new Color(Red.r, Red.g, Red.b, pulse);
            }

            if (_popupDelay >= 0f)
            {
                _popupDelay -= dt;
                if (_popupDelay < 0f)
                {
                    Time.timeScale = 0f;
                    _popup.Open();
                }
            }
        }

        private static bool HelpPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.H);
#endif
        }

        // ------------------------------------------------------------------ events

        private void HandleObjectiveProgress(int deposited, int total)
        {
            total = Mathf.Max(1, total);
            _objectiveCounter.text = $"{Mathf.Min(deposited, total)} / {total}";
            bool done = deposited >= total;
            _objectivePill.color = done ? new Color(Green.r, Green.g, Green.b, 0.35f) : new Color(Accent.r, Accent.g, Accent.b, 0.18f);
            _objectiveCounter.color = done ? Green : Color.white;
        }

        private void HandleFuelChanged(float fuel, float startFuel)
        {
            float fraction = startFuel > 0f ? Mathf.Clamp01(fuel / startFuel) : 0f;
            _fuelFill.anchorMax = new Vector2(fraction, 1f);
            Color barColor = fraction > 0.5f ? Green : fraction > 0.25f ? Amber : Red;
            _fuelFillImage.color = barColor;
            _fuelValue.text = fuel.ToString("0.0");
            if (fuel >= 2f) _fuelValue.color = Color.white;
        }

        private void HandleImpact(Vector3 point, Vector3 normal, float severity, float damage, bool hardCrash)
        {
            if (damage <= 0f) return;

            // Feedback scales with the force of the hit.
            _flash = Mathf.Max(_flash, Mathf.Lerp(0.35f, 1f, severity));
            _shake = Mathf.Max(_shake, Mathf.Lerp(0.3f, 1f, severity));
            _penaltyTimer = 1.2f;
            _penaltyText.text = $"-{Mathf.Max(1, Mathf.RoundToInt(damage))}%";
            _ghostHold = 0.45f;
            if (hardCrash) RefreshCrashes();
        }

        private void HandleIntegrityChanged(float normalized)
        {
            _integrityShown = normalized;
            int score = _run.Score;
            _scoreValue.text = $"{score}%";
            Color color = normalized > 0.6f ? Green : normalized > 0.3f ? Amber : Red;
            _scoreValue.color = normalized > 0.6f ? Color.white : color;
            _integrityFillImage.color = color;
            _integrityFill.anchorMax = new Vector2(normalized, 1f);
            if (_ghostValue < normalized) _ghostValue = normalized;
        }

        private void RefreshCrashes()
        {
            int collisions = _run.Collisions;
            _scoreCaption.text = $"Choques fuertes {collisions} / {LevelRunManager.MaxCollisions}";

            for (int i = 0; i < _pips.Length; i++)
            {
                bool lost = i >= LevelRunManager.MaxCollisions - collisions;
                _pips[i].color = lost ? Red : new Color(1f, 1f, 1f, 0.25f);
            }
        }

        private void HandleStateChanged(LevelRunState state)
        {
            if (state == LevelRunState.Won)
            {
                string levelLabel = _session != null ? _session.CurrentLevelDisplayLabel : "el nivel";
                _popupTitle.text = "¡NIVEL COMPLETADO!";
                _popupTitle.color = Green;
                _popupMessage.text = $"¡Excelente trabajo! Dejaste limpio <b>{levelLabel}</b>.";
                _popupStats.text =
                    $"Integridad <b>{_run.Score}%</b>     •     Choques fuertes <b>{_run.Collisions} / {LevelRunManager.MaxCollisions}</b>\n" +
                    $"Combustible sobrante <b>{_run.Fuel:0.0}</b>  <color=#72E8E1>→ se suma al siguiente nivel</color>";
                _starsRow.SetActive(true);
                _popupStats.rectTransform.anchoredPosition = new Vector2(-320f, -282f);
                for (int i = 0; i < _popupStars.Length; i++)
                {
                    bool earned = i < _run.StarsEarned;
                    if (_starOn != null && _starOff != null)
                    {
                        _popupStars[i].sprite = earned ? _starOn : _starOff;
                        _popupStars[i].color = Color.white;
                    }
                    else
                    {
                        _popupStars[i].color = earned ? Amber : TrackColor;
                    }
                }
                _nextButton.SetActive(true);
                _popupDelay = 0.8f;
            }
            else if (state == LevelRunState.Lost)
            {
                _popupTitle.text = "¡MISIÓN FALLIDA!";
                _popupTitle.color = Red;
                _popupMessage.text = _run.LoseReason == LevelLoseReason.OutOfFuel
                    ? "El dron se quedó <b>sin combustible</b>.\nVuela directo al objetivo para gastar menos."
                    : _run.LoseReason == LevelLoseReason.Destroyed
                        ? "¡La integridad del dron llegó a <b>0%</b>!\nLos golpes fuertes y los roces lo destrozaron."
                        : $"El dron sufrió <b>{LevelRunManager.MaxCollisions} choques fuertes</b> y quedó averiado.\nEsquiva los obstáculos con cuidado.";
                _popupStats.text =
                    $"Integridad <b>{_run.Score}%</b>     •     Choques fuertes <b>{_run.Collisions} / {LevelRunManager.MaxCollisions}</b>\n" +
                    $"Combustible <b>{_run.Fuel:0.0}</b>";
                _starsRow.SetActive(false);
                _popupStats.rectTransform.anchoredPosition = new Vector2(-320f, -200f);
                _nextButton.SetActive(false);
                // Let the last crash sparks play before freezing the game.
                _popupDelay = 0.9f;
            }
        }

        // ------------------------------------------------------------------ building

        private void BuildCanvas()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
        }

        private static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;

            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            go.AddComponent<InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        private void BuildLevelCard(string scenarioTitle, string levelTitle)
        {
            RectTransform card = Panel(transform, "Card_Level", new Vector2(0f, 1f), new Vector2(Margin, -Margin), new Vector2(640f, CardHeight), PanelColor);
            Panel(card, "Accent", new Vector2(0f, 1f), new Vector2(12f, -18f), new Vector2(6f, CardHeight - 36f), Accent);

            Label(card, "Text_Scenario", new Vector2(0f, 1f), new Vector2(34f, -16f), new Vector2(580f, 26f), scenarioTitle.ToUpperInvariant(), 18f, Accent, true, TextAlignmentOptions.Left);
            Label(card, "Text_Level", new Vector2(0f, 1f), new Vector2(34f, -42f), new Vector2(590f, 40f), levelTitle, 30f, Color.white, true, TextAlignmentOptions.Left);
            Panel(card, "Divider", new Vector2(0f, 1f), new Vector2(34f, -92f), new Vector2(580f, 2f), TrackColor).GetComponent<Image>().sprite = null;

            _objectiveText = Label(card, "Text_Objective", new Vector2(0f, 1f), new Vector2(34f, -102f), new Vector2(440f, 36f), string.Empty, 21f, Color.white, false, TextAlignmentOptions.Left);
            _objectiveText.enableAutoSizing = true;
            _objectiveText.fontSizeMin = 14f;
            _objectiveText.fontSizeMax = 21f;

            RectTransform pill = Panel(card, "Pill_Counter", new Vector2(1f, 1f), new Vector2(-20f, -100f), new Vector2(124f, 40f), new Color(Accent.r, Accent.g, Accent.b, 0.18f));
            _objectivePill = pill.GetComponent<Image>();
            _objectiveCounter = Label(pill, "Text_Counter", Vector2.zero, Vector2.zero, Vector2.zero, "0 / 0", 22f, Color.white, true, TextAlignmentOptions.Center);
            Stretch(_objectiveCounter.rectTransform);
        }

        private void BuildScoreCard()
        {
            _scoreCard = Panel(transform, "Card_Integrity", new Vector2(1f, 1f), new Vector2(-Margin, -Margin), new Vector2(ScoreCardWidth, CardHeight), PanelColor);
            _scoreCardHome = _scoreCard.anchoredPosition;

            Label(_scoreCard, "Text_Title", new Vector2(0f, 1f), new Vector2(24f, -16f), new Vector2(200f, 26f), "INTEGRIDAD", 18f, Accent, true, TextAlignmentOptions.Left);
            _scoreValue = Label(_scoreCard, "Text_Value", new Vector2(1f, 1f), new Vector2(-22f, -8f), new Vector2(150f, 52f), "100%", 40f, Color.white, true, TextAlignmentOptions.Right);

            RectTransform track = Panel(_scoreCard, "Bar_Track", new Vector2(0f, 1f), new Vector2(24f, -76f), new Vector2(ScoreCardWidth - 48f, 22f), TrackColor);
            _integrityGhost = StretchBar(track, "Bar_Ghost", new Color(1f, 1f, 1f, 0.85f)).rectTransform;
            _integrityFillImage = StretchBar(track, "Bar_Fill", Green);
            _integrityFill = _integrityFillImage.rectTransform;

            _scoreCaption = Label(_scoreCard, "Text_Caption", new Vector2(0f, 1f), new Vector2(24f, -112f), new Vector2(200f, 26f), string.Empty, 17f, Dim, false, TextAlignmentOptions.Left);

            _pips = new Image[LevelRunManager.MaxCollisions];
            for (int i = 0; i < _pips.Length; i++)
            {
                RectTransform pip = Rect(_scoreCard, $"Pip_{i + 1}", new Vector2(1f, 1f), new Vector2(-24f - (LevelRunManager.MaxCollisions - 1 - i) * 22f, -116f), new Vector2(16f, 16f));
                _pips[i] = pip.gameObject.AddComponent<Image>();
                _pips[i].sprite = CircleSprite();
                _pips[i].raycastTarget = false;
            }

            _penaltyText = Label(transform, "Text_Penalty", new Vector2(1f, 1f), new Vector2(-24f, -CardHeight - 8f), new Vector2(200f, 44f), string.Empty, 34f, Red, true, TextAlignmentOptions.Right);
            _penaltyText.alpha = 0f;
        }

        private static Image StretchBar(Transform track, string name, Color color)
        {
            RectTransform rt = Rect(track, name, Vector2.zero, Vector2.zero, Vector2.zero);
            Stretch(rt);
            Image image = rt.gameObject.AddComponent<Image>();
            image.sprite = RoundedSprite();
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 2f;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private void BuildFuelCard()
        {
            RectTransform card = Panel(transform, "Card_Fuel", new Vector2(1f, 1f), new Vector2(-Margin - ScoreCardWidth - 16f, -Margin), new Vector2(380f, CardHeight), PanelColor);

            Label(card, "Text_Title", new Vector2(0f, 1f), new Vector2(24f, -16f), new Vector2(200f, 26f), "COMBUSTIBLE", 18f, Accent, true, TextAlignmentOptions.Left);
            _fuelValue = Label(card, "Text_Value", new Vector2(1f, 1f), new Vector2(-22f, -8f), new Vector2(150f, 52f), "10.0", 40f, Color.white, true, TextAlignmentOptions.Right);

            RectTransform track = Panel(card, "Bar_Track", new Vector2(0f, 1f), new Vector2(24f, -76f), new Vector2(332f, 22f), TrackColor);
            _fuelFill = Rect(track, "Bar_Fill", Vector2.zero, Vector2.zero, Vector2.zero);
            _fuelFill.anchorMin = Vector2.zero;
            _fuelFill.anchorMax = Vector2.one;
            _fuelFill.offsetMin = Vector2.zero;
            _fuelFill.offsetMax = Vector2.zero;
            _fuelFillImage = _fuelFill.gameObject.AddComponent<Image>();
            _fuelFillImage.sprite = RoundedSprite();
            _fuelFillImage.type = Image.Type.Sliced;
            _fuelFillImage.pixelsPerUnitMultiplier = 2f;
            _fuelFillImage.color = Green;
            _fuelFillImage.raycastTarget = false;

            string carried = _run.CarriedFuel > 0.05f
                ? $"Base 10  •  <color=#72E8E1>+{_run.CarriedFuel:0.0} del nivel anterior</color>"
                : "Base 10  •  Se gasta con el tiempo";
            _fuelCaption = Label(card, "Text_Caption", new Vector2(0f, 1f), new Vector2(24f, -112f), new Vector2(340f, 26f), carried, 17f, Dim, false, TextAlignmentOptions.Left);
        }

        private void BuildControlsHint()
        {
            RectTransform pill = Panel(transform, "Hint_Controls", new Vector2(0.5f, 0f), new Vector2(0f, Margin), new Vector2(1100f, 52f), PanelColor);
            pill.pivot = new Vector2(0.5f, 0f);
            pill.anchoredPosition = new Vector2(0f, Margin);
            _hintGroup = pill.gameObject.AddComponent<CanvasGroup>();
            _hintGroup.blocksRaycasts = false;
            _hintText = Label(pill, "Text_Hint", Vector2.zero, Vector2.zero, Vector2.zero, string.Empty, 20f, Color.white, false, TextAlignmentOptions.Center);
            Stretch(_hintText.rectTransform);
        }

        private void BuildHitFlash()
        {
            RectTransform rt = Rect(transform, "Flash_Hit", Vector2.zero, Vector2.zero, Vector2.zero);
            Stretch(rt);
            rt.SetAsFirstSibling();
            _hitFlash = rt.gameObject.AddComponent<Image>();
            _hitFlash.color = new Color(Red.r, Red.g, Red.b, 0f);
            _hitFlash.raycastTarget = false;
        }

        private void BuildResultPopup()
        {
            RectTransform root = Rect(transform, "Popup_Result", Vector2.zero, Vector2.zero, Vector2.zero);
            Stretch(root);
            Image dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.62f);

            RectTransform card = Panel(root, "Card", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 500f), new Color32(10, 32, 46, 245));
            card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = Vector2.zero;

            _popupTitle = Label(card, "Text_Title", new Vector2(0.5f, 1f), new Vector2(-330f, -34f), new Vector2(660f, 66f), string.Empty, 52f, Green, true, TextAlignmentOptions.Center);
            _popupMessage = Label(card, "Text_Message", new Vector2(0.5f, 1f), new Vector2(-320f, -104f), new Vector2(640f, 70f), string.Empty, 23f, Color.white, false, TextAlignmentOptions.Center);

            _starsRow = Rect(card, "Stars", new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(300f, 88f)).gameObject;
            _popupStars = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                float size = i == 1 ? 88f : 72f;
                RectTransform star = Rect(_starsRow.transform, $"Star_{i + 1}", new Vector2(0f, 1f), new Vector2(50f + i * 100f - size * 0.5f, i == 1 ? 0f : -10f), new Vector2(size, size));
                _popupStars[i] = star.gameObject.AddComponent<Image>();
                _popupStars[i].sprite = _starOff != null ? _starOff : CircleSprite();
                _popupStars[i].preserveAspect = true;
                _popupStars[i].raycastTarget = false;
            }

            _popupStats = Label(card, "Text_Stats", new Vector2(0.5f, 1f), new Vector2(-320f, -282f), new Vector2(640f, 80f), string.Empty, 21f, Dim, false, TextAlignmentOptions.Center);

            RectTransform row = Rect(card, "Buttons", new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(660f, 64f));
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 20f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            MakeButton(row, "Btn_Retry", "Reintentar", Blue, () => { if (_session != null) _session.ReloadCurrentLevel(); });
            MakeButton(row, "Btn_Route", "Ruta", new Color(1f, 1f, 1f, 0.14f), () => { if (_session != null) _session.ReturnToLevelRoute(); });
            _nextButton = MakeButton(row, "Btn_Next", "Siguiente", new Color32(30, 180, 110, 255), () => { if (_session != null) _session.AdvanceAfterCompletion(); });

            // UIPopupWindow animates the first child (the card), so it is added after the card exists.
            root.gameObject.AddComponent<CanvasGroup>();
            _popup = root.gameObject.AddComponent<UIPopupWindow>();
            _popup.InitializeClosed();
        }

        private GameObject MakeButton(Transform parent, string name, string text, Color color, UnityEngine.Events.UnityAction onClick)
        {
            RectTransform rt = Panel(parent, name, new Vector2(0f, 0f), Vector2.zero, new Vector2(200f, 64f), color);
            Image image = rt.GetComponent<Image>();
            image.raycastTarget = true;
            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);
            TextMeshProUGUI label = Label(rt, "Text", Vector2.zero, Vector2.zero, Vector2.zero, text, 24f, Color.white, true, TextAlignmentOptions.Center);
            Stretch(label.rectTransform);
            return rt.gameObject;
        }

        // ------------------------------------------------------------------ helpers

        private static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            RectTransform rt = Rect(parent, name, anchor, position, size);
            Image image = rt.gameObject.AddComponent<Image>();
            image.sprite = RoundedSprite();
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return rt;
        }

        private TextMeshProUGUI Label(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size,
            string text, float fontSize, Color color, bool bold, TextAlignmentOptions alignment)
        {
            RectTransform rt = Rect(parent, name, anchor, position, size);
            if (anchor == new Vector2(0.5f, 1f)) rt.pivot = new Vector2(0f, 1f);
            var label = rt.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = bold ? _bold : _regular;
            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            return label;
        }

        private static Sprite RoundedSprite()
        {
            if (_roundedSprite == null) _roundedSprite = BuildRoundedSprite(64, 20f, "HUD_Rounded");
            return _roundedSprite;
        }

        private static Sprite CircleSprite()
        {
            if (_circleSprite == null) _circleSprite = BuildRoundedSprite(64, 32f, "HUD_Circle");
            return _circleSprite;
        }

        private static Sprite BuildRoundedSprite(int size, float radius, string name)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    float cx = Mathf.Clamp(px, radius, size - radius);
                    float cy = Mathf.Clamp(py, radius, size - radius);
                    float d = Vector2.Distance(new Vector2(px, py), new Vector2(cx, cy));
                    byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            float border = Mathf.Min(radius, size * 0.5f - 1f);
            Sprite sprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
