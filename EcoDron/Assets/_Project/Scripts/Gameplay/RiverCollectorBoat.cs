using UnityEngine;

namespace EcoDron.Gameplay
{
    [RequireComponent(typeof(Rigidbody))]
    public class RiverCollectorBoat : MonoBehaviour
    {
        [SerializeField] private float moveSpeed = 4f;
        [SerializeField] private float travelDistance = 16f;
        [SerializeField] private float pauseTime = 1.2f;
        [SerializeField] private float rockAmplitude = 0.1f;
        [SerializeField] private float rockFrequency = 2f;

        private Rigidbody rb;
        private Vector3 startPos;
        private Vector3 endPos;
        private bool movingToEnd = true;
        private float pauseTimer = 0f;
        private float timeOffset;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
            }
            startPos = transform.position;
            endPos = startPos + new Vector3(travelDistance, 0f, 0f);
            timeOffset = Random.Range(0f, 10f);
        }

        private void FixedUpdate()
        {
            if (pauseTimer > 0f)
            {
                pauseTimer -= Time.fixedDeltaTime;
                ApplyRocking();
                return;
            }

            Vector3 target = movingToEnd ? endPos : startPos;
            Vector3 newPos = Vector3.MoveTowards(rb.position, target, moveSpeed * Time.fixedDeltaTime);
            
            ApplyRocking();
            rb.MovePosition(newPos);

            if (Vector3.Distance(rb.position, target) < 0.05f)
            {
                pauseTimer = pauseTime;
                movingToEnd = !movingToEnd;
            }
        }

        private void ApplyRocking()
        {
            float rockX = Mathf.Sin((Time.time + timeOffset) * rockFrequency) * rockAmplitude;
            float rockZ = Mathf.Cos((Time.time + timeOffset) * (rockFrequency * 0.8f)) * (rockAmplitude * 0.7f);
            
            Quaternion baseRot = Quaternion.identity;
            Quaternion rockRot = Quaternion.Euler(rockX * 10f, 0f, rockZ * 10f);
            rb.MoveRotation(baseRot * rockRot);
        }

        private void OnDrawGizmos()
        {
            Vector3 gizmoStart = Application.isPlaying ? startPos : transform.position;
            Vector3 gizmoEnd = gizmoStart + new Vector3(travelDistance, 0f, 0f);

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(gizmoStart, gizmoEnd);
            Gizmos.DrawSphere(gizmoStart, 0.4f);
            Gizmos.DrawSphere(gizmoEnd, 0.4f);
        }
    }
}
