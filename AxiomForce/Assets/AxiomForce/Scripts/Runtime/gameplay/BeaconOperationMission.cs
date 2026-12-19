#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// Shared shape of a city operation: destroy a beacon, open a gate, and reach the exit.
    /// </summary>
    public abstract class BeaconOperationMission : CityOperationMission
    {
        private PalaceObjective _beacon = null!, _exit = null!;
        private PalacePlatform? _gate;

        /// <summary>
        /// The objective line to show. <see cref="CodeLevel"/> rebuilds the shown objective from
        /// <see cref="ComputeObjective"/> on every physics step, so the text has to be kept here and returned from
        /// that method; assigning <c>CurrentObjective</c> directly is overwritten on the next step.
        /// </summary>
        private string _objective = "";

        /// <summary>Returns the operation's current objective: approach, destroy the beacon, then extract.</summary>
        protected override string ComputeObjective() => _objective;

        public bool BeaconDestroyed { get; private set; }

        protected abstract Vector2 BeaconPosition { get; }
        protected abstract Vector2 ExitPosition { get; }
        protected abstract string ApproachObjective { get; }
        protected abstract string BeaconObjective { get; }
        protected abstract float BeaconZoneX { get; }

        protected PalacePlatform Ground(float x, float top, float width, PalaceSurface surface = PalaceSurface.Stone) =>
            AddPlatform(x, top, width, 1400f - top, surface);

        protected void AddOperationGate(float x, float floorTop) =>
            _gate = AddPlatform(x, WorldBounds.y, 40f, floorTop - WorldBounds.y, PalaceSurface.Gate, false, "OperationGate");

        protected void AddTimedLaser(float x, float floorTop)
        {
            AddPlatform(x - 24f, floorTop - 204f, 48f, 28f, PalaceSurface.Stone, false, "LaserBracket");
            var prefab = Resources.Load<GameObject>("Phase10/cyber_laser_grid_2d");
            if (prefab != null)
            {
                var go = Instantiate(prefab, Actors);
                go.transform.localPosition = AxiomForce.Parity.PixelSpace.ToUnity(new Vector2(x, floorTop - 176f));
                if (go.TryGetComponent<CyberLaserGrid2D>(out var laser))
                {
                    laser.BeamLength = 176f;
                    laser.ActiveDuration = 2.0f;
                    laser.InactiveDuration = 2.2f;
                }
            }
        }

        protected override void BuildObjectives()
        {
            var beaconGo = new GameObject("OperationBeacon");
            beaconGo.transform.SetParent(Actors, false);
            _beacon = beaconGo.AddComponent<PalaceObjective>();
            _beacon.Kind = "Beacon";
            _beacon.SetSpawnPosition(BeaconPosition);
            _beacon.Neutralized += () =>
            {
                if (BeaconDestroyed) return;
                BeaconDestroyed = true;
                if (_gate != null) _gate.gameObject.SetActive(false);
                _objective = "Reach the extraction point";
            };

            var exitGo = new GameObject("OperationExit");
            exitGo.transform.SetParent(Actors, false);
            _exit = exitGo.AddComponent<PalaceObjective>();
            _exit.Kind = "Exit";
            _exit.SetSpawnPosition(ExitPosition);
            _objective = ApproachObjective;
        }

        protected override void UpdateMission()
        {
            if (Player == null) return;
            if (!BeaconDestroyed && Player.GlobalPosition.x >= BeaconZoneX)
                _objective = BeaconObjective;
            if (BeaconDestroyed && Vector2.Distance(Player.GlobalPosition, _exit.Position) <= 64f)
                CompleteMission();
        }
    }
}
