using System.Collections.Generic;
using EcoDron.Drone;
using EcoDron.Interaction;
using UnityEngine;

namespace EcoDron.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class Level32RiverField : MonoBehaviour
    {
        [SerializeField] private Transform whirlpoolCenter;
        [SerializeField] private BoxCollider waterVolume;
        [SerializeField] private DroneController drone;
        [SerializeField] private GameObject logPrefab;
        [SerializeField] private GrabbableObject[] trashPool = System.Array.Empty<GrabbableObject>();
        [SerializeField] private TrashBinZone[] recyclingBins = System.Array.Empty<TrashBinZone>();
        [SerializeField] private float upstreamZ = -50f;
        [SerializeField] private float recycleZ = 56f;
        [SerializeField] private float bendStartZ = 28f;
        [SerializeField] private float outletX = -26f;
        [SerializeField] private float spawnHalfWidth = 13f;
        [SerializeField] private float centerSpeed = 3f;
        [SerializeField] private float edgeSpeed = 1.3f;
        [SerializeField] private float outerRadius = 13.5f;
        [SerializeField] private float innerRadius = 4.5f;
        [SerializeField] private float maxWaterInfluenceY = 1.05f;
        [SerializeField, Range(0f, 1f)] private float logProbability = .22f;
        [SerializeField, Min(.1f)] private float spawnInterval = 3.1f;
        [SerializeField, Min(1)] private int maxFloaters = 9;

        private const float WaterY = .5f;
        private const float WetDamping = .7f;
        private const float Response = 5.8f;
        private const float BankHalfWidth = 17.7f;
        private readonly Queue<GrabbableObject> waitingTrash = new();
        private readonly HashSet<GrabbableObject> deposited = new();
        private readonly List<Floater> active = new();
        private float nextRelease;
        private float logQuota;

        private sealed class Floater
        {
            internal Rigidbody Body;
            internal GrabbableObject Cargo;
            internal float DryLinearDamping;
            internal float DryAngularDamping;
            internal float NoiseSeed;
            internal float EscapeAngle;
            internal bool Wet;
            internal Vector2 LastRadial;
            internal float SweptAngle;
            internal float EscapeProgress;
        }

        private void OnEnable()
        {
            foreach (var bin in recyclingBins)
                if (bin != null) bin.OnTrashDeposited += OnDeposited;
        }

        private void OnDisable()
        {
            foreach (var bin in recyclingBins)
                if (bin != null) bin.OnTrashDeposited -= OnDeposited;

            foreach (var floater in active)
                if (floater.Body != null) SetWet(floater, false);
        }

        private void Start()
        {
            if (!IsPureLog(logPrefab) || whirlpoolCenter == null || waterVolume == null)
            {
                Debug.LogError("La Muyuna requiere un tronco sin componentes de basura y un volumen de agua.", this);
                enabled = false;
                return;
            }

            foreach (var item in trashPool)
            {
                if (item == null) continue;
                item.gameObject.SetActive(false);
                waitingTrash.Enqueue(item);
            }
            logQuota = Random.Range(.15f, .60f);
            nextRelease = Time.time;
        }

        private void Update()
        {
            if (Time.time < nextRelease || active.Count >= maxFloaters) return;
            if (!FindUpstreamOpening(out Vector3 start))
            {
                nextRelease = Time.time + .35f;
                return;
            }

            while (waitingTrash.Count > 0 && (waitingTrash.Peek() == null || deposited.Contains(waitingTrash.Peek())))
                waitingTrash.Dequeue();

            float nextQuota = logQuota + logProbability;
            if (nextQuota >= 1f)
            {
                ReleaseLog(start);
                logQuota = nextQuota - 1f;
            }
            else if (waitingTrash.Count > 0)
            {
                ReleaseTrash(waitingTrash.Dequeue(), start);
                logQuota = nextQuota;
            }
            nextRelease = Time.time + spawnInterval;
        }

        private bool FindUpstreamOpening(out Vector3 start)
        {
            for (int attempt = 0; attempt < 7; attempt++)
            {
                start = new Vector3(Random.Range(-spawnHalfWidth, spawnHalfWidth), WaterY, upstreamZ);
                if (!Physics.CheckBox(start, new Vector3(.85f, .26f, 1.4f), Quaternion.identity, 1, QueryTriggerInteraction.Ignore))
                    return true;
            }
            start = default;
            return false;
        }

        private void ReleaseTrash(GrabbableObject cargo, Vector3 start)
        {
            var body = cargo.GetComponent<Rigidbody>();
            cargo.transform.SetPositionAndRotation(start, Quaternion.identity);
            cargo.gameObject.SetActive(true);
            BeginDrift(body, cargo, start);
        }

        private void ReleaseLog(Vector3 start)
        {
            var log = Instantiate(logPrefab, start, Quaternion.Euler(0, Random.Range(72f, 108f), 0), transform);
            log.name = "Tronco de cabecera";
            foreach (var node in log.GetComponentsInChildren<Transform>(true))
            {
                node.gameObject.tag = "Untagged";
                node.gameObject.layer = 0;
            }

            log.transform.localScale = Vector3.one * Random.Range(.54f, .73f);
            var visual = log.transform.Find("Visual_Placeholder");
            if (visual != null) visual.localPosition += Vector3.down * .38f;
            var capsule = log.GetComponent<CapsuleCollider>();
            if (capsule != null) capsule.center += Vector3.down * .38f;

            var body = log.GetComponent<Rigidbody>();
            if (body == null) body = log.AddComponent<Rigidbody>();
            body.mass = 2.2f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            BeginDrift(body, null, start);
        }

        private static bool IsPureLog(GameObject prefab)
        {
            return prefab != null && prefab.GetComponentsInChildren<GrabbableObject>(true).Length == 0;
        }

        private void BeginDrift(Rigidbody body, GrabbableObject cargo, Vector3 start)
        {
            body.position = start;
            body.useGravity = true;
            body.angularVelocity = Vector3.zero;
            body.linearVelocity = Vector3.zero;
            var floater = new Floater
            {
                Body = body,
                Cargo = cargo,
                DryLinearDamping = body.linearDamping,
                DryAngularDamping = body.angularDamping,
                NoiseSeed = Random.Range(1f, 1024f),
                EscapeAngle = Random.Range(390f, 520f)
            };
            body.linearVelocity = RiverVelocity(start, floater.NoiseSeed);
            active.Add(floater);
        }

        private void FixedUpdate()
        {
            Bounds water = waterVolume.bounds;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var floater = active[i];
                var body = floater.Body;
                if (body == null)
                {
                    active.RemoveAt(i);
                    continue;
                }
                if (floater.Cargo != null && deposited.Contains(floater.Cargo))
                {
                    SetWet(floater, false);
                    active.RemoveAt(i);
                    continue;
                }
                if (floater.Cargo != null && floater.Cargo.IsGrabbed)
                {
                    SetWet(floater, false);
                    ClearOrbit(floater);
                    continue;
                }

                Vector3 p = body.position;
                if (p.z >= recycleZ || p.y < -2.4f)
                {
                    Recycle(floater);
                    active.RemoveAt(i);
                    continue;
                }
                bool inWater = p.y <= maxWaterInfluenceY && !body.isKinematic &&
                    p.x >= water.min.x && p.x <= water.max.x && p.z >= water.min.z && p.z <= water.max.z;
                SetWet(floater, inWater);
                if (inWater) ApplyWaterVelocity(floater, p);
            }
            ApplyShallowDroneDrift();
        }

        private void ApplyShallowDroneDrift()
        {
            if (drone == null || drone.transform.position.y > maxWaterInfluenceY) return;
            Vector3 inward = Vector3.ProjectOnPlane(whirlpoolCenter.position - drone.transform.position, Vector3.up);
            float distance = inward.magnitude;
            if (distance <= .01f || distance >= outerRadius) return;

            inward /= distance;
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(outerRadius, innerRadius, distance));
            drone.AddExternalVelocityOffset((inward * 1.04f + Vector3.Cross(Vector3.up, inward) * 4.68f) * weight);
        }

        private void ApplyWaterVelocity(Floater floater, Vector3 position)
        {
            var body = floater.Body;
            Vector3 desired = RiverVelocity(position, floater.NoiseSeed);
            Vector3 local = position - whirlpoolCenter.position;
            var offset = new Vector2(local.x, local.z);
            float distance = offset.magnitude;
            if (distance < outerRadius)
                desired = Vector3.Lerp(desired, WhirlpoolVelocity(floater, offset, distance, out float weight), weight);
            else if (distance > outerRadius + .4f)
                ClearOrbit(floater);

            float step = Time.fixedDeltaTime;
            float blend = 1f - Mathf.Exp(-Response * step);
            float damping = Mathf.Max(.5f, 1f - body.linearDamping * step);
            float horizontalCompensation = (1f / damping - (1f - blend)) / blend;
            desired *= horizontalCompensation;
            float wave = Mathf.Sin(Time.fixedTime * 2.15f + floater.NoiseSeed) * .035f;
            desired.y = (WaterY + wave - position.y) * 4.25f - Physics.gravity.y * step / blend;
            body.linearVelocity = Vector3.Lerp(body.linearVelocity, desired, blend);
        }

        private Vector3 RiverVelocity(Vector3 position, float seed)
        {
            float center = CenterX(position.z);
            float slope = (CenterX(position.z + .1f) - CenterX(position.z - .1f)) / .2f;
            float offset = position.x - center;
            float speed = Mathf.Lerp(centerSpeed, edgeSpeed, Mathf.SmoothStep(0, 1, Mathf.Abs(offset) / BankHalfWidth));
            var tangent = new Vector3(slope, 0f, 1f).normalized;
            float noise = (Mathf.PerlinNoise(seed, position.z * .077f + Time.fixedTime * .17f) - .5f) * .60f;
            float bankSteering = Mathf.Sign(offset) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(12.9f, 16.65f, Mathf.Abs(offset))) * 2.05f;
            return tangent * speed + Vector3.right * (noise - bankSteering);
        }

        private float CenterX(float z)
        {
            if (z >= bendStartZ)
                return Mathf.SmoothStep(0f, outletX, Mathf.InverseLerp(bendStartZ, recycleZ, z));

            float progress = Mathf.InverseLerp(upstreamZ, bendStartZ, z);
            float envelope = Mathf.Sin(Mathf.PI * progress);
            return 1.7f * envelope * envelope * Mathf.Sin(2f * Mathf.PI * progress);
        }

        private Vector3 WhirlpoolVelocity(Floater floater, Vector2 offset, float distance, out float weight)
        {
            Vector2 radial = distance > .04f ? offset / distance :
                floater.LastRadial.sqrMagnitude > .0001f ? floater.LastRadial : Vector2.right;
            float influence = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(outerRadius, innerRadius, distance));
            if (influence > .24f && floater.LastRadial.sqrMagnitude > .0001f)
                floater.SweptAngle += Mathf.Max(0f, Vector2.SignedAngle(floater.LastRadial, radial));
            floater.LastRadial = radial;
            if (floater.SweptAngle >= floater.EscapeAngle)
                floater.EscapeProgress = Mathf.MoveTowards(floater.EscapeProgress, 1f, Time.fixedDeltaTime / 3.4f);

            weight = influence * (1f - Mathf.SmoothStep(0f, 1f, floater.EscapeProgress));
            float radialSpeed = Mathf.Clamp((innerRadius - distance) * .39f, -1.62f, 1.6f);
            float turnSpeed = Mathf.Lerp(4.45f, 6.45f, Mathf.InverseLerp(innerRadius, outerRadius, distance));
            var tangent = new Vector3(-radial.y, 0f, radial.x);
            return tangent * turnSpeed + new Vector3(radial.x, 0f, radial.y) * radialSpeed;
        }

        private static void ClearOrbit(Floater floater)
        {
            floater.LastRadial = Vector2.zero;
            floater.SweptAngle = 0f;
            floater.EscapeProgress = 0f;
        }

        private static void SetWet(Floater floater, bool wet)
        {
            if (floater.Wet == wet) return;
            floater.Wet = wet;
            floater.Body.linearDamping = wet ? WetDamping : floater.DryLinearDamping;
            floater.Body.angularDamping = wet ? 2f : floater.DryAngularDamping;
        }

        private void Recycle(Floater floater)
        {
            SetWet(floater, false);
            if (floater.Cargo == null)
            {
                Destroy(floater.Body.gameObject);
                return;
            }
            floater.Cargo.gameObject.SetActive(false);
            waitingTrash.Enqueue(floater.Cargo);
        }

        private void OnDeposited(GrabbableObject cargo, int count)
        {
            deposited.Add(cargo);
        }
    }
}
