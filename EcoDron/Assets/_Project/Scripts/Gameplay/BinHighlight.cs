using System.Collections.Generic;
using EcoDron.Interaction;
using UnityEngine;

namespace EcoDron.Gameplay
{
    /// <summary>
    /// Ilumina el tacho mientras el dron lleva un objeto: borde verde que late sobre su modelo y un haz de luz alto
    /// para encontrarlo de lejos. Se apaga al soltar. TrashBinZone lo añade solo.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BinHighlight : MonoBehaviour
    {
        public static readonly Color BinColor = new Color(0.35f, 1.80f, 0.55f, 1f);

        [SerializeField] private float beaconHeight = 9f;
        [SerializeField] private float beaconWidth = 0.55f;

        private Transform _visualRoot;
        private readonly List<MeshRenderer> _shells = new List<MeshRenderer>();
        private List<MeshRenderer> _sources = new List<MeshRenderer>();
        private LineRenderer _beacon;
        private MaterialPropertyBlock _mpb, _beaconMpb;
        private bool _on;

        public bool IsLit => _on;

        /// <summary>El modelo del tacho es el padre de la zona de depósito.</summary>
        public void Init(Transform visualRoot) => _visualRoot = visualRoot;

        private void Start()
        {
            var root = _visualRoot != null ? _visualRoot : transform;
            _sources = GlowFx.VisibleRenderers(root, t => t.GetComponentInParent<GrabbableObject>() != null);
            float inflate = GlowFx.BuildShells(_sources, _shells, 0.012f, 0.06f);
            _mpb = new MaterialPropertyBlock();
            _mpb.SetFloat(GlowFx.InflateId, inflate);
            _mpb.SetColor(GlowFx.GlowColorId, BinColor);
            _mpb.SetFloat(GlowFx.IntensityId, 1.2f);
            _mpb.SetFloat(GlowFx.PulseSpeedId, 5f);
            foreach (var s in _shells) s.SetPropertyBlock(_mpb);

            _beacon = GlowFx.BuildBeacon(transform, beaconWidth, 0.45f);
            if (_beacon != null)
            {
                _beaconMpb = new MaterialPropertyBlock();
                _beaconMpb.SetColor(GlowFx.ColorId, BinColor);
                _beacon.SetPropertyBlock(_beaconMpb);
            }

            GrabbableObject.CarryingChanged += SetLit;
            SetLit(GrabbableObject.AnyCarried);
        }

        private void OnDestroy() => GrabbableObject.CarryingChanged -= SetLit;

        private void SetLit(bool on)
        {
            _on = on;
            foreach (var s in _shells) if (s != null) s.enabled = on;
            if (_beacon != null) _beacon.enabled = on;
            if (on) UpdateBeacon();
        }

        private void LateUpdate()
        {
            if (_on) UpdateBeacon();
        }

        private void UpdateBeacon()
        {
            if (_beacon == null) return;
            Bounds b = GlowFx.Bounds(_sources);
            if (b.size == Vector3.zero) b = new Bounds(transform.position, Vector3.one);
            _beacon.SetPosition(0, new Vector3(b.center.x, b.max.y, b.center.z));
            _beacon.SetPosition(1, new Vector3(b.center.x, b.max.y + beaconHeight, b.center.z));
        }
    }
}
