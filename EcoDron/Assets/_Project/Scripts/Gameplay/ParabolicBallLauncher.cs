using EcoDron.Drone;
using UnityEngine;

namespace EcoDron.Gameplay
{
    /// <summary>
    /// Periodically launches a ball in a smooth parabolic arc between two points across a 3D/2.5D playfield.
    /// Shows a clear trajectory preview / warning indicator before launch. If the ball impacts EcoDron,
    /// applies a smooth knockback velocity offset and optionally releases held cargo.
    /// Requires no custom tags or layers.
    /// </summary>
    public class ParabolicBallLauncher : MonoBehaviour
    {
        [Header("Trajectory Endpoints (World Offsets From Launcher)")]
        [SerializeField] private Vector3 startOffset = Vector3.zero;
        [SerializeField] private Vector3 endOffset = new Vector3(14f, 0f, 0f);
        [Tooltip("Peak height added above the linear midpoint of the arc (meters).")]
        [SerializeField, Min(0.5f)] private float arcHeight = 3.5f;

        [Header("Timing (Seconds)")]
        [Tooltip("Total time between consecutive launches (must be >= flightDuration).")]
        [SerializeField, Min(1.5f)] private float launchInterval = 6.2f;
        [Tooltip("Duration the ball spends flying from start to end.")]
        [SerializeField, Min(0.5f)] private float flightDuration = 2.4f;
        [Tooltip("Warning cue duration right before each launch.")]
        [SerializeField, Min(0f)] private float warningDuration = 1.0f;
        [Tooltip("Normalized initial cycle offset [0..1] to stagger multiple launchers.")]
        [SerializeField, Range(0f, 1f)] private float phaseOffset = 0f;

        [Header("Impact With EcoDron")]
        [SerializeField, Min(0.2f)] private float impactRadius = 0.95f;
        [Tooltip("Velocity push applied to EcoDron when hit by the ball.")]
        [SerializeField, Min(0f)] private float knockbackSpeed = 7.5f;
        [SerializeField, Min(0.05f)] private float knockbackDuration = 0.28f;
        [Tooltip("If true, forces EcoDron to open its claw and drop carried cargo on hit.")]
        [SerializeField] private bool dropCargoOnHit = true;
        [SerializeField, Min(0.2f)] private float hitCooldown = 1.2f;

        [Header("Visual References")]
        [SerializeField] private Transform ballTransform;
        [SerializeField] private Renderer warningMarkerRenderer;
        [SerializeField] private bool showArcPreviewLine = true;
        [SerializeField] private Color idleArcColor = new Color(1f, 0.85f, 0.35f, 0.16f);
        [SerializeField] private Color activeArcColor = new Color(1f, 0.45f, 0.15f, 0.55f);

        [Header("Audio")]
        [Tooltip("Optional 3D AudioSource played each time a ball is launched.")]
        [SerializeField] private AudioSource launchAudioSource;
        [Tooltip("One-shot clip played on launch (falls back to launchAudioSource.clip if omitted).")]
        [SerializeField] private AudioClip launchClip;
        [SerializeField] private Vector2 launchPitchRange = new Vector2(0.95f, 1.05f);

        private float _elapsed;
        private bool _wasInFlight;
        private float _hitCooldownTimer;
        private DroneController _knockbackTarget;
        private Vector3 _knockbackVelocity;
        private float _knockbackTimer;
        private LineRenderer _arcLine;
        private Material _warningMat;
        private readonly Collider[] _overlapBuffer = new Collider[12];

        public Vector3 StartWorldPos => transform.position + startOffset;
        public Vector3 EndWorldPos => transform.position + endOffset;

        private void Awake()
        {
            float cycle = Mathf.Max(flightDuration + 0.5f, launchInterval);
            _elapsed = phaseOffset * cycle;
            _wasInFlight = _elapsed > 0.05f && _elapsed < flightDuration;

            if (warningMarkerRenderer != null)
            {
                _warningMat = warningMarkerRenderer.material;
            }

            if (showArcPreviewLine)
            {
                SetupArcLine();
            }
        }

        private void SetupArcLine()
        {
            GameObject lineGo = new GameObject("ArcPreviewLine");
            lineGo.transform.SetParent(transform, false);
            _arcLine = lineGo.AddComponent<LineRenderer>();
            _arcLine.useWorldSpace = true;
            _arcLine.startWidth = 0.08f;
            _arcLine.endWidth = 0.08f;
            _arcLine.positionCount = 19;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _arcLine.material = new Material(shader);
            }

            RefreshArcLinePoints();
        }

        private void RefreshArcLinePoints()
        {
            if (_arcLine == null) return;
            int count = _arcLine.positionCount;
            for (int i = 0; i < count; i++)
            {
                float u = i / (float)(count - 1);
                _arcLine.SetPosition(i, EvaluateArcPosition(u));
            }
        }

        public Vector3 EvaluateArcPosition(float u)
        {
            float t = Mathf.Clamp01(u);
            Vector3 linear = Vector3.Lerp(StartWorldPos, EndWorldPos, t);
            float parabola = 4f * arcHeight * t * (1f - t);
            linear.y += parabola;
            return linear;
        }

