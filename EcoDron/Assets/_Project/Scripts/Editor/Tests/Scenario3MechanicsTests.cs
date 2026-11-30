#if UNITY_EDITOR
using System.Collections.Generic;
using EcoDron.Core;
using EcoDron.Drone;
using EcoDron.Gameplay;
using EcoDron.Interaction;
using NUnit.Framework;
using UnityEngine;

namespace EcoDron.Tests.Editor
{
    public class Scenario3MechanicsTests
    {
        private GameObject _testRoot;

        [SetUp]
        public void SetUp()
        {
            _testRoot = new GameObject("[TestRoot_Scenario3]");
        }

        [TearDown]
        public void TearDown()
        {
            if (_testRoot != null)
            {
                Object.DestroyImmediate(_testRoot);
            }
        }

        [Test]
        public void RiverCurrentZone_LinearFlow_DriftsFreeCargo_AndIgnoresGrabbed()
        {
            GameObject zoneGo = new GameObject("LinearCurrent");
            zoneGo.transform.SetParent(_testRoot.transform);
            zoneGo.AddComponent<BoxCollider>();
            RiverCurrentZone zone = zoneGo.AddComponent<RiverCurrentZone>();
            zone.ConfigureLinear(Vector3.right, 3.0f, -0.35f);

            GrabbableObject cargo = CreateTestGrabbable("TestCargo_Linear", new Vector3(0f, -0.7f, 0f), 1.0f);

            for (int i = 0; i < 40; i++)
            {
                zone.ApplyCurrentTo(cargo, 0.02f);
            }

            Assert.Greater(cargo.Rigidbody.linearVelocity.x, 2.4f, "Free cargo should accelerate along +X river current.");
            Assert.Greater(cargo.Rigidbody.linearVelocity.y, 0.0f, "Submerged cargo should receive upward buoyancy velocity.");

            // Grabbing should stop the current from overwriting cargo velocity
            cargo.OnGrabbed(_testRoot.transform);
            cargo.Rigidbody.linearVelocity = Vector3.zero;
            zone.ApplyCurrentTo(cargo, 0.02f);
            Assert.AreEqual(Vector3.zero, cargo.Rigidbody.linearVelocity, "Grabbed cargo must not be pushed by river current.");
        }

        [Test]
        public void RiverCurrentZone_CircularEddy_ProducesTangentialAndCenteringFlow()
        {
            GameObject zoneGo = new GameObject("CircularEddy");
            zoneGo.transform.SetParent(_testRoot.transform);
            zoneGo.transform.position = new Vector3(18f, 0f, 18f);
            zoneGo.AddComponent<BoxCollider>();
            RiverCurrentZone zone = zoneGo.AddComponent<RiverCurrentZone>();
            zone.ConfigureCircularEddy(4.0f, 2.0f, true, -0.35f);

            // Exactly on ring at +X -> clockwise tangent should be -Z
            Vector3 onRing = zone.ComputeFlowVelocityAt(new Vector3(22f, 0f, 18f));
            Assert.AreEqual(0f, onRing.x, 0.01f);
            Assert.AreEqual(-2.0f, onRing.z, 0.01f);

            // Outside ring at +X -> should have inward (-X) centering component
            Vector3 outsideRing = zone.ComputeFlowVelocityAt(new Vector3(24f, 0f, 18f));
            Assert.Less(outsideRing.x, -0.5f, "Circular eddy should gently pull outward cargo back toward eddy radius.");
            Assert.Less(outsideRing.z, -1.5f, "Circular eddy should maintain clockwise tangential flow.");
        }

