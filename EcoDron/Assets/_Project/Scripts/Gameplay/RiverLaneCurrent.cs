using System;
using System.Collections.Generic;
using EcoDron.Interaction;
using UnityEngine;

namespace EcoDron.Gameplay
{
    public sealed class RiverLaneCurrent : MonoBehaviour
    {
        [Serializable]
        private class Lane
        {
            public Transform spawn;
            public Vector2 xRange;
            public float speed;
        }

        [SerializeField] private Lane[] lanes = Array.Empty<Lane>();
        [SerializeField] private RiverWhirlpool whirlpool;
        [SerializeField] private Rigidbody floatingBranch;
        [SerializeField] private Transform floatingBranchStart;
        [SerializeField] private float recycleZ = 45f;

        private readonly Dictionary<GrabbableObject, Lane> assignments = new();

        internal Vector3 GetReleaseVelocity(GrabbableObject item, Transform spawn, Vector3 fallback)
        {
            foreach (var lane in lanes)
            {
                if (lane.spawn != spawn) continue;

                assignments[item] = lane;
                return Vector3.forward * lane.speed;
            }

            assignments.Remove(item);
            return fallback;
        }

        private void FixedUpdate()
        {
            foreach (var pair in assignments)
            {
                var item = pair.Key;
                if (item != null && item.isActiveAndEnabled && !item.IsGrabbed && item.Rigidbody != null)
                    ApplyCurrent(item.Rigidbody, pair.Value, pair.Value.spawn.position.x);
            }

            if (floatingBranch == null || floatingBranchStart == null || lanes.Length == 0) return;

            if (floatingBranch.position.z >= recycleZ || floatingBranch.position.y < -2f)
            {
                floatingBranch.position = floatingBranchStart.position;
                floatingBranch.rotation = floatingBranchStart.rotation;
                floatingBranch.linearVelocity = Vector3.forward * lanes[0].speed;
                floatingBranch.angularVelocity = Vector3.zero;
            }
            ApplyCurrent(floatingBranch, lanes[0], floatingBranchStart.position.x);
        }

        private void ApplyCurrent(Rigidbody body, Lane lane, float laneX)
        {
            Vector3 position = body.position;
            if (body.isKinematic || !body.useGravity || position.y > .75f || position.y < -.55f) return;
            if (whirlpool != null && whirlpool.Influences(position)) return;

            float targetX = Mathf.Clamp(laneX, lane.xRange.x, lane.xRange.y);
            float lateralSpeed = Mathf.Clamp((targetX - position.x) * 2f, -2.5f, 2.5f);
            Vector3 velocity = body.linearVelocity;
            float dampingCompensation = 1f / Mathf.Max(.5f, 1f - body.linearDamping * Time.fixedDeltaTime);
            body.linearVelocity = new Vector3(lateralSpeed * dampingCompensation, velocity.y, lane.speed * dampingCompensation);
        }
    }
}
