using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EcoDron.Gameplay.Scenario02
{
    /// <summary>
    /// Controls visibility of a tree's canopy renderers when the camera-to-drone line of sight
    /// is blocked. Uses ShadowCastingMode.ShadowsOnly so trunks and ground shadows remain visible
    /// without needing expensive transparent shader variants.
    /// </summary>
    public class TreeCanopyFadeTarget : MonoBehaviour
    {
        [Tooltip("Renderers belonging ONLY to the tree canopy (auto-discovered if left empty).")]
        [SerializeField] private Renderer[] canopyRenderers;

        private bool _isOccluding;

        private void Awake()
        {
            if (canopyRenderers == null || canopyRenderers.Length == 0)
            {
                AutoCollectCanopyRenderers();
            }
        }

        private void OnDisable()
        {
            ApplyShadowMode(false);
            _isOccluding = false;
        }

        /// <summary>
        /// Assigns canopy renderers explicitly (used by editor builders when assembling prefabs).
        /// </summary>
        public void SetCanopyRenderers(Renderer[] renderers)
        {
            canopyRenderers = renderers;
        }

        /// <summary>
        /// Toggles whether this tree canopy is currently blocking the camera view of EcoDron.
        /// </summary>
        public void SetOccludingCamera(bool occluding)
        {
            if (_isOccluding == occluding) return;
            _isOccluding = occluding;
            ApplyShadowMode(occluding);
        }

        private void ApplyShadowMode(bool shadowsOnly)
        {
            if (canopyRenderers == null) return;
            ShadowCastingMode mode = shadowsOnly ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            for (int i = 0; i < canopyRenderers.Length; i++)
            {
                if (canopyRenderers[i] != null)
                {
                    canopyRenderers[i].shadowCastingMode = mode;
                }
            }
        }

        [ContextMenu("Auto-Collect Canopy Renderers")]
        private void AutoCollectCanopyRenderers()
        {
            Renderer[] all = GetComponentsInChildren<Renderer>(true);
            List<Renderer> filtered = new List<Renderer>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                Renderer r = all[i];
                if (r == null) continue;
                string n = r.name.ToLowerInvariant();
                Transform p = r.transform.parent;
                string pn = p != null ? p.name.ToLowerInvariant() : string.Empty;

                bool looksLikeTrunk = n.Contains("tronco") || n.Contains("trunk") || n.Contains("root") || n.Contains("raiz");
                bool looksLikeCanopy = n.Contains("copa") || n.Contains("canopy") || n.Contains("foliage") || n.Contains("hojas")
                    || pn.Contains("copa") || pn.Contains("canopy");

                if (!looksLikeTrunk && (looksLikeCanopy || all.Length == 1))
                {
                    filtered.Add(r);
                }
            }

            canopyRenderers = filtered.ToArray();
        }
    }
}
