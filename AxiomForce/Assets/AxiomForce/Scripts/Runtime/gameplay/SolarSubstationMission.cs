#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// the solar substation purge. Climb the route, destroy the control beacon and leave through the gate.
    /// Uses the shared <see cref="BeaconOperationMission"/> rules; only the layout and text are specific to this operation.
    /// </summary>
    public sealed class SolarSubstationMission : BeaconOperationMission
    {
        /// <summary>Matches the operation id the city's <see cref="CitySpec"/> generates.</summary>
        protected override string OperationId => "side_op_solar_station_purge";
        /// <summary>Playable rectangle of the level, in level units.</summary>
        protected override RectInt WorldBounds => new(0, -1300, 6000, 2120);
        /// <summary>Where the player starts, on the opening ground.</summary>
        protected override Vector2 StartPosition => new(220f, 320f);
        /// <summary>Where the control beacon stands.</summary>
        protected override Vector2 BeaconPosition => new(4950f, -260f);
        /// <summary>Where the exit gate stands.</summary>
        protected override Vector2 ExitPosition => new(5650f, -260f);
        /// <summary>Objective text shown while approaching the beacon.</summary>
        protected override string ApproachObjective => "Cross the solar field";
        /// <summary>Objective text shown at the beacon.</summary>
        protected override string BeaconObjective => "Destroy the substation's control beacon";
        /// <summary>Horizontal position where the beacon objective starts.</summary>
        protected override float BeaconZoneX => 3900f;
        /// <summary>Banner shown when the operation is finished.</summary>
        protected override string CompletionLine => "OPERATION COMPLETE  /  SOLAR SUBSTATION PURGE";
        /// <summary>Opening briefing line.</summary>
        protected override string IntroLine() => "AXIOM-7: Drones are taking over the substation. Cross the panel field and cut the control beacon.";

        /// <summary>Builds the walls, ground and platforms of this level.</summary>
        protected override void BuildGeometry()
        {
            AddPlatform(-160f, WorldBounds.y, 160f, 2400f, PalaceSurface.Wall);
            Ground(0f, 340f, 1700f);
            AddPlatform(1640f, 220f, 800f, 40f);
            AddPlatform(2380f, 80f, 700f, 40f);
            AddTimedLaser(2900f, 80f);
            AddPlatform(3020f, -100f, 700f, 40f);
            AddPlatform(3660f, -260f, 2280f, 40f);
            AddOperationGate(5280f, -260f);
            AddPlatform(5940f, WorldBounds.y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
        }
    }
}
