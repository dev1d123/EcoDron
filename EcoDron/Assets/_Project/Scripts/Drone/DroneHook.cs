using System.Collections.Generic;
using UnityEngine;
using EcoDron.Interaction;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace EcoDron.Drone
{
    /// <summary>
    /// Controls the drone's actual 3D modeled robotic arm and 3-finger claw.
    /// Completely removes legacy procedural primitives (rope/cylinder), and
    /// rigs the 3D model transforms to aim with the mouse and arrow keys,
    /// bend with 2-bone Inverse Kinematics, open/close the 3 claw fingers,
    /// and grab/fling cargo boxes.
    /// </summary>
    public class DroneHook : MonoBehaviour
    {
        [Header("Robotic Arm Kinematics")]
        [Tooltip("Maximum reach of the robotic arm when fully extended (meters)")]
        [SerializeField] private float maxReach = 1.3f;

        [Tooltip("Minimum reach of the robotic arm (meters)")]
        [SerializeField] private float minReach = 0.35f;

        [Tooltip("Target smoothing time for mechanical arm aim (higher = heavier, more mechanical lag)")]
        [SerializeField] private float armAimSmoothTime = 0.16f;

        [Tooltip("Mechanical servo angular lerp speed for shoulder, elbow, and wrist joints")]
        [SerializeField] private float armJointLerpSpeed = 9.0f;

        [Header("Arrow Key Fine Nudge")]
        [Tooltip("Speed of fine arm offset with Arrow Keys (m/s)")]
        [SerializeField] private float arrowNudgeSpeed = 2.5f;

        [Header("Claw & Fingers Configuration")]
        [Tooltip("Uniform visual scale multiplier for the claw assembly (wrist + 3 fingers) for 2.5D visibility")]
        [SerializeField, Range(0.5f, 4.0f)] private float clawScale = 2.2f;

        [Tooltip("Additional scale multiplier applied to each of the 3 claw fingers")]
        [SerializeField, Range(0.5f, 2.5f)] private float fingerScale = 1.15f;

        [Tooltip("Outward rotation angle of each claw finger when open (degrees)")]
        [SerializeField] private float fingerOpenAngle = 68f;

        [Tooltip("Slight outward angle of each claw finger when gripping cargo so fingers hug the handle")]
        [SerializeField] private float fingerHoldAngle = 18f;

        [Tooltip("Speed of opening/closing fingers animation")]
        [SerializeField] private float fingerAnimationSpeed = 16f;

        [Tooltip("Detection radius around claw grip socket to grab cargo")]
        [SerializeField] private float grabRadius = 1.9f;

        [Header("Polished Cargo Hold Physics")]
        [Tooltip("Spring stiffness pulling grabbed cargo into the claw grip socket")]
        [SerializeField] private float holdPositionStiffness = 28f;

        [Tooltip("How firmly the cargo tracks the claw velocity (higher = less lag)")]
        [SerializeField] private float holdVelocityDamping = 18f;

        [Tooltip("Maximum subtle pendulum swing tilt (degrees) while flying with cargo")]
        [SerializeField] private float maxCargoSwingTilt = 16f;

        [Tooltip("Rotation stabilization speed for held cargo")]
        [SerializeField] private float holdRotationSpeed = 10f;

        [Header("Mouse Fling / Slingshot Mechanics")]
        [Tooltip("Multiplier for throwing cargo with mouse flick velocity upon release")]
        [SerializeField] private float flingForceMultiplier = 1.45f;

        [Tooltip("Maximum fling velocity boost allowed")]
        [SerializeField] private float maxFlingBoost = 15.0f;

        [Header("Visual Feedback & Aiming Guide")]
        [SerializeField] private bool showAimingLaser = true;
        [SerializeField] private Color laserIdleColor = new Color(0.0f, 0.85f, 1.0f, 0.35f);
        [SerializeField] private Color laserLockedColor = new Color(0.1f, 1.0f, 0.5f, 0.85f);
        [SerializeField] private Color ledOpenColor = new Color(0.1f, 1.0f, 0.4f);
        [SerializeField] private Color ledCarryingColor = new Color(1.0f, 0.75f, 0.1f);
        [SerializeField] private Color ledClosedColor = new Color(0.0f, 0.8f, 1.0f);

        [Header("Status (Read Only)")]
        [SerializeField] private bool isClawOpen = false;
        [SerializeField] private GrabbableObject attachedCargo = null;
        [SerializeField] private GrabbableObject hoveredCargo = null;

        // Auto-rigged pivots
        private Transform shoulderPivot;
        private Transform elbowPivot;
        private Transform wristPivot;
        private Transform clawGripSocket;
        private List<FingerRig> fingerRigs = new List<FingerRig>();

        // Rest orientations & vectors
        private Vector3 initialUpperArmVector;
        private Vector3 initialForearmVector;
        private Vector3 initialWristForwardVector;
        private Quaternion initialShoulderWorldRot;
        private Quaternion initialElbowWorldRot;
        private Quaternion initialWristWorldRot;

        private float naturalUpperArmLength = 0.55f;
        private float naturalForearmLength = 0.74f;
        private float naturalTotalReach = 1.29f;

        private float currentClawOpenAmount = 0f; // 0 = closed, 1 = open
        private GrabbableObject previousHoveredCargo = null;

        private Vector3 desiredArmTarget;
        private Vector3 currentArmTarget;
        private Vector3 armTargetVelocity;
        private Vector3 directionalOffset = Vector3.zero;

        private Vector3 mouseWorldPos;
        private Vector3 prevMouseWorldPos;
        private Vector3 mouseWorldVelocity;
        private float targetZ = 0f;

        private Camera mainCamera;
        private Rigidbody droneRb;
        private DroneController droneController;
        private Collider[] droneColliders;
        private Collider[] heldCargoColliders;
        private Vector3 prevDroneVelocity;
        private Vector3 smoothedCargoAccel;

        private bool Is3DMode => droneController != null && droneController.IsFull3DFlight;

        private LineRenderer aimingLaser;
        private Renderer ledRingRenderer;

        public bool IsClawOpen => isClawOpen;
        public bool IsHoldingCargo => attachedCargo != null;
        public float AttachedCargoMass => (attachedCargo != null && attachedCargo.Rigidbody != null) ? attachedCargo.Rigidbody.mass : 0f;
        public GrabbableObject AttachedCargo => attachedCargo;
        public Vector3 ClawPosition => clawGripSocket != null ? clawGripSocket.position : (wristPivot != null ? wristPivot.position : transform.position);

        private class FingerRig
        {
            public Transform pivot;
            public Quaternion initialWorldRot;
            public Vector3 hingeAxis;
        }

        private void Awake()
        {
            droneRb = GetComponent<Rigidbody>();
            droneController = GetComponent<DroneController>();
            droneColliders = GetComponentsInChildren<Collider>(true);
            mainCamera = Camera.main;
            targetZ = transform.position.z;

            CleanUpLegacyProceduralObjects();
            BuildRoboticArmHierarchy();
            SetupAimingVisuals();

            // Marcador en el suelo de dónde caerá lo que lleva la garra.
            if (GetComponent<CargoDropMarker>() == null) gameObject.AddComponent<CargoDropMarker>();
        }

        private void Start()
        {
            if (shoulderPivot != null)
            {
                currentArmTarget = shoulderPivot.position + Vector3.down * maxReach;
                desiredArmTarget = currentArmTarget;
                prevMouseWorldPos = currentArmTarget;
            }
        }

        private void FixedUpdate()
        {
            UpdateHeldCargoPhysics();
        }

        private void UpdateHeldCargoPhysics()
        {
            if (attachedCargo == null || attachedCargo.Rigidbody == null) return;

            Rigidbody cargoRb = attachedCargo.Rigidbody;
            Vector3 socketPos = ClawPosition;

            // Keep the cargo's AttachPoint centered right inside the 3 claw fingers
            Vector3 attachOffset = attachedCargo.AttachPoint.position - attachedCargo.transform.position;
            Vector3 targetBodyPos = socketPos - attachOffset;
            Vector3 posError = targetBodyPos - cargoRb.position;

            Vector3 droneVel = Vector3.zero;
            if (droneRb != null)
            {
#if UNITY_6000_0_OR_NEWER
                droneVel = droneRb.linearVelocity;
#else
                droneVel = droneRb.velocity;
#endif
            }

            // Compute subtle drone acceleration for natural pendulum swing tilt
            Vector3 rawAccel = (droneVel - prevDroneVelocity) / Mathf.Max(0.0001f, Time.fixedDeltaTime);
            prevDroneVelocity = droneVel;
            smoothedCargoAccel = Vector3.Lerp(smoothedCargoAccel, Vector3.ClampMagnitude(rawAccel, 14f), Time.fixedDeltaTime * 6f);

            // Feed-forward drone velocity + crisp spring-damper pull into grip pocket
            Vector3 desiredVel = droneVel + posError * holdPositionStiffness;
            if (!Is3DMode) desiredVel.z = 0f;

#if UNITY_6000_0_OR_NEWER
            cargoRb.linearVelocity = Vector3.Lerp(cargoRb.linearVelocity, desiredVel, Mathf.Clamp01(holdVelocityDamping * Time.fixedDeltaTime));
#else
            cargoRb.velocity = Vector3.Lerp(cargoRb.velocity, desiredVel, Mathf.Clamp01(holdVelocityDamping * Time.fixedDeltaTime));
#endif

            // Stabilize cargo rotation upright with gentle swing opposite to horizontal acceleration
            float swingRoll = Mathf.Clamp(smoothedCargoAccel.x * 1.4f, -maxCargoSwingTilt, maxCargoSwingTilt);
            float swingPitch = Is3DMode ? Mathf.Clamp(-smoothedCargoAccel.z * 1.4f, -maxCargoSwingTilt, maxCargoSwingTilt) : 0f;
            Quaternion targetRot = Quaternion.Euler(swingPitch, cargoRb.rotation.eulerAngles.y, swingRoll);
            Quaternion smoothedRot = Quaternion.Slerp(cargoRb.rotation, targetRot, Mathf.Clamp01(holdRotationSpeed * Time.fixedDeltaTime));
            cargoRb.MoveRotation(smoothedRot);
            cargoRb.angularVelocity *= 0.85f;
        }

        /// <summary>
        /// Destroys legacy procedural primitives (the old grey rope and green cylinder).
        /// </summary>
        private void CleanUpLegacyProceduralObjects()
        {
            Transform oldClaw = transform.Find("HookClaw");
            if (oldClaw != null) Destroy(oldClaw.gameObject);

            Transform oldOrigin = transform.Find("CableOrigin");
            if (oldOrigin != null) Destroy(oldOrigin.gameObject);

            Transform oldReticle = transform.Find("MouseReticle");
            if (oldReticle != null) Destroy(oldReticle.gameObject);

            LineRenderer lr = GetComponent<LineRenderer>();
            if (lr != null) Destroy(lr);
        }

        /// <summary>
        /// Finds the actual 3D modeled arm nodes from EcoDron.fbx and builds
        /// an articulated kinematic hierarchy with shoulder, elbow, wrist, and 3-finger pivots.
        /// </summary>
        private void BuildRoboticArmHierarchy()
        {
            Transform[] allChildren = GetComponentsInChildren<Transform>(true);
            Dictionary<string, Transform> map = new Dictionary<string, Transform>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var t in allChildren)
            {
                if (!map.ContainsKey(t.name)) map.Add(t.name, t);
            }

            // 1. Locate key joint centers using bounds center for exact world positions
            Vector3 shoulderPos = GetWorldCenter(map, "Arm_BaseHinge", transform.position + new Vector3(-0.02f, -0.3f, 0f));
            Vector3 elbowPos = GetWorldCenter(map, "Arm_ElbowJoint", shoulderPos + new Vector3(-0.25f, -0.4f, 0f));
            Vector3 wristPos = GetWorldCenter(map, "Claw_Palm_Chassis", elbowPos + new Vector3(-0.35f, -0.5f, 0f));

            initialUpperArmVector = (elbowPos - shoulderPos);
            naturalUpperArmLength = Mathf.Max(0.1f, initialUpperArmVector.magnitude);
            initialForearmVector = (wristPos - elbowPos);
            naturalForearmLength = Mathf.Max(0.1f, initialForearmVector.magnitude);
            naturalTotalReach = naturalUpperArmLength + naturalForearmLength;
            maxReach = naturalTotalReach;
            minReach = Mathf.Min(minReach, naturalTotalReach * 0.35f);

            // 2. Create Shoulder Pivot
            GameObject shoulderObj = new GameObject("Arm_ShoulderPivot");
            shoulderObj.transform.position = shoulderPos;
            shoulderObj.transform.rotation = transform.rotation;
            shoulderObj.transform.SetParent(transform, true);
            shoulderPivot = shoulderObj.transform;
            initialShoulderWorldRot = shoulderPivot.rotation;

            // 3. Create Elbow Pivot
            GameObject elbowObj = new GameObject("Arm_ElbowPivot");
            elbowObj.transform.position = elbowPos;
            elbowObj.transform.rotation = transform.rotation;
            elbowObj.transform.SetParent(shoulderPivot, true);
            elbowPivot = elbowObj.transform;
            initialElbowWorldRot = elbowPivot.rotation;

            // 4. Create Wrist / Palm Pivot
            GameObject wristObj = new GameObject("Arm_WristPivot");
            wristObj.transform.position = wristPos;
            wristObj.transform.rotation = transform.rotation;
            wristObj.transform.SetParent(elbowPivot, true);
            wristPivot = wristObj.transform;
            initialWristWorldRot = wristPivot.rotation;

            initialWristForwardVector = (wristPos - elbowPos).normalized;

            // 5. Parent Upper Arm meshes to Shoulder Pivot
            string[] shoulderParts = { "Arm_BaseHinge", "Arm_ShoulderPin", "Arm_Shoulder_Washer_-1", "Arm_Shoulder_Washer_1", "Arm_Segment1", "Arm_Seg1_Strip" };
            foreach (var part in shoulderParts)
            {
                if (map.TryGetValue(part, out Transform t)) t.SetParent(shoulderPivot, true);
            }

            // 6. Parent Forearm meshes to Elbow Pivot
            string[] elbowParts = { "Arm_ElbowJoint", "Arm_ElbowCap", "Arm_Segment2", "Cable_Arm" };
            foreach (var part in elbowParts)
            {
                if (map.TryGetValue(part, out Transform t)) t.SetParent(elbowPivot, true);
            }

            // 7. Parent Wrist & Palm chassis to Wrist Pivot
            string[] wristParts = {
                "Claw_Palm_Chassis", "Claw_Axis1_PitchCylinder", "Claw_Axis1_PitchServo",
                "Claw_Axis2_ForkArm_-1", "Claw_Axis2_ForkArm_1", "Claw_Axis2_YawBearing",
                "Claw_Axis3_LEDRing", "Claw_Axis3_RollCollar", "Claw_Axis3_ToolFlange", "Claw_CentralDriveRam"
            };
            foreach (var part in wristParts)
            {
                if (map.TryGetValue(part, out Transform t))
                {
                    t.SetParent(wristPivot, true);
                    if (part == "Claw_Axis3_LEDRing") ledRingRenderer = t.GetComponent<Renderer>();
                }
            }

            // 8. Build 3-Finger Rigs (Finger 0, 1, 2)
            fingerRigs.Clear();
            for (int i = 0; i < 3; i++)
            {
                string hingeName = $"Claw_BaseHinge_{i}";
                Vector3 fingerHingePos = GetWorldCenter(map, hingeName, wristPos);

                GameObject fingerObj = new GameObject($"Claw_Finger_{i}_Pivot");
                fingerObj.transform.position = fingerHingePos;
                fingerObj.transform.rotation = wristPivot.rotation;
                fingerObj.transform.SetParent(wristPivot, true);

                // Compute radial outward direction and hinge rotation axis
                Vector3 radialOut = (fingerHingePos - wristPos);
                if (radialOut.sqrMagnitude < 0.0001f)
                    radialOut = Quaternion.Euler(0, 0, i * 120f) * Vector3.right;
                Vector3 hingeAxis = Vector3.Cross(initialWristForwardVector, radialOut.normalized).normalized;
                if (hingeAxis.sqrMagnitude < 0.001f) hingeAxis = Vector3.forward;

                FingerRig rig = new FingerRig
                {
                    pivot = fingerObj.transform,
                    initialWorldRot = fingerObj.transform.rotation,
                    hingeAxis = hingeAxis
                };

                // Parent all meshes belonging to this finger
                string suffix = $"_{i}";
                foreach (var kvp in map)
                {
                    if (kvp.Key.StartsWith("Claw_") && kvp.Key.EndsWith(suffix))
                    {
                        kvp.Value.SetParent(fingerObj.transform, true);
                    }
                }

                fingerRigs.Add(rig);
            }

            // 9. Build exact Claw Grip Socket at the center of the 3 fingers' grip pocket
            Vector3 gripCenter = Vector3.zero;
            int gripSamples = 0;
            for (int i = 0; i < 3; i++)
            {
                if (map.TryGetValue($"Claw_RubberPad_{i}", out Transform padT))
                {
                    Renderer r = padT.GetComponent<Renderer>();
                    gripCenter += r != null ? r.bounds.center : padT.position;
                    gripSamples++;
                }
                else if (map.TryGetValue($"Claw_Hook_{i}", out Transform hookT))
                {
                    Renderer r = hookT.GetComponent<Renderer>();
                    gripCenter += r != null ? r.bounds.center : hookT.position;
                    gripSamples++;
                }
            }
            if (gripSamples > 0) gripCenter /= gripSamples;
            else gripCenter = wristPos + initialWristForwardVector * 0.18f;

            GameObject socketObj = new GameObject("Claw_GripSocket");
            socketObj.transform.position = gripCenter;
            socketObj.transform.rotation = wristPivot.rotation;
            socketObj.transform.SetParent(wristPivot, true);
            clawGripSocket = socketObj.transform;

            ApplyClawScale();

            Debug.Log($"<b><color=#00FF7F>[DroneHook]</color></b> Brazo robótico 3D auto-rigged con éxito: hombro, codo, muñeca y {fingerRigs.Count} dedos de garra (escala garra: {clawScale:F2}x, dedos: {fingerScale:F2}x).");
        }

        private void ApplyClawScale()
        {
            if (wristPivot != null)
            {
                wristPivot.localScale = Vector3.one * clawScale;
            }

            for (int i = 0; i < fingerRigs.Count; i++)
            {
                var rig = fingerRigs[i];
                if (rig != null && rig.pivot != null)
                {
                    rig.pivot.localScale = Vector3.one * fingerScale;
                }
            }
        }

        private Vector3 GetWorldCenter(Dictionary<string, Transform> map, string key, Vector3 fallback)
        {
            if (map.TryGetValue(key, out Transform t))
            {
                Renderer rend = t.GetComponent<Renderer>();
                if (rend != null) return rend.bounds.center;
                return t.position;
            }
            return fallback;
        }

        private void SetupAimingVisuals()
        {
            if (showAimingLaser && aimingLaser == null)
            {
                GameObject laserObj = new GameObject("ArmAimingLaser");
                laserObj.transform.SetParent(transform);
                aimingLaser = laserObj.AddComponent<LineRenderer>();
                aimingLaser.startWidth = 0.02f;
                aimingLaser.endWidth = 0.008f;
                aimingLaser.positionCount = 2;
                aimingLaser.material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                aimingLaser.startColor = laserIdleColor;
                aimingLaser.endColor = laserIdleColor;
                aimingLaser.useWorldSpace = true;
            }
        }

        private void Update()
        {
            ApplyClawScale();
            UpdateMouseCoordinates();
            HandlePlayerInputs();
            SolveArmInverseKinematics();
            AnimateClawFingers();
            UpdateVisualFeedback();
        }

        private void UpdateMouseCoordinates()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null) return;

            Vector2 mouseScreenPos = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null) mouseScreenPos = Mouse.current.position.ReadValue();
