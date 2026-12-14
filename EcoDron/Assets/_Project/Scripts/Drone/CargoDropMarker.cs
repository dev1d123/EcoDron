using EcoDron.Gameplay;
using EcoDron.Interaction;
using UnityEngine;
using UnityEngine.Rendering;

namespace EcoDron.Drone
{
    /// <summary>
    /// Mientras el dron lleva un objeto, marca en el suelo dónde caerá si lo suelta: un anillo con punto central y
    /// una línea punteada desde el objeto. Se pone verde si caería dentro de un tacho (TrashBinZone) y se apoya en
    /// la superficie del agua cuando el objeto flota. DroneHook lo añade solo.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CargoDropMarker : MonoBehaviour
    {
        [SerializeField] private Color groundColor = new Color(1.00f, 0.80f, 0.22f, 0.90f);
        [SerializeField] private Color binColor = new Color(0.30f, 1.00f, 0.45f, 0.95f);
        [SerializeField] private float maxDistance = 120f;

        private const int Segments = 48;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private DroneHook _hook;
        private Transform _root;
        private GameObject _markerGo;
        private MeshRenderer _ring;
        private LineRenderer _line;
        private MaterialPropertyBlock _mpb;
        private readonly RaycastHit[] _hits = new RaycastHit[32];
        private readonly Collider[] _overlap = new Collider[16];

        /// <summary>Dónde caería lo que lleva la garra (para el minimapa).</summary>
        public bool HasTarget { get; private set; }
        public Vector3 TargetPoint { get; private set; }
        public bool TargetIntoBin { get; private set; }

        private void Awake()
        {
            _hook = GetComponent<DroneHook>();
            _root = transform.root;
        }

        private void OnDestroy()
        {
            if (_markerGo != null) Destroy(_markerGo);
        }

        private void LateUpdate()
        {
            var cargo = _hook != null ? _hook.AttachedCargo : null;
            HasTarget = false;
            if (cargo == null || !cargo.isActiveAndEnabled) { Show(false); return; }
            if (_markerGo == null) Create();
            if (_markerGo == null) return;

            Bounds b = CargoBounds(cargo);
            Vector3 origin = b.center;
            if (!FindLanding(cargo, origin, out Vector3 point, out Vector3 normal, out bool intoBin)) { Show(false); return; }

            // Flotantes: si debajo hay agua, el objeto se queda en la superficie.
            var buoy = cargo.GetComponent<WaterBuoyancy>();
            if (buoy != null && buoy.TryGetWaterSurface(point, out float waterY) && waterY > point.y)
            {
                point.y = waterY;
                normal = Vector3.up;
            }

            Show(true);
            HasTarget = true;
            TargetPoint = point;
            TargetIntoBin = intoBin;
            float radius = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z) * 1.15f + 0.2f, 0.45f, 1.6f);
            var t = _markerGo.transform;
            t.position = point + normal * 0.03f;
            t.rotation = Quaternion.FromToRotation(Vector3.up, normal);
            t.localScale = Vector3.one * radius;

            Color c = intoBin ? binColor : groundColor;
            _mpb.SetColor(ColorId, c);
            _ring.SetPropertyBlock(_mpb);
            _line.SetPropertyBlock(_mpb);

