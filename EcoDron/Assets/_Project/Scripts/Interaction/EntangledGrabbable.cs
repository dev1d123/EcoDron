using System;
using UnityEngine;

namespace EcoDron.Interaction
{
    /// <summary>
    /// Makes a GrabbableObject start entangled in jungle vines or branches.
    /// While entangled it stays anchored in place; when the player grabs it with
    /// the drone claw and pulls away past the break threshold, it snaps free.
    /// </summary>
    [RequireComponent(typeof(GrabbableObject))]
    public class EntangledGrabbable : MonoBehaviour
    {
        [Header("Entanglement Settings")]
        [SerializeField] private bool startEntangled = true;
        [Tooltip("Optional world anchor transform (e.g. a branch or vine node). Defaults to initial position.")]
        [SerializeField] private Transform anchorTransform;
        [Tooltip("Distance the player must pull the object from the anchor to snap it free immediately.")]
        [SerializeField, Min(0.2f)] private float breakPullDistance = 1.15f;
        [Tooltip("Sustained tug time (seconds) while past 60% of breakPullDistance to also snap free.")]
        [SerializeField, Min(0.05f)] private float sustainedTugDuration = 0.30f;
        [Tooltip("Resistive spring stiffness pulling the object back toward the vine anchor while entangled.")]
        [SerializeField, Min(0f)] private float tetherStiffness = 14f;

        [Header("Visual Feedback")]
        [Tooltip("Optional vine/branch mesh group hidden once freed.")]
        [SerializeField] private GameObject vineVisualRoot;
        [SerializeField] private bool drawTetherLine = true;
        [SerializeField] private Color vineRelaxedColor = new Color(0.18f, 0.56f, 0.22f, 0.95f);
        [SerializeField] private Color vineStrainedColor = new Color(0.95f, 0.72f, 0.16f, 1.0f);

        private GrabbableObject _grabbable;
        private Rigidbody _rb;
        private Vector3 _initialAnchorPos;
        private bool _isEntangled;
        private float _tugTimer;
        private LineRenderer _tetherLine;

        public event Action<EntangledGrabbable> OnFreed;

        public bool IsEntangled => _isEntangled;
        public float BreakPullDistance => breakPullDistance;
        public float SustainedTugDuration => sustainedTugDuration;
        public float TensionNormalized => _isEntangled
            ? Mathf.Clamp01(Vector3.Distance(transform.position, AnchorPosition) / Mathf.Max(0.1f, breakPullDistance))
            : 0f;
        public Vector3 AnchorPosition => anchorTransform != null ? anchorTransform.position : _initialAnchorPos;

        private void Awake()
        {
            _grabbable = GetComponent<GrabbableObject>();
            _rb = GetComponent<Rigidbody>();
            _initialAnchorPos = transform.position;
            _isEntangled = startEntangled;

            if (_isEntangled && _rb != null)
            {
                _rb.useGravity = false;
            }

            if (drawTetherLine && _isEntangled)
            {
                SetupTetherLine();
            }
        }

        public void Configure(Transform customAnchor, float pullDistance = 1.15f, float tugDuration = 0.30f, GameObject vineVisual = null)
        {
            anchorTransform = customAnchor;
            breakPullDistance = Mathf.Max(0.2f, pullDistance);
            sustainedTugDuration = Mathf.Max(0.05f, tugDuration);
            vineVisualRoot = vineVisual;
            _initialAnchorPos = transform.position;
            _isEntangled = true;
            _tugTimer = 0f;

            if (_rb != null) _rb.useGravity = false;
            if (vineVisualRoot != null) vineVisualRoot.SetActive(true);
            if (_tetherLine != null) _tetherLine.enabled = true;
        }

        private void FixedUpdate()
        {
            if (!_isEntangled) return;
            EvaluateEntanglementStep(Time.fixedDeltaTime);
        }

        private void LateUpdate()
        {
            UpdateTetherVisual();
        }