        [Test]
        public void EntangledGrabbable_StaysAnchoredUntilPulledPastBreakDistance()
        {
            GameObject anchor = new GameObject("VineAnchor");
            anchor.transform.SetParent(_testRoot.transform);
            anchor.transform.position = new Vector3(0f, 3f, 0f);

            GrabbableObject cargo = CreateTestGrabbable("TestCargo_Entangled", anchor.transform.position, 1.4f);
            GameObject vineVisual = new GameObject("VineVisual");
            vineVisual.transform.SetParent(cargo.transform);

            EntangledGrabbable entangled = cargo.gameObject.AddComponent<EntangledGrabbable>();
            entangled.Configure(anchor.transform, 1.15f, 0.30f, vineVisual);

            int freedEvents = 0;
            entangled.OnFreed += _ => freedEvents++;

            // Displace slightly while NOT grabbed -> remains entangled and pulls back toward anchor
            cargo.transform.position = anchor.transform.position + new Vector3(0.35f, 0f, 0f);
            entangled.EvaluateEntanglementStep(0.02f);
            Assert.IsTrue(entangled.IsEntangled);
            Assert.IsTrue(vineVisual.activeSelf);
            Assert.Less(cargo.Rigidbody.linearVelocity.x, 0f, "Un-grabbed entangled cargo should be pulled back toward vine anchor.");

            // Grabbed, light pull below threshold -> still entangled
            cargo.OnGrabbed(_testRoot.transform);
            cargo.transform.position = anchor.transform.position + new Vector3(0.45f, 0f, 0f);
            entangled.EvaluateEntanglementStep(0.02f);
            Assert.IsTrue(entangled.IsEntangled);
            Assert.AreEqual(0, freedEvents);

            // Grabbed, pulled past breakPullDistance -> snaps free!
            cargo.transform.position = anchor.transform.position + new Vector3(1.30f, 0f, 0f);
            entangled.EvaluateEntanglementStep(0.02f);
            Assert.IsFalse(entangled.IsEntangled, "Entangled cargo should snap free past breakPullDistance.");
            Assert.IsFalse(vineVisual.activeSelf, "Vine visual should deactivate once freed.");
            Assert.AreEqual(1, freedEvents, "OnFreed event should fire exactly once.");
        }

        [Test]
        public void EntangledGrabbable_SustainedTug_BreaksFreeAfterDuration()
        {
            GameObject anchor = new GameObject("VineAnchor_Tug");
            anchor.transform.SetParent(_testRoot.transform);
            anchor.transform.position = Vector3.zero;

            GrabbableObject cargo = CreateTestGrabbable("TestCargo_Tug", Vector3.zero, 1.4f);
            EntangledGrabbable entangled = cargo.gameObject.AddComponent<EntangledGrabbable>();
            entangled.Configure(anchor.transform, 1.20f, 0.20f, null);

            cargo.OnGrabbed(_testRoot.transform);
            // Hold at 75% of break distance (0.9m)
            cargo.transform.position = new Vector3(0.90f, 0f, 0f);

            // 0.10s is not enough yet
            for (int i = 0; i < 5; i++) entangled.EvaluateEntanglementStep(0.02f);
            Assert.IsTrue(entangled.IsEntangled, "Should still be entangled before sustainedTugDuration elapses.");

            // Another 0.14s exceeds 0.20s -> breaks free
            for (int i = 0; i < 7; i++) entangled.EvaluateEntanglementStep(0.02f);
            Assert.IsFalse(entangled.IsEntangled, "Should snap free after sustained tug exceeds sustainedTugDuration.");
        }

        [Test]
        public void WindGustZone_CyclicWind_ScalesWithCargoMass()
        {
            GameObject windGo = new GameObject("TestWind");
            windGo.transform.SetParent(_testRoot.transform);
            windGo.AddComponent<BoxCollider>();
            WindGustZone wind = windGo.AddComponent<WindGustZone>();
            wind.Configure(Vector3.left, 1.5f, 3.5f, 4.0f, 0.25f);

            // At t=0 -> base speed (1.5), at t=2 (half-cycle) -> peak speed (3.5)
            Assert.AreEqual(1.5f, wind.EvaluateWindSpeedAtTime(0f), 0.01f);
            Assert.AreEqual(3.5f, wind.EvaluateWindSpeedAtTime(2.0f), 0.01f);

            Vector3 emptyWind = wind.ComputeDroneWindVelocity(0f, 2.0f);
            Vector3 heavyWind = wind.ComputeDroneWindVelocity(3.2f, 2.0f); // 1 + 3.2*0.25 = 1.8x

            Assert.AreEqual(-3.5f, emptyWind.x, 0.01f);
            Assert.AreEqual(-6.3f, heavyWind.x, 0.01f, "Heavy cargo should increase wind drift proportionally.");
        }

