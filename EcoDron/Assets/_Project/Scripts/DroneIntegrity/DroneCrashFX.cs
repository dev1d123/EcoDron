using EcoDron.Gameplay;
using UnityEngine;

namespace EcoDron.Drone
{
    /// <summary>
    /// Welding-style crash feedback for the drone, driven by <see cref="LevelRunManager"/>:
    /// - Impact: white-blue arc flash + light, a spray of hot sparks that bounce off the floor, glowing embers,
    ///   and a metallic hit sound whose weight follows the impact force.
    /// - Scrape: continuous grinder-like spark stream trailing the motion, flickering light and a looping crackle.
    /// - Badly damaged drone: random short-circuit sparks and crackles.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DroneCrashFX : MonoBehaviour
    {
        [Header("Visual")]
        [SerializeField] private Material sparksMaterial;
        [SerializeField] private Color arcColor = new Color(0.72f, 0.86f, 1f, 1f);

        [Header("Audio")]
        [SerializeField] private AudioClip impactHeavy;
        [SerializeField] private AudioClip impactMedium;
        [SerializeField] private AudioClip impactLight;
        [SerializeField] private AudioClip scrapeLoop;
        [SerializeField] private AudioClip sparkCrackle;
        [SerializeField, Range(0f, 1f)] private float volume = 0.9f;

        [Header("Daño residual")]
        [SerializeField, Range(0f, 1f)] private float shortCircuitBelow = 0.4f;

        private ParticleSystem _sparks;
        private ParticleSystem _flash;
        private ParticleSystem _embers;
        private Light _light;
        private AudioSource _oneShot;
        private AudioSource _loop;
        private LevelRunManager _run;

        private float _lightIntensity;
        private float _lastScrapeTime = -10f;
        private float _scrapeIntensity;
        private Vector3 _scrapePoint;
        private Vector3 _scrapeNormal = Vector3.up;
        private Vector3 _scrapeDirection = Vector3.right;
        private float _scrapeEmitDebt;
        private float _integrity = 1f;
        private float _nextShortCircuit = float.PositiveInfinity;

        private void Awake()
        {
            var root = new GameObject("CrashFX").transform;
            root.SetParent(transform, false);

            _sparks = CreateSparks(root);
            _flash = CreateFlash(root);
            _embers = CreateEmbers(root);

            _light = new GameObject("CrashFX_Light").AddComponent<Light>();
            _light.transform.SetParent(root, false);
            _light.type = LightType.Point;
            _light.color = arcColor;
            _light.range = 5f;
            _light.intensity = 0f;
            _light.shadows = LightShadows.None;
            _light.enabled = false;

            _oneShot = CreateSource("CrashFX_Audio", false);
            _loop = CreateSource("CrashFX_ScrapeLoop", true);
            _loop.clip = scrapeLoop;
            _loop.volume = 0f;
        }

        private void Start()
        {
            _run = LevelRunManager.Instance;
            if (_run == null) return;

            _run.OnImpact += HandleImpact;
            _run.OnScrape += HandleScrape;
            _run.OnIntegrityChanged += HandleIntegrity;
        }

        private void OnDestroy()
        {
            if (_run == null) return;

            _run.OnImpact -= HandleImpact;
            _run.OnScrape -= HandleScrape;
            _run.OnIntegrityChanged -= HandleIntegrity;
        }

        // ------------------------------------------------------------------ events

        private void HandleImpact(Vector3 point, Vector3 normal, float severity, float damage, bool hardCrash)
        {
            if (normal == Vector3.zero) normal = Vector3.up;

            // Arc flash: one bright blue-white burst at the contact.
            var flash = new ParticleSystem.EmitParams
            {
                position = point + normal * 0.03f,
                startSize = Mathf.Lerp(0.25f, 1.1f, severity),
                startLifetime = Mathf.Lerp(0.06f, 0.12f, severity),
                startColor = arcColor
            };
            _flash.Emit(flash, 1);
            flash.startSize *= 0.45f;
            flash.startColor = Color.white;
            _flash.Emit(flash, 1);

            EmitSparks(point, normal, Vector3.zero, Mathf.RoundToInt(Mathf.Lerp(12f, 90f, severity)), Mathf.Lerp(3f, 10f, severity), 1.6f);
            EmitEmbers(point, normal, Mathf.RoundToInt(Mathf.Lerp(3f, 22f, severity)));

            _light.transform.position = point + normal * 0.25f;
            _lightIntensity = Mathf.Max(_lightIntensity, Mathf.Lerp(2.5f, 12f, severity));

            AudioClip clip = severity >= 0.5f ? impactHeavy : severity >= 0.18f ? impactMedium : impactLight;
            if (clip == null) clip = impactMedium != null ? impactMedium : impactHeavy;
            if (clip != null)
            {
                _oneShot.transform.position = point;
                _oneShot.pitch = Random.Range(0.92f, 1.08f) * (damage <= 0f ? 1.15f : 1f);
                _oneShot.PlayOneShot(clip, volume * Mathf.Lerp(damage <= 0f ? 0.25f : 0.55f, 1f, severity));
            }
        }

        private void HandleScrape(Vector3 point, Vector3 normal, Vector3 slideDirection, float intensity)
        {
            _lastScrapeTime = Time.time;
            _scrapePoint = point;
            _scrapeNormal = normal == Vector3.zero ? Vector3.up : normal;
            _scrapeDirection = slideDirection;
            _scrapeIntensity = Mathf.Max(intensity, 0.15f);
        }

        private void HandleIntegrity(float integrity)
        {
            _integrity = integrity;
            if (integrity < shortCircuitBelow && float.IsPositiveInfinity(_nextShortCircuit))
            {
                _nextShortCircuit = Time.time + Random.Range(0.4f, 1.2f);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool scraping = Time.time - _lastScrapeTime < 0.1f && Time.timeScale > 0f;

            if (scraping)
            {
                // Grinder stream: sparks fly backwards from the sliding direction, hugging the surface.
                _scrapeEmitDebt += dt * Mathf.Lerp(140f, 650f, _scrapeIntensity);
                int count = Mathf.FloorToInt(_scrapeEmitDebt);
                _scrapeEmitDebt -= count;
                if (count > 0)
                {
                    EmitSparks(_scrapePoint, _scrapeNormal, -_scrapeDirection, count, Mathf.Lerp(2.5f, 7f, _scrapeIntensity), 0.9f);
                    if (Random.value < 0.25f) EmitEmbers(_scrapePoint, _scrapeNormal, 1);
                }

                _light.transform.position = _scrapePoint + _scrapeNormal * 0.25f;
                _lightIntensity = Mathf.Max(_lightIntensity, Random.Range(1.2f, 4.5f) * (0.5f + _scrapeIntensity));
            }

            if (_loop.clip != null)
            {
                float target = scraping ? volume * Mathf.Lerp(0.35f, 0.9f, _scrapeIntensity) : 0f;
                _loop.volume = Mathf.MoveTowards(_loop.volume, target, Time.unscaledDeltaTime * (scraping ? 8f : 4f));
                _loop.pitch = Mathf.Lerp(0.9f, 1.25f, _scrapeIntensity);
                if (_loop.volume > 0.001f && !_loop.isPlaying) _loop.Play();
                else if (_loop.volume <= 0.001f && _loop.isPlaying) _loop.Stop();
                _loop.transform.position = _scrapePoint;
            }

            if (Time.time >= _nextShortCircuit && Time.timeScale > 0f)
            {
                ShortCircuit();
                float damage = Mathf.InverseLerp(shortCircuitBelow, 0f, _integrity);
                _nextShortCircuit = _integrity < shortCircuitBelow
                    ? Time.time + Random.Range(Mathf.Lerp(1.6f, 0.35f, damage), Mathf.Lerp(3f, 0.9f, damage))
                    : float.PositiveInfinity;
            }

            _lightIntensity = Mathf.MoveTowards(_lightIntensity, 0f, dt * 60f);
            _light.intensity = _lightIntensity;
            _light.enabled = _lightIntensity > 0.01f;
        }

        private void ShortCircuit()
        {
            Vector3 point = transform.TransformPoint(Random.insideUnitSphere * 0.3f + Vector3.up * 0.1f);
            Vector3 normal = (point - transform.position).normalized;
            if (normal == Vector3.zero) normal = Vector3.up;

            var flash = new ParticleSystem.EmitParams { position = point, startSize = 0.22f, startLifetime = 0.05f, startColor = arcColor };
            _flash.Emit(flash, 1);
            EmitSparks(point, normal, Vector3.zero, Random.Range(5, 14), 2.5f, 1.3f);
            _light.transform.position = point;
            _lightIntensity = Mathf.Max(_lightIntensity, 1.8f);

            if (sparkCrackle != null)
            {
                _oneShot.pitch = Random.Range(0.9f, 1.2f);
                _oneShot.PlayOneShot(sparkCrackle, volume * 0.4f);
            }
        }

        // ------------------------------------------------------------------ emission

        private void EmitSparks(Vector3 point, Vector3 normal, Vector3 bias, int count, float speed, float spread)
        {
            Vector3 tangent = Vector3.Cross(normal, Vector3.up);
            if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.Cross(normal, Vector3.right);
            tangent.Normalize();
            Vector3 bitangent = Vector3.Cross(normal, tangent);

            var p = new ParticleSystem.EmitParams { position = point };
            for (int i = 0; i < count; i++)
            {
                Vector2 fan = Random.insideUnitCircle * spread;
                Vector3 dir = normal * Random.Range(0.25f, 0.9f) + tangent * fan.x + bitangent * fan.y + bias * 1.4f + Vector3.up * 0.2f;
                p.velocity = dir.normalized * speed * Random.Range(0.45f, 1.25f);
                p.startLifetime = Random.Range(0.18f, 0.6f);
                p.startSize = Random.Range(0.03f, 0.07f);
                _sparks.Emit(p, 1);
            }
        }

        private void EmitEmbers(Vector3 point, Vector3 normal, int count)
        {
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                p.position = point + Random.insideUnitSphere * 0.05f;
                p.velocity = (normal + Random.insideUnitSphere * 0.9f).normalized * Random.Range(0.4f, 1.8f);
                _embers.Emit(p, 1);
            }
        }

        // ------------------------------------------------------------------ setup

        private ParticleSystem CreateSparks(Transform parent)
        {
            ParticleSystem ps = NewSystem(parent, "CrashFX_Sparks", 600);
            var main = ps.main;
            main.gravityModifier = 1.4f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.75f), new Color(1f, 0.7f, 0.25f));

            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Medium;
            collision.bounce = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            collision.dampen = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            collision.lifetimeLoss = 0.15f;
            collision.radiusScale = 0.5f;
            collision.enableDynamicColliders = false;

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(1f, 0.78f, 0.3f), 0.25f),
                    new GradientColorKey(new Color(1f, 0.35f, 0.05f), 0.7f),
                    new GradientColorKey(new Color(0.6f, 0.08f, 0.02f), 1f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 2f;
            renderer.velocityScale = 0.06f;
            return ps;
        }

        private ParticleSystem CreateFlash(Transform parent)
        {
            ParticleSystem ps = NewSystem(parent, "CrashFX_Flash", 16);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.4f));

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(arcColor, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        private ParticleSystem CreateEmbers(Transform parent)
        {
            ParticleSystem ps = NewSystem(parent, "CrashFX_Embers", 120);
            var main = ps.main;
            main.gravityModifier = 0.25f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.15f), new Color(1f, 0.8f, 0.35f));

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 1.5f;

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = 1.5f;

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.8f, 0.4f), 0f), new GradientColorKey(new Color(0.8f, 0.15f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;
            return ps;
        }

        private ParticleSystem NewSystem(Transform parent, string name, int maxParticles)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticles;
            main.startSpeed = 0f;

            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = sparksMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        private AudioSource CreateSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0.55f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 3f;
            source.maxDistance = 40f;
            source.dopplerLevel = 0f;
            return source;
        }
    }
}
