using System.Collections.Generic;
using EcoDron.Interaction;
using UnityEngine;

namespace EcoDron.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class Level33CochaFlow : MonoBehaviour
    {
        private const float SpawnZ = -52f;
        private const float OutletZ = 50f;
        private const float BendEndZ = 56f;
        private const float DropStartZ = 36f;
        private const float DropEndZ = 50f;
        private const float RecycleY = -4.2f;
        private const float LogShare = .35f;
        private const float EddyRadius = 6.5f;
        private const float WaterCutoff = .55f;

        [SerializeField] private Transform westEddy;
        [SerializeField] private Transform eastEddy;
        [SerializeField] private TrashBinZone recyclingBin;
        [SerializeField] private GameObject logPrefab;
        [SerializeField] private Renderer waterSurface;
        [SerializeField] private float waterScrollSpeed = .11f;
        [SerializeField] private GrabbableObject[] floatingTrash = System.Array.Empty<GrabbableObject>();
        [SerializeField, Min(1)] private int maxFloaters = 11;
        [SerializeField, Min(.1f)] private float releaseInterval = 3.0f;

        private readonly Queue<GrabbableObject> waiting = new();
        private readonly HashSet<GrabbableObject> deposited = new();
        private readonly List<Floater> active = new();
        private float nextRelease;
        private float logQuota;
        private Material animatedWater;

        private sealed class Floater
        {
            internal Rigidbody Body;
            internal GrabbableObject Cargo;
            internal float OriginalLinearDamping, OriginalAngularDamping, NoiseSeed, IslandSide;
            internal bool Wet;
            internal bool Entrained;
            internal int Eddy;
            internal Vector2 PreviousRadial;
            internal float Turn, Escape;
        }

        public static float GetWaterY(float z)
        {
            if (z < DropStartZ)
                return Mathf.SmoothStep(1.6f, .4f, Mathf.InverseLerp(-12f, -2f, z));
            return Mathf.SmoothStep(.4f, -5f, Mathf.InverseLerp(DropStartZ, DropEndZ, z));
        }

        public static float GetCenterX(float z) =>
            Mathf.SmoothStep(0f, -26f, Mathf.InverseLerp(29f, BendEndZ, z));

        public static float GetHalfWidth(float z)
        {
            float expansion = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-12f, -2f, z));
            float bend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(34f, BendEndZ, z));
            float head = 1.35f * Mathf.Exp(-Mathf.Pow((z - SpawnZ) / 6f, 2f));
            return Mathf.Lerp(12.15f, 21.5f, expansion) - bend * 3.85f + head;
        }

        private void OnEnable()
        {
            if (recyclingBin != null) recyclingBin.OnTrashDeposited += RecordDeposit;
        }

        private void OnDisable()
        {
            if (recyclingBin != null) recyclingBin.OnTrashDeposited -= RecordDeposit;
            foreach (var item in active)
                if (item.Body != null) SetWet(item, false);
        }

        private void Start()
        {
            if (westEddy == null || eastEddy == null || recyclingBin == null || logPrefab == null ||
                logPrefab.GetComponentInChildren<GrabbableObject>(true) != null)
            {
                Debug.LogError("La Cocha requiere ambas muyunas, un tacho y un tronco sin componente recolectable.", this);
                enabled = false;
                return;
            }
            foreach (var cargo in floatingTrash)
            {
                if (cargo == null) continue;
                cargo.gameObject.SetActive(false);
                waiting.Enqueue(cargo);
            }
            logQuota = Random.Range(.12f, .48f);
            nextRelease = Time.time;
            if (waterSurface != null)
            {
                animatedWater = new Material(waterSurface.sharedMaterial);
                waterSurface.sharedMaterial = animatedWater;
            }
        }

        private void OnDestroy()
        {
            if (animatedWater != null) Destroy(animatedWater);
        }

        private void Update()
        {
            if (animatedWater != null)
            {
                // The water ribbon maps world +Z to increasing V.
                Vector2 uv = animatedWater.mainTextureOffset;
                uv.y = Mathf.Repeat(uv.y - waterScrollSpeed * Time.deltaTime, 1f);
                animatedWater.mainTextureOffset = uv;
            }
            if (Time.time < nextRelease || active.Count >= maxFloaters) return;
            while (waiting.Count > 0 && (waiting.Peek() == null || deposited.Contains(waiting.Peek()))) waiting.Dequeue();

            float quota = logQuota + LogShare;
            bool releaseLog = quota >= 1f;
            if (!releaseLog && waiting.Count == 0) return;
            if (!FindSpawn(out Vector3 start))
            {
                nextRelease = Time.time + .45f;
                return;
            }

            if (releaseLog) SpawnLog(start);
            else LaunchTrash(waiting.Dequeue(), start);
            logQuota = releaseLog ? quota - 1f : quota;
            nextRelease = Time.time + releaseInterval;
        }

        private bool FindSpawn(out Vector3 point)
        {
            for (int i = 0; i < 9; i++)
            {
                point = new Vector3(Random.Range(-12f, 12f), GetWaterY(SpawnZ), SpawnZ);
                if (!Physics.CheckBox(point, new Vector3(.8f, .28f, 1.4f), Quaternion.identity, 1, QueryTriggerInteraction.Ignore))
                    return true;
            }
            point = default;
            return false;
        }

        private void SpawnLog(Vector3 start)
        {
            var log = Instantiate(logPrefab, start, Quaternion.Euler(0f, Random.Range(73f, 107f), 0f), transform);
            log.name = "Tronco flotante de la Cocha";
            foreach (var part in log.GetComponentsInChildren<Transform>(true))
            {
                part.gameObject.tag = "Untagged";
                part.gameObject.layer = 0;
            }
            log.transform.localScale = Vector3.one * Random.Range(.58f, .78f);
            var visual = log.transform.Find("Visual_Placeholder");
            if (visual != null) visual.localPosition += Vector3.down * .38f;
            var capsule = log.GetComponent<CapsuleCollider>();
            if (capsule != null) capsule.center += Vector3.down * .38f;
            var body = log.GetComponent<Rigidbody>();
            if (body == null) body = log.AddComponent<Rigidbody>();
            body.mass = 2.4f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            Launch(body, null, start);
        }

        private void LaunchTrash(GrabbableObject cargo, Vector3 start)
        {
            cargo.transform.SetPositionAndRotation(start, Quaternion.identity);
            cargo.gameObject.SetActive(true);
            Launch(cargo.GetComponent<Rigidbody>(), cargo, start);
        }

        private void Launch(Rigidbody body, GrabbableObject cargo, Vector3 start)
        {
            body.position = start;
            body.useGravity = true;
            body.angularVelocity = Vector3.zero;
            var floater = new Floater
            {
                Body = body,
                Cargo = cargo,
                OriginalLinearDamping = body.linearDamping,
                OriginalAngularDamping = body.angularDamping,
                NoiseSeed = Random.Range(1f, 1024f),
                IslandSide = start.x < 0f ? -1f : 1f
            };
            body.linearVelocity = RiverVelocity(start, floater);
            active.Add(floater);
        }

        private void FixedUpdate()
        {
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
                    ClearEddy(floater);
                    continue;
                }

                Vector3 position = body.position;
                if (position.z >= OutletZ || position.y <= RecycleY)
                {
                    Recycle(floater);
                    active.RemoveAt(i);
                    continue;
                }
                bool wet = !body.isKinematic && position.y <= GetWaterY(position.z) + WaterCutoff;
                SetWet(floater, wet);
                if (wet) MoveInWater(floater, position);
            }
        }

        private void MoveInWater(Floater floater, Vector3 position)
        {
            Vector3 desired = RiverVelocity(position, floater);
            var west = new Vector2(position.x - westEddy.position.x, position.z - westEddy.position.z);
            var east = new Vector2(position.x - eastEddy.position.x, position.z - eastEddy.position.z);
            bool left = west.sqrMagnitude < east.sqrMagnitude;
            Vector2 offset = left ? west : east;
            if (offset.sqrMagnitude < EddyRadius * EddyRadius)
                desired = MixEddy(floater, desired, offset, left);
            else if (offset.sqrMagnitude > (EddyRadius + .35f) * (EddyRadius + .35f))
                ClearEddy(floater);

            float dt = Time.fixedDeltaTime;
            float blend = 1f - Mathf.Exp(-6.4f * dt);
            var body = floater.Body;
            float damping = Mathf.Max(.5f, 1f - body.linearDamping * dt);
            desired *= (1f / damping - 1f + blend) / blend;
            float wave = Mathf.Sin(Time.fixedTime * 2.05f + floater.NoiseSeed) * .032f;
            float waterSlope = (GetWaterY(position.z + .12f) - GetWaterY(position.z - .12f)) / .24f;
            float waterY = GetWaterY(position.z);
            if (position.z >= DropStartZ && position.y > waterY - .23f)
                desired.y = body.linearVelocity.y;
            else
                desired.y = (waterY + wave - position.y) * 5.2f +
                    waterSlope * body.linearVelocity.z - Physics.gravity.y * dt / blend;
            body.linearVelocity = Vector3.Lerp(body.linearVelocity, desired, blend);
        }

        private static Vector3 RiverVelocity(Vector3 pos, Floater floater)
        {
            float offset = pos.x - GetCenterX(pos.z);
            float slope = (GetCenterX(pos.z + .12f) - GetCenterX(pos.z - .12f)) / .24f;
            float halfWidth = GetHalfWidth(pos.z);
            float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(halfWidth * .63f, halfWidth - .85f, Mathf.Abs(offset)));
            float speed = Mathf.Lerp(2.85f, 1.35f, edge);
            if (pos.z > -12f && pos.z < -2f) speed = 4.5f;
            if (pos.z >= DropStartZ)
                speed = Mathf.Lerp(speed, 5.5f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DropStartZ, 39f, pos.z)));
            float drift = (Mathf.PerlinNoise(floater.NoiseSeed, pos.z * .091f + Time.fixedTime * .21f) - .5f) * .48f;
            float split = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-40f, -32f, pos.z)) *
                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-15f, -12f, pos.z)));
            float towardsBranch = Mathf.Clamp((floater.IslandSide * 8.65f - pos.x) * 1.65f, -3.6f, 3.6f);
            float lateral = Mathf.Lerp(drift - Mathf.Sign(offset) * edge * 2.6f, towardsBranch, split);
            return new Vector3(slope, 0f, 1f).normalized * speed + Vector3.right * lateral;
        }

        private static Vector3 MixEddy(Floater floater, Vector3 river, Vector2 offset, bool clockwise)
        {
            int eddy = clockwise ? 1 : 2;
            if (floater.Eddy != eddy)
            {
                ClearEddy(floater);
                floater.Eddy = eddy;
            }
            float radius = offset.magnitude;
            Vector2 radial = radius > .04f ? offset / radius :
                floater.PreviousRadial.sqrMagnitude > .0001f ? floater.PreviousRadial : Vector2.right;
            float influence = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(EddyRadius, 2.65f, radius));
            if (influence >= .65f) floater.Entrained = true;
            if (floater.Entrained)
            {
                float retention = .96f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(EddyRadius, 5.8f, radius));
                influence = Mathf.Max(influence, retention);
            }
            if (influence > .22f && floater.PreviousRadial.sqrMagnitude > .0001f)
            {
                float signed = Vector2.SignedAngle(floater.PreviousRadial, radial) * (clockwise ? -1f : 1f);
                floater.Turn += Mathf.Max(0f, signed);
            }
            floater.PreviousRadial = radial;
            if (floater.Turn >= 385f)
                floater.Escape = Mathf.MoveTowards(floater.Escape, 1f, Time.fixedDeltaTime / 2.75f);

            Vector3 tangent = new Vector3(-radial.y, 0f, radial.x) * (clockwise ? -1f : 1f);
            float centering = floater.Entrained
                ? Mathf.Clamp((2.85f - radius) * 1.18f, -2.3f, 1.85f)
                : Mathf.Clamp((2.85f - radius) * .68f, -1.35f, 1.65f);
            Vector3 orbital = tangent * 4.85f + new Vector3(radial.x, 0f, radial.y) * centering;
            return Vector3.Lerp(river, orbital, influence * (1f - Mathf.SmoothStep(0f, 1f, floater.Escape)));
        }

        private static void ClearEddy(Floater item)
        {
            item.Eddy = 0;
            item.Entrained = false;
            item.PreviousRadial = Vector2.zero;
            item.Turn = 0f;
            item.Escape = 0f;
        }

        private static void SetWet(Floater item, bool wet)
        {
            if (item.Wet == wet) return;
            item.Wet = wet;
            item.Body.linearDamping = wet ? .66f : item.OriginalLinearDamping;
            item.Body.angularDamping = wet ? 2f : item.OriginalAngularDamping;
        }

        private void Recycle(Floater item)
        {
            SetWet(item, false);
            if (item.Cargo == null)
            {
                Destroy(item.Body.gameObject);
                return;
            }
            item.Cargo.gameObject.SetActive(false);
            waiting.Enqueue(item.Cargo);
        }

        private void RecordDeposit(GrabbableObject cargo, int count)
        {
            deposited.Add(cargo);
        }
    }
}
