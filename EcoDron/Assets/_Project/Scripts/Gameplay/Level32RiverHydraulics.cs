using System.Collections.Generic;
using EcoDron.Drone;
using EcoDron.Interaction;
using UnityEngine;

namespace EcoDron.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class Level32RiverHydraulics : MonoBehaviour
    {
        [SerializeField] private Transform whirlpoolCenter;
        [SerializeField] private DroneController drone;
        [SerializeField] private Rigidbody[] trashPool;
        [SerializeField] private Rigidbody[] localFloaters;
        [SerializeField] private bool enableVortex;
        [SerializeField] private float vortexRadius = 12.5f;
        [SerializeField] private float outerRingRadius = 6.5f;
        [SerializeField] private float forwardFractionInVortex = 0.15f;
        [SerializeField] private float outletZ = 56f;
        [SerializeField] private float outletX = -26f;
        [SerializeField] private float bendStartZ = 28f;

        private static readonly float[] LaneOffsets = { -15.5f, -9.5f, 0f, 9.5f, 15.5f };
        private static readonly float[] LaneSpeeds = { 1.6f, 2.4f, 3.8f, 2.3f, 1.5f };

        private enum Motion { Drift, Orbit, Exit }

        private sealed class Floater
        {
            internal Rigidbody Body;
            internal GrabbableObject Cargo;
            internal Vector3 Start;
            internal Quaternion StartRotation;
            internal bool RecycleLocally;
            internal bool SpawnedLog;
            internal bool Active;
            internal int Lane;
            internal Motion Motion;
            internal Vector2 LastRadial;
            internal float AngleTravel;
            internal float OrbitRadius;
            internal float OrbitDuration;
            internal float ExitZ;
        }

        private readonly List<Floater> floaters = new();
        private const float WaterY = 0.5f;

        public float OutletZ => outletZ;

        private void Awake()
        {
            RegisterSceneBodies(trashPool, false);
            RegisterSceneBodies(localFloaters, true);
        }

        private void RegisterSceneBodies(Rigidbody[] bodies, bool recycleLocally)
        {
            if (bodies == null) return;
            foreach (var body in bodies)
            {
                if (body == null) continue;
                floaters.Add(new Floater
                {
                    Body = body,
                    Cargo = body.GetComponent<GrabbableObject>(),
                    Start = body.position,
                    StartRotation = body.rotation,
                    RecycleLocally = recycleLocally
                });
            }
        }

        internal void RegisterSpawnedLog(Rigidbody body, int lane)
        {
            body.linearVelocity = Vector3.forward * LaneSpeeds[lane];
            floaters.Add(new Floater { Body = body, SpawnedLog = true, Active = true, Lane = lane });
        }

        private void FixedUpdate()
        {
            for (int i = floaters.Count - 1; i >= 0; i--)
            {
                var floater = floaters[i];
                var body = floater.Body;
                if (body == null)
                {
                    floaters.RemoveAt(i);
                    continue;
                }
                if (!body.gameObject.activeInHierarchy || (floater.Cargo != null && floater.Cargo.IsGrabbed))
                {
                    floater.Active = false;
                    continue;
                }
                if (body.isKinematic) continue;
                if (floater.SpawnedLog)
                {
                    if (body.position.z >= outletZ || body.position.y < -2f)
                    {
                        Destroy(body.gameObject);
                        floaters.RemoveAt(i);
                        continue;
                    }
                    FloatLog(body);
                }
                if (floater.RecycleLocally && (body.position.z >= outletZ || body.position.y < -2f))
                {
                    body.position = floater.Start;
                    body.rotation = floater.StartRotation;
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                    floater.Active = false;
                }
                if (!floater.Active)
                {
                    floater.Active = true;
                    floater.Motion = Motion.Drift;
                    floater.Lane = FindLane(body.position.x - CurveX(body.position.z));
                }
                if (body.position.y <= WaterY + .36f) MoveFloater(floater);
            }
            ApplyShallowDroneDrift();
        }

        private void MoveFloater(Floater floater)
        {
            var body = floater.Body;
            Vector3 position = body.position;
            Vector3 offset = whirlpoolCenter == null ? Vector3.zero : position - whirlpoolCenter.position;
            Vector2 radialOffset = new Vector2(offset.x, offset.z);
            float r = radialOffset.magnitude;
            if (enableVortex && whirlpoolCenter != null && floater.Motion == Motion.Drift && r <= vortexRadius)
            {
                floater.Motion = Motion.Orbit;
                floater.LastRadial = radialOffset;
                floater.AngleTravel = 0f;
                floater.OrbitDuration = 0f;
                floater.OrbitRadius = r > outerRingRadius ? Mathf.Clamp(r - 1f, 7.3f, 10.4f) : Mathf.Clamp(r, 2.8f, 5.2f);
            }

            if (floater.Motion == Motion.Orbit)
            {
                Orbit(floater, radialOffset, r);
                return;
            }
            if (floater.Motion == Motion.Exit)
            {
                if (r < vortexRadius + .5f || position.z < floater.ExitZ - .45f)
                {
                    Vector3 exit = new Vector3(LaneOffsets[floater.Lane] - position.x, 0, floater.ExitZ - position.z);
                    SetHorizontal(body, exit.normalized * 5.9f);
                    return;
                }
                floater.Motion = Motion.Drift;
            }

            float t = Mathf.InverseLerp(bendStartZ, outletZ, position.z);
            float slope = outletX * 6f * t * (1f - t) / Mathf.Max(1f, outletZ - bendStartZ);
            float xError = CurveX(position.z) + LaneOffsets[floater.Lane] - position.x;
            var tangent = new Vector3(slope, 0, 1).normalized;
            SetHorizontal(body, tangent * LaneSpeeds[floater.Lane] + Vector3.right * Mathf.Clamp(xError * 2.6f, -3f, 3f));
        }

        private void Orbit(Floater floater, Vector2 offset, float radius)
        {
            Vector2 radial = radius > .08f ? offset / radius :
                floater.LastRadial.sqrMagnitude > .0064f ? floater.LastRadial.normalized : Vector2.right;
            if (offset.sqrMagnitude > .0064f && floater.LastRadial.sqrMagnitude > .0064f)
                floater.AngleTravel += Mathf.Max(0f, Vector2.SignedAngle(floater.LastRadial, offset));
            floater.LastRadial = radial;
            floater.OrbitDuration += Time.fixedDeltaTime;

            float requiredDegrees = floater.OrbitRadius > outerRingRadius ? 360f : 450f;
            if (floater.AngleTravel >= requiredDegrees || floater.OrbitDuration >= 18f)
            {
                bool right = radial.x >= 0f;
                floater.Lane = floater.OrbitRadius > outerRingRadius ? (right ? 4 : 0) : (right ? 3 : 1);
                floater.ExitZ = vortexRadius + 2.1f;
                floater.Motion = Motion.Exit;
                float side = right ? 1f : -1f;
                floater.Body.AddForce(new Vector3(side, 0, .75f).normalized * 3.4f, ForceMode.VelocityChange);
                return;
            }

            var outward = new Vector3(radial.x, 0, radial.y);
            var tangent = new Vector3(-radial.y, 0, radial.x);
            float turnSpeed = floater.OrbitRadius > outerRingRadius ? 7.4f : 5.5f;
            Vector3 drift = Vector3.forward * (LaneSpeeds[floater.Lane] * forwardFractionInVortex);
            SetHorizontal(floater.Body, tangent * turnSpeed + outward * ((floater.OrbitRadius - radius) * 2.8f) + drift);
        }

        private float CurveX(float z)
        {
            return Mathf.SmoothStep(0f, outletX, Mathf.InverseLerp(bendStartZ, outletZ, z));
        }

        private static int FindLane(float x)
        {
            int nearest = 0;
            for (int i = 1; i < LaneOffsets.Length; i++)
                if (Mathf.Abs(x - LaneOffsets[i]) < Mathf.Abs(x - LaneOffsets[nearest])) nearest = i;
            return nearest;
        }

        private static void SetHorizontal(Rigidbody body, Vector3 desired)
        {
            float damping = 1f / Mathf.Max(.5f, 1f - body.linearDamping * Time.fixedDeltaTime);
            body.linearVelocity = new Vector3(desired.x * damping, body.linearVelocity.y, desired.z * damping);
        }

        private static void FloatLog(Rigidbody body)
        {
            bool wet = body.position.y <= WaterY + .29f;
            body.linearDamping = wet ? 2.5f : .15f;
            body.angularDamping = wet ? 2f : .15f;
            if (!wet) return;

            float wave = Mathf.Sin(Time.fixedTime * 2f + body.position.z * .46f);
            float lift = -Physics.gravity.y + (WaterY + wave * .032f - body.position.y) * 21f - body.linearVelocity.y * 3f;
            body.AddForce(Vector3.up * Mathf.Clamp(lift, 0f, 29f), ForceMode.Acceleration);
            Vector3 waveUp = new Vector3(wave * .09f, 1f, Mathf.Cos(Time.fixedTime * 1.4f) * .07f).normalized;
            body.AddTorque(Vector3.Cross(body.transform.up, waveUp) * 7f, ForceMode.Acceleration);
        }

        private void ApplyShallowDroneDrift()
        {
            if (!enableVortex || drone == null || whirlpoolCenter == null || drone.transform.position.y > 1.05f) return;
            Vector3 inward = Vector3.ProjectOnPlane(whirlpoolCenter.position - drone.transform.position, Vector3.up);
            if (inward.sqrMagnitude <= .01f || inward.sqrMagnitude > vortexRadius * vortexRadius) return;

            inward.Normalize();
            drone.AddExternalVelocityOffset((inward * 4.35f + Vector3.Cross(Vector3.up, inward) * 19.5f) * .24f);
        }
    }
}
