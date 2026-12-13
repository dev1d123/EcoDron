using EcoDron.Drone;
using EcoDron.Interaction;
using UnityEngine;

namespace EcoDron.Gameplay
{
    /// <summary>
    /// Trigger volume that applies a gentle or cyclic wind gust (e.g. waterfall mist breeze
    /// or canyon crosswind) to the EcoDron and optionally to free GrabbableObjects.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class WindGustZone : MonoBehaviour
    {
        [Header("Wind Direction & Strength")]
        [SerializeField] private Vector3 windDirection = new Vector3(-1f, 0f, 0f);
        [Tooltip("Constant minimum breeze velocity (m/s) while inside the zone.")]
        [SerializeField, Min(0f)] private float baseWindSpeed = 1.4f;
        [Tooltip("Peak gust velocity (m/s) at the top of each wind wave.")]
        [SerializeField, Min(0f)] private float gustPeakSpeed = 3.2f;

        [Header("Gust Cycle")]
        [Tooltip("Duration in seconds of a full breeze -> gust -> breeze cycle. 0 = steady wind.")]
        [SerializeField, Min(0f)] private float gustCycleDuration = 5.0f;
        [SerializeField] private float phaseOffset = 0f;

        [Header("Cargo & Object Interaction")]
        [Tooltip("Additional wind push multiplier per kg of attached cargo mass.")]
        [SerializeField, Min(0f)] private float cargoWindMultiplier = 0.25f;
        [SerializeField] private bool affectFreeCargo = true;
        [SerializeField, Min(0f)] private float freeCargoAccelFactor = 1.6f;

        [Header("Intermittent On/Off Cycle")]
        [Tooltip("When enabled, alternates cleanly between active blowing and complete pause (e.g. school hallway fan).")]
        [SerializeField] private bool useIntermittentCycle = false;
        [Tooltip("Seconds the fan/wind stays ON pushing the drone.")]
        [SerializeField, Min(0.2f)] private float activeDuration = 3.0f;
        [Tooltip("Seconds the fan/wind stays OFF so the player can safely cross with cargo.")]
        [SerializeField, Min(0.2f)] private float inactiveDuration = 3.6f;
        [Tooltip("Final seconds of the OFF phase used as a visual wind-up warning before blowing.")]
        [SerializeField, Min(0f)] private float warningDuration = 0.7f;

        [Header("Optional Visual Feedback (Fan / Airflow Cone)")]
        [Tooltip("Airflow cone or wind visual group shown ONLY while wind is actively blowing.")]
        [SerializeField] private GameObject airflowVisualRoot;
        [Tooltip("Optional fan rotor/blades pivot that spins when active and stops during pause.")]
        [SerializeField] private Transform fanBladesPivot;
        [SerializeField] private Vector3 fanBladesSpinAxis = Vector3.up;
        [SerializeField] private float fanActiveSpinSpeed = 900f;
        [Tooltip("Optional indicator renderer showing cyan (active), amber (warning), or dark slate (off).")]
        [SerializeField] private Renderer statusIndicatorRenderer;
        [SerializeField] private Color activeIndicatorColor = new Color(0.18f, 0.88f, 1.0f, 1f);
        [SerializeField] private Color warningIndicatorColor = new Color(1.0f, 0.72f, 0.14f, 1f);
        [SerializeField] private Color inactiveIndicatorColor = new Color(0.24f, 0.28f, 0.32f, 1f);

        [Tooltip("Optional directional air streaks/chevrons that travel along windDirection to clearly communicate flow.")]
        [SerializeField] private Transform[] windStreakVisuals;
        [Tooltip("Travel span (meters) over which directional wind streaks loop.")]
        [SerializeField, Min(0.5f)] private float streakTravelSpan = 8.0f;
        [Tooltip("Visual speed multiplier for moving wind streaks.")]
        [SerializeField, Min(0.2f)] private float streakSpeedMultiplier = 1.6f;

        [Header("Optional Audio Feedback")]
        [Tooltip("Optional 3D looping AudioSource modulated by wind intensity or intermittent fan state.")]
        [SerializeField] private AudioSource windAudioSource;
        [SerializeField, Range(0f, 1f)] private float activeAudioVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] private float warningAudioVolume = 0.22f;
        [SerializeField, Range(0f, 1f)] private float idleAudioVolume = 0.0f;
        [SerializeField, Range(0.5f, 1.5f)] private float minAudioPitch = 0.85f;
        [SerializeField, Range(0.5f, 1.5f)] private float maxAudioPitch = 1.05f;
        [SerializeField, Min(0.5f)] private float audioFadeSpeed = 4.5f;

