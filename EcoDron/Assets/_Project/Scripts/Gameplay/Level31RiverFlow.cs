using System.Collections.Generic;
using EcoDron.Interaction;
using EcoDron.Core;
using UnityEngine;

namespace EcoDron.Gameplay
{
    public sealed class Level31RiverFlow : MonoBehaviour
    {
        public GameObject[] waste;
        public GameObject logPrefab;
        public TrashBinZone bin;
        public Transform flightBounds;
        public GrabbableObject[] starters;

        readonly List<Rigidbody> floating = new();
        Collider[] walls;
        float nextRelease;
        const float WaterSurfaceY = .5f;
        readonly Plane[] planes = new Plane[6];
        Camera view;

        // The scene meshes sample both banks in one-metre rows.
        public static float BankShift(float z, int side)
        {
            float ripple = .42f * Mathf.Sin(.38f*z + side) + .19f * Mathf.Sin(.91f*z - side);
            if (side > 0 && z >= -32 && z <= -12) ripple *= .22f;
            return ripple;
        }

        static float Shore(float z, int side)
        {
            float edge = GetCenterX(z) + side * 12f;
            if (side > 0)
            {
                float bay = Mathf.SmoothStep(0, 1, (z + 42) / 11)
                          * Mathf.SmoothStep(0, 1, (-z - 4) / 12);
                edge = Mathf.Lerp(edge, 14f, bay);
            }
            // Intersection of the sloping sand strip with the water plane.
            float wet = Mathf.Lerp(-.45f, .35f, Mathf.InverseLerp(-.61f, .82f, WaterSurfaceY));
            return edge + BankShift(z, side) + side * wet;
        }

        static bool InWater(Vector3 p)
        {
            // The visual downstream ribbon continues to Z=245. Keep a visible
            // floater on its surface even when the camera looks around the bend.
            if (p.y > WaterSurfaceY + .15f || p.y < -.6f || p.z < -52 || p.z > 245) return false;
            float z = Mathf.Floor(p.z);
            return p.x >= Mathf.Lerp(Shore(z, -1), Shore(z + 1, -1), p.z - z)
                && p.x <= Mathf.Lerp(Shore(z, 1), Shore(z + 1, 1), p.z - z);
        }

        public static float GetCenterX(float z)
        {
            if (z <= 26f) return Mathf.Sin(z * .065f) * 5f;
            if (z >= 55f)
            {
                float end = Mathf.Clamp01((z - 55f) / 3f);
                return -30f - 3f * end + end * end * end;
            }
            float t = (z - 26f) / 29f;
            // Match the S bend at entry and the final stretch at (-30, 55).
            return Mathf.SmoothStep(5f * Mathf.Sin(1.69f), -30f, t)
                + 29f * t * (1f - t) * (.325f * Mathf.Cos(1.69f) * (1f - t) + t);
        }

        public Renderer[] water;
        Material current;
        Texture2D ripples;

