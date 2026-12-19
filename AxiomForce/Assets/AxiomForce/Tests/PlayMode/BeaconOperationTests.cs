#nullable enable
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// The beacon operations ("destroy the beacon, open the gate, reach the exit"), checked on
    /// <see cref="BeirutCedarDepotMission"/>, which stands for all fifteen missions built on
    /// <see cref="BeaconOperationMission"/>. Two faults were found by playing it: the beacon had no area for attacks to
    /// hit, so it could never be destroyed, and the HUD never moved off the default "Reach the end of the mission".
    /// </summary>
    public sealed class BeaconOperationTests
    {
        private GameObject _root = null!;
        private BeirutCedarDepotMission _mission = null!;

        /// <summary>Starts from a clean physics world and no leftover managers.</summary>
        [SetUp]
        public void SetUp()
        {
            if (ManagerRoot.Instance != null) Object.DestroyImmediate(ManagerRoot.Instance.gameObject);
            AxPhysicsWorld.Reset();
        }

        /// <summary>Removes the mission and restores the campaign selection other tests expect.</summary>
        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.Destroy(_root);
            AxPhysicsWorld.Reset();
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
        }

        /// <summary>Builds the mission, lets it start and skips any arrival cutscene.</summary>
        private IEnumerator StartMission()
        {
            CampaignProgress.PrepareMission(1, "Cyber Shogun");
            _root = new GameObject("beirut_cedar_depot");
            _mission = _root.AddComponent<BeirutCedarDepotMission>();
            yield return null;
            var intro = _root.GetComponentInChildren<CutsceneOverlayBase>(true);
            if (_mission.ArrivalActive && intro != null) intro.Finish();
            yield return null;
        }

        /// <summary>The beacon needs a hurtbox on the layer the player's attacks hit, and it must stand where it was placed.</summary>
        [UnityTest]
        public IEnumerator BeaconHasAnAreaThatAttacksCanHit()
        {
            yield return StartMission();
            var beacon = _root.GetComponentsInChildren<PalaceObjective>(true).Single(o => o.Kind == "Beacon");
            var area = beacon.GetComponentInChildren<AxArea2D>();
            Assert.That(area, Is.Not.Null, "a beacon with no area cannot be hit, so the gate would never open");
            Assert.That(area!.Body.CollisionLayer, Is.EqualTo(2u), "layer 2 is the one the player's attack looks for");
            Assert.That(area.transform.parent, Is.EqualTo(beacon.transform),
                "the player's melee check reads the damageable from the area's parent, so the area must be a child of the beacon");
            Assert.That(area.transform.parent.GetComponent<IDamageable>(), Is.Not.Null, "what the melee check would damage");
            Assert.That(beacon.Position.x, Is.EqualTo(4800f).Within(0.5f), "the beacon stays at its placed position");
            Assert.That(area.GlobalPosition.x, Is.EqualTo(4800f).Within(0.5f), "the area stands on the beacon, not at the origin");
        }

        /// <summary>The exit is not a beacon and must not get a hurtbox.</summary>
        [UnityTest]
        public IEnumerator ExitHasNoHurtbox()
        {
            yield return StartMission();
            var exit = _root.GetComponentsInChildren<PalaceObjective>(true).Single(o => o.Kind == "Exit");
            Assert.That(exit.GetComponentInChildren<AxArea2D>(), Is.Null);
        }

        /// <summary>
        /// The objective line follows the mission: approach text first, the beacon text past the beacon zone, and the
        /// extraction text once the beacon is down, which also removes the gate.
        /// </summary>
        [UnityTest]
        public IEnumerator ObjectiveFollowsTheMission()
        {
            yield return StartMission();

            _mission.StepPhysics(0.016f);
            Assert.That(_mission.CurrentObjective, Is.EqualTo("Cross the cedar depot"));

            _mission.Player.ResetAtCheckpoint(new Vector2(3800f, -118f));
            _mission.StepPhysics(0.016f);
            Assert.That(_mission.CurrentObjective, Is.EqualTo("Destroy the depot's control beacon"));

            var beacon = _root.GetComponentsInChildren<PalaceObjective>(true).Single(o => o.Kind == "Beacon");
            beacon.TakeDamage(1000f);
            _mission.StepPhysics(0.016f);
            Assert.That(_mission.BeaconDestroyed, Is.True);
            Assert.That(_mission.CurrentObjective, Is.EqualTo("Reach the extraction point"));
            Assert.That(_root.GetComponentsInChildren<Transform>(true).Single(t => t.name == "OperationGate").gameObject.activeSelf,
                Is.False, "destroying the beacon opens the gate");
        }
    }
}