        private void Update()
        {
            float cycle = Mathf.Max(flightDuration + 0.5f, launchInterval);
            _elapsed = (_elapsed + Time.deltaTime) % cycle;

            if (_hitCooldownTimer > 0f)
            {
                _hitCooldownTimer = Mathf.Max(0f, _hitCooldownTimer - Time.deltaTime);
            }

            bool inFlight = _elapsed < flightDuration;
            if (inFlight && !_wasInFlight)
            {
                PlayLaunchAudio();
            }
            _wasInFlight = inFlight;

            float clampedWarn = Mathf.Min(warningDuration, cycle - flightDuration);
            bool inWarning = !inFlight && clampedWarn > 0.01f && _elapsed >= (cycle - clampedWarn);

            if (ballTransform != null)
            {
                if (inFlight)
                {
                    if (!ballTransform.gameObject.activeSelf) ballTransform.gameObject.SetActive(true);
                    float u = Mathf.Clamp01(_elapsed / Mathf.Max(0.1f, flightDuration));
                    ballTransform.position = EvaluateArcPosition(u);
                    ballTransform.Rotate(new Vector3(260f, 180f, 90f) * Time.deltaTime, Space.Self);
                }
                else
                {
                    if (ballTransform.gameObject.activeSelf) ballTransform.gameObject.SetActive(false);
                }
            }

            UpdateVisualCues(inFlight, inWarning);
        }

        private void PlayLaunchAudio()
        {
            if (launchAudioSource == null) return;
            AudioClip clipToPlay = launchClip != null ? launchClip : launchAudioSource.clip;
            if (clipToPlay == null) return;

            float minPitch = Mathf.Min(launchPitchRange.x, launchPitchRange.y);
            float maxPitch = Mathf.Max(launchPitchRange.x, launchPitchRange.y);
            launchAudioSource.pitch = Random.Range(minPitch, maxPitch);
            launchAudioSource.PlayOneShot(clipToPlay);
        }

        private void FixedUpdate()
        {
            // Apply decaying knockback push smoothly across physics steps
            if (_knockbackTimer > 0f && _knockbackTarget != null)
            {
                float frac = _knockbackTimer / Mathf.Max(0.05f, knockbackDuration);
                _knockbackTarget.AddExternalVelocityOffset(_knockbackVelocity * frac);
                _knockbackTimer = Mathf.Max(0f, _knockbackTimer - Time.fixedDeltaTime);
            }

            if (ballTransform == null || !ballTransform.gameObject.activeSelf || _hitCooldownTimer > 0f)
            {
                return;
            }

            int hits = Physics.OverlapSphereNonAlloc(
                ballTransform.position,
                impactRadius,
                _overlapBuffer,
                ~0,
                QueryTriggerInteraction.Ignore
            );

            for (int i = 0; i < hits; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col == null) continue;

                DroneController drone = col.GetComponentInParent<DroneController>();
                if (drone == null) continue;

                HandleDroneHit(drone);
                break;
            }
        }

        private void HandleDroneHit(DroneController drone)
        {
            _hitCooldownTimer = hitCooldown;

            Vector3 travelDir = (EndWorldPos - StartWorldPos);
            travelDir.y = 0f;
            if (travelDir.sqrMagnitude < 0.001f) travelDir = Vector3.right;
            travelDir.Normalize();

            Vector3 pushDir = (travelDir + Vector3.up * 0.35f).normalized;
            _knockbackTarget = drone;
            _knockbackVelocity = pushDir * knockbackSpeed;
            _knockbackTimer = knockbackDuration;

            if (dropCargoOnHit)
            {
                DroneHook hook = drone.GetComponent<DroneHook>();
                if (hook != null && hook.IsHoldingCargo)
                {
                    hook.OpenClaw();
                    Debug.Log($"<b><color=#FF7043>[ParabolicBallLauncher]</color></b> ¡Pelotazo de <b>{name}</b>! EcoDron soltó la carga.");
                }
            }
        }

        private void UpdateVisualCues(bool inFlight, bool inWarning)
        {
            if (_arcLine != null)
            {
                _arcLine.enabled = inFlight || inWarning;
                Color c = (inFlight || inWarning) ? activeArcColor : idleArcColor;
                if (inWarning)
                {
                    float blink = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.time * 12f));
                    c.a *= blink;
                }
                _arcLine.startColor = c;
                _arcLine.endColor = c;
            }

            if (_warningMat != null)
            {
                Color markerColor = inFlight
                    ? new Color(1.0f, 0.36f, 0.14f, 1f)
                    : (inWarning ? new Color(1.0f, 0.78f, 0.12f, 1f) : new Color(0.28f, 0.34f, 0.40f, 1f));

                if (_warningMat.HasProperty("_BaseColor")) _warningMat.SetColor("_BaseColor", markerColor);
                else if (_warningMat.HasProperty("_Color")) _warningMat.color = markerColor;

                if (_warningMat.HasProperty("_EmissionColor"))
                {
                    float boost = inWarning ? 1.3f : (inFlight ? 0.9f : 0f);
                    if (boost > 0.01f)
                    {
                        _warningMat.EnableKeyword("_EMISSION");
                        _warningMat.SetColor("_EmissionColor", markerColor * boost);
                    }
                    else
                    {
                        _warningMat.SetColor("_EmissionColor", Color.black);
                    }
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1.0f, 0.52f, 0.14f, 0.9f);
            Vector3 prev = StartWorldPos;
            const int segs = 20;
            for (int i = 1; i <= segs; i++)
            {
                Vector3 next = EvaluateArcPosition(i / (float)segs);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
            Gizmos.DrawWireSphere(StartWorldPos, 0.35f);
            Gizmos.DrawWireSphere(EndWorldPos, 0.35f);
        }
    }
}