        private Material _indicatorMat;
        private float _currentBladeSpinSpeed;
        private Vector3 _baseAirflowScale = Vector3.one;
        private Vector3[] _streakBaseLocalPositions;
        private float _streakScrollDistance;

        public Vector3 NormalizedDirection
        {
            get
            {
                if (windDirection.sqrMagnitude < 0.0001f) return Vector3.left;
                return windDirection.normalized;
            }
        }

        public float CurrentWindSpeed => EvaluateWindSpeedAtTime(Time.time);
        public bool IsWindActive => EvaluateIsActiveAtTime(Time.time);
        public bool IsWarning => EvaluateIsWarningAtTime(Time.time);

        private void Awake()
        {
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }

            if (airflowVisualRoot != null)
            {
                _baseAirflowScale = airflowVisualRoot.transform.localScale;
            }

            if (statusIndicatorRenderer != null)
            {
                _indicatorMat = statusIndicatorRenderer.material;
            }

            if (windStreakVisuals != null && windStreakVisuals.Length > 0)
            {
                _streakBaseLocalPositions = new Vector3[windStreakVisuals.Length];
                for (int i = 0; i < windStreakVisuals.Length; i++)
                {
                    _streakBaseLocalPositions[i] = windStreakVisuals[i] != null ? windStreakVisuals[i].localPosition : Vector3.zero;
                }
            }

            if (windAudioSource != null)
            {
                windAudioSource.loop = true;
            }

