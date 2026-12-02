using System.Collections.Generic;
using EcoDron.Drone;
using UnityEngine;

namespace EcoDron.Gameplay.Scenario02
{
    /// <summary>
    /// Casts a sphere corridor from the Main Camera toward EcoDron after camera movement completes.
    /// Any tree canopy intersected between camera and drone switches to ShadowsOnly so the player
    /// never loses sight of the drone inside dense woodland.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class TreeCameraOcclusionFade : MonoBehaviour
    {
        [Header("Tracking")]
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 targetAimOffset = new Vector3(0f, 0.2f, 0f);

        [Header("Occlusion Probe")]
        [SerializeField] private float probeRadius = 0.30f;
        [SerializeField] private float droneClearanceBack = 1.85f;
        [SerializeField] private float minTreeDistanceFromDrone = 2.8f;
        [SerializeField] private LayerMask occlusionMask = ~0;

        private readonly RaycastHit[] _hitBuffer = new RaycastHit[48];
        private readonly Collider[] _overlapBuffer = new Collider[24];
        private readonly HashSet<TreeCanopyFadeTarget> _activeOccluding = new HashSet<TreeCanopyFadeTarget>();
        private readonly HashSet<TreeCanopyFadeTarget> _nextOccluding = new HashSet<TreeCanopyFadeTarget>();
        private readonly List<TreeCanopyFadeTarget> _toRestore = new List<TreeCanopyFadeTarget>();

        private void Start()
        {
            if (target == null)
            {
                DroneController drone = FindAnyObjectByType<DroneController>();
                if (drone != null) target = drone.transform;
            }
        }

        private void OnDisable()
        {
            foreach (TreeCanopyFadeTarget t in _activeOccluding)
            {
                if (t != null) t.SetOccludingCamera(false);
            }
            _activeOccluding.Clear();
            _nextOccluding.Clear();
        }

        private void LateUpdate()
        {
            if (target == null) return;

            _nextOccluding.Clear();

            Vector3 camPos = transform.position;
            Vector3 targetPos = target.position + targetAimOffset;
            Vector3 toTarget = targetPos - camPos;
            float fullDist = toTarget.magnitude;

            if (fullDist > 0.05f)
            {
                Vector3 dir = toTarget / fullDist;
                float castDist = Mathf.Max(0.25f, fullDist - droneClearanceBack);

                int hitCount = Physics.SphereCastNonAlloc(
                    camPos,
                    probeRadius,
                    dir,
                    _hitBuffer,
                    castDist,
                    occlusionMask,
                    QueryTriggerInteraction.Collide
                );

                for (int i = 0; i < hitCount; i++)
                {
                    Collider col = _hitBuffer[i].collider;
                    if (col == null || !col.isTrigger) continue;

                    // Ignore canopies sitting alongside, behind, or immediately next to the drone
                    Vector3 center = col.bounds.center;
                    float centerAlongRay = Vector3.Dot(center - camPos, dir);
                    if (centerAlongRay >= fullDist - droneClearanceBack) continue;
                    if (Vector3.Distance(targetPos, center) < minTreeDistanceFromDrone) continue;

                    TreeCanopyFadeTarget fadeTarget = col.GetComponentInParent<TreeCanopyFadeTarget>();
                    if (fadeTarget != null)
                    {
                        _nextOccluding.Add(fadeTarget);
                    }
                }
            }

            // Also detect if the camera itself is inside a canopy trigger volume
            int overlapCount = Physics.OverlapSphereNonAlloc(
                camPos,
                probeRadius,
                _overlapBuffer,
                occlusionMask,
                QueryTriggerInteraction.Collide
            );

            for (int i = 0; i < overlapCount; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col == null || !col.isTrigger) continue;
                TreeCanopyFadeTarget fadeTarget = col.GetComponentInParent<TreeCanopyFadeTarget>();
                if (fadeTarget != null)
                {
                    _nextOccluding.Add(fadeTarget);
                }
            }

            _toRestore.Clear();
            foreach (TreeCanopyFadeTarget prev in _activeOccluding)
            {
                if (prev == null || !_nextOccluding.Contains(prev))
                {
                    _toRestore.Add(prev);
                }
            }

            for (int i = 0; i < _toRestore.Count; i++)
            {
                TreeCanopyFadeTarget t = _toRestore[i];
                if (t != null) t.SetOccludingCamera(false);
                _activeOccluding.Remove(t);
            }

            foreach (TreeCanopyFadeTarget next in _nextOccluding)
            {
                if (next == null) continue;
                if (_activeOccluding.Add(next))
                {
                    next.SetOccludingCamera(true);
                }
            }
        }
    }
}
