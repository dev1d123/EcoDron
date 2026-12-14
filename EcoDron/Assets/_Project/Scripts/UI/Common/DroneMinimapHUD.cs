using System.Collections.Generic;
using EcoDron.Drone;
using EcoDron.Gameplay;
using EcoDron.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace EcoDron.UI.Common
{
    /// <summary>
    /// Minimapa en la esquina inferior derecha: una cámara ortográfica sobre el dron (gira con la cámara del juego,
    /// así "arriba" del mapa es hacia donde miras) y encima los objetivos:
    ///   · basura por recoger (cian), · tachos (verde; laten y se agrandan cuando llevas algo),
    ///   · punto donde caerá lo que llevas (ámbar, verde si cae en el tacho), · el dron (flecha blanca).
    /// Lo que queda fuera del mapa se pega al borde con una flecha. M lo muestra/oculta.
    /// DroneController lo añade solo, igual que el altímetro.
    /// </summary>
    public sealed class DroneMinimapHUD : MonoBehaviour
    {
        [SerializeField] private float viewRadius = 18f;
        [SerializeField] private float cameraHeightAboveDrone = 3f;
        [SerializeField] private float panelSize = 260f;

        private static readonly Color TrashColor = new Color(0.30f, 0.85f, 1.00f, 1f);
        private static readonly Color BinColor = new Color(0.35f, 1.00f, 0.45f, 1f);
        private static readonly Color TargetColor = new Color(1.00f, 0.80f, 0.22f, 1f);
        private static readonly Color PanelColor = new Color(0.05f, 0.11f, 0.16f, 0.82f);

        private Transform _drone;
        private DroneHook _hook;
        private CargoDropMarker _marker;
        private Camera _mapCam;
        private RenderTexture _rt;
        private RectTransform _panel, _mapRect;
        private TextMeshProUGUI _title;
        private Image _droneIcon, _targetIcon;
        private readonly List<Image> _pool = new List<Image>();
        private int _used;
        private float _mapPixels;
        private bool _visible = true;

        private static Sprite s_dot, s_ring, s_arrow, s_square;

        private void Start()
        {
            _drone = transform;
            _hook = GetComponent<DroneHook>();
            BuildSprites();
            BuildCamera();
            BuildUI();
        }

        private void OnDestroy()
        {
            if (_mapCam != null) Destroy(_mapCam.gameObject);
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            if (_panel != null) Destroy(_panel.gameObject);
        }

        private void Update()
        {
            if (TogglePressed())
            {
                _visible = !_visible;
                if (_panel != null) _panel.gameObject.SetActive(_visible);
                if (_mapCam != null) _mapCam.enabled = _visible;
            }
        }

        private void LateUpdate()
        {
            if (_mapCam == null || _panel == null || !_visible) return;
            if (_marker == null) _marker = GetComponent<CargoDropMarker>();

            // Cámara: sobre el dron, girada con la vista del jugador.
            float camYaw = 0f;
            var main = Camera.main;
            if (main != null)
            {
                Vector3 f = Vector3.ProjectOnPlane(main.transform.forward, Vector3.up);
                if (f.sqrMagnitude > 0.001f) camYaw = Quaternion.LookRotation(f).eulerAngles.y;
            }
            var p = _drone.position;
            _mapCam.transform.SetPositionAndRotation(new Vector3(p.x, p.y + cameraHeightAboveDrone, p.z), Quaternion.Euler(90f, camYaw, 0f));

            Vector3 df = Vector3.ProjectOnPlane(_drone.forward, Vector3.up);
            float droneYaw = df.sqrMagnitude > 0.001f ? Quaternion.LookRotation(df).eulerAngles.y : camYaw;
            _droneIcon.rectTransform.localEulerAngles = new Vector3(0f, 0f, -(droneYaw - camYaw));

            bool carrying = _hook != null && _hook.IsHoldingCargo;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
            _used = 0;
            int pending = 0;

            foreach (var g in GrabbableObject.All)
            {
                if (g == null || g.IsDeposited || g.IsGrabbed) continue;
                pending++;
                PlaceIcon(g.transform.position, s_dot, TrashColor, 14f, true);
            }

            foreach (var bin in TrashBinZone.All)
            {
                if (bin == null) continue;
                Color c = carrying ? Color.Lerp(BinColor, Color.white, pulse * 0.35f) : BinColor * new Color(1f, 1f, 1f, 0.8f);
                float size = carrying ? 24f + pulse * 6f : 18f;
                PlaceIcon(bin.ZoneBounds.center, s_square, c, size, true);
            }

            if (_marker != null && _marker.HasTarget)
            {
                _targetIcon.enabled = true;
                _targetIcon.color = _marker.TargetIntoBin ? BinColor : TargetColor;
                _targetIcon.rectTransform.anchoredPosition = ToMap(_marker.TargetPoint, out _);
            }
            else _targetIcon.enabled = false;

            for (int i = _used; i < _pool.Count; i++) _pool[i].enabled = false;
            _title.text = pending > 0 ? $"MAPA  ·  {pending} por recoger" : "MAPA";
        }

        /// <summary>Coloca un ícono; si está fuera del mapa lo pega al borde con una flecha hacia él.</summary>
        private void PlaceIcon(Vector3 world, Sprite sprite, Color color, float size, bool clampToEdge)
        {
            Vector2 pos = ToMap(world, out bool outside);
            if (outside && !clampToEdge) return;
            var img = NextIcon();
            img.enabled = true;
            var rt = img.rectTransform;
            if (outside)
            {
                float half = _mapPixels * 0.5f - 10f;
                Vector2 dir = pos.normalized;
                float k = half / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y));
                rt.anchoredPosition = dir * k;
                rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                img.sprite = s_arrow;
                rt.sizeDelta = Vector2.one * size * 0.85f;
                img.color = new Color(color.r, color.g, color.b, color.a * 0.85f);
            }
            else
            {
                rt.anchoredPosition = pos;
                rt.localEulerAngles = Vector3.zero;
                img.sprite = sprite;
                rt.sizeDelta = Vector2.one * size;
                img.color = color;
            }
        }

        private Vector2 ToMap(Vector3 world, out bool outside)
        {
            Vector3 v = _mapCam.WorldToViewportPoint(world);
            outside = v.x < 0.03f || v.x > 0.97f || v.y < 0.03f || v.y > 0.97f;
            return new Vector2((v.x - 0.5f) * _mapPixels, (v.y - 0.5f) * _mapPixels);
        }

        private Image NextIcon()
        {
            if (_used < _pool.Count) return _pool[_used++];
            var img = NewImage("Icono", _mapRect, s_dot, Color.white);
            img.rectTransform.SetSiblingIndex(_mapRect.childCount - 3); // debajo del punto de caída y del dron
            _pool.Add(img);
            _used++;
            return img;
        }

        private void BuildCamera()
        {
            _rt = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32) { name = "RT_Minimapa", antiAliasing = 1 };
            var go = new GameObject("MinimapCamera");
            _mapCam = go.AddComponent<Camera>();
            _mapCam.orthographic = true;
            _mapCam.orthographicSize = viewRadius;
            _mapCam.nearClipPlane = 0.2f;
            _mapCam.farClipPlane = cameraHeightAboveDrone + 40f;
            _mapCam.clearFlags = CameraClearFlags.SolidColor;
            _mapCam.backgroundColor = new Color(0.06f, 0.10f, 0.12f, 1f);
            // Sin UI ni Ignore Raycast (haces de luz y marcador del suelo: en el mapa van como íconos).
            _mapCam.cullingMask = ~((1 << 5) | (1 << 2));
            _mapCam.targetTexture = _rt;
            _mapCam.depth = -10;
            _mapCam.useOcclusionCulling = false;
            _mapCam.allowHDR = false;
            _mapCam.allowMSAA = false;
            var data = _mapCam.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.requiresDepthTexture = false;
            data.requiresColorTexture = false;
            data.antialiasing = AntialiasingMode.None;
        }

        private void BuildUI()
        {
            Canvas canvas = null;
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
                if (c.renderMode == RenderMode.ScreenSpaceOverlay && c.isRootCanvas) { canvas = c; break; }
            if (canvas == null)
            {
                var cgo = new GameObject("Canvas_Minimapa");
                canvas = cgo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 10;
                var scaler = cgo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
            }

            // Panel abajo a la derecha (bajo el altímetro), mismo estilo que el resto del HUD.
            var panel = NewImage("HUD_Minimapa", canvas.transform, null, PanelColor);
            _panel = panel.rectTransform;
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = new Vector2(1f, 0f);
            _panel.anchoredPosition = new Vector2(-28f, 28f);
            _panel.sizeDelta = new Vector2(panelSize, panelSize + 30f);

            var titleGo = new GameObject("Titulo", typeof(RectTransform));
            titleGo.transform.SetParent(_panel, false);
            var trt = (RectTransform)titleGo.transform;
            trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f); trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -4f);
            trt.sizeDelta = new Vector2(-24f, 26f);
            _title = titleGo.AddComponent<TextMeshProUGUI>();
            _title.text = "MAPA";
            _title.fontSize = 15f;
            _title.fontStyle = FontStyles.Bold;
            _title.color = new Color(0.75f, 0.88f, 0.94f, 0.9f);
            _title.alignment = TextAlignmentOptions.Left;
            _title.raycastTarget = false;

            _mapPixels = panelSize - 20f;
            var mapGo = new GameObject("Mapa", typeof(RectTransform));
            mapGo.transform.SetParent(_panel, false);
            _mapRect = (RectTransform)mapGo.transform;
            _mapRect.anchorMin = _mapRect.anchorMax = _mapRect.pivot = new Vector2(0.5f, 0f);
            _mapRect.anchoredPosition = new Vector2(0f, 10f);
            _mapRect.sizeDelta = new Vector2(_mapPixels, _mapPixels);
            mapGo.AddComponent<RectMask2D>();
            var raw = mapGo.AddComponent<RawImage>();
            raw.texture = _rt;
            raw.raycastTarget = false;

            // Borde fino
            var frame = NewImage("Borde", _mapRect, null, new Color(0.55f, 0.85f, 0.95f, 0.25f));
            Stretch(frame.rectTransform, -2f);
            frame.rectTransform.SetAsFirstSibling();
            frame.transform.SetParent(_panel, false);
            frame.rectTransform.anchorMin = frame.rectTransform.anchorMax = frame.rectTransform.pivot = new Vector2(0.5f, 0f);
            frame.rectTransform.anchoredPosition = new Vector2(0f, 8f);
            frame.rectTransform.sizeDelta = new Vector2(_mapPixels + 4f, _mapPixels + 4f);
            frame.transform.SetSiblingIndex(_mapRect.GetSiblingIndex());

            _targetIcon = NewImage("Punto_Caida", _mapRect, s_ring, TargetColor);
            _targetIcon.rectTransform.sizeDelta = Vector2.one * 20f;
            _targetIcon.enabled = false;
            _droneIcon = NewImage("Dron", _mapRect, s_arrow, Color.white);
            _droneIcon.rectTransform.sizeDelta = new Vector2(20f, 24f);
            _droneIcon.rectTransform.anchoredPosition = Vector2.zero;
        }

        private static void Stretch(RectTransform rt, float pad)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad); rt.offsetMax = new Vector2(-pad, -pad);
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            return img;
        }

        private static bool TogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.M);
