using EcoDron.Interaction;
using UnityEngine;

namespace EcoDron.Gameplay
{
    public enum CurrentFlowMode
    {
        Linear = 0,
        CircularEddy = 1
    }

    /// <summary>
    /// Trigger volume simulating a river current or gentle circular eddy that moves
    /// free floating GrabbableObjects while keeping them buoyant near the water surface.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class RiverCurrentZone : MonoBehaviour
    {
        [Header("Flow Configuration")]
        [SerializeField] private CurrentFlowMode flowMode = CurrentFlowMode.Linear;
        [SerializeField] private Vector3 linearDirection = new Vector3(1f, 0f, 0f);
        [SerializeField, Min(0f)] private float flowSpeed = 2.0f;
        [SerializeField, Min(0.1f)] private float flowResponsiveness = 4.0f;

        [Header("Circular Eddy Settings")]
        [Tooltip("Optional custom center for the circular eddy; defaults to this transform.")]
        [SerializeField] private Transform eddyCenter;
        [SerializeField, Min(0.5f)] private float eddyRadius = 3.2f;
        [SerializeField] private bool clockwise = true;
        [SerializeField, Min(0f)] private float radialCenteringStrength = 1.4f;

        [Header("Water Surface Buoyancy")]
        [SerializeField] private bool enableBuoyancy = true;
        [SerializeField] private float waterSurfaceY = -0.35f;
        [SerializeField] private float floatSubmersionOffset = 0.08f;
        [SerializeField, Min(0f)] private float buoyancyStrength = 14f;
        [SerializeField, Min(0f)] private float waterVerticalDamping = 4.5f;

        public CurrentFlowMode FlowMode => flowMode;
        public float FlowSpeed => flowSpeed;
        public float WaterSurfaceY => waterSurfaceY;
        public Vector3 EddyCenterPosition => eddyCenter != null ? eddyCenter.position : transform.position;

        private void Awake()
        {
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        public void ConfigureLinear(Vector3 direction, float speed, float surfaceY = -0.35f)
        {
            flowMode = CurrentFlowMode.Linear;
            linearDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.right;
            flowSpeed = Mathf.Max(0f, speed);
            waterSurfaceY = surfaceY;
        }

        public void ConfigureCircularEddy(float radius, float speed, bool isClockwise = true, float surfaceY = -0.35f)
        {
            flowMode = CurrentFlowMode.CircularEddy;
            eddyRadius = Mathf.Max(0.5f, radius);
            flowSpeed = Mathf.Max(0f, speed);
            clockwise = isClockwise;
            waterSurfaceY = surfaceY;
        }

        private void OnTriggerStay(Collider other)
        {
            GrabbableObject grabbable = other.GetComponentInParent<GrabbableObject>();
            if (grabbable == null) return;

            ApplyCurrentTo(grabbable, Time.fixedDeltaTime);
        }

        /// <summary>
        /// Computes the desired horizontal water velocity at the given world position.
        /// </summary>
        public Vector3 ComputeFlowVelocityAt(Vector3 worldPos)
        {
            if (flowSpeed <= 0.0001f) return Vector3.zero;

            if (flowMode == CurrentFlowMode.Linear)
            {
                Vector3 dir = linearDirection;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) dir = Vector3.right;
                return dir.normalized * flowSpeed;
            }

            Vector3 center = EddyCenterPosition;
            Vector3 radial = worldPos - center;
            radial.y = 0f;

            if (radial.sqrMagnitude < 0.0001f)
            {
                radial = Vector3.right * eddyRadius;
            }

            float currentRadius = radial.magnitude;
            Vector3 radialDir = radial / currentRadius;
            Vector3 tangent = clockwise
                ? new Vector3(radialDir.z, 0f, -radialDir.x)
                : new Vector3(-radialDir.z, 0f, radialDir.x);

            float radiusError = eddyRadius - currentRadius;
            Vector3 centeringVel = radialDir * (radiusError * radialCenteringStrength);

            return tangent * flowSpeed + centeringVel;
        }

        /// <summary>
        /// Applies current drift and buoyancy to a free GrabbableObject.
        /// </summary>
        public void ApplyCurrentTo(GrabbableObject grabbable, float deltaTime)
        {
            if (grabbable == null || grabbable.IsGrabbed || grabbable.Rigidbody == null) return;

            Rigidbody rb = grabbable.Rigidbody;
            if (rb.isKinematic) return;

            Vector3 targetFlow = ComputeFlowVelocityAt(rb.position);

#if UNITY_6000_0_OR_NEWER
            Vector3 vel = rb.linearVelocity;
#else
            Vector3 vel = rb.velocity;
#endif

            float blend = 1f - Mathf.Exp(-flowResponsiveness * Mathf.Max(0.0001f, deltaTime));
            vel.x = Mathf.Lerp(vel.x, targetFlow.x, blend);
            vel.z = Mathf.Lerp(vel.z, targetFlow.z, blend);

            if (enableBuoyancy)
            {
                float targetY = waterSurfaceY + floatSubmersionOffset;
                float depth = targetY - rb.position.y;
                if (depth > -0.35f)
                {
                    float verticalAccel = depth * buoyancyStrength - vel.y * waterVerticalDamping;
                    vel.y += verticalAccel * deltaTime;
                }
            }

#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = vel;
#else
            rb.velocity = vel;
#endif
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.12f, 0.78f, 1.0f, 0.75f);
            Vector3 center = EddyCenterPosition;

            if (flowMode == CurrentFlowMode.Linear)
            {
                Vector3 dir = linearDirection;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) dir = Vector3.right;
                dir.Normalize();

                Vector3 start = transform.position - dir * 2.5f;
                Vector3 end = transform.position + dir * 2.5f;
                Gizmos.DrawLine(start, end);
                Gizmos.DrawSphere(end, 0.25f);
            }
            else
            {
                const int segments = 24;
                Vector3 prev = center + new Vector3(eddyRadius, 0f, 0f);
                for (int i = 1; i <= segments; i++)
                {
                    float angle = (i / (float)segments) * Mathf.PI * 2f;
                    Vector3 next = center + new Vector3(Mathf.Cos(angle) * eddyRadius, 0f, Mathf.Sin(angle) * eddyRadius);
                    Gizmos.DrawLine(prev, next);
                    prev = next;
                }
            }
        }
    }
}
