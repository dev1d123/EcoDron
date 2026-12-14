using System;
using System.Collections.Generic;
using UnityEngine;

namespace EcoDron.Interaction
{
    [RequireComponent(typeof(Rigidbody))]
    public class GrabbableObject : MonoBehaviour
    {
        [Header("Cargo Attributes")]
        [SerializeField] private string cargoName = "Bio-Waste Container";
        [SerializeField] private float mass = 1.5f;

        [Header("Attach Point")]
        [Tooltip("Exact point where the hook or cable attaches. Defaults to top of object if null.")]
        [SerializeField] private Transform attachPoint;

        [Header("Visual Feedback")]
        [SerializeField] private Renderer mainRenderer;
        [SerializeField] private Color normalColor = new Color(0.2f, 0.6f, 0.9f);
        [SerializeField] private Color targetedColor = new Color(0.1f, 1.0f, 0.6f);
        [SerializeField] private Color grabbedColor = new Color(1.0f, 0.8f, 0.1f);

        [Header("Respawn")]
        [SerializeField] private float fallThresholdY = -15f;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;

        private Rigidbody rb;
        private Material instanceMat;
        private Vector3 baseScale;
        private bool isTargeted = false;
        private bool isGrabbed = false;
        private Transform currentHook;
        private CargoHighlight highlight;
        private bool isDeposited;

        /// <summary>Objetos recogibles activos (para el minimapa).</summary>
        public static readonly List<GrabbableObject> All = new List<GrabbableObject>();
        /// <summary>Se dispara cuando el dron empieza (true) o deja (false) de llevar algo.</summary>
        public static event Action<bool> CarryingChanged;
        public static bool AnyCarried => s_carried > 0;
        private static int s_carried;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
            s_carried = 0;
            CarryingChanged = null;
        }

        public bool IsDeposited => isDeposited;

        private void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        private void OnDisable()
        {
            All.Remove(this);
            if (isGrabbed) SetCarried(false);
        }

        private void SetCarried(bool carried)
        {
            s_carried = Mathf.Max(0, s_carried + (carried ? 1 : -1));
            CarryingChanged?.Invoke(s_carried > 0);
        }

        public bool IsGrabbed => isGrabbed;
        public Rigidbody Rigidbody => rb;
        public Transform AttachPoint => attachPoint != null ? attachPoint : transform;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;

            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            baseScale = transform.localScale;

            highlight = GetComponent<CargoHighlight>();
            if (highlight == null) highlight = gameObject.AddComponent<CargoHighlight>();

            if (mainRenderer == null)
            {
                mainRenderer = GetComponent<Renderer>();
            }

            if (mainRenderer != null)
            {
                instanceMat = mainRenderer.material;
                SetColor(normalColor);
            }
        }

        private void Update()
        {
            // Safety respawn if falling into the void
            if (transform.position.y < fallThresholdY)
            {
                Respawn();
            }

            // Subtle visual pulse when highlighted as grab target
            if (isTargeted && !isGrabbed)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 7f) * 0.045f;
                transform.localScale = baseScale * pulse;
            }
            else if (transform.localScale != baseScale)
            {
                transform.localScale = Vector3.Lerp(transform.localScale, baseScale, Time.deltaTime * 12f);
            }
        }

        public void SetTargeted(bool targeted)
        {
            if (isGrabbed) return;
            if (isTargeted == targeted) return;
            isTargeted = targeted;
            if (highlight != null) highlight.SetTargeted(targeted);
            SetColor(isTargeted ? targetedColor : normalColor, isTargeted ? 0.35f : 0f);
        }

        public void OnGrabbed(Transform hookTransform)
        {
            if (!isGrabbed) SetCarried(true);
            isDeposited = false;
            isGrabbed = true;
            isTargeted = false;
            currentHook = hookTransform;
            transform.localScale = baseScale;
            if (highlight != null) { highlight.SetTargeted(false); highlight.SetGrabbed(true); }
            SetColor(grabbedColor, 0.15f);
        }

        public void OnReleased()
        {
            if (isGrabbed) SetCarried(false);
            isGrabbed = false;
            currentHook = null;
            if (highlight != null) highlight.SetGrabbed(false);
            SetColor(normalColor, 0f);
        }

        /// <summary>Lo llama TrashBinZone al contar el objeto: deja de brillar dentro del tacho.</summary>
        public void MarkDeposited()
        {
            isDeposited = true;
            if (highlight != null) highlight.SetDeposited(true);
        }

        private void SetColor(Color col, float emissionStrength = 0f)
        {
            if (instanceMat == null) return;

            if (instanceMat.HasProperty("_BaseColor"))
            {
                instanceMat.SetColor("_BaseColor", col);
            }
            else if (instanceMat.HasProperty("_Color"))
            {
                instanceMat.color = col;
            }

            if (instanceMat.HasProperty("_EmissionColor"))
            {
                if (emissionStrength > 0.001f)
                {
                    instanceMat.EnableKeyword("_EMISSION");
                    instanceMat.SetColor("_EmissionColor", col * emissionStrength);
                }
                else
                {
                    instanceMat.SetColor("_EmissionColor", Color.black);
                }
            }
        }

        public void Respawn()
        {
            if (isGrabbed && currentHook != null)
            {
                OnReleased();
            }

            rb.useGravity = true;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            transform.position = spawnPosition;
            transform.rotation = spawnRotation;
        }
    }
}
