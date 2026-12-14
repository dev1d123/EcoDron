using System;
using System.Collections.Generic;
using EcoDron.Interaction;
using UnityEngine;

namespace EcoDron.Gameplay
{
    /// <summary>
    /// Detects GrabbableObject trash items deposited inside the trash bin trigger volume.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class TrashBinZone : MonoBehaviour
    {
        [Header("Visual Feedback")]
        [SerializeField] private Renderer indicatorRenderer;
        [SerializeField] private Color idleColor = new Color(0.95f, 0.72f, 0.15f);
        [SerializeField] private Color completedColor = new Color(0.15f, 0.92f, 0.42f);

        [Header("Imantación (evita que la basura rebote fuera)")]
        [Tooltip("Margen horizontal (m) alrededor de la zona donde empieza a atraer.")]
        [SerializeField] private float magnetMargin = 1.1f;
        [Tooltip("Altura (m) sobre la zona donde empieza a atraer lo que cae.")]
        [SerializeField] private float magnetHeight = 2.5f;
        [SerializeField] private float magnetPull = 9f;
        [SerializeField] private float magnetMaxAccel = 14f;
        [Tooltip("Frenado dentro de la zona (1/s): absorbe el rebote.")]
        [SerializeField] private float insideDamping = 7f;

        private readonly HashSet<GrabbableObject> _depositedItems = new HashSet<GrabbableObject>();
        private readonly Collider[] _magnetHits = new Collider[32];
        private readonly HashSet<Rigidbody> _magnetBodies = new HashSet<Rigidbody>();
        private Material _indicatorMat;
        private Collider _zone;

        /// <summary>Tachos activos (para el minimapa).</summary>
        public static readonly List<TrashBinZone> All = new List<TrashBinZone>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => All.Clear();

        public Bounds ZoneBounds => _zone != null ? _zone.bounds : new Bounds(transform.position, Vector3.one);

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() => All.Remove(this);

        public event Action<GrabbableObject, int> OnTrashDeposited;
        public int DepositedCount => _depositedItems.Count;

        private void Awake()
        {
            Collider col = GetComponent<Collider>();
            _zone = col;
            if (col != null)
            {
                col.isTrigger = true;
            }

            // El tacho se ilumina mientras el dron lleva algo.
            if (GetComponent<BinHighlight>() == null)
                gameObject.AddComponent<BinHighlight>().Init(transform.parent != null ? transform.parent : transform);

            if (indicatorRenderer != null)
            {
                _indicatorMat = indicatorRenderer.material;
                SetIndicatorColor(idleColor);
            }
        }

        private void OnTriggerStay(Collider other)
        {
            GrabbableObject grabbable = other.GetComponentInParent<GrabbableObject>();
            if (grabbable == null) return;

            // Only count once the player releases the trash inside the bin
            if (grabbable.IsGrabbed) return;

            if (_depositedItems.Add(grabbable))
            {
                Debug.Log($"<b><color=#00FF7F>[TrashBinZone]</color></b> ¡Basura depositada dentro del tacho: <b>{grabbable.name}</b>! Total en tacho: {_depositedItems.Count}");
                SetIndicatorColor(completedColor);
                grabbable.MarkDeposited();
                OnTrashDeposited?.Invoke(grabbable, _depositedItems.Count);
            }
        }

        /// <summary>
        /// Imantación suave: lo que cae sobre el tacho (o justo al lado) se dirige a su centro, y dentro de la zona
        /// se frena y no puede salir rebotando. Lo que lleva la garra no se toca.
        /// </summary>
        private void FixedUpdate()
        {
            if (_zone == null) return;
            Bounds z = _zone.bounds;
            var area = new Vector3(z.extents.x + magnetMargin, (z.size.y + magnetHeight) * 0.5f, z.extents.z + magnetMargin);
            var areaCenter = new Vector3(z.center.x, z.min.y + area.y, z.center.z);
            int n = Physics.OverlapBoxNonAlloc(areaCenter, area, _magnetHits, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);

            _magnetBodies.Clear();
            for (int i = 0; i < n; i++)
            {
                var rb = _magnetHits[i].attachedRigidbody;
                if (rb == null || rb.isKinematic || !_magnetBodies.Add(rb)) continue;
                var g = rb.GetComponent<GrabbableObject>();
                if (g == null || g.IsGrabbed) continue;
                Attract(rb, z);
            }
        }

        private void Attract(Rigidbody rb, Bounds z)
        {
            Vector3 p = rb.worldCenterOfMass;
            Vector3 v = rb.linearVelocity;
            bool inside = p.x > z.min.x && p.x < z.max.x && p.z > z.min.z && p.z < z.max.z && p.y < z.max.y + 0.3f;
            // Fuera de la zona solo atrae lo que está por encima del borde (cayendo o rebotando),
            // no la basura que descansa en el suelo junto al tacho.
            if (!inside && p.y < z.max.y - 0.1f) return;

            // Tirón horizontal hacia el centro, más fuerte cuanto más lejos (limitado).
            Vector3 toCenter = new Vector3(z.center.x - p.x, 0f, z.center.z - p.z);
            Vector3 accel = Vector3.ClampMagnitude(toCenter * magnetPull, magnetMaxAccel);
            // Frena la deriva lateral para que no pase de largo.
            accel -= new Vector3(v.x, 0f, v.z) * (inside ? insideDamping : 2.5f);

            if (inside)
            {
                // Sin rebote: se amortigua la subida y se acompaña la caída hacia el fondo.
                if (v.y > 0f) accel.y -= v.y * insideDamping * 2f;
                accel.y -= 4f;
                rb.angularVelocity *= Mathf.Clamp01(1f - 4f * Time.fixedDeltaTime);
            }
            else if (v.y > 0f && p.y < z.max.y + magnetHeight)
            {
                // Rebotó en el borde: se le quita el impulso hacia arriba para que vuelva a entrar.
                accel.y -= v.y * 4f;
            }
            rb.AddForce(accel, ForceMode.Acceleration);
        }

        public void SetCompletedVisual(bool completed)
        {
            SetIndicatorColor(completed ? completedColor : idleColor);
        }

        private void SetIndicatorColor(Color color)
        {
            if (_indicatorMat == null) return;
            if (_indicatorMat.HasProperty("_BaseColor"))
            {
                _indicatorMat.SetColor("_BaseColor", color);
            }
            else if (_indicatorMat.HasProperty("_Color"))
            {
                _indicatorMat.color = color;
            }
        }
    }
}
