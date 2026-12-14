using UnityEngine;

namespace EcoDron.Gameplay
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class WaterBuoyancy : MonoBehaviour
    {
        [SerializeField] private BoxCollider waterVolume;
        [SerializeField] private float waterLevel = 0.5f;
        [SerializeField, Min(0f)] private float submersion;

        private Rigidbody body;
        private float dryLinearDamping;
        private float dryAngularDamping;
        private bool submerged;
        private Transform orbitCenter;
        private float orbitRadius;
        private float orbitSpeed;

        internal bool HasOrbit => orbitCenter != null;

        /// <summary>Altura del agua en ese punto (si cae dentro del volumen de agua), para el marcador de caída.</summary>
        public bool TryGetWaterSurface(Vector3 point, out float surfaceY)
        {
            surfaceY = waterLevel;
            if (waterVolume == null) return false;
            var b = waterVolume.bounds;
            return point.x >= b.min.x && point.x <= b.max.x && point.z >= b.min.z && point.z <= b.max.z;
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            dryLinearDamping = body.linearDamping;
            dryAngularDamping = body.angularDamping;
        }

        private void OnDisable()
        {
            SetSubmerged(false);
        }

        internal void SetOrbit(Transform center, float degreesPerSecond)
        {
            orbitRadius = Vector3.ProjectOnPlane(transform.position - center.position, Vector3.up).magnitude;
            if (orbitRadius < 0.01f) return;

            orbitCenter = center;
            orbitSpeed = degreesPerSecond * Mathf.Deg2Rad * orbitRadius;
        }

        private void FixedUpdate()
        {
            bool inWater = waterVolume != null && body.useGravity && !body.isKinematic
                && waterVolume.bounds.Contains(body.position);
            SetSubmerged(inWater);
            if (!inWater) return;

            float phase = Time.fixedTime * 2.1f + body.position.x * 0.43f + body.position.z * 0.3f;
            float wave = Mathf.Sin(phase);
            float targetY = waterLevel - submersion + 0.035f * wave;
            float lift = -Physics.gravity.y + (targetY - body.position.y) * 20f - body.linearVelocity.y * 3f;
            body.AddForce(Vector3.up * Mathf.Clamp(lift, 0f, 30f), ForceMode.Acceleration);

            Vector3 waveUp = new Vector3(wave * 0.11f, 1f, Mathf.Cos(phase) * 0.08f).normalized;
            body.AddTorque(Vector3.Cross(transform.up, waveUp) * 7f, ForceMode.Acceleration);
            if (orbitCenter != null) ApplyOrbit();
        }

        private void ApplyOrbit()
        {
            Vector3 offset = Vector3.ProjectOnPlane(body.position - orbitCenter.position, Vector3.up);
            if (offset.sqrMagnitude < 0.01f) return;

            Vector3 outward = offset.normalized;
            Vector3 desiredVelocity = Vector3.Cross(Vector3.up, outward) * orbitSpeed;
            Vector3 horizontalVelocity = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
            float radialCorrection = (orbitRadius - offset.magnitude) * 9f;
            float centripetal = orbitSpeed * orbitSpeed / orbitRadius;
            body.AddForce((desiredVelocity - horizontalVelocity) * 5f + desiredVelocity * body.linearDamping
                + outward * (radialCorrection - centripetal), ForceMode.Acceleration);
            Vector3 heading = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            float yawError = Vector3.SignedAngle(heading, desiredVelocity, Vector3.up) * Mathf.Deg2Rad;
            body.AddTorque(Vector3.up * (yawError * 8f - body.angularVelocity.y * 2f), ForceMode.Acceleration);
        }

        private void SetSubmerged(bool value)
        {
            if (submerged == value || body == null) return;

            submerged = value;
            body.linearDamping = value ? 2.5f : dryLinearDamping;
            body.angularDamping = value ? 2.0f : dryAngularDamping;
        }
    }
}
