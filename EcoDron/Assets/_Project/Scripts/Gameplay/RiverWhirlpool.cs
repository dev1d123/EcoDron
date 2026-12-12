using UnityEngine;

namespace EcoDron.Gameplay
{
    [RequireComponent(typeof(SphereCollider))]
    public class RiverWhirlpool : MonoBehaviour
    {
        [SerializeField] private float pullForce = 8f;
        [SerializeField] private float spinForce = 15f;
        [SerializeField] private float whirlpoolRadius = 6f;
        [SerializeField] private float maxWaterInfluenceY = 1.05f;
        [SerializeField] private bool affectPlayerDrone;
        [SerializeField] private Transform orbitingLogs;

        private SphereCollider sphereCollider;

        internal bool Influences(Vector3 position)
        {
            if (position.y > maxWaterInfluenceY) return false;

            Vector2 offset = new Vector2(position.x - transform.position.x, position.z - transform.position.z);
            return offset.sqrMagnitude <= whirlpoolRadius * whirlpoolRadius;
        }

        private void Awake()
        {
            sphereCollider = GetComponent<SphereCollider>();
            if (sphereCollider != null)
            {
                sphereCollider.isTrigger = true;
                sphereCollider.radius = whirlpoolRadius;
            }
        }

        private void Start()
        {
            if (orbitingLogs == null) return;

            foreach (var floater in orbitingLogs.GetComponentsInChildren<WaterBuoyancy>())
            {
                Vector3 radialOffset = Vector3.ProjectOnPlane(floater.transform.position - transform.position, Vector3.up);
                float normalizedRadius = Mathf.InverseLerp(4.5f, 10.5f, radialOffset.magnitude);
                float speedMultiplier = Mathf.Lerp(1.4f, 0.6f, normalizedRadius);
                floater.SetOrbit(transform, -spinForce * speedMultiplier);
            }
        }

        private void OnTriggerStay(Collider other)
        {
            Rigidbody rb = other.attachedRigidbody;
            if (rb == null || !Influences(rb.position)) return;

            var drone = rb.GetComponent<EcoDron.Drone.DroneController>();
            if (!affectPlayerDrone && (drone != null || other.CompareTag("Player") || other.name.Contains("Dron"))) return;

            var grabbable = other.GetComponent<EcoDron.Interaction.GrabbableObject>();
            if (grabbable == null)
            {
                grabbable = rb.GetComponent<EcoDron.Interaction.GrabbableObject>();
            }

            if (grabbable != null && grabbable.IsGrabbed) return;
            if (grabbable == null && drone == null)
            {
                var floater = rb.GetComponent<WaterBuoyancy>();
                if (floater == null || floater.HasOrbit) return;
            }

            Vector3 center = transform.position;
            Vector3 otherPos = rb.position;
            Vector3 toCenter = center - otherPos;
            toCenter.y = 0f; // Keep on horizontal plane

            float distance = toCenter.magnitude;
            if (distance < 0.01f) return;

            Vector3 pullDir = toCenter.normalized;
            Vector3 tangentDir = Vector3.Cross(Vector3.up, pullDir).normalized;

            Vector3 force = (pullDir * pullForce) + (tangentDir * spinForce);
            if (drone != null)
                drone.AddExternalVelocityOffset(force * 0.24f);
            else
                rb.AddForce(force, ForceMode.Acceleration);
        }

        private void OnValidate()
        {
            if (sphereCollider == null)
            {
                sphereCollider = GetComponent<SphereCollider>();
            }
            if (sphereCollider != null)
            {
                sphereCollider.isTrigger = true;
                sphereCollider.radius = whirlpoolRadius;
            }
        }
    }
}