        [Test]
        public void RockDeflectorZone_DeflectsFreeCargoLaterally_AndIgnoresGrabbed()
        {
            GameObject rockGo = new GameObject("TestRockDeflector");
            rockGo.transform.SetParent(_testRoot.transform);
            rockGo.transform.position = new Vector3(0f, 0f, 0f);
            rockGo.AddComponent<SphereCollider>();
            RockDeflectorZone deflector = rockGo.AddComponent<RockDeflectorZone>();
            deflector.ConfigureAutoAway(10.0f, 4.5f, Vector3.right);

            // Cargo passing slightly on the +Z side of the rock should deflect toward +Z
            GrabbableObject northCargo = CreateTestGrabbable("NorthCargo", new Vector3(-1f, 0f, 1.2f), 1.0f);
            for (int i = 0; i < 15; i++) deflector.ApplyDeflectionTo(northCargo, 0.02f);
            Assert.Greater(northCargo.Rigidbody.linearVelocity.z, 2.0f, "Cargo on +Z side should deflect further +Z.");

            // Cargo passing slightly on the -Z side should deflect toward -Z
            GrabbableObject southCargo = CreateTestGrabbable("SouthCargo", new Vector3(-1f, 0f, -1.2f), 1.0f);
            for (int i = 0; i < 15; i++) deflector.ApplyDeflectionTo(southCargo, 0.02f);
            Assert.Less(southCargo.Rigidbody.linearVelocity.z, -2.0f, "Cargo on -Z side should deflect further -Z.");

            // Grabbed cargo must not be deflected
            southCargo.OnGrabbed(_testRoot.transform);
            southCargo.Rigidbody.linearVelocity = Vector3.zero;
            deflector.ApplyDeflectionTo(southCargo, 0.02f);
            Assert.AreEqual(Vector3.zero, southCargo.Rigidbody.linearVelocity, "Grabbed cargo must ignore rock deflection.");
        }

        [Test]
        public void RiverTrashFlowController_ReleasesOnCadence_AndRecirculatesMissed()
        {
            GameObject lane1 = new GameObject("Lane1");
            lane1.transform.SetParent(_testRoot.transform);
            lane1.transform.position = new Vector3(-20f, 0f, 2f);

            GameObject lane2 = new GameObject("Lane2");
            lane2.transform.SetParent(_testRoot.transform);
            lane2.transform.position = new Vector3(-20f, 0f, -2f);

            var pool = new List<GrabbableObject>
            {
                CreateTestGrabbable("FlowItem_1", Vector3.zero, 1f),
                CreateTestGrabbable("FlowItem_2", Vector3.zero, 1f),
                CreateTestGrabbable("FlowItem_3", Vector3.zero, 1f)
            };

            GameObject flowGo = new GameObject("TestFlowController");
            flowGo.transform.SetParent(_testRoot.transform);
            RiverTrashFlowController flow = flowGo.AddComponent<RiverTrashFlowController>();
            flow.Configure(pool, new List<Transform> { lane1.transform, lane2.transform }, 2.0f, 2, 30f, new Vector3(4f, 0f, 0f));
            flow.InitializePoolForFlow();

            // Initially 1 item active, 2 waiting
            Assert.AreEqual(1, flow.ActiveInRiverCount);
            Assert.AreEqual(2, flow.WaitingCount);

            // After 0.5s second item releases (reaches maxSimultaneous = 2)
            flow.StepFlow(0.5f);
            Assert.AreEqual(2, flow.ActiveInRiverCount);
            Assert.AreEqual(1, flow.WaitingCount);

            // Even after 5s, maxSimultaneous (2) is respected
            flow.StepFlow(5.0f);
            Assert.AreEqual(2, flow.ActiveInRiverCount);

            // Move item 0 past downstreamRecycleX -> recirculates!
            pool[0].transform.position = new Vector3(32f, 0f, 0f);
            flow.StepFlow(0.1f);
            Assert.AreEqual(1, flow.RecirculatedCount, "Missed river item past downstream X must recirculate.");
        }

