using EcoDron.Gameplay;
using UnityEngine;

namespace EcoDron.Drone
{
    /// <summary>
    /// Visual effects of the drone, added at runtime by <see cref="DroneController"/>:
    /// - Rotor downwash: dust over the ground, spray over water, stronger when flying lower.
    /// - Navigation lights: red on the left, green on the right, white strobe.
    /// - Smoke when integrity is low.
    /// Materials: Resources/FX/M_DroneDust (alpha) and M_DroneGlowDot (additive).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DroneVisualFx : MonoBehaviour
    {
        [SerializeField] private float downwashRange = 4.5f;
        [SerializeField] private float maxDustRate = 70f;

        private static readonly Color DustColor = new Color(0.72f, 0.65f, 0.52f, 0.38f);
        private static readonly Color GrassColor = new Color(0.55f, 0.62f, 0.42f, 0.30f);
        private static readonly Color SprayColor = new Color(0.88f, 0.95f, 1f, 0.55f);

        private DroneHook _hook;
        private ParticleSystem _dust;
        private ParticleSystem _lights;
        private ParticleSystem _smoke;
        private WaterBuoyancy[] _waters;
        private Transform[] _hubs;
        private readonly RaycastHit[] _hits = new RaycastHit[12];
        private float _dustAccumulator;
        private float _smokeAccumulator;
        private float _nextHubSearch;

        private void Start()
        {
            _hook = GetComponentInChildren<DroneHook>();
            _waters = FindObjectsByType<WaterBuoyancy>(FindObjectsSortMode.None);

            Material dustMat = LoadMaterial("FX/M_DroneDust", false);
            Material glowMat = LoadMaterial("FX/M_DroneGlowDot", true);

            _dust = CreateSystem("FX_Downwash", dustMat, 400, true);
            var dustMain = _dust.main;
            dustMain.gravityModifier = 0.05f;
            var sol = _dust.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 1.6f));
            var col = _dust.colorOverLifetime;
            col.enabled = true;
            col.color = FadeGradient(0.15f);
            var drag = _dust.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = 2.2f;

