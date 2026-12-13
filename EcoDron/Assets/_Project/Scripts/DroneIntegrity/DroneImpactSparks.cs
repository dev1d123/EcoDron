using UnityEngine;

namespace EcoDron.Drone
{
    [DisallowMultipleComponent, RequireComponent(typeof(DroneIntegrityController))]
    public sealed class DroneImpactSparks : MonoBehaviour
    {
        [SerializeField] private Material sparksMaterial;
        [SerializeField, Range(0f, 1f)] private float lowIntegrityThreshold = 0.75f;

        private DroneIntegrityController controller;
        private ParticleSystem sparks;
        private Vector3 _lastHitLocalPoint = DroneIntegrityController.DefaultImpactLocalPoint;
        private Vector3 _lastHitLocalNormal = Vector3.up;
        private float nextResidualTime = float.PositiveInfinity;

        private void Awake()
        {
            controller = GetComponent<DroneIntegrityController>();
            var emitter = new GameObject("Drone impact sparks");
            emitter.transform.SetParent(transform, false);
            sparks = emitter.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = sparks.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.4f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 96;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.36f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.045f);
            main.gravityModifier = 1.35f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color32(255, 153, 30, 255), new Color32(255, 249, 158, 255));

            var emission = sparks.emission;
            emission.enabled = false;
            var shape = sparks.shape;
            shape.enabled = false;

            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f),
                                 new GradientColorKey(new Color(1f, 0.32f, 0.04f), 1f) },
                         new[] { new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(0f, 1f) });
            var color = sparks.colorOverLifetime;
            color.enabled = true;
            color.color = fade;

            var particles = sparks.GetComponent<ParticleSystemRenderer>();
            particles.sharedMaterial = sparksMaterial;
            particles.renderMode = ParticleSystemRenderMode.Stretch;
            particles.lengthScale = 1.6f;
            particles.velocityScale = 0.025f;
        }

        private void OnEnable()
        {
            controller.OnImpact += OnImpact;
            controller.OnIntegrityChanged += OnIntegrityChanged;
            OnIntegrityChanged(controller.NormalizedIntegrity);
        }

        private void OnDisable()
        {
            controller.OnImpact -= OnImpact;
            controller.OnIntegrityChanged -= OnIntegrityChanged;
            nextResidualTime = float.PositiveInfinity;
        }

        private void OnImpact(Vector3 worldPoint, Vector3 worldNormal, float intensity)
        {
            Vector3 normal = worldNormal == Vector3.zero ? transform.up : worldNormal;
            _lastHitLocalPoint = transform.InverseTransformPoint(worldPoint);
            _lastHitLocalNormal = transform.InverseTransformDirection(normal);
            EmitBurst(worldPoint, normal, Mathf.RoundToInt(Mathf.Lerp(8f, 22f, intensity)), false);
        }

        private void OnIntegrityChanged(float integrity)
        {
            if (integrity >= lowIntegrityThreshold)
            {
                nextResidualTime = float.PositiveInfinity;
                return;
            }

            // Repeated scraping can bring the next flash forward, never postpone it.
            nextResidualTime = Mathf.Min(nextResidualTime, Time.time + ResidualInterval(integrity));
        }

        private float ResidualInterval(float integrity)
        {
            float damage = integrity <= 0.25f ? 1f : Mathf.InverseLerp(lowIntegrityThreshold, 0.25f, integrity);
            return Random.Range(Mathf.Lerp(1.4f, 0.25f, damage), Mathf.Lerp(2.6f, 0.55f, damage));
        }

        private void Update()
        {
            if (Time.time < nextResidualTime) return;

            EmitBurst(transform.TransformPoint(_lastHitLocalPoint),
                      transform.TransformDirection(_lastHitLocalNormal), Random.Range(2, 7), true);
            nextResidualTime = Time.time + ResidualInterval(controller.NormalizedIntegrity);
        }

        private void EmitBurst(Vector3 point, Vector3 normal, int count, bool residual)
        {
            Quaternion orientation = Quaternion.FromToRotation(Vector3.forward, normal);
            var burst = new ParticleSystem.EmitParams { position = point };
            // Only new particles follow the hit point. Live particles stay in world space.
            for (int i = 0; i < count; i++)
            {
                Vector2 spread = Random.insideUnitCircle * 1.6f;
                Vector3 direction = new Vector3(spread.x, spread.y, 1f).normalized;
                float speed = Random.Range(2f, 5.5f);
                if (residual)
                {
                    speed *= Random.Range(0.45f, 0.8f);
                    burst.startSize = Random.Range(0.012f, 0.028f);
                    burst.startLifetime = Random.Range(0.08f, 0.18f);
                }
                burst.velocity = orientation * direction * speed;
                sparks.Emit(burst, 1);
            }
        }
    }
}