            SyncVisualState(Time.time, 0f);
        }

        private void OnDisable()
        {
            if (windAudioSource != null && windAudioSource.isPlaying)
            {
                windAudioSource.Stop();
            }
        }

        private void Update()
        {
            if (!useIntermittentCycle && fanBladesPivot == null && airflowVisualRoot == null && statusIndicatorRenderer == null && windAudioSource == null && (windStreakVisuals == null || windStreakVisuals.Length == 0))
            {
                return;
            }

            SyncVisualState(Time.time, Time.deltaTime);
        }

        public void Configure(Vector3 direction, float baseSpeed, float peakSpeed, float cycleDuration = 5.0f, float cargoMult = 0.25f)
        {
            useIntermittentCycle = false;
            windDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.left;
            baseWindSpeed = Mathf.Max(0f, baseSpeed);
            gustPeakSpeed = Mathf.Max(baseWindSpeed, peakSpeed);
            gustCycleDuration = Mathf.Max(0f, cycleDuration);
            cargoWindMultiplier = Mathf.Max(0f, cargoMult);
        }

        public void ConfigureIntermittent(
            Vector3 direction,
            float pushSpeed,
            float onSeconds,
            float offSeconds,
            float warnSeconds = 0.7f,
            float cargoMult = 0.22f,
            float startPhase = 0f)
        {
            useIntermittentCycle = true;
            windDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.down;
            baseWindSpeed = Mathf.Max(0f, pushSpeed);
            gustPeakSpeed = Mathf.Max(0f, pushSpeed);
            activeDuration = Mathf.Max(0.2f, onSeconds);
            inactiveDuration = Mathf.Max(0.2f, offSeconds);
            warningDuration = Mathf.Clamp(warnSeconds, 0f, inactiveDuration * 0.5f);
            cargoWindMultiplier = Mathf.Max(0f, cargoMult);
            phaseOffset = startPhase;
        }

        public bool EvaluateIsActiveAtTime(float time)
        {
            if (!useIntermittentCycle) return true;
            float total = Mathf.Max(0.4f, activeDuration + inactiveDuration);
            float localT = Mathf.Repeat(time + phaseOffset, total);
            return localT < activeDuration;
        }

        public bool EvaluateIsWarningAtTime(float time)
        {
            if (!useIntermittentCycle || warningDuration <= 0.001f) return false;
            float total = Mathf.Max(0.4f, activeDuration + inactiveDuration);
            float localT = Mathf.Repeat(time + phaseOffset, total);
            float clampedWarn = Mathf.Min(warningDuration, inactiveDuration * 0.6f);
            return localT >= activeDuration && localT >= (total - clampedWarn);
        }

        /// <summary>
        /// Evaluates smooth cyclic or intermittent wind speed at a given timestamp.
        /// </summary>
        public float EvaluateWindSpeedAtTime(float time)
        {
            if (useIntermittentCycle)
            {
                float total = Mathf.Max(0.4f, activeDuration + inactiveDuration);
                float localT = Mathf.Repeat(time + phaseOffset, total);
                if (localT >= activeDuration) return 0f;

                float ramp = Mathf.Min(0.22f, activeDuration * 0.2f);
                float fadeIn = ramp > 0.001f ? Mathf.Clamp01(localT / ramp) : 1f;
                float fadeOut = ramp > 0.001f ? Mathf.Clamp01((activeDuration - localT) / ramp) : 1f;
                return gustPeakSpeed * Mathf.Min(fadeIn, fadeOut);
            }

            if (gustCycleDuration <= 0.001f || gustPeakSpeed <= baseWindSpeed)
            {
                return baseWindSpeed;
            }

            float phase = ((time + phaseOffset) / gustCycleDuration) * Mathf.PI * 2f;
            float wave = 0.5f - 0.5f * Mathf.Cos(phase); // 0 at t=0, 1 at half-cycle
            return Mathf.Lerp(baseWindSpeed, gustPeakSpeed, wave);
        }

        /// <summary>
        /// Computes the wind velocity offset for a drone carrying the specified cargo mass.
        /// </summary>
        public Vector3 ComputeDroneWindVelocity(float cargoMass, float time)
        {
            float speed = EvaluateWindSpeedAtTime(time);
            if (speed <= 0.0001f) return Vector3.zero;
            float scale = 1f + Mathf.Max(0f, cargoMass) * cargoWindMultiplier;
            return NormalizedDirection * (speed * scale);
        }

        private void SyncVisualState(float time, float deltaTime)
        {
            bool active = EvaluateIsActiveAtTime(time);
            bool warning = !active && EvaluateIsWarningAtTime(time);

            if (airflowVisualRoot != null)
            {
                if (airflowVisualRoot.activeSelf != active)
                {
                    airflowVisualRoot.SetActive(active);
                }

                if (active)
                {
                    float pulse = 1f + Mathf.Sin(time * 14f) * 0.04f;
                    airflowVisualRoot.transform.localScale = new Vector3(
                        _baseAirflowScale.x * pulse,
                        _baseAirflowScale.y,
                        _baseAirflowScale.z * pulse
                    );
                }
            }

            if (fanBladesPivot != null && deltaTime > 0f)
            {
                float targetSpin = active ? fanActiveSpinSpeed : (warning ? fanActiveSpinSpeed * 0.35f : 0f);
                _currentBladeSpinSpeed = Mathf.MoveTowards(_currentBladeSpinSpeed, targetSpin, deltaTime * fanActiveSpinSpeed * 2.2f);
                if (_currentBladeSpinSpeed > 1f)
                {
                    Vector3 axis = fanBladesSpinAxis.sqrMagnitude > 0.0001f ? fanBladesSpinAxis.normalized : Vector3.up;
                    fanBladesPivot.Rotate(axis, _currentBladeSpinSpeed * deltaTime, Space.Self);
                }
            }

            if (windStreakVisuals != null && _streakBaseLocalPositions != null && deltaTime > 0f)
            {
                float windSpeed = EvaluateWindSpeedAtTime(time);
                bool showStreaks = active && windSpeed > 0.05f;
                float span = Mathf.Max(0.5f, streakTravelSpan);
                float flowVisualSpeed = Mathf.Max(1.2f, windSpeed * streakSpeedMultiplier);
                _streakScrollDistance += flowVisualSpeed * deltaTime;

                Vector3 localDir = transform.InverseTransformDirection(NormalizedDirection).normalized;
                if (localDir.sqrMagnitude < 0.0001f) localDir = Vector3.right;

                for (int i = 0; i < windStreakVisuals.Length; i++)
                {
                    Transform st = windStreakVisuals[i];
                    if (st == null) continue;
                    if (st.gameObject.activeSelf != showStreaks) st.gameObject.SetActive(showStreaks);
                    if (!showStreaks) continue;

                    float phaseSpan = (i / (float)windStreakVisuals.Length) * span;
                    float offset = Mathf.Repeat(_streakScrollDistance + phaseSpan, span) - span * 0.5f;
                    st.localPosition = _streakBaseLocalPositions[i] + localDir * offset;
                }
            }

            if (_indicatorMat != null)
            {
                Color targetColor = active ? activeIndicatorColor : (warning ? warningIndicatorColor : inactiveIndicatorColor);
                if (_indicatorMat.HasProperty("_BaseColor")) _indicatorMat.SetColor("_BaseColor", targetColor);
                else if (_indicatorMat.HasProperty("_Color")) _indicatorMat.color = targetColor;

                if (_indicatorMat.HasProperty("_EmissionColor"))
                {
                    float emissiveBoost = active ? 1.25f : (warning ? 0.9f : 0f);
                    if (emissiveBoost > 0.01f)
                    {
                        _indicatorMat.EnableKeyword("_EMISSION");
                        _indicatorMat.SetColor("_EmissionColor", targetColor * emissiveBoost);
                    }
                    else
                    {
                        _indicatorMat.SetColor("_EmissionColor", Color.black);
                    }
                }
            }

            SyncAudioState(time, deltaTime, active, warning);
        }

        private void SyncAudioState(float time, float deltaTime, bool active, bool warning)
        {
            if (windAudioSource == null || windAudioSource.clip == null) return;

            float targetVolume;
            float targetPitch;

            if (useIntermittentCycle)
            {
                if (active)
                {
                    targetVolume = activeAudioVolume;
                    targetPitch = maxAudioPitch;
                }
                else if (warning)
                {
                    targetVolume = warningAudioVolume;
                    targetPitch = minAudioPitch;
                }
                else
                {
                    targetVolume = idleAudioVolume;
                    targetPitch = minAudioPitch;
                }
            }
            else
            {
                float speed = EvaluateWindSpeedAtTime(time);
                float t = (gustPeakSpeed > baseWindSpeed + 0.001f)
                    ? Mathf.InverseLerp(baseWindSpeed, gustPeakSpeed, speed)
                    : (speed > 0.001f ? 1f : 0f);
                targetVolume = Mathf.Lerp(idleAudioVolume, activeAudioVolume, t);
                targetPitch = Mathf.Lerp(minAudioPitch, maxAudioPitch, t);
            }

            if (deltaTime <= 0f)
            {
                windAudioSource.volume = targetVolume;
                windAudioSource.pitch = targetPitch;
            }
            else
            {
                windAudioSource.volume = Mathf.MoveTowards(windAudioSource.volume, targetVolume, deltaTime * audioFadeSpeed);
                windAudioSource.pitch = Mathf.MoveTowards(windAudioSource.pitch, targetPitch, deltaTime * audioFadeSpeed);
            }

            if (targetVolume > 0.005f)
            {
                if (!windAudioSource.isPlaying)
                {
                    windAudioSource.loop = true;
                    windAudioSource.Play();
                }
            }
            else if (windAudioSource.volume <= 0.001f && windAudioSource.isPlaying)
            {
                windAudioSource.Pause();
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (useIntermittentCycle && !IsWindActive) return;

            DroneController drone = other.GetComponentInParent<DroneController>();
            if (drone != null)
            {
                DroneHook hook = drone.GetComponent<DroneHook>();
                float cargoMass = (hook != null) ? hook.AttachedCargoMass : 0f;
                Vector3 windVel = ComputeDroneWindVelocity(cargoMass, Time.time);
                if (windVel.sqrMagnitude > 0.0001f)
                {
                    drone.AddExternalVelocityOffset(windVel);
                }
                return;
            }

            if (!affectFreeCargo) return;

            GrabbableObject grabbable = other.GetComponentInParent<GrabbableObject>();
            if (grabbable != null && !grabbable.IsGrabbed && grabbable.Rigidbody != null && !grabbable.Rigidbody.isKinematic)
            {
                float speed = CurrentWindSpeed;
                if (speed > 0.0001f)
                {
                    grabbable.Rigidbody.AddForce(NormalizedDirection * (speed * freeCargoAccelFactor), ForceMode.Acceleration);
                }
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.70f, 0.94f, 1.0f, 0.75f);
            Vector3 dir = NormalizedDirection;
            Vector3 start = transform.position - dir * 2.2f;
            Vector3 end = transform.position + dir * 2.2f;
            Gizmos.DrawLine(start, end);
            Gizmos.DrawSphere(end, 0.24f);
        }
    }
}
