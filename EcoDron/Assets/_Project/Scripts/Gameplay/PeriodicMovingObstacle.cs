using UnityEngine;

namespace EcoDron.Gameplay
{
    public enum ObstacleMotionMode
    {
        LinearPingPong = 0,
        PendulumSwing = 1
    }

    /// <summary>
    /// Reusable periodic moving obstacle for 2.5D and 3D levels.
    /// Drives a kinematic Rigidbody cleanly in FixedUpdate (no custom tags or layers required).
    /// Supports linear ping-pong travel with optional end pauses and harmonic pendulum swinging.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class PeriodicMovingObstacle : MonoBehaviour
    {
        [Header("Motion Mode")]
        [SerializeField] private ObstacleMotionMode motionMode = ObstacleMotionMode.LinearPingPong;

        [Header("Linear Ping-Pong Settings")]
        [Tooltip("Offset from initial position to endpoint A (world units).")]
        [SerializeField] private Vector3 pointAOffset = new Vector3(-3f, 0f, 0f);
        [Tooltip("Offset from initial position to endpoint B (world units).")]
        [SerializeField] private Vector3 pointBOffset = new Vector3(3f, 0f, 0f);
        [Tooltip("Pause duration (seconds) at each endpoint for readable timing.")]
        [SerializeField, Min(0f)] private float endPauseSeconds = 0.6f;

        [Header("Pendulum Swing Settings")]
        [Tooltip("Maximum swing angle in degrees to each side of rest orientation.")]
        [SerializeField, Range(0f, 85f)] private float maxSwingAngle = 32f;
        [Tooltip("Local rotation axis for pendulum swing (Z = 2.5D XY plane).")]
        [SerializeField] private Vector3 swingAxis = Vector3.forward;

        [Header("Timing")]
        [Tooltip("Full round-trip cycle duration in seconds.")]
        [SerializeField, Min(0.5f)] private float cycleDuration = 5.5f;
        [Tooltip("Initial normalized phase offset [0..1] to stagger multiple obstacles.")]
        [SerializeField, Range(0f, 1f)] private float phaseOffset = 0f;

        [Header("Optional Audio")]
        [Tooltip("Optional 3D looping AudioSource modulated by obstacle movement speed.")]
        [SerializeField] private AudioSource movementAudioSource;
        [Tooltip("When enabled, modulates volume with movement speed and pauses cleanly during endpoint stops.")]
        [SerializeField] private bool modulateVolumeBySpeed = false;
        [SerializeField, Range(0f, 1f)] private float maxAudioVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] private float idleAudioVolume = 0.0f;
        [SerializeField, Min(0.5f)] private float audioFadeSpeed = 5.0f;

        private Rigidbody _rb;
        private Vector3 _originPosition;
        private Quaternion _originRotation;
        private float _elapsed;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.isKinematic = true;
            _rb.useGravity = false;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;

            _originPosition = transform.position;
            _originRotation = transform.rotation;
            _elapsed = phaseOffset * Mathf.Max(0.5f, cycleDuration);