            Vector3 bottom = new Vector3(origin.x, b.min.y, origin.z);
            _line.SetPosition(0, bottom);
            _line.SetPosition(1, point + normal * 0.03f);
        }

        /// <summary>Primer suelo sólido bajo el objeto (sin contar el dron ni el propio objeto) y si cruza un tacho antes.</summary>
        private bool FindLanding(GrabbableObject cargo, Vector3 origin, out Vector3 point, out Vector3 normal, out bool intoBin)
        {
            point = default; normal = Vector3.up; intoBin = false;
            int n = Physics.RaycastNonAlloc(origin, Vector3.down, _hits, maxDistance, ~0, QueryTriggerInteraction.Collide);
            float best = float.MaxValue, binDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = _hits[i];
                var tr = h.collider.transform;
                if (tr.IsChildOf(cargo.transform) || tr.IsChildOf(_root)) continue;
                if (h.collider.isTrigger)
                {
                    if (h.collider.GetComponent<TrashBinZone>() != null) binDist = Mathf.Min(binDist, h.distance);
                    continue;
                }
                if (h.distance < best) { best = h.distance; point = h.point; normal = h.normal; }
            }
            if (best == float.MaxValue) return false;
            // Cae al tacho si cruza su zona antes de tocar algo sólido (o la toca justo al fondo),
            // o si el objeto ya está dentro de la zona (el rayo no detecta colliders donde empieza).
            intoBin = binDist <= best + 0.05f;
            if (!intoBin)
            {
                int m = Physics.OverlapSphereNonAlloc(origin, 0.05f, _overlap, ~0, QueryTriggerInteraction.Collide);
                for (int i = 0; i < m && !intoBin; i++)
                    intoBin = _overlap[i].isTrigger && _overlap[i].GetComponent<TrashBinZone>() != null;
            }
            if (Vector3.Dot(normal, Vector3.up) < 0.35f) normal = Vector3.up;
            return true;
        }

        private static Bounds CargoBounds(GrabbableObject cargo)
        {
            bool any = false; Bounds b = default;
            foreach (var r in cargo.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || r.name == "CargoGlow_Shell") continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any)
            {
                foreach (var c in cargo.GetComponentsInChildren<Collider>())
                {
                    if (!c.enabled || c.isTrigger) continue;
                    if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
                }
            }
            return any ? b : new Bounds(cargo.transform.position, Vector3.one * 0.3f);
        }

        private void Show(bool on)
        {
            if (_markerGo != null && _markerGo.activeSelf != on) _markerGo.SetActive(on);
            if (_line != null && _line.enabled != on) _line.enabled = on;
        }

        private void Create()
        {
            var ringMat = Load("FX/M_DropMarker_Ring", 0f);
            var lineMat = Load("FX/M_DropMarker_Line", 3f);
            if (ringMat == null || lineMat == null) { enabled = false; return; }

            _mpb = new MaterialPropertyBlock();
            _markerGo = new GameObject("CargoDropMarker");
            _markerGo.layer = 2; // Ignore Raycast
            _markerGo.AddComponent<MeshFilter>().sharedMesh = BuildRingMesh();
            _ring = _markerGo.AddComponent<MeshRenderer>();
            _ring.sharedMaterial = ringMat;
            Configure(_ring);

            var lineGo = new GameObject("CargoDropLine");
            lineGo.layer = 2;
            _line = lineGo.AddComponent<LineRenderer>();
            _line.sharedMaterial = lineMat;
            _line.positionCount = 2;
            _line.useWorldSpace = true;
            _line.widthMultiplier = 0.035f;
            _line.textureMode = LineTextureMode.Tile;
            _line.numCapVertices = 2;
            Configure(_line);
            // La línea vive junto al anillo; se destruyen juntas.
            _markerGo.AddComponent<DestroyWith>().other = lineGo;
        }

        private static void Configure(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private static Material Load(string path, float dash)
        {
            var m = Resources.Load<Material>(path);
            if (m != null) return m;
            var shader = Shader.Find("EcoDron/URP/DropMarker");
            if (shader == null) return null;
            m = new Material(shader);
            m.SetFloat("_Dash", dash);
            return m;
        }

        /// <summary>Anillo (radio 0,72–1) con borde suave y punto central (radio 0,16), en el plano XZ.</summary>
        private static Mesh BuildRingMesh()
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var cols = new System.Collections.Generic.List<Color>();
            var tris = new System.Collections.Generic.List<int>();

            void Band(float r0, float r1, float a0, float a1)
            {
                int start = verts.Count;
                for (int i = 0; i <= Segments; i++)
                {
                    float ang = i * Mathf.PI * 2f / Segments;
                    var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    verts.Add(dir * r0); cols.Add(new Color(1, 1, 1, a0));
                    verts.Add(dir * r1); cols.Add(new Color(1, 1, 1, a1));
                }
                for (int i = 0; i < Segments; i++)
                {
                    int k = start + i * 2;
                    tris.Add(k); tris.Add(k + 1); tris.Add(k + 2);
                    tris.Add(k + 1); tris.Add(k + 3); tris.Add(k + 2);
                }
            }

            Band(0.64f, 0.72f, 0f, 1f);   // borde interior suave
            Band(0.72f, 0.92f, 1f, 1f);   // anillo
            Band(0.92f, 1.00f, 1f, 0f);   // borde exterior suave
            Band(0.08f, 0.16f, 1f, 0f);   // halo del punto
            // Punto central sólido
            int c0 = verts.Count;
            verts.Add(Vector3.zero); cols.Add(Color.white);
            for (int i = 0; i <= Segments; i++)
            {
                float ang = i * Mathf.PI * 2f / Segments;
                verts.Add(new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * 0.08f); cols.Add(Color.white);
            }
            for (int i = 0; i < Segments; i++) { tris.Add(c0); tris.Add(c0 + i + 2); tris.Add(c0 + i + 1); }

            var mesh = new Mesh { name = "CargoDropMarker_Ring" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private sealed class DestroyWith : MonoBehaviour
        {
            public GameObject other;
            private void OnDestroy() { if (other != null) Destroy(other); }
        }
    }
}