        void Awake()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene() != gameObject.scene) return;
            CampaignProgress.SelectedScenarioId = "scenario_03";
            CampaignProgress.SelectedLevelId = "3.1";
        }

        void PrepareWater()
        {
            current = new Material(water[0].sharedMaterial);
            foreach (var surface in water) surface.sharedMaterial = current;
            // Seamless, low-contrast variations make the UV drift visible.
            const int size = 128;
            ripples = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x * Mathf.PI * 2 / size;
                float v = y * Mathf.PI * 2 / size;
                float light = .91f + .05f * Mathf.Sin(8*u + 2*v + Mathf.Sin(5*v))
                                   + .04f * Mathf.Sin(17*u - 3*v + Mathf.Sin(3*u + v));
                ripples.SetPixel(x, y, new Color(light, light, light));
            }
            ripples.Apply(true, true);
            current.mainTexture = ripples;
        }

        void Update()
        {
            // V increases downstream. Decreasing the offset moves features toward +Z.
            current.mainTextureOffset = Vector2.down * Mathf.Repeat(Time.time * .12f, 1f);
        }

        void Start()
        {
            view = Camera.main;
            PrepareWater();
            walls = flightBounds.GetComponentsInChildren<Collider>();
            bin.OnTrashDeposited += Deposit;
            foreach (var item in starters) Register(item.gameObject);
        }

        void OnDestroy()
        {
            if (current) Destroy(current);
            if (ripples) Destroy(ripples);
            if (bin) bin.OnTrashDeposited -= Deposit;
        }

        void Deposit(GrabbableObject item, int count)
        {
            floating.Remove(item.Rigidbody);
        }

        void Register(GameObject obj)
        {
            if (obj.TryGetComponent(out WaterBuoyancy buoyancy)) buoyancy.enabled = false;
            var body = obj.GetComponent<Rigidbody>();
            if (!body)
            {
                body = obj.AddComponent<Rigidbody>();
                body.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            }
            // Some waste prefabs lock vertical movement in their original scene.
            body.constraints &= ~RigidbodyConstraints.FreezePositionY;
            foreach (var col in obj.GetComponentsInChildren<Collider>())
                foreach (var wall in walls) Physics.IgnoreCollision(col, wall);
            floating.Add(body);
        }

        bool Release()
        {
            Vector3 start = default;
            for (int attempt = 0; attempt < 9; attempt++)
            {
                start = new Vector3(GetCenterX(-50f) + Random.Range(-9.5f, 9.5f), WaterSurfaceY, -50f);
                if (!Physics.CheckBox(start, new Vector3(.85f, .28f, 1.4f), Quaternion.identity,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) break;
                if (attempt == 8) return false;
            }
            bool log = Random.value < .15f;
            var obj = Instantiate(log ? logPrefab : waste[Random.Range(0, waste.Length)],
                start, Quaternion.Euler(0, Random.Range(0f, 360f), 0), transform);
            if (log)
            {
                obj.transform.localScale = Vector3.one * .72f;
                foreach (Transform child in obj.GetComponentsInChildren<Transform>())
                {
                    child.tag = "Untagged";
                    child.gameObject.layer = 0;
                }
            }
            Register(obj);
            return true;
        }

        bool OutOfSight(Rigidbody body)
        {
            if (!view) return false;
            GeometryUtility.CalculateFrustumPlanes(view, planes);
            foreach (var renderer in body.GetComponentsInChildren<Renderer>())
            {
                Bounds b = renderer.bounds;
                if (!GeometryUtility.TestPlanesAABB(planes, b)) continue;
                // Only solid bank meshes count as cover, never invisible flight limits.
                for (int i = 0; i < 9; i++)
                {
                    Vector3 point = i == 8 ? b.center : new Vector3(
                        (i & 1) == 0 ? b.min.x : b.max.x,
                        (i & 2) == 0 ? b.min.y : b.max.y,
                        (i & 4) == 0 ? b.min.z : b.max.z);
                    Vector3 origin = view.transform.position;
                    Ray ray = new Ray(origin, point - origin);
                    bool covered = false;
                    foreach (var bank in banks)
                        if (bank.Raycast(ray, out _, Vector3.Distance(origin, point)))
                        {
                            covered = true;
                            break;
                        }
                    if (!covered) return false;
                }
            }
            return true;
        }

        public MeshCollider[] banks;

        void FixedUpdate()
        {
            if (Time.time >= nextRelease)
                nextRelease = Time.time + (Release() ? 3.1f : .45f);

            for (int i = floating.Count - 1; i >= 0; i--)
            {
                var rb = floating[i];
                if (!rb) { floating.RemoveAt(i); continue; }
                if (rb.isKinematic) continue;
                bool trash = rb.TryGetComponent(out GrabbableObject item);
                if (trash && item.IsGrabbed) continue;
                Vector3 p = rb.position;
                bool wet = InWater(p);
                if (!wet && p.z <= 245f) continue;
                if ((p.z >= 56f || (p.x <= -30f && p.z >= 28f)) && OutOfSight(rb))
                {
                    floating.RemoveAt(i);
                    Destroy(rb.gameObject);
                    continue;
                }
                if (!wet) continue;
                float offset = p.x - GetCenterX(p.z);
                bool bay = p.z > -31f && p.z < -16f && p.x > 8f;
                float slope = (GetCenterX(p.z + .1f) - GetCenterX(p.z - .1f)) * 5f;
                float speed = Mathf.Lerp(2.2f, 1.1f, Mathf.Abs(offset) / 9.5f);
                Vector3 flow = bay ? Vector3.forward * .25f :
                    new Vector3(slope, 0, 1).normalized * speed;
                // Return to the main channel before the beach narrows.
                if (!bay && offset > 10f)
                {
                    flow.x -= Mathf.Min(2f, offset - 10f);
                    flow = flow.normalized * speed;
                }
                float blend = 1f - Mathf.Exp(-6f * Time.fixedDeltaTime);
                flow.y = ((trash ? .6f : .29f) - p.y) * 4f;
                if (rb.useGravity) flow.y -= Physics.gravity.y * Time.fixedDeltaTime / blend;
                rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, flow, blend);
            }
        }
    }
}