            if (modulateVolumeBySpeed && movementAudioSource != null)
            {
                movementAudioSource.loop = true;
                UpdateMovementAudio(EvaluateNormalizedSpeed(_elapsed, Mathf.Max(0.5f, cycleDuration)), 0f);
            }
        }

        private void OnDisable()
        {
            if (modulateVolumeBySpeed && movementAudioSource != null && movementAudioSource.isPlaying)
            {
                movementAudioSource.Stop();
            }
        }

        private void FixedUpdate()
        {
            float duration = Mathf.Max(0.5f, cycleDuration);
            _elapsed += Time.fixedDeltaTime;

            if (motionMode == ObstacleMotionMode.LinearPingPong)
            {
                float t = EvaluatePingPongWithPause(_elapsed, duration, endPauseSeconds);
                Vector3 posA = _originPosition + pointAOffset;
                Vector3 posB = _originPosition + pointBOffset;
                Vector3 targetPos = Vector3.Lerp(posA, posB, t);

                if (_rb != null) _rb.MovePosition(targetPos);
                else transform.position = targetPos;
            }
            else
            {
                float anglePhase = (_elapsed / duration) * Mathf.PI * 2f;
                float angle = Mathf.Sin(anglePhase) * maxSwingAngle;
                Vector3 axis = swingAxis.sqrMagnitude > 0.0001f ? swingAxis.normalized : Vector3.forward;
                Quaternion targetRot = _originRotation * Quaternion.AngleAxis(angle, axis);

                if (_rb != null) _rb.MoveRotation(targetRot);
                else transform.rotation = targetRot;
            }

            if (modulateVolumeBySpeed)
            {
                UpdateMovementAudio(EvaluateNormalizedSpeed(_elapsed, duration), Time.fixedDeltaTime);
            }
        }

        private float EvaluateNormalizedSpeed(float time, float duration)
        {
            if (motionMode == ObstacleMotionMode.LinearPingPong)
            {
                float halfCycle = duration * 0.5f;
                float clampedPause = Mathf.Clamp(endPauseSeconds, 0f, halfCycle * 0.45f);
                float moveTime = Mathf.Max(0.05f, halfCycle - clampedPause);
                float localTime = Mathf.Repeat(time, duration);
                float segTime = localTime < halfCycle ? localTime : (localTime - halfCycle);
                if (segTime >= moveTime) return 0f;

                float u = Mathf.Clamp01(segTime / moveTime);
                return Mathf.Clamp01(Mathf.Sin(u * Mathf.PI) * 1.35f);
            }

            float anglePhase = (time / duration) * Mathf.PI * 2f;
            return Mathf.Abs(Mathf.Cos(anglePhase));
        }

        private void UpdateMovementAudio(float normalizedSpeed, float deltaTime)
        {
            if (movementAudioSource == null || movementAudioSource.clip == null) return;

            float targetVolume = Mathf.Lerp(idleAudioVolume, maxAudioVolume, Mathf.Clamp01(normalizedSpeed));
            if (deltaTime <= 0f)
            {
                movementAudioSource.volume = targetVolume;
            }
            else
            {
                movementAudioSource.volume = Mathf.MoveTowards(movementAudioSource.volume, targetVolume, deltaTime * audioFadeSpeed);
            }

            if (targetVolume > 0.005f)
            {
                if (!movementAudioSource.isPlaying)
                {
                    movementAudioSource.loop = true;
                    movementAudioSource.Play();
                }
            }
            else if (movementAudioSource.volume <= 0.001f && movementAudioSource.isPlaying)
            {
                movementAudioSource.Pause();
            }
        }

        /// <summary>
        /// Evaluates a smooth cosine-eased 0 -> 1 -> 0 ping-pong factor with symmetric endpoint pauses.
        /// </summary>
        private static float EvaluatePingPongWithPause(float time, float cycle, float pause)
        {
            float halfCycle = cycle * 0.5f;
            float clampedPause = Mathf.Clamp(pause, 0f, halfCycle * 0.45f);
            float moveTime = Mathf.Max(0.05f, halfCycle - clampedPause);
            float localTime = Mathf.Repeat(time, cycle);

            if (localTime < halfCycle)
            {
                float u = Mathf.Clamp01(localTime / moveTime);
                return 0.5f - 0.5f * Mathf.Cos(u * Mathf.PI);
            }
            else
            {
                float u = Mathf.Clamp01((localTime - halfCycle) / moveTime);
                return 0.5f + 0.5f * Mathf.Cos(u * Mathf.PI);
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 origin = Application.isPlaying ? _originPosition : transform.position;
            Gizmos.color = new Color(1.0f, 0.78f, 0.12f, 0.85f);

            if (motionMode == ObstacleMotionMode.LinearPingPong)
            {
                Vector3 a = origin + pointAOffset;
                Vector3 b = origin + pointBOffset;
                Gizmos.DrawLine(a, b);
                Gizmos.DrawWireSphere(a, 0.28f);
                Gizmos.DrawWireSphere(b, 0.28f);
            }
            else
            {
                Vector3 axis = swingAxis.sqrMagnitude > 0.0001f ? swingAxis.normalized : Vector3.forward;
                Vector3 leftArm = Quaternion.AngleAxis(-maxSwingAngle, axis) * Vector3.down * 3.0f;
                Vector3 rightArm = Quaternion.AngleAxis(maxSwingAngle, axis) * Vector3.down * 3.0f;
                Gizmos.DrawLine(origin, origin + leftArm);
                Gizmos.DrawLine(origin, origin + rightArm);
                Gizmos.DrawWireSphere(origin, 0.22f);
            }
        }
    }
}
