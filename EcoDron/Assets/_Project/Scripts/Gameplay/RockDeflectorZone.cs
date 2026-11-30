using EcoDron.Interaction;
using UnityEngine;

namespace EcoDron.Gameplay
{
    public enum DeflectionMode
    {
        AutoAwayFromRock = 0,
        FixedDirection = 1
    }

    /// <summary>
    /// Trigger zone placed around river boulders that deflects approaching floating
    /// GrabbableObjects laterally, changing their trajectory before or after obstacles
    /// such as a bridge pillar.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class RockDeflectorZone : MonoBehaviour
    {
        [Header("Deflection Settings")]
        [SerializeField] private DeflectionMode mode = DeflectionMode.AutoAwayFromRock;
        [Tooltip("Used when mode == FixedDirection; pushes trash laterally in this horizontal direction.")]
        [SerializeField] private Vector3 fixedDeflectionDirection = new Vector3(0f, 0f, 1f);
        [Tooltip("Lateral deflection strength (m/s acceleration) applied while trash passes near the rock.")]
        [SerializeField, Min(0f)] private float deflectionStrength = 9.5f;
        [Tooltip("Maximum lateral speed imparted by the rock wake.")]
        [SerializeField, Min(0.5f)] private float maxLateralSpeed = 4.5f;
        [Tooltip("Subtle downstream bias so deflected trash never stalls against the rock.")]
        [SerializeField] private Vector3 downstreamAxis = new Vector3(1f, 0f, 0f);
        [SerializeField, Min(0f)] private float downstreamAssist = 1.2f;

        public DeflectionMode Mode => mode;
        public float DeflectionStrength => deflectionStrength;

        private void Awake()
        {
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        public void ConfigureAutoAway(float strength = 9.5f, float maxSpeed = 4.5f, Vector3? downstream = null)
        {
            mode = DeflectionMode.AutoAwayFromRock;
            deflectionStrength = Mathf.Max(0f, strength);
            maxLateralSpeed = Mathf.Max(0.5f, maxSpeed);
            if (downstream.HasValue && downstream.Value.sqrMagnitude > 0.0001f)
            {
                downstreamAxis = downstream.Value.normalized;
            }
        }

        public void ConfigureFixedDirection(Vector3 direction, float strength = 9.5f, float maxSpeed = 4.5f, Vector3? downstream = null)
        {
            mode = DeflectionMode.FixedDirection;
            direction.y = 0f;
            fixedDeflectionDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            deflectionStrength = Mathf.Max(0f, strength);
            maxLateralSpeed = Mathf.Max(0.5f, maxSpeed);
            if (downstream.HasValue && downstream.Value.sqrMagnitude > 0.0001f)
            {
                downstreamAxis = downstream.Value.normalized;
            }
        }

        private void OnTriggerStay(Collider other)
        {
            GrabbableObject grabbable = other.GetComponentInParent<GrabbableObject>();
            if (grabbable == null) return;

            ApplyDeflectionTo(grabbable, Time.fixedDeltaTime);
        }

        /// <summary>
        /// Computes the horizontal deflection direction for an object at worldPos.
        /// </summary>
        public Vector3 ComputeDeflectionDirection(Vector3 worldPos)
        {
            if (mode == DeflectionMode.FixedDirection)
            {
                Vector3 fixedDir = fixedDeflectionDirection;
                fixedDir.y = 0f;
                return fixedDir.sqrMagnitude > 0.0001f ? fixedDir.normalized : Vector3.forward;
            }

            Vector3 away = worldPos - transform.position;
            away.y = 0f;

            // Project perpendicular to downstream axis so the rock deflects cleanly left or right
            Vector3 ds = downstreamAxis;
            ds.y = 0f;
            if (ds.sqrMagnitude < 0.0001f) ds = Vector3.right;
            ds.Normalize();

            Vector3 lateral = away - Vector3.Dot(away, ds) * ds;
            if (lateral.sqrMagnitude < 0.001f)
            {
                // Deterministic tie-breaker if dead-center
                lateral = Vector3.Cross(Vector3.up, ds);
            }

            return lateral.normalized;
        }

        /// <summary>
        /// Applies lateral deflection velocity to a free GrabbableObject.
        /// </summary>
        public void ApplyDeflectionTo(GrabbableObject grabbable, float deltaTime)
        {
            if (grabbable == null || grabbable.IsGrabbed || grabbable.Rigidbody == null) return;

            Rigidbody rb = grabbable.Rigidbody;
            if (rb.isKinematic) return;

            Vector3 deflectDir = ComputeDeflectionDirection(rb.position);
            Vector3 ds = downstreamAxis;
            ds.y = 0f;
            if (ds.sqrMagnitude < 0.0001f) ds = Vector3.right;
            ds.Normalize();

#if UNITY_6000_0_OR_NEWER
            Vector3 vel = rb.linearVelocity;
#else
            Vector3 vel = rb.velocity;
#endif

            float currentLateral = Vector3.Dot(vel, deflectDir);
            if (currentLateral < maxLateralSpeed)
            {
                float add = Mathf.Min(deflectionStrength * deltaTime, maxLateralSpeed - currentLateral);
                vel += deflectDir * add;
            }

            vel += ds * (downstreamAssist * deltaTime);

#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = vel;
#else
            rb.velocity = vel;
#endif
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1.0f, 0.56f, 0.14f, 0.72f);
            Gizmos.DrawWireSphere(transform.position, 2.2f);
            Vector3 dir = mode == DeflectionMode.FixedDirection
                ? (fixedDeflectionDirection.sqrMagnitude > 0.001f ? fixedDeflectionDirection.normalized : Vector3.forward)
                : Vector3.forward;
            Gizmos.DrawLine(transform.position, transform.position + dir * 2.6f);
        }
    }
}
