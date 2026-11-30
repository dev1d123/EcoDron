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

        public Vector3 NormalizedDirection
        {
            get
            {
                if (windDirection.sqrMagnitude < 0.0001f) return Vector3.left;
                return windDirection.normalized;
            }
        }

        public float CurrentWindSpeed => EvaluateWindSpeedAtTime(Time.time);

        private void Awake()
        {
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        public void Configure(Vector3 direction, float baseSpeed, float peakSpeed, float cycleDuration = 5.0f, float cargoMult = 0.25f)
        {
            windDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.left;
            baseWindSpeed = Mathf.Max(0f, baseSpeed);
            gustPeakSpeed = Mathf.Max(baseWindSpeed, peakSpeed);
            gustCycleDuration = Mathf.Max(0f, cycleDuration);
            cargoWindMultiplier = Mathf.Max(0f, cargoMult);
        }

        /// <summary>
        /// Evaluates smooth cyclic wind speed at a given timestamp.
        /// </summary>
        public float EvaluateWindSpeedAtTime(float time)
        {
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
            float scale = 1f + Mathf.Max(0f, cargoMass) * cargoWindMultiplier;
            return NormalizedDirection * (speed * scale);
        }

        private void OnTriggerStay(Collider other)
        {
            DroneController drone = other.GetComponentInParent<DroneController>();
            if (drone != null)
            {
                DroneHook hook = drone.GetComponent<DroneHook>();
                float cargoMass = (hook != null) ? hook.AttachedCargoMass : 0f;
                Vector3 windVel = ComputeDroneWindVelocity(cargoMass, Time.time);
                drone.AddExternalVelocityOffset(windVel);
                return;
            }

            if (!affectFreeCargo) return;

            GrabbableObject grabbable = other.GetComponentInParent<GrabbableObject>();
            if (grabbable != null && !grabbable.IsGrabbed && grabbable.Rigidbody != null && !grabbable.Rigidbody.isKinematic)
            {
                float speed = CurrentWindSpeed;
                grabbable.Rigidbody.AddForce(NormalizedDirection * (speed * freeCargoAccelFactor), ForceMode.Acceleration);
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
