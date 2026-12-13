using System;
using System.Collections.Generic;
using UnityEngine;

namespace EcoDron.Drone
{
    [DisallowMultipleComponent, RequireComponent(typeof(Rigidbody))]
    public sealed class DroneIntegrityController : MonoBehaviour
    {
        [SerializeField, Range(1f, 100f)] private float maxIntegrity = 100f;
        [SerializeField, Range(0f, 100f)] private float currentIntegrity = 100f;
        [SerializeField] private Renderer[] chassisRenderers = Array.Empty<Renderer>();

        private const float Cooldown = 0.18f;
        private const float HitThreshold = 1.2f;
        private const float ScrapeThreshold = 0.45f;
        internal static readonly Vector3 DefaultImpactLocalPoint = new Vector3(0.25f, 0.05f, 0f);
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColor = Shader.PropertyToID("_Color");
        private static readonly int Smoothness = Shader.PropertyToID("_Smoothness");
        private static readonly int RustAmount = Shader.PropertyToID("_RustAmount");
        private static readonly int RustBoundsCenter = Shader.PropertyToID("_RustBoundsCenter");
        private static readonly int RustBoundsExtents = Shader.PropertyToID("_RustBoundsExtents");
        private static readonly Color Rust = new Color32(0x6E, 0x3A, 0x1E, 255);

        public event Action<float> OnIntegrityChanged;
        public event Action<Vector3, Vector3, float> OnImpact;
        public float NormalizedIntegrity => Mathf.Clamp01(currentIntegrity / maxIntegrity);

        private struct Surface
        {
            public Renderer renderer;
            public int slot;
            public int colorId;
            public Color originalColor;
            public float originalSmoothness;
            public bool hasSmoothness;
            public bool hasRustAmount;
        }

        private readonly List<Surface> surfaces = new List<Surface>();
        private MaterialPropertyBlock block;
        private float nextContactTime;
        private float appliedIntegrity = 1f;
        private bool externalDamage;

        /// <summary>
        /// When enabled (by LevelRunManager) this component no longer computes damage from contacts:
        /// it only shows the wear of the integrity it is given through <see cref="SetExternalIntegrity"/>.
        /// </summary>
        public void UseExternalDamage(bool enabled) => externalDamage = enabled;

        public void SetExternalIntegrity(float normalized)
        {
            currentIntegrity = Mathf.Clamp01(normalized) * maxIntegrity;
            RefreshIntegrity();
        }

        private void Awake()
        {
            currentIntegrity = Mathf.Clamp(currentIntegrity, 0f, maxIntegrity);
            block = new MaterialPropertyBlock();
            foreach (Renderer target in chassisRenderers)
            {
                if (!target) continue;
                Material[] materials = target.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];
                    if (!material) continue;
                    int colorId = material.HasProperty(BaseColor) ? BaseColor : LegacyColor;
                    if (!material.HasProperty(colorId)) continue;
                    bool smooth = material.HasProperty(Smoothness);
                    surfaces.Add(new Surface
                    {
                        renderer = target, slot = i, colorId = colorId,
                        originalColor = material.GetColor(colorId),
                        hasSmoothness = smooth,
                        hasRustAmount = material.HasProperty(RustAmount),
                        originalSmoothness = smooth ? material.GetFloat(Smoothness) : 0f
                    });
                }
            }
            RefreshIntegrity();
        }

#if UNITY_EDITOR
        // Inspector edits in Play mode bypass ApplyDamage, including repairs.
        private void Update() => RefreshIntegrity();
#endif

        private void OnCollisionEnter(Collision collision) => HandleContact(collision, false);
        private void OnCollisionStay(Collision collision) => HandleContact(collision, true);

        private void HandleContact(Collision collision, bool scraping)
        {
            if (externalDamage || !isActiveAndEnabled || Time.time < nextContactTime) return;

            ContactPoint contact = collision.contactCount > 0 ? collision.GetContact(0) : default;
            Vector3 point = contact.point;
            Vector3 normal = contact.normal;
            if (normal == Vector3.zero)
            {
                point = collision.collider.ClosestPoint(transform.position);
                normal = (transform.position - point).normalized;
            }

            Vector3 velocity = collision.relativeVelocity;
            // Only motion along the surface counts as sustained scraping.
            float speed = scraping ? Vector3.ProjectOnPlane(velocity, normal).magnitude : velocity.magnitude;
            if (speed <= (scraping ? ScrapeThreshold : HitThreshold)) return;

            nextContactTime = Time.time + Cooldown;
            ApplyDamage(speed * (scraping ? 0.45f : 2.5f), point, normal, Mathf.Clamp01(speed / 10f));
        }

        private void ApplyDamage(float amount, Vector3 point, Vector3 normal, float intensity)
        {
            if (currentIntegrity > 0f)
            {
                currentIntegrity = Mathf.Max(0f, currentIntegrity - amount);
                RefreshIntegrity();
            }
            OnImpact?.Invoke(point, normal, intensity);
        }

        private void RefreshIntegrity()
        {
            float integrity = NormalizedIntegrity;
            if (integrity == appliedIntegrity) return;
            appliedIntegrity = integrity;
            float wear = 1f - integrity;
            foreach (Surface surface in surfaces)
            {
                if (!surface.renderer) continue;
                surface.renderer.GetPropertyBlock(block, surface.slot);
                Color color = Color.Lerp(surface.originalColor, Rust, wear);
                color.a = surface.originalColor.a;
                block.SetColor(surface.colorId, color);
                if (surface.hasSmoothness)
                    block.SetFloat(Smoothness, Mathf.Lerp(surface.originalSmoothness, 0.12f, wear));
                if (surface.hasRustAmount)
                {
                    // Several chassis meshes have off-center pivots and share one material.
                    Bounds bounds = surface.renderer.localBounds;
                    block.SetVector(RustBoundsCenter, bounds.center);
                    block.SetVector(RustBoundsExtents, bounds.extents);
                    block.SetFloat(RustAmount, wear);
                }
                surface.renderer.SetPropertyBlock(block, surface.slot);
            }
            OnIntegrityChanged?.Invoke(integrity);
        }

        [ContextMenu("Simular daño (-20)")]
        private void SimulateDamage()
        {
            if (!Application.isPlaying || !isActiveAndEnabled) return;
            ApplyDamage(20f, transform.TransformPoint(DefaultImpactLocalPoint), transform.up, 0.8f);
        }
    }
}
