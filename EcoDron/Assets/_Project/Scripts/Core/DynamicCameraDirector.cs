using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace EcoDron.Core
{
    public enum CameraPerspectiveMode
    {
        Side25D,
        TopDownCenital,
        ThirdPersonChase,
        IsometricDiorama,
        LowAngleHero,
        OrbitalScenic
    }

    [Serializable]
    public class CameraViewPreset
    {
        public string zoneLabel = "2.5D LATERAL";
        public CameraPerspectiveMode mode = CameraPerspectiveMode.Side25D;

        [Header("Positioning")]
        [Tooltip("Fixed world-space offset relative to target")]
        public Vector3 followOffset = new Vector3(0f, 3.0f, -12.0f);
        [Tooltip("Used when mode == OrbitalScenic (fixed scenic vantage point)")]
        public Vector3 fixedWorldPosition = Vector3.zero;
        [Tooltip("Look-at offset when useFixedRotation is false")]
        public Vector3 lookAtOffset = Vector3.zero;
        [Tooltip("Use fixed Euler rotation (steady non-spinning camera)")]
        public bool useFixedRotation = true;
        public Vector3 fixedEulerAngles = new Vector3(12f, 0f, 0f);

        [Header("Lens")]
        [Range(30f, 90f)] public float fieldOfView = 56f;

        [Header("3D Dynamic Pan & Sweep")]
        [Tooltip("Optional 3D offset shift applied proportionally to target displacement from zone center for sweeping pans")]
        public Vector3 panOffsetScale = Vector3.zero;
        [Tooltip("Maximum magnitude of the dynamic 3D pan offset shift")]
        [Min(0f)] public float maxPanOffset = 4.5f;
        [Tooltip("Gentle continuous yaw/height breathing sweep (degrees) when > 0")]
        [Range(0f, 20f)] public float dynamicYawPanDegrees = 0f;

        public static CameraViewPreset CreateDefault(CameraPerspectiveMode mode, string label = null)
        {
            switch (mode)
            {
                case CameraPerspectiveMode.TopDownCenital:
                    return new CameraViewPreset
                    {
                        zoneLabel = label ?? "CENITAL // RÁPIDOS DEL RÍO",
                        mode = mode,
                        followOffset = new Vector3(0f, 17.5f, -3.2f),
                        useFixedRotation = true,
                        fixedEulerAngles = new Vector3(79f, 0f, 0f),
                        fieldOfView = 52f
                    };

                case CameraPerspectiveMode.ThirdPersonChase:
                    return new CameraViewPreset
                    {
                        zoneLabel = label ?? "3RA PERSONA ESTÁTICA // CAÑÓN",
                        mode = mode,
                        followOffset = new Vector3(-11.0f, 6.5f, -10.0f),
                        useFixedRotation = true,
                        fixedEulerAngles = new Vector3(24f, 44f, 0f),
                        fieldOfView = 54f
                    };

                case CameraPerspectiveMode.IsometricDiorama:
                    return new CameraViewPreset
                    {
                        zoneLabel = label ?? "ISOMÉTRICA 3/4 // MEANDRO",
                        mode = mode,
                        followOffset = new Vector3(-12.0f, 12.0f, -12.0f),
                        useFixedRotation = true,
                        fixedEulerAngles = new Vector3(35f, 45f, 0f),
                        fieldOfView = 46f
                    };

                case CameraPerspectiveMode.LowAngleHero:
                    return new CameraViewPreset
                    {
                        zoneLabel = label ?? "CONTRAPICADO // ARCO DEL PUENTE",
                        mode = mode,
                        followOffset = new Vector3(-10.0f, 2.0f, -10.5f),
                        useFixedRotation = true,
                        fixedEulerAngles = new Vector3(5f, 40f, 0f),
                        fieldOfView = 60f
                    };

                case CameraPerspectiveMode.OrbitalScenic:
                    return new CameraViewPreset
                    {
                        zoneLabel = label ?? "PANORÁMICA FIJA // CASCADA Y PRESA",
                        mode = mode,
                        followOffset = new Vector3(0f, 7f, -14f),
                        fixedWorldPosition = new Vector3(-5f, 10.5f, -10f),
                        useFixedRotation = true,
                        fixedEulerAngles = new Vector3(26f, 145f, 0f),
                        fieldOfView = 56f
                    };

                default: // Side25D
                    return new CameraViewPreset
                    {
                        zoneLabel = label ?? "2.5D LATERAL // MUELLE NORTE",
                        mode = CameraPerspectiveMode.Side25D,
                        followOffset = new Vector3(0f, 3.0f, -12.0f),
                        useFixedRotation = true,
                        fixedEulerAngles = new Vector3(12f, 0f, 0f),
                        fieldOfView = 56f
                    };
            }
        }
    }

    /// <summary>
    /// Spatial position-driven multi-camera director.
    /// Continuously blends camera position, fixed orientation, and FOV based on the drone's
    /// 3D proximity to CameraTransitionZone anchors, with slow cinematic damping (no trigger snaps).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class DynamicCameraDirector : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Transform target;
        [SerializeField] private CameraViewPreset fallbackPreset = null;

        [Header("Slow Cinematic Damping")]
        [Tooltip("Higher = slower, more cinematic camera glide as the drone moves between zones")]
        [Range(0.2f, 2.5f)]
        [SerializeField] private float positionSmoothTime = 0.85f;

        [Tooltip("Lower = slower, gentler rotation transition between camera angles")]
        [Range(0.5f, 8.0f)]
        [SerializeField] private float rotationSmoothSpeed = 2.0f;

        [Tooltip("Lower = slower FOV zoom transition")]
        [Range(0.5f, 8.0f)]
        [SerializeField] private float fovSmoothSpeed = 2.0f;

        [Header("Manual Preview Shortcut")]
        [Tooltip("Press C to cycle manual camera preview (press again past last mode to return to spatial auto)")]
        [SerializeField] private bool allowManualCycleWithC = true;

        [Header("HUD Banner")]
        [SerializeField] private bool showCameraModeHud = true;

        private Camera _cam;
        private readonly List<CameraTransitionZone> _spatialZones = new List<CameraTransitionZone>();
        private Vector3 _positionVelocity;

        private string _dominantLabel = "2.5D LATERAL";
        private float _dominantWeight = 1f;
        private int _manualOverrideIndex = -1; // -1 = Spatial Position Auto

        private GUIStyle _bannerBgStyle;
        private GUIStyle _bannerLabelStyle;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            FindTargetIfMissing();
            RefreshSpatialZones();

            if (fallbackPreset == null || string.IsNullOrEmpty(fallbackPreset.zoneLabel))
            {
                fallbackPreset = CameraViewPreset.CreateDefault(CameraPerspectiveMode.Side25D);
            }
        }

        private void Start()
        {
            FindTargetIfMissing();
            RefreshSpatialZones();

            if (target != null)
            {
                EvaluateTargetCameraPose(out Vector3 idealPos, out Quaternion idealRot, out float idealFov);
                transform.position = idealPos;
                transform.rotation = idealRot;
                if (_cam != null) _cam.fieldOfView = idealFov;
            }
        }

        private void Update()
        {
            bool toggleHudPressed = false;
            bool cyclePressed = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                toggleHudPressed = Keyboard.current.lKey.wasPressedThisFrame;
                cyclePressed = allowManualCycleWithC && Keyboard.current.cKey.wasPressedThisFrame;
            }