        /// <summary>
        /// Advances entanglement resistance and pull-to-break evaluation by one physics step.
        /// </summary>
        public void EvaluateEntanglementStep(float deltaTime)
        {
            if (!_isEntangled) return;
            if (_grabbable == null) _grabbable = GetComponent<GrabbableObject>();
            if (_rb == null) _rb = GetComponent<Rigidbody>();

            Vector3 anchor = AnchorPosition;
            Vector3 offset = transform.position - anchor;
            float dist = offset.magnitude;

            bool grabbed = _grabbable != null && _grabbable.IsGrabbed;

            if (!grabbed)
            {
                _tugTimer = 0f;
                if (_rb != null && !_rb.isKinematic)
                {
                    _rb.useGravity = false;
                    Vector3 holdVel = -offset * Mathf.Max(6f, tetherStiffness);
#if UNITY_6000_0_OR_NEWER
                    _rb.linearVelocity = Vector3.Lerp(_rb.linearVelocity, holdVel, Mathf.Clamp01(12f * deltaTime));
#else
                    _rb.velocity = Vector3.Lerp(_rb.velocity, holdVel, Mathf.Clamp01(12f * deltaTime));
#endif
                    _rb.angularVelocity *= 0.85f;
                }
                return;
            }

            // Player is grabbing the entangled object: apply gentle resistance while measuring pull
            if (dist >= breakPullDistance)
            {
                FreeFromEntanglement();
                return;
            }

            if (dist >= breakPullDistance * 0.6f)
            {
                _tugTimer += deltaTime;
                if (_tugTimer >= sustainedTugDuration)
                {
                    FreeFromEntanglement();
                    return;
                }
            }
            else
            {
                _tugTimer = Mathf.Max(0f, _tugTimer - deltaTime * 2f);
            }

            if (_rb != null && !_rb.isKinematic)
            {
                Vector3 resistAccel = -offset * tetherStiffness;
#if UNITY_6000_0_OR_NEWER
                _rb.linearVelocity += resistAccel * deltaTime;
#else
                _rb.velocity += resistAccel * deltaTime;
#endif
            }
        }

        public void FreeFromEntanglement()
        {
            if (!_isEntangled) return;
            _isEntangled = false;
            _tugTimer = 0f;

            if (_rb != null && (_grabbable == null || !_grabbable.IsGrabbed))
            {
                _rb.useGravity = true;
            }

            if (vineVisualRoot != null)
            {
                vineVisualRoot.SetActive(false);
            }

            if (_tetherLine != null)
            {
                _tetherLine.enabled = false;
            }

            Debug.Log($"<b><color=#00FF7F>[EntangledGrabbable]</color></b> ¡Objeto liberado de las lianas: <b>{name}</b>!");
            OnFreed?.Invoke(this);
        }

        private void SetupTetherLine()
        {
            GameObject lineObj = new GameObject("VineTetherLine");
            lineObj.transform.SetParent(transform, false);
            _tetherLine = lineObj.AddComponent<LineRenderer>();
            _tetherLine.positionCount = 2;
            _tetherLine.startWidth = 0.08f;
            _tetherLine.endWidth = 0.05f;
            _tetherLine.useWorldSpace = true;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _tetherLine.material = new Material(shader);
            }
        }

        private void UpdateTetherVisual()
        {
            if (_tetherLine == null) return;
            if (!_isEntangled)
            {
                _tetherLine.enabled = false;
                return;
            }

            _tetherLine.enabled = true;
            _tetherLine.SetPosition(0, AnchorPosition);
            _tetherLine.SetPosition(1, transform.position + Vector3.up * 0.45f);

            Color c = Color.Lerp(vineRelaxedColor, vineStrainedColor, TensionNormalized);
            _tetherLine.startColor = c;
            _tetherLine.endColor = c;
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 anchor = Application.isPlaying ? AnchorPosition : (anchorTransform != null ? anchorTransform.position : transform.position);
            Gizmos.color = new Color(0.25f, 0.92f, 0.35f, 0.7f);
            Gizmos.DrawWireSphere(anchor, breakPullDistance);
            Gizmos.DrawLine(anchor, transform.position);
        }
    }
}