        [Test]
        public void LevelObjectiveController_MultiBin_SumsAcrossTwoBins_AndTriggersVictory()
        {
            GameObject objGo = new GameObject("TestObjectiveCtrl");
            objGo.transform.SetParent(_testRoot.transform);
            LevelObjectiveController objective = objGo.AddComponent<LevelObjectiveController>();
            objective.SetTargetTrashCount(2);

            GrabbableObject item1 = CreateTestGrabbable("BinItem_1", Vector3.zero, 1f);
            GrabbableObject item2 = CreateTestGrabbable("BinItem_2", Vector3.right, 1f);

            // Simulate item1 deposited in Bin 1 (count=1) and duplicate trigger ignored
            objective.HandleTrashDeposited(item1, 1);
            objective.HandleTrashDeposited(item1, 1);
            Assert.AreEqual(1, objective.DepositedCount);
            Assert.IsFalse(objective.IsVictoryTriggered);

            // Simulate item2 deposited in Bin 2 (bin2 local count=1, total across bins=2 -> victory!)
            objective.HandleTrashDeposited(item2, 1);
            Assert.AreEqual(2, objective.DepositedCount);
            Assert.IsTrue(objective.IsVictoryTriggered, "Depositing target count across two bins should trigger victory.");
        }

        [Test]
        public void DynamicCameraDirector_3DPanning_SweepsPositionAndRotation()
        {
            GameObject camGo = new GameObject("TestCamDirector");
            camGo.transform.SetParent(_testRoot.transform);
            camGo.AddComponent<Camera>();
            DynamicCameraDirector director = camGo.AddComponent<DynamicCameraDirector>();

            CameraViewPreset panPreset = new CameraViewPreset
            {
                mode = CameraPerspectiveMode.LowAngleHero,
                followOffset = new Vector3(-10f, 3f, -10f),
                lookAtOffset = new Vector3(0f, 1f, 0f),
                useFixedRotation = false,
                panOffsetScale = new Vector3(0.2f, 0.15f, 0.25f),
                maxPanOffset = 4.5f,
                dynamicYawPanDegrees = 14f
            };

            Vector3 anchor = new Vector3(4f, 3f, 0f);
            director.ComputeSinglePresetPose(panPreset, anchor + new Vector3(-5f, 0f, -4f), anchor, out Vector3 posA, out Quaternion rotA);
            director.ComputeSinglePresetPose(panPreset, anchor + new Vector3(5f, 2f, 4f), anchor, out Vector3 posB, out Quaternion rotB);

            float angleDelta = Quaternion.Angle(rotA, rotB);
            Assert.Greater(angleDelta, 5.0f, "3D panning preset should smoothly pan camera rotation as drone moves across the zone.");
            Assert.Greater(Vector3.Distance(posA, posB), 8.0f, "3D panning preset should sweep camera position in 3D.");
        }

        private GrabbableObject CreateTestGrabbable(string name, Vector3 pos, float mass)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(_testRoot.transform);
            go.transform.position = pos;
            go.AddComponent<BoxCollider>();
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            GrabbableObject grabbable = go.AddComponent<GrabbableObject>();

            // Ensure Awake-style fields are initialized in EditMode
            var rbField = typeof(GrabbableObject).GetField("rb", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            rbField?.SetValue(grabbable, rb);
            return grabbable;
        }
    }
}
#endif