#else
            toggleHudPressed = Input.GetKeyDown(KeyCode.L);
            cyclePressed = allowManualCycleWithC && Input.GetKeyDown(KeyCode.C);
#endif
            if (toggleHudPressed)
            {
                showCameraModeHud = !showCameraModeHud;
            }

            if (cyclePressed)
            {
                int modeCount = Enum.GetValues(typeof(CameraPerspectiveMode)).Length;
                _manualOverrideIndex++;
                if (_manualOverrideIndex >= modeCount)
                {
                    _manualOverrideIndex = -1; // Back to Spatial Auto
                }
            }
        }

        private void LateUpdate()
        {
            FindTargetIfMissing();
            if (target == null) return;

            EvaluateTargetCameraPose(out Vector3 idealPos, out Quaternion idealRot, out float idealFov);

            // Slow, silky position damping
            transform.position = Vector3.SmoothDamp(
                transform.position,
                idealPos,
                ref _positionVelocity,
                positionSmoothTime,
                Mathf.Infinity,
                Time.deltaTime
            );

            // Slow, frame-rate independent rotation slerp
            float rotT = 1f - Mathf.Exp(-rotationSmoothSpeed * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, idealRot, rotT);

            // Slow FOV interpolation
            if (_cam != null)
            {
                float fovT = 1f - Mathf.Exp(-fovSmoothSpeed * Time.deltaTime);
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, idealFov, fovT);
            }
        }

        private void EvaluateTargetCameraPose(out Vector3 outPos, out Quaternion outRot, out float outFov)
        {
            Vector3 dronePos = target.position;

            // Optional manual preview mode
            if (_manualOverrideIndex >= 0)
            {
                CameraPerspectiveMode mode = (CameraPerspectiveMode)_manualOverrideIndex;
                CameraViewPreset manualPreset = CameraViewPreset.CreateDefault(mode);
                ComputeSinglePresetPose(manualPreset, dronePos, out outPos, out outRot);
                outFov = manualPreset.fieldOfView;
                _dominantLabel = $"MANUAL: {manualPreset.zoneLabel}";
                _dominantWeight = 1f;
                return;
            }

            if (_spatialZones.Count == 0)
            {
                ComputeSinglePresetPose(fallbackPreset, dronePos, out outPos, out outRot);
                outFov = fallbackPreset.fieldOfView;
                _dominantLabel = fallbackPreset.zoneLabel;
                _dominantWeight = 1f;
                return;
            }

            // Continuous spatial blending across all CameraTransitionZone anchors based on drone position
            Vector3 sumPos = Vector3.zero;
            Vector3 sumForward = Vector3.zero;
            Vector3 sumUp = Vector3.zero;
            float sumFov = 0f;
            float totalWeight = 0f;

            float bestWeight = -1f;
            string bestLabel = fallbackPreset.zoneLabel;

            for (int i = 0; i < _spatialZones.Count; i++)
            {
                CameraTransitionZone zone = _spatialZones[i];
                if (zone == null || zone.TargetPreset == null) continue;

                float w = zone.EvaluateWeight(dronePos);
                if (w <= 0.0001f) continue;

                ComputeSinglePresetPose(zone.TargetPreset, dronePos, zone.transform.position, out Vector3 p, out Quaternion r);

                sumPos += p * w;
                sumForward += (r * Vector3.forward) * w;
                sumUp += (r * Vector3.up) * w;
                sumFov += zone.TargetPreset.fieldOfView * w;
                totalWeight += w;

                if (w > bestWeight)
                {
                    bestWeight = w;
                    bestLabel = zone.TargetPreset.zoneLabel;
                }
            }

            if (totalWeight <= 0.0001f)
            {
                ComputeSinglePresetPose(fallbackPreset, dronePos, out outPos, out outRot);
                outFov = fallbackPreset.fieldOfView;
                _dominantLabel = fallbackPreset.zoneLabel;
                _dominantWeight = 1f;
                return;
            }

            outPos = sumPos / totalWeight;
            outFov = sumFov / totalWeight;

            Vector3 avgFwd = sumForward.sqrMagnitude > 0.0001f ? sumForward.normalized : Vector3.forward;
            Vector3 avgUp = sumUp.sqrMagnitude > 0.0001f ? sumUp.normalized : Vector3.up;
            outRot = Quaternion.LookRotation(avgFwd, avgUp);

            _dominantLabel = bestLabel;
            _dominantWeight = Mathf.Clamp01(bestWeight / totalWeight);
        }

        public void ComputeSinglePresetPose(CameraViewPreset preset, Vector3 dronePos, out Vector3 pos, out Quaternion rot)
        {
            ComputeSinglePresetPose(preset, dronePos, dronePos, out pos, out rot);
        }

        public void ComputeSinglePresetPose(CameraViewPreset preset, Vector3 dronePos, Vector3 zoneAnchorPos, out Vector3 pos, out Quaternion rot)
        {
            Vector3 relativeDelta = dronePos - zoneAnchorPos;
            Vector3 panShift = Vector3.Scale(relativeDelta, preset.panOffsetScale);
            if (preset.maxPanOffset > 0f && panShift.magnitude > preset.maxPanOffset)
            {
                panShift = panShift.normalized * preset.maxPanOffset;
            }

            Vector3 effectiveFollowOffset = preset.followOffset + panShift;
            if (Mathf.Abs(preset.dynamicYawPanDegrees) > 0.01f)
            {
                // Smoothly pan the camera azimuth in 3D as the drone moves laterally across the zone
                float normalizedSide = Mathf.Clamp((relativeDelta.x + relativeDelta.z) * 0.08f, -1f, 1f);
                Quaternion yawPan = Quaternion.Euler(0f, normalizedSide * preset.dynamicYawPanDegrees, 0f);
                effectiveFollowOffset = yawPan * effectiveFollowOffset;
            }

            if (preset.mode == CameraPerspectiveMode.OrbitalScenic)
            {
                pos = preset.fixedWorldPosition + panShift;
            }
            else
            {
                pos = dronePos + effectiveFollowOffset;
            }

            if (preset.useFixedRotation)
            {
                rot = Quaternion.Euler(preset.fixedEulerAngles);
            }
            else
            {
                Vector3 dir = (dronePos + preset.lookAtOffset) - pos;
                rot = dir.sqrMagnitude > 0.001f
                    ? Quaternion.LookRotation(dir.normalized, Vector3.up)
                    : transform.rotation;
            }
        }

        public void RefreshSpatialZones()
        {
            _spatialZones.Clear();
            CameraTransitionZone[] found = FindObjectsByType<CameraTransitionZone>(FindObjectsSortMode.None);
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] != null) _spatialZones.Add(found[i]);
            }
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
        }

        public void SetInitialPreset(CameraViewPreset preset)
        {
            fallbackPreset = preset;
        }

        private void FindTargetIfMissing()
        {
            if (target == null)
            {
                GameObject drone = GameObject.Find("EcoDron");
                if (drone != null) target = drone.transform;
            }
        }

        private void OnGUI()
        {
            if (!showCameraModeHud) return;

            EnsureStyles();

            float boxWidth = 460f;
            float boxHeight = 42f;
            float x = (Screen.width - boxWidth) * 0.5f;
            float y = Screen.height - boxHeight - 20f;

            int pct = Mathf.RoundToInt(_dominantWeight * 100f);
            string label = _manualOverrideIndex >= 0
                ? $"CAM // {_dominantLabel}   [C: Siguiente]"
                : $"CAM // {_dominantLabel} ({pct}%)   [Auto Espacial]";

            GUILayout.BeginArea(new Rect(x, y, boxWidth, boxHeight), _bannerBgStyle);
            GUILayout.Label(label, _bannerLabelStyle);
            GUILayout.EndArea();
        }

        private void EnsureStyles()
        {
            if (_bannerBgStyle == null)
            {
                Texture2D tex = new Texture2D(1, 1);
                tex.SetPixel(0, 0, new Color(0.05f, 0.11f, 0.16f, 0.84f));
                tex.Apply();

                _bannerBgStyle = new GUIStyle(GUI.skin.box)
                {
                    padding = new RectOffset(14, 14, 10, 10)
                };
                _bannerBgStyle.normal.background = tex;
            }

            if (_bannerLabelStyle == null)
            {
                _bannerLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                _bannerLabelStyle.normal.textColor = new Color(0.32f, 0.96f, 0.80f);
            }
        }
    }
}
