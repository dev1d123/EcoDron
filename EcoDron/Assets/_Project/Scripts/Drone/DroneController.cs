using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace EcoDron.Drone
{
    [RequireComponent(typeof(Rigidbody))]
    public class DroneController : MonoBehaviour
    {
        [Header("Flight Dynamics")]
        [Tooltip("Maximum horizontal speed (A/D)")]
        [SerializeField] private float maxHorizontalSpeed = 10f;

        [Tooltip("Maximum vertical climb/descent speed (W/S)")]
        [SerializeField] private float maxVerticalSpeed = 8f;

        [Tooltip("Global boost over each level's max speeds (horizontal and vertical). 1.5 = +50%.")]
        [SerializeField] private float maxSpeedBoost = 1.5f;

        [Tooltip("Time in seconds to reach full speed (lower = more responsive)")]
        [SerializeField] private float accelerationTime = 0.12f;

        [Tooltip("Time in seconds to come to a full stop when releasing keys")]
        [SerializeField] private float decelerationTime = 0.18f;

        [Header("2.5D / 3D Flight Mode")]
        [Tooltip("Enable full 3D flight (WASD camera-relative horizontal, Space/E up, Shift/Q down)")]
        [SerializeField] private bool full3DFlight = false;

        [Tooltip("Lock drone strictly to the 2.5D plane (ignored when full3DFlight is true)")]
        [SerializeField] private bool lockZPosition = true;
        [SerializeField] private float targetZ = 0f;

        [Tooltip("Yaw rotation speed when flying in full 3D mode (deg/sec)")]
        [SerializeField] private float yawSmoothSpeed = 7f;

        public bool IsFull3DFlight => full3DFlight;

        [Header("Tilt & Banking Aesthetics")]
        [Tooltip("Maximum roll tilt angle when moving horizontally (degrees)")]
        [SerializeField] private float maxRollAngle = 22f;

        [Tooltip("Maximum pitch tilt angle when climbing/descending (degrees)")]
        [SerializeField] private float maxPitchAngle = 10f;

        [Tooltip("Smooth time for tilt rotation (lower = quicker response)")]
        [SerializeField] private float tiltSmoothTime = 0.1f;

        [Header("Propellers & Rotors")]
        [Tooltip("Rotor spin speed at idle (degrees/sec)")]
        [SerializeField] private float idleRotorSpeed = 1800f;

        [Tooltip("Rotor spin speed under full throttle")]
        [SerializeField] private float activeRotorSpeed = 4000f;

        [Header("Cargo Weight & Inertia Dynamics")]
        [Tooltip("Additional inertia/drag applied to acceleration and braking when carrying cargo")]
        [SerializeField] private float cargoInertiaMultiplier = 0.6f;

        [Tooltip("Downward gravity pull speed when carrying cargo without upward throttle (W)")]
        [SerializeField] private float cargoGravitySagSpeed = 2.8f;

        [Tooltip("Extra roll tilt induced by the offset weight of the cargo")]
        [SerializeField] private float cargoWeightTiltAngle = 12f;

        [Tooltip("Sudden downward dip velocity when grabbing cargo (weight droop feel)")]
        [SerializeField] private float weightDroopImpulse = 2.6f;

        [Header("Hover Bobbing (Organic Floating)")]
        [Tooltip("Enable subtle vertical sine-wave floating when hovering")]
        [SerializeField] private bool enableHoverBobbing = true;
        [SerializeField] private float hoverBobAmplitude = 0.35f;
        [SerializeField] private float hoverBobFrequency = 2.2f;

        private Rigidbody rb;
        private DroneHook hook;
        private Vector2 moveInput;
        private float vertical3DInput;
        private Vector3 currentVelocity = Vector3.zero;
        private Vector3 desiredVelocity = Vector3.zero;
        private Vector3 velocitySmoothing = Vector3.zero;

        private Quaternion baseRotation;
        private float currentYaw = 0f;
        private float currentRoll = 0f;
        private float currentPitch = 0f;
        private float rollVelocity = 0f;
        private float pitchVelocity = 0f;
        private float bobPhase = 0f;
        private float droopTimer = 0f;
        private float activeDroopOffset = 0f;
        private Vector3 pendingExternalVelocity = Vector3.zero;

        public Vector3 LastExternalVelocityOffset { get; private set; }
        public Vector3 CurrentVelocity => currentVelocity;

        // Structured Rotors
        private class RotorHub
        {
            public Transform hubTransform;
            public float spinDirection; // +1 or -1
        }
        private readonly List<RotorHub> rotorHubs = new List<RotorHub>();

        private void Awake()
        {
            maxHorizontalSpeed *= Mathf.Max(0.1f, maxSpeedBoost);
            maxVerticalSpeed *= Mathf.Max(0.1f, maxSpeedBoost);

            rb = GetComponent<Rigidbody>();
            hook = GetComponent<DroneHook>();
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate; // Essential for silky smooth camera tracking
            rb.collisionDetectionMode = CollisionDetectionMode.Discrete;

            // Use PhysX constraints so Z and rotation are natively locked without resetting interpolation buffer
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            if (lockZPosition && !full3DFlight)
            {
                rb.constraints |= RigidbodyConstraints.FreezePositionZ;
            }

            baseRotation = transform.localRotation;
            if (lockZPosition && !full3DFlight)
            {
                targetZ = transform.position.z;
            }

            SetupRotorHubs();

            if (GetComponent<EcoDron.UI.Common.DroneAltimeterHUD>() == null)
            {
                gameObject.AddComponent<EcoDron.UI.Common.DroneAltimeterHUD>();
            }

            if (GetComponent<EcoDron.UI.Common.DroneMinimapHUD>() == null)
            {
                gameObject.AddComponent<EcoDron.UI.Common.DroneMinimapHUD>();
            }

            // Las paredes invisibles de los límites se muestran como campo de fuerza al acercarse.
            if (GetComponent<EcoDron.Gameplay.BoundaryWallFx>() == null)
            {
                gameObject.AddComponent<EcoDron.Gameplay.BoundaryWallFx>();
            }

            // Sonidos de juego (motor, garra, depósito, victoria/derrota, alertas) y efectos visuales del dron.
            if (GetComponent<DroneAudioFx>() == null) gameObject.AddComponent<DroneAudioFx>();
            if (GetComponent<DroneVisualFx>() == null) gameObject.AddComponent<DroneVisualFx>();
        }

        public void SetupRotorHubs()
        {
            rotorHubs.Clear();

            var bladeDict = new Dictionary<string, List<Transform>>();
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("Blade_"))
                {
                    string[] parts = t.name.Split('_');
                    if (parts.Length >= 2)
                    {
                        string rotorKey = $"{parts[0]}_{parts[1]}";
                        if (!bladeDict.ContainsKey(rotorKey))
                            bladeDict[rotorKey] = new List<Transform>();
                        bladeDict[rotorKey].Add(t);
                    }
                }
            }

            var spinDirections = new Dictionary<string, float>
            {
                { "Blade_FL",  1f },
                { "Blade_FR", -1f },
                { "Blade_BL", -1f },
                { "Blade_BR",  1f }
            };

            foreach (var kvp in bladeDict)
            {
                string key = kvp.Key;
                List<Transform> blades = kvp.Value;
                if (blades.Count == 0) continue;

                string hubName = $"RotorHub_{key}";
                Transform existingHub = transform.Find(hubName);
                if (existingHub != null)
                {
                    float dir = spinDirections.ContainsKey(key) ? spinDirections[key] : 1f;
                    rotorHubs.Add(new RotorHub { hubTransform = existingHub, spinDirection = dir });
                    continue;
                }

                Vector3 center = Vector3.zero;
                int validCount = 0;
                foreach (var b in blades)
                {
                    Renderer r = b.GetComponent<Renderer>();
                    if (r != null)
                    {
                        center += r.bounds.center;
                        validCount++;
                    }
                    else
                    {
                        center += b.position;
                        validCount++;
                    }
                }
                if (validCount > 0) center /= validCount;

                GameObject hubObj = new GameObject(hubName);
                hubObj.transform.position = center;
                hubObj.transform.rotation = transform.rotation;
                hubObj.transform.SetParent(transform, true);

                foreach (var b in blades)
                {
                    b.SetParent(hubObj.transform, true);
                }

                float spinDir = spinDirections.ContainsKey(key) ? spinDirections[key] : 1f;
                rotorHubs.Add(new RotorHub { hubTransform = hubObj.transform, spinDirection = spinDir });
            }
        }

        private void Update()
        {
            ReadInput();
            SpinRotors();
        }

        private void FixedUpdate()
        {
            ApplyFlightVelocity();
            ApplyAestheticRotation();
        }

        private void ReadInput()
        {
            float h = 0f;
            float v = 0f;
            float upDown = 0f;

#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                var k = Keyboard.current;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) h -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) h += 1f;
                if (k.wKey.isPressed || k.upArrowKey.isPressed)   v += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) v -= 1f;

                if (full3DFlight)
                {
                    if (k.spaceKey.isPressed || k.eKey.isPressed) upDown += 1f;
                    if (k.leftShiftKey.isPressed || k.qKey.isPressed || k.leftCtrlKey.isPressed) upDown -= 1f;
                }
            }
            else
            {
                h = Input.GetAxisRaw("Horizontal");
                v = Input.GetAxisRaw("Vertical");
                if (full3DFlight)
                {
                    if (Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.E)) upDown += 1f;
                    if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.LeftControl)) upDown -= 1f;
                }
            }
