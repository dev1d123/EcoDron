using System.Collections.Generic;
using UnityEngine;

namespace EcoDron.Interaction
{
    /// <summary>
    /// Hace fácil de ver un objeto recogible: una copia algo inflada de sus mallas visibles con un borde brillante
    /// que late (shader EcoDron/URP/CargoGlow) y un haz de luz vertical para encontrarlo de lejos.
    /// GrabbableObject lo añade solo; los estados vienen de él y de TrashBinZone.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CargoHighlight : MonoBehaviour
    {
        // Cian: la basura. Los tachos usan verde (BinHighlight) y el punto de caída ámbar.
        public static readonly Color IdleColor = new Color(0.25f, 1.25f, 1.70f, 1f);
        public static readonly Color TargetedColor = new Color(1.20f, 2.00f, 2.20f, 1f);

        [Header("Haz vertical (para verlo de lejos)")]
        [SerializeField] private float beaconHeight = 2.2f;
        [SerializeField] private float beaconWidth = 0.16f;

        private readonly List<MeshRenderer> _shells = new List<MeshRenderer>();
        private List<MeshRenderer> _sources = new List<MeshRenderer>();
        private LineRenderer _beacon;
        private MaterialPropertyBlock _mpb, _beaconMpb;
        private bool _targeted, _grabbed, _deposited, _built;

        private void Start() => Build();

        public void SetTargeted(bool value) { _targeted = value; Apply(); }
        public void SetGrabbed(bool value) { _grabbed = value; if (value) _deposited = false; Apply(); }
        public void SetDeposited(bool value) { _deposited = value; Apply(); }

        private void Build()
        {
            if (_built) return;
            _built = true;
            // Lianas y red del enredo no brillan: solo la basura.
            _sources = GlowFx.VisibleRenderers(transform, IsTangle);
            float inflate = GlowFx.BuildShells(_sources, _shells);
            _mpb = new MaterialPropertyBlock();
            _mpb.SetFloat(GlowFx.InflateId, inflate);
            if (_sources.Count > 0)
            {
                _beacon = GlowFx.BuildBeacon(transform, beaconWidth);
                _beaconMpb = new MaterialPropertyBlock();
            }
            Apply();
        }

        private void LateUpdate()
        {
            if (_beacon == null || !_beacon.enabled) return;
            Bounds b = GlowFx.Bounds(_sources);
            if (b.size == Vector3.zero) { _beacon.enabled = false; return; }
            _beacon.SetPosition(0, b.center);
            _beacon.SetPosition(1, new Vector3(b.center.x, b.max.y + beaconHeight, b.center.z));
        }

        private void Apply()
        {
            if (_mpb == null) return;
            bool visible = !_deposited;
            Color color = _targeted && !_grabbed ? TargetedColor : IdleColor;
            _mpb.SetColor(GlowFx.GlowColorId, color);
            _mpb.SetFloat(GlowFx.IntensityId, _grabbed ? 0.35f : _targeted ? 2.0f : 1.0f);
            _mpb.SetFloat(GlowFx.PulseSpeedId, _targeted && !_grabbed ? 9f : 3.2f);
            foreach (var s in _shells)
            {
                if (s == null) continue;
                s.enabled = visible;
                s.SetPropertyBlock(_mpb);
            }
            if (_beacon != null)
            {
                // El haz solo cuando el objeto espera a ser recogido; al llevarlo manda el marcador de caída.
                _beacon.enabled = visible && !_grabbed;
                _beaconMpb.SetColor(GlowFx.ColorId, color);
                _beacon.SetPropertyBlock(_beaconMpb);
            }
        }

        private bool IsTangle(Transform t)
        {
            for (var p = t; p != null && p != transform.parent; p = p.parent)
                if (p.name.Contains("Enredo") || p.name.Contains("Vine")) return true;
            return false;
        }
    }
}