#endif
        }

        // ------------------------------------------------------------------
        // Íconos generados en código (círculo, anillo, flecha, tacho)
        // ------------------------------------------------------------------
        private static void BuildSprites()
        {
            if (s_dot != null) return;
            s_dot = MakeSprite("Mini_Punto", (x, y) => Soft(0.80f - Mathf.Sqrt(x * x + y * y), 0.10f)
                * (Mathf.Sqrt(x * x + y * y) > 0.62f ? 0.55f : 1f));
            s_ring = MakeSprite("Mini_Anillo", (x, y) =>
            {
                float r = Mathf.Sqrt(x * x + y * y);
                return Soft(0.85f - r, 0.08f) * Soft(r - 0.55f, 0.08f) + Soft(0.18f - r, 0.08f);
            });
            s_arrow = MakeSprite("Mini_Flecha", (x, y) =>
            {
                // Triángulo con punta arriba y muesca atrás.
                float yy = (y + 1f) * 0.5f;               // 0 abajo … 1 arriba
                float halfW = (1f - yy) * 0.85f;
                float inside = Mathf.Min(halfW - Mathf.Abs(x), yy - 0.05f, 0.95f - yy);
                float notch = (Mathf.Abs(x) * 0.9f + 0.05f) - yy;
                return Soft(Mathf.Min(inside, -notch + 0.25f), 0.06f);
            });
            s_square = MakeSprite("Mini_Tacho", (x, y) =>
            {
                float d = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y));
                float body = Soft(0.80f - d, 0.08f);
                float inner = Soft(0.45f - d, 0.08f) * 0.55f; // centro más oscuro: "boca" del tacho
                return Mathf.Clamp01(body - inner);
            });
        }

        private static float Soft(float d, float w) => Mathf.Clamp01(d / w + 0.5f);

        private static Sprite MakeSprite(string name, System.Func<float, float, float> alpha)
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float x = (i + 0.5f) / n * 2f - 1f, y = (j + 0.5f) / n * 2f - 1f;
                    px[j * n + i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(x, y)) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