#else
            mouseScreenPos = Input.mousePosition;
#endif

            Plane plane;
            if (Is3DMode)
            {
                // Use a plane facing the camera through the drone (works for 2.5D, 3rd person, isometric & top-down)
                Vector3 planeNormal = -mainCamera.transform.forward;
                Vector3 anchorPoint = shoulderPivot != null ? shoulderPivot.position + Vector3.down * 0.8f : transform.position;
                plane = new Plane(planeNormal, anchorPoint);
            }
            else
            {
                plane = new Plane(Vector3.forward, new Vector3(0f, 0f, targetZ));
            }

            Ray ray = mainCamera.ScreenPointToRay(mouseScreenPos);
            if (plane.Raycast(ray, out float enter))
            {
                mouseWorldPos = ray.GetPoint(enter);
                if (!Is3DMode)
                {
                    mouseWorldPos.z = targetZ;
                }

                if (Time.deltaTime > 0.0001f)
                {
                    Vector3 rawVel = (mouseWorldPos - prevMouseWorldPos) / Time.deltaTime;
                    mouseWorldVelocity = Vector3.Lerp(mouseWorldVelocity, rawVel, Time.deltaTime * 15f);
                }
                prevMouseWorldPos = mouseWorldPos;
            }
        }

        private void HandlePlayerInputs()
        {
            // 1. Arrow Keys: Fine-tune arm offset (disabled in 3D mode where arrows also steer)
            float arrowX = 0f;
            float arrowY = 0f;
            if (!Is3DMode)
            {
#if ENABLE_INPUT_SYSTEM
                if (Keyboard.current != null)
                {
                    var k = Keyboard.current;
                    if (k.upArrowKey.isPressed) arrowY += 1f;
                    if (k.downArrowKey.isPressed) arrowY -= 1f;
                    if (k.leftArrowKey.isPressed) arrowX -= 1f;
                    if (k.rightArrowKey.isPressed) arrowX += 1f;
                }
#else
                if (Input.GetKey(KeyCode.UpArrow)) arrowY += 1f;
                if (Input.GetKey(KeyCode.DownArrow)) arrowY -= 1f;
                if (Input.GetKey(KeyCode.LeftArrow)) arrowX -= 1f;
                if (Input.GetKey(KeyCode.RightArrow)) arrowX += 1f;
#endif
            }
            directionalOffset.x += arrowX * arrowNudgeSpeed * Time.deltaTime;
            directionalOffset.y += arrowY * arrowNudgeSpeed * Time.deltaTime;
            directionalOffset.x = Mathf.Clamp(directionalOffset.x, -2.5f, 2.5f);
            directionalOffset.y = Mathf.Clamp(directionalOffset.y, -2.5f, 2.5f);

            if (Mathf.Abs(arrowX) < 0.01f) directionalOffset.x = Mathf.MoveTowards(directionalOffset.x, 0f, Time.deltaTime * 1.5f);
            if (Mathf.Abs(arrowY) < 0.01f) directionalOffset.y = Mathf.MoveTowards(directionalOffset.y, 0f, Time.deltaTime * 1.5f);

            // 3. Smart Claw Actions:
            // - Holding cargo: Left-Click / F (or Space in 2.5D) releases immediately
            // - Hovering highlighted cargo: 1-click grabs immediately (no awkward double-click)
            // - Empty air: Left-Click toggles open/close, Right-Click closes
            bool primaryPressed = false;
            bool secondaryPressed = false;

#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            var kb = Keyboard.current;
            bool keyToggle = Is3DMode
                ? (kb != null && kb.fKey.wasPressedThisFrame)
                : (kb != null && kb.spaceKey.wasPressedThisFrame);

            primaryPressed = keyToggle || (m != null && m.leftButton.wasPressedThisFrame);
            secondaryPressed = (m != null && m.rightButton.wasPressedThisFrame);
#else
            bool keyToggle = Is3DMode ? Input.GetKeyDown(KeyCode.F) : Input.GetKeyDown(KeyCode.Space);
            primaryPressed = keyToggle || Input.GetMouseButtonDown(0);
            secondaryPressed = Input.GetMouseButtonDown(1);
#endif

            if (primaryPressed)
            {
                if (attachedCargo != null)
                {
                    OpenClaw();
                }
                else if (hoveredCargo != null)
                {
                    CloseClaw();
                }
                else
                {
                    if (isClawOpen) CloseClaw();
                    else OpenClaw();
                }
            }
            else if (secondaryPressed)
            {
                CloseClaw();
            }
        }

        /// <summary>
        /// Solves 2-bone Inverse Kinematics on the 2.5D XY plane so the 3D robotic arm
        /// points and bends smoothly towards the target or cargo.
        /// </summary>
        private void SolveArmInverseKinematics()
        {
            if (shoulderPivot == null || elbowPivot == null || wristPivot == null) return;

            Vector3 shoulderPos = shoulderPivot.position;

            // Direction from shoulder to mouse cursor
            Vector3 aimDir = mouseWorldPos - shoulderPos;
            if (!Is3DMode)
            {
                aimDir.z = 0f;
            }

            float dist = aimDir.magnitude;
            if (dist > maxReach) aimDir = aimDir.normalized * maxReach;
            if (dist < minReach) aimDir = aimDir.normalized * minReach;

            // Restrict upper elevation so it stays beneath the rotor disk
            if (aimDir.y > -0.05f) aimDir.y = -0.05f;

            // Direct player mouse aim (NO MAGNET EFFECT - 100% free manual control)
            desiredArmTarget = shoulderPos + aimDir + directionalOffset;
            if (!Is3DMode)
            {
                desiredArmTarget.z = targetZ;
            }

            // Check hovered cargo within grab radius & activate target highlight
            GrabbableObject nextHovered = (attachedCargo == null) ? FindNearestGrabbable(ClawPosition, grabRadius) : null;
            if (nextHovered != previousHoveredCargo)
            {
                if (previousHoveredCargo != null) previousHoveredCargo.SetTargeted(false);
                if (nextHovered != null) nextHovered.SetTargeted(true);
                previousHoveredCargo = nextHovered;
            }
            hoveredCargo = nextHovered;

            // Smooth target position
            currentArmTarget = Vector3.SmoothDamp(currentArmTarget, desiredArmTarget, ref armTargetVelocity, armAimSmoothTime);
            if (!Is3DMode)
            {
                currentArmTarget.z = targetZ;
            }

            // 2-Bone IK calculation (Fixed natural rigid length - NO STRETCHING)
            Vector3 targetDelta = currentArmTarget - shoulderPos;
            if (!Is3DMode)
            {
                targetDelta.z = 0f;
            }
            float targetDist = targetDelta.magnitude;
            if (targetDist < 0.01f) return;

            float l1 = naturalUpperArmLength;
            float l2 = naturalForearmLength;

            // Strict clamp to physical reach of the 3D model
            float d = Mathf.Clamp(targetDist, Mathf.Abs(l1 - l2) + 0.02f, (l1 + l2) - 0.002f);

            // Law of Cosines:
            float cosAlpha = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            float alpha = Mathf.Acos(cosAlpha) * Mathf.Rad2Deg;

            // 1. Shoulder alignment using FromToRotation (Locked at 1.0 scale)
            Vector3 bendAxis = Vector3.forward;
            if (Is3DMode)
            {
                bendAxis = Vector3.Cross(targetDelta.normalized, Vector3.up);
                if (bendAxis.sqrMagnitude < 0.001f) bendAxis = transform.right;
                bendAxis.Normalize();
            }

            Vector3 targetUpperArmDir = Quaternion.AngleAxis(-alpha, bendAxis) * targetDelta.normalized;
            Quaternion desiredShoulderRot = Quaternion.FromToRotation(initialUpperArmVector.normalized, targetUpperArmDir) * initialShoulderWorldRot;

            // 2. Elbow alignment bending towards wrist target (Locked at 1.0 scale)
            Vector3 currentElbowPos = shoulderPos + targetUpperArmDir * l1;
            Vector3 targetForearmDir = (currentArmTarget - currentElbowPos).normalized;
            Quaternion desiredElbowRot = Quaternion.FromToRotation(initialForearmVector.normalized, targetForearmDir) * initialElbowWorldRot;

            // 3. Wrist alignment pointing towards target
            Quaternion desiredWristRot = Quaternion.FromToRotation(initialWristForwardVector, targetForearmDir) * initialWristWorldRot;

            // Mechanical servo Slerp so joints feel weighty and robotic instead of 1:1 mouse snapping
            float jointLerpT = 1f - Mathf.Exp(-armJointLerpSpeed * Time.deltaTime);
            shoulderPivot.rotation = Quaternion.Slerp(shoulderPivot.rotation, desiredShoulderRot, jointLerpT);
            shoulderPivot.localScale = Vector3.one;

            elbowPivot.rotation = Quaternion.Slerp(elbowPivot.rotation, desiredElbowRot, jointLerpT);
            elbowPivot.localScale = Vector3.one;

            wristPivot.rotation = Quaternion.Slerp(wristPivot.rotation, desiredWristRot, jointLerpT);
        }

        /// <summary>
        /// Smoothly animates the 3 claw fingers rotating outwards (wide open) or inwards (closed).
        /// </summary>
        private void AnimateClawFingers()
        {
            float targetOpen = isClawOpen ? 1.0f : (attachedCargo != null ? (fingerHoldAngle / Mathf.Max(1f, fingerOpenAngle)) : 0.0f);
            currentClawOpenAmount = Mathf.MoveTowards(currentClawOpenAmount, targetOpen, Time.deltaTime * fingerAnimationSpeed);

            Quaternion wristDelta = (wristPivot != null) ? (wristPivot.rotation * Quaternion.Inverse(initialWristWorldRot)) : Quaternion.identity;

            for (int i = 0; i < fingerRigs.Count; i++)
            {
                var rig = fingerRigs[i];
                if (rig == null || rig.pivot == null) continue;

                float angle = currentClawOpenAmount * fingerOpenAngle;
                Vector3 currentHingeAxis = wristDelta * rig.hingeAxis;
                rig.pivot.rotation = Quaternion.AngleAxis(angle, currentHingeAxis) * (wristDelta * rig.initialWorldRot);
            }
        }

        public void OpenClaw()
        {
            isClawOpen = true;
            ReleaseAttachedCargo();
            Debug.Log("<b><color=#00FF7F>[DroneHook]</color></b> Garras mecánicas ABIERTAS (Claw Opened).");
        }

        public void CloseClaw()
        {
            isClawOpen = false;

            // Grab nearest cargo if within reach of the claw grip pocket
            GrabbableObject candidate = hoveredCargo ?? FindNearestGrabbable(ClawPosition, grabRadius);
            if (candidate != null)
            {
                AttachCargo(candidate);
            }
            Debug.Log("<b><color=#FFD700>[DroneHook]</color></b> Garras mecánicas CERRADAS (Claw Closed).");
        }

        private GrabbableObject FindNearestGrabbable(Vector3 searchCenter, float radius)
        {
            Collider[] hits = Physics.OverlapSphere(searchCenter, radius);
            GrabbableObject best = null;
            float closest = float.MaxValue;

            foreach (var hit in hits)
            {
                GrabbableObject g = hit.GetComponentInParent<GrabbableObject>();
                if (g != null && !g.IsGrabbed)
                {
                    float d = Vector3.Distance(searchCenter, g.AttachPoint.position);
                    if (d < closest)
                    {
                        closest = d;
                        best = g;
                    }
                }
            }
            return best;
        }

        private void AttachCargo(GrabbableObject cargo)
        {
            if (previousHoveredCargo != null)
            {
                previousHoveredCargo.SetTargeted(false);
                previousHoveredCargo = null;
            }
            hoveredCargo = null;

            attachedCargo = cargo;
            cargo.OnGrabbed(clawGripSocket != null ? clawGripSocket : wristPivot);

            // Disable gravity on the cargo while held (the drone simulates the payload weight)
            // and ignore drone <-> cargo collisions so the claw holds it cleanly with zero jitter
            if (cargo.Rigidbody != null)
            {
                cargo.Rigidbody.useGravity = false;
                cargo.Rigidbody.angularVelocity = Vector3.zero;
            }

            heldCargoColliders = cargo.GetComponentsInChildren<Collider>(true);
            SetDroneCargoCollisionIgnored(true);

            if (droneRb != null)
            {
#if UNITY_6000_0_OR_NEWER
                prevDroneVelocity = droneRb.linearVelocity;
#else
                prevDroneVelocity = droneRb.velocity;
#endif
            }
            smoothedCargoAccel = Vector3.zero;

            // Tactile weight droop dip on the drone when latching onto cargo
            if (droneController != null)
            {
                float cargoMass = cargo.Rigidbody != null ? cargo.Rigidbody.mass : 1.5f;
                droneController.TriggerWeightDroop(cargoMass);
            }

            Debug.Log($"<b><color=#00E5FF>[DroneHook]</color></b> Objeto sujetado firmemente en la garra: [{cargo.name}]");
        }

        private void ReleaseAttachedCargo()
        {
            if (attachedCargo != null)
            {
                SetDroneCargoCollisionIgnored(false);
                heldCargoColliders = null;

                attachedCargo.OnReleased();

                if (attachedCargo.Rigidbody != null)
                {
                    // Restore gravity immediately upon release
                    attachedCargo.Rigidbody.useGravity = true;

                    Vector3 releaseVelocity = Vector3.zero;
                    if (droneRb != null)
                    {
#if UNITY_6000_0_OR_NEWER
                        releaseVelocity = droneRb.linearVelocity;
#else
                        releaseVelocity = droneRb.velocity;
#endif
                    }

                    // Controlled mouse slingshot fling
                    Vector3 mouseFlick = Vector3.ClampMagnitude(mouseWorldVelocity * flingForceMultiplier * 0.55f, maxFlingBoost);
                    if (!Is3DMode) mouseFlick.z = 0f;
                    releaseVelocity += mouseFlick;

#if UNITY_6000_0_OR_NEWER
                    attachedCargo.Rigidbody.linearVelocity = releaseVelocity;
#else
                    attachedCargo.Rigidbody.velocity = releaseVelocity;
#endif
                }

                attachedCargo = null;
            }
        }

        private void SetDroneCargoCollisionIgnored(bool ignore)
        {
            if (droneColliders == null || heldCargoColliders == null) return;

            for (int i = 0; i < droneColliders.Length; i++)
            {
                Collider dc = droneColliders[i];
                if (dc == null) continue;
                for (int j = 0; j < heldCargoColliders.Length; j++)
                {
                    Collider cc = heldCargoColliders[j];
                    if (cc == null || cc.isTrigger) continue;
                    Physics.IgnoreCollision(dc, cc, ignore);
                }
            }
        }

        private void UpdateVisualFeedback()
        {
            // Aiming Laser from wrist/claw to mouse target
            if (aimingLaser != null && showAimingLaser)
            {
                aimingLaser.enabled = (attachedCargo == null);
                if (aimingLaser.enabled && wristPivot != null)
                {
                    aimingLaser.SetPosition(0, wristPivot.position);
                    aimingLaser.SetPosition(1, currentArmTarget);

                    Color targetColor = (hoveredCargo != null) ? laserLockedColor : laserIdleColor;
                    aimingLaser.startColor = targetColor;
                    aimingLaser.endColor = targetColor;
                }
            }

            // LED Ring Color Feedback
            if (ledRingRenderer != null)
            {
                Color ledColor = isClawOpen ? ledOpenColor :
                                (attachedCargo != null ? ledCarryingColor : ledClosedColor);

                if (ledRingRenderer.material.HasProperty("_EmissionColor"))
                {
                    ledRingRenderer.material.SetColor("_EmissionColor", ledColor * 1.5f);
                    ledRingRenderer.material.EnableKeyword("_EMISSION");
                }
                else if (ledRingRenderer.material.HasProperty("_BaseColor"))
                {
                    ledRingRenderer.material.SetColor("_BaseColor", ledColor);
                }
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (wristPivot != null)
            {
                Gizmos.color = isClawOpen ? Color.green : Color.yellow;
                Gizmos.DrawWireSphere(wristPivot.position, grabRadius);
            }
        }
    }
}
