using UnityEngine;

namespace EcoDron.Core
{
    /// <summary>
    /// Spatial camera anchor that continuously influences DynamicCameraDirector based on
    /// the EcoDron's 3D proximity (no discrete trigger snapping).
    /// </summary>
    public class CameraTransitionZone : MonoBehaviour
    {
        [SerializeField] private CameraViewPreset targetPreset = new CameraViewPreset();

        [Header("Spatial Blending")]
        [Tooltip("Full-strength core radius around this anchor where this camera dominates")]
        [SerializeField] private float innerRadius = 6.5f;

        [Tooltip("Soft falloff distance over which this camera blends smoothly with neighbors")]
        [SerializeField] private float blendRadius = 14.0f;

        [SerializeField] private Color gizmoColor = new Color(0.15f, 0.9f, 1f, 0.25f);

        public CameraViewPreset TargetPreset => targetPreset;
        public float InnerRadius => innerRadius;
        public float BlendRadius => blendRadius;

        public void Configure(CameraViewPreset preset, Color color, float inner = 6.5f, float blend = 14.0f)
        {
            targetPreset = preset;
            gizmoColor = color;
            innerRadius = Mathf.Max(0.5f, inner);
            blendRadius = Mathf.Max(1.0f, blend);
        }

        /// <summary>
        /// Computes a smooth, continuous spatial influence weight for a given world position.
        /// </summary>
        public float EvaluateWeight(Vector3 worldPos)
        {
            float dist = Vector3.Distance(worldPos, transform.position);
            float effectiveDist = Mathf.Max(0f, dist - innerRadius);
            float falloff = Mathf.Max(1f, blendRadius);
            float ratio = effectiveDist / falloff;
            return 1f / (1f + Mathf.Pow(ratio, 2.6f));
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, 0.75f);
            Gizmos.DrawWireSphere(transform.position, innerRadius);
            Gizmos.color = new Color(gizmoColor.r, gizmoColor.g, gizmoColor.b, 0.22f);
            Gizmos.DrawWireSphere(transform.position, innerRadius + blendRadius);
        }
    }
}