#else
            h = Input.GetAxisRaw("Horizontal");
            v = Input.GetAxisRaw("Vertical");
            if (full3DFlight)
            {
                if (Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.E)) upDown += 1f;
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.LeftControl)) upDown -= 1f;
            }
#endif

            moveInput = new Vector2(h, v);
            vertical3DInput = upDown;
        }

        /// <summary>
        /// Smooth velocity interpolation using continuous SmoothDamp.
        /// Supports both classic 2.5D plane flight and camera-relative full 3D flight.
        /// </summary>
        private void ApplyFlightVelocity()
        {
            float cargoMass = (hook != null) ? hook.AttachedCargoMass : 0f;
            bool isCarrying = cargoMass > 0.01f;

            // When carrying cargo: max speeds are heavier
            float speedFactor = isCarrying ? (1f / (1f + cargoMass * 0.15f)) : 1f;
            float currentMaxH = maxHorizontalSpeed * speedFactor;
            float currentMaxV = maxVerticalSpeed * speedFactor;

            float inertiaFactor = isCarrying ? (1f + cargoMass * cargoInertiaMultiplier) : 1f;

            if (full3DFlight)
            {
                Vector3 camForward = Vector3.forward;
                Vector3 camRight = Vector3.right;
                Camera cam = Camera.main;
                if (cam != null)
                {
                    camForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                    if (camForward.sqrMagnitude < 0.001f)
                    {
                        camForward = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
                    }
                    camForward.Normalize();
                    camRight = Vector3.Cross(Vector3.up, camForward).normalized;
                }

                Vector3 planarDir = camRight * moveInput.x + camForward * moveInput.y;
                if (planarDir.sqrMagnitude > 1f) planarDir.Normalize();

                desiredVelocity.x = planarDir.x * currentMaxH;
                desiredVelocity.z = planarDir.z * currentMaxH;
                desiredVelocity.y = vertical3DInput * currentMaxV;

                if (isCarrying && vertical3DInput <= 0.05f)
                {
                    float sagSpeed = cargoGravitySagSpeed * 0.65f * (1f + cargoMass * 0.25f);
                    desiredVelocity.y -= sagSpeed;
                }

                float xzTime = (planarDir.sqrMagnitude > 0.01f ? accelerationTime : decelerationTime) * inertiaFactor;
                float yTime = (Mathf.Abs(vertical3DInput) > 0.01f ? accelerationTime : decelerationTime) * inertiaFactor;

                currentVelocity.x = Mathf.SmoothDamp(currentVelocity.x, desiredVelocity.x, ref velocitySmoothing.x, xzTime, Mathf.Infinity, Time.fixedDeltaTime);
                currentVelocity.z = Mathf.SmoothDamp(currentVelocity.z, desiredVelocity.z, ref velocitySmoothing.z, xzTime, Mathf.Infinity, Time.fixedDeltaTime);
                currentVelocity.y = Mathf.SmoothDamp(currentVelocity.y, desiredVelocity.y, ref velocitySmoothing.y, yTime, Mathf.Infinity, Time.fixedDeltaTime);
            }
            else
            {
                desiredVelocity.x = moveInput.x * currentMaxH;
                desiredVelocity.y = moveInput.y * currentMaxV;
                desiredVelocity.z = 0f;

                if (isCarrying && moveInput.y <= 0.05f)
                {
                    float sagSpeed = cargoGravitySagSpeed * (1f + cargoMass * 0.35f);
                    desiredVelocity.y -= sagSpeed;
                }

                float xTime = ((Mathf.Abs(moveInput.x) > 0.01f) ? accelerationTime : decelerationTime) * inertiaFactor;
                float yTime = ((Mathf.Abs(moveInput.y) > 0.01f) ? accelerationTime : decelerationTime) * inertiaFactor;

                currentVelocity.x = Mathf.SmoothDamp(currentVelocity.x, desiredVelocity.x, ref velocitySmoothing.x, xTime, Mathf.Infinity, Time.fixedDeltaTime);
                currentVelocity.y = Mathf.SmoothDamp(currentVelocity.y, desiredVelocity.y, ref velocitySmoothing.y, yTime, Mathf.Infinity, Time.fixedDeltaTime);
                currentVelocity.z = 0f;
            }

            // Hover Bobbing (gentle organic vertical oscillation, strongest when hovering in place)
            float hoverBobVelocity = 0f;
            if (enableHoverBobbing)
            {
                bobPhase += Time.fixedDeltaTime * hoverBobFrequency;
                float inputMag = full3DFlight
                    ? Mathf.Clamp01(moveInput.magnitude + Mathf.Abs(vertical3DInput))
                    : Mathf.Clamp01(moveInput.magnitude);
                float bobWeight = Mathf.Lerp(1f, 0.2f, inputMag);
                hoverBobVelocity = Mathf.Cos(bobPhase) * hoverBobAmplitude * bobWeight;
            }

            // Weight Droop decay (brief downward sink when cargo is suddenly grabbed)
            if (droopTimer > 0f)
            {
                droopTimer = Mathf.Max(0f, droopTimer - Time.fixedDeltaTime);
                activeDroopOffset = Mathf.Lerp(activeDroopOffset, 0f, Time.fixedDeltaTime * 6.5f);
            }
            else
            {
                activeDroopOffset = 0f;
            }

            Vector3 finalVelocity = currentVelocity;
            finalVelocity.y += hoverBobVelocity + activeDroopOffset;

            Vector3 externalOffset = pendingExternalVelocity;
            if (!full3DFlight) externalOffset.z = 0f;
            finalVelocity += externalOffset;
            LastExternalVelocityOffset = externalOffset;
            pendingExternalVelocity = Vector3.zero;

#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = finalVelocity;
#else
            rb.velocity = finalVelocity;
#endif
        }

        /// <summary>
        /// Accumulates an external velocity offset (e.g. wind gusts or waterfall breeze)
        /// for the current FixedUpdate physics step.
        /// </summary>
        public void AddExternalVelocityOffset(Vector3 velocityOffset)
        {
            pendingExternalVelocity += velocityOffset;
        }

        /// <summary>
        /// Applies a tactile downward dip ("weight droop") when the claw latches onto cargo.
        /// </summary>
        public void TriggerWeightDroop(float cargoMass)
        {
            float scaledImpulse = weightDroopImpulse * Mathf.Clamp(0.65f + cargoMass * 0.35f, 0.6f, 2.2f);
            activeDroopOffset = -scaledImpulse;
            currentVelocity.y = Mathf.Min(currentVelocity.y, -scaledImpulse * 0.55f);
            droopTimer = 0.45f;
        }

        /// <summary>
        /// Applies smooth quadcopter banking tilt via Rigidbody.MoveRotation in FixedUpdate.
        /// In 3D mode, also smoothly yaws towards horizontal travel direction.
        /// </summary>
        private void ApplyAestheticRotation()
        {
            float targetRoll;
            float targetPitch;

            if (full3DFlight)
            {
                Vector3 planarVel = new Vector3(currentVelocity.x, 0f, currentVelocity.z);
                if (planarVel.sqrMagnitude > 0.25f)
                {
                    float desiredYaw = Mathf.Atan2(planarVel.x, planarVel.z) * Mathf.Rad2Deg;
                    currentYaw = Mathf.LerpAngle(currentYaw, desiredYaw, Time.fixedDeltaTime * yawSmoothSpeed);
                }

                // Local velocity relative to drone yaw for natural forward pitch & side roll
                Vector3 localVel = Quaternion.Euler(0f, -currentYaw, 0f) * currentVelocity;
                targetRoll = -(localVel.x / maxHorizontalSpeed) * maxRollAngle;
                targetPitch = (localVel.z / maxHorizontalSpeed) * maxRollAngle * 0.75f;
            }
            else
            {
                targetRoll = -(currentVelocity.x / maxHorizontalSpeed) * maxRollAngle;
                targetPitch = (currentVelocity.y / maxVerticalSpeed) * maxPitchAngle;

                if (hook != null && hook.IsHoldingCargo)
                {
                    Vector3 clawOffset = hook.ClawPosition - transform.position;
                    float cargoRollOffset = -Mathf.Clamp(clawOffset.x * 1.5f, -1f, 1f) * cargoWeightTiltAngle;
                    targetRoll += cargoRollOffset;
                }
            }

            currentRoll = Mathf.SmoothDamp(currentRoll, targetRoll, ref rollVelocity, tiltSmoothTime, Mathf.Infinity, Time.fixedDeltaTime);
            currentPitch = Mathf.SmoothDamp(currentPitch, targetPitch, ref pitchVelocity, tiltSmoothTime, Mathf.Infinity, Time.fixedDeltaTime);

            Quaternion worldTilt = Quaternion.Euler(0f, currentYaw, 0f) * Quaternion.Euler(currentPitch, 0f, currentRoll);
            Quaternion targetRotation = worldTilt * baseRotation;

            rb.MoveRotation(targetRotation);
        }

        /// <summary>
        /// Rotates the rotor blades every frame in Update for maximum visual fluidity (60/120/144Hz).
        /// Spins faster under heavy cargo load.
        /// </summary>
        private void SpinRotors()
        {
            if (rotorHubs == null || rotorHubs.Count == 0) return;

            float cargoBoost = (hook != null && hook.IsHoldingCargo) ? 0.35f : 0f;
            float throttleNorm = Mathf.Clamp01(Mathf.Max(Mathf.Abs(moveInput.x), Mathf.Abs(moveInput.y)) + cargoBoost);
            float currentSpeed = Mathf.Lerp(idleRotorSpeed, activeRotorSpeed, throttleNorm);
            float step = currentSpeed * Time.deltaTime;

            for (int i = 0; i < rotorHubs.Count; i++)
            {
                var hub = rotorHubs[i];
                if (hub != null && hub.hubTransform != null)
                {
                    hub.hubTransform.Rotate(Vector3.forward, step * hub.spinDirection, Space.Self);
                }
            }
        }

        public void SetLockZ(bool lockZ, float z = 0f)
        {
            lockZPosition = lockZ;
            targetZ = z;
            if (lockZ) full3DFlight = false;
            if (rb != null)
            {
                if (lockZ && !full3DFlight) rb.constraints |= RigidbodyConstraints.FreezePositionZ;
                else rb.constraints &= ~RigidbodyConstraints.FreezePositionZ;
            }
        }

        public void SetFull3DFlight(bool enable3D)
        {
            full3DFlight = enable3D;
            lockZPosition = !enable3D;
            if (rb != null)
            {
                if (enable3D) rb.constraints &= ~RigidbodyConstraints.FreezePositionZ;
                else rb.constraints |= RigidbodyConstraints.FreezePositionZ;
            }
        }
    }
}