            _smoke = CreateSystem("FX_HumoDanio", dustMat, 150, true);
            var smokeCol = _smoke.colorOverLifetime;
            smokeCol.enabled = true;
            smokeCol.color = FadeGradient(0.2f);
            var smokeSize = _smoke.sizeOverLifetime;
            smokeSize.enabled = true;
            smokeSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.2f));

            _lights = CreateSystem("FX_LucesNavegacion", glowMat, 32, false);
        }

        private void LateUpdate()
        {
            if (_dust == null) return;
            UpdateDownwash();
            UpdateNavLights();
            UpdateSmoke();
        }

        private void UpdateDownwash()
        {
            Vector3 origin = transform.position + Vector3.up * 0.1f;
            float range = downwashRange + 0.1f;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, _hits, range, ~(1 << 2), QueryTriggerInteraction.Ignore);

            float groundDist = float.MaxValue;
            Vector3 groundPoint = Vector3.zero;
            Collider groundCollider = null;
            for (int i = 0; i < count; i++)
            {
                Collider c = _hits[i].collider;
                if (c == null || c.transform.IsChildOf(transform)) continue;
                if (_hook != null && _hook.AttachedCargo != null && c.transform.IsChildOf(_hook.AttachedCargo.transform)) continue;
                if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;
                if (_hits[i].distance < groundDist)
                {
                    groundDist = _hits[i].distance;
                    groundPoint = _hits[i].point;
                    groundCollider = c;
                }
            }

            bool overWater = false;
            if (_waters != null)
            {
                for (int i = 0; i < _waters.Length; i++)
                {
                    if (_waters[i] == null || !_waters[i].TryGetWaterSurface(origin, out float surfaceY)) continue;
                    float d = origin.y - surfaceY;
                    if (d > 0f && d < range && d < groundDist)
                    {
                        groundDist = d;
                        groundPoint = new Vector3(origin.x, surfaceY + 0.05f, origin.z);
                        overWater = true;
                    }
                }
            }

            if (groundDist > range)
            {
                _dustAccumulator = 0f;
                return;
            }

            float strength = 1f - Mathf.Clamp01((groundDist - 0.6f) / (downwashRange - 0.6f));
            strength *= strength;
            _dustAccumulator += maxDustRate * strength * Time.deltaTime;

            Color baseColor = overWater ? SprayColor : IsGrass(groundCollider) ? GrassColor : DustColor;
            while (_dustAccumulator >= 1f)
            {
                _dustAccumulator -= 1f;
                Vector2 dir2 = Random.insideUnitCircle.normalized;
                Vector3 dir = new Vector3(dir2.x, 0f, dir2.y);
                float ring = Random.Range(0.2f, 0.9f);
                var p = new ParticleSystem.EmitParams
                {
                    position = groundPoint + dir * ring + Vector3.up * 0.05f,
                    velocity = dir * Random.Range(2.5f, 5f) * (0.5f + strength * 0.5f)
                               + Vector3.up * (overWater ? Random.Range(0.8f, 2.2f) : Random.Range(0.1f, 0.6f)),
                    startSize = overWater ? Random.Range(0.12f, 0.3f) : Random.Range(0.35f, 0.75f),
                    startLifetime = overWater ? Random.Range(0.5f, 0.9f) : Random.Range(0.8f, 1.5f),
                    startColor = baseColor,
                    rotation = Random.Range(0f, 360f)
                };
                _dust.Emit(p, 1);
            }
        }

        private void UpdateNavLights()
        {
            if (_hubs == null || _hubs.Length == 0)
            {
                if (Time.time < _nextHubSearch) return;
                _nextHubSearch = Time.time + 1f;
                FindHubs();
                if (_hubs == null || _hubs.Length == 0) return;
            }

            float blink = Mathf.Repeat(Time.time, 1.2f);
            bool strobe = blink < 0.07f || (blink > 0.18f && blink < 0.25f);
            Vector3 right = transform.right;
            Vector3 center = transform.position;

            for (int i = 0; i < _hubs.Length; i++)
            {
                Transform hub = _hubs[i];
                if (hub == null) continue;
                float side = Vector3.Dot(hub.position - center, right);
                Color c = side < 0f ? new Color(1f, 0.12f, 0.08f, 1f) : new Color(0.1f, 1f, 0.3f, 1f);
                float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 6f + i);
                var p = new ParticleSystem.EmitParams
                {
                    position = hub.position + Vector3.down * 0.04f,
                    velocity = Vector3.zero,
                    startSize = 0.16f * pulse,
                    startLifetime = Time.deltaTime * 1.5f + 0.01f,
                    startColor = c
                };
                _lights.Emit(p, 1);
            }

            if (strobe)
            {
                var s = new ParticleSystem.EmitParams
                {
                    position = center + Vector3.up * 0.12f,
                    velocity = Vector3.zero,
                    startSize = 0.35f,
                    startLifetime = Time.deltaTime * 1.5f + 0.01f,
                    startColor = new Color(1f, 1f, 1f, 1f)
                };
                _lights.Emit(s, 1);
            }
        }

        private void UpdateSmoke()
        {
            LevelRunManager run = LevelRunManager.Instance;
            if (run == null || run.State != LevelRunState.Playing) return;
            float damage = Mathf.InverseLerp(45f, 5f, run.Integrity);
            if (damage <= 0f) return;

            _smokeAccumulator += Mathf.Lerp(4f, 22f, damage) * Time.deltaTime;
            while (_smokeAccumulator >= 1f)
            {
                _smokeAccumulator -= 1f;
                float g = Random.Range(0.12f, 0.3f);
                var p = new ParticleSystem.EmitParams
                {
                    position = transform.position + Random.insideUnitSphere * 0.15f,
                    velocity = Vector3.up * Random.Range(0.6f, 1.4f) + Random.insideUnitSphere * 0.25f,
                    startSize = Random.Range(0.2f, 0.4f),
                    startLifetime = Random.Range(1f, 1.8f),
                    startColor = new Color(g, g, g, Mathf.Lerp(0.25f, 0.55f, damage)),
                    rotation = Random.Range(0f, 360f)
                };
                _smoke.Emit(p, 1);
            }
        }

        private void FindHubs()
        {
            var list = new System.Collections.Generic.List<Transform>();
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("RotorHub_")) list.Add(t);
            }
            _hubs = list.ToArray();
        }

        private static bool IsGrass(Collider c)
        {
            if (c == null) return false;
            if (c is TerrainCollider) return true;
            string n = c.name.ToLowerInvariant();
            return n.Contains("pasto") || n.Contains("grass") || n.Contains("cesped") || n.Contains("terreno");
        }

        private static Gradient FadeGradient(float fadeIn)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        private static Material LoadMaterial(string resourcePath, bool additive)
        {
            Material m = Resources.Load<Material>(resourcePath);
            if (m != null) return m;
            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s == null) s = Shader.Find("Sprites/Default");
            m = new Material(s);
            if (additive) m.SetFloat("_Blend", 2f);
            return m;
        }

        private ParticleSystem CreateSystem(string systemName, Material material, int maxParticles, bool world)
        {
            var go = new GameObject(systemName);
            go.layer = 2;
            go.transform.SetParent(world ? null : transform, false);
            if (world) go.transform.position = Vector3.zero;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingFudge = world ? 0f : -10f;
            ps.Play();
            if (world) _ownedSystems.Add(go);
            return ps;
        }

        private readonly System.Collections.Generic.List<GameObject> _ownedSystems = new System.Collections.Generic.List<GameObject>();

        private void OnDestroy()
        {
            foreach (GameObject go in _ownedSystems)
            {
                if (go != null) Destroy(go);
            }
        }
    }
}
