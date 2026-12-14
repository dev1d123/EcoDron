using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EcoDron.Interaction
{
    /// <summary>
    /// Hace fácil de ver un objeto recogible: una copia algo inflada de sus mallas visibles con un borde brillante
    /// que late (shader EcoDron/URP/CargoGlow). Se ve también, más tenue, cuando el objeto queda tapado.
    /// GrabbableObject lo añade solo; los estados vienen de él y de TrashBinZone.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CargoHighlight : MonoBehaviour
    {
        private const string MaterialPath = "FX/M_CargoGlow";
        private const string ShellName = "CargoGlow_Shell";

        private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        private static readonly int PulseSpeedId = Shader.PropertyToID("_PulseSpeed");
        private static readonly int InflateId = Shader.PropertyToID("_Inflate");
        private static Material s_material;

        [SerializeField] private Color idleColor = new Color(0.30f, 1.60f, 1.10f, 1f);
        [SerializeField] private Color targetedColor = new Color(1.30f, 2.20f, 1.40f, 1f);

        [Header("Haz vertical (para verlo de lejos)")]
        [SerializeField] private float beaconHeight = 2.2f;
        [SerializeField] private float beaconWidth = 0.16f;

        private const string BeaconMaterialPath = "FX/M_DropMarker_Ring";
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static Material s_beaconMaterial;

        private readonly List<MeshRenderer> _shells = new List<MeshRenderer>();
        private readonly List<Renderer> _sources = new List<Renderer>();
        private LineRenderer _beacon;
        private MaterialPropertyBlock _beaconMpb;
        private MaterialPropertyBlock _mpb;
        private bool _targeted, _grabbed, _deposited, _built;

        private void Start() => Build();

        public void SetTargeted(bool value) { _targeted = value; Apply(); }
        public void SetGrabbed(bool value) { _grabbed = value; if (value) _deposited = false; Apply(); }
        public void SetDeposited(bool value) { _deposited = value; Apply(); }

        private void Build()
        {
            if (_built) return;
            _built = true;
            if (s_material == null) s_material = LoadMaterial();
            if (s_material == null) return;

            var sources = new List<MeshRenderer>();
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name == ShellName || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (IsTangle(r.transform)) continue; // lianas y red del enredo: solo brilla la basura
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                sources.Add(r);
            }
            _sources.AddRange(sources);

            Bounds total = default;
            for (int i = 0; i < sources.Count; i++)
            {
                if (i == 0) total = sources[i].bounds; else total.Encapsulate(sources[i].bounds);
            }
            // Borde proporcional al tamaño: ~3 % del objeto, entre 1,2 y 4 cm.
            float inflate = Mathf.Clamp(total.size.magnitude * 0.03f, 0.012f, 0.04f);

            _mpb = new MaterialPropertyBlock();
            foreach (var src in sources)
            {
                var mesh = src.GetComponent<MeshFilter>().sharedMesh;
                var go = new GameObject(ShellName);
                go.layer = src.gameObject.layer;
                go.transform.SetParent(src.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var shell = go.AddComponent<MeshRenderer>();
                var mats = new Material[Mathf.Max(1, mesh.subMeshCount)];
                for (int m = 0; m < mats.Length; m++) mats[m] = s_material;
                shell.sharedMaterials = mats;
                shell.shadowCastingMode = ShadowCastingMode.Off;
                shell.receiveShadows = false;
                shell.lightProbeUsage = LightProbeUsage.Off;
                shell.reflectionProbeUsage = ReflectionProbeUsage.Off;
                shell.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                shell.allowOcclusionWhenDynamic = false;
                _shells.Add(shell);
            }
            _mpb.SetFloat(InflateId, inflate);
            if (sources.Count > 0) BuildBeacon();
            Apply();
        }

        /// <summary>Haz de luz que sube desde el objeto y se desvanece: se ve de lejos y a través de la vegetación.</summary>
        private void BuildBeacon()
        {
            if (s_beaconMaterial == null) s_beaconMaterial = Resources.Load<Material>(BeaconMaterialPath);
            if (s_beaconMaterial == null) return;
            var go = new GameObject("CargoGlow_Beacon") { layer = 2 };
            go.transform.SetParent(transform, false);
            _beacon = go.AddComponent<LineRenderer>();
            _beacon.sharedMaterial = s_beaconMaterial;
            _beacon.useWorldSpace = true;
            _beacon.positionCount = 2;
            _beacon.alignment = LineAlignment.View;
            _beacon.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.25f));
            _beacon.widthMultiplier = beaconWidth;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0.35f, 0.35f), new GradientAlphaKey(0f, 1f) });
            _beacon.colorGradient = grad;
            _beacon.shadowCastingMode = ShadowCastingMode.Off;
            _beacon.receiveShadows = false;
            _beacon.lightProbeUsage = LightProbeUsage.Off;
            _beacon.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _beaconMpb = new MaterialPropertyBlock();
        }

        private void LateUpdate()
        {
            if (_beacon == null || !_beacon.enabled) return;
            Bounds b = default; bool any = false;
            foreach (var r in _sources)
            {
                if (r == null || !r.enabled) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) { _beacon.enabled = false; return; }
            var top = new Vector3(b.center.x, b.max.y, b.center.z);
            _beacon.SetPosition(0, new Vector3(b.center.x, b.center.y, b.center.z));
            _beacon.SetPosition(1, top + Vector3.up * beaconHeight);
        }

        private void Apply()
        {
            if (_mpb == null) return;
            bool visible = !_deposited;
            Color color = _targeted && !_grabbed ? targetedColor : idleColor;
            float intensity = _grabbed ? 0.35f : _targeted ? 2.0f : 1.0f;
            float pulse = _targeted && !_grabbed ? 9f : 3.2f;
            _mpb.SetColor(GlowColorId, color);
            _mpb.SetFloat(IntensityId, intensity);
            _mpb.SetFloat(PulseSpeedId, pulse);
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
                _beaconMpb.SetColor(ColorId, _targeted ? targetedColor : idleColor);
                _beacon.SetPropertyBlock(_beaconMpb);
            }
        }

        private bool IsTangle(Transform t)
        {
            for (var p = t; p != null && p != transform.parent; p = p.parent)
            {
                string n = p.name;
                if (n.Contains("Enredo") || n.Contains("Vine")) return true;
            }
            return false;
        }

        private static Material LoadMaterial()
        {
            var m = Resources.Load<Material>(MaterialPath);
            if (m != null) return m;
            var shader = Shader.Find("EcoDron/URP/CargoGlow");
            return shader != null ? new Material(shader) { name = "M_CargoGlow (runtime)" } : null;
        }
    }
}
