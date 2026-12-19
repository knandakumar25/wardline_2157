#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// the storm observatory raid. Climb the route, destroy the control beacon and leave through the gate.
    /// Uses the shared <see cref="BeaconOperationMission"/> rules; only the layout and text are specific to this operation.
    /// </summary>
    public sealed class StormObservatoryMission : BeaconOperationMission
    {
        /// <summary>Matches the operation id the city's <see cref="CitySpec"/> generates.</summary>
        protected override string OperationId => "side_op_storm_observatory";
        /// <summary>Playable rectangle of the level, in level units.</summary>
        protected override RectInt WorldBounds => new(0, -1300, 6000, 2120);
        /// <summary>Where the player starts, on the opening ground.</summary>
        protected override Vector2 StartPosition => new(220f, 320f);
        /// <summary>Where the control beacon stands.</summary>
        protected override Vector2 BeaconPosition => new(4900f, -340f);
        /// <summary>Where the exit gate stands.</summary>
        protected override Vector2 ExitPosition => new(5650f, -340f);
        /// <summary>Objective text shown while approaching the beacon.</summary>
        protected override string ApproachObjective => "Climb to the observatory";
        /// <summary>Objective text shown at the beacon.</summary>
        protected override string BeaconObjective => "Destroy the observatory's control beacon";
        /// <summary>Horizontal position where the beacon objective starts.</summary>
        protected override float BeaconZoneX => 3800f;
        /// <summary>Banner shown when the operation is finished.</summary>
        protected override string CompletionLine => "OPERATION COMPLETE  /  STORM OBSERVATORY RAID";
        /// <summary>Opening briefing line.</summary>
        protected override string IntroLine() => "AXIOM-7: The dome is aiming a weather weapon at the city. Climb to the roof and cut the control beacon.";

        /// <summary>Builds the walls, ground and platforms of this level.</summary>
        protected override void BuildGeometry()
        {
            AddPlatform(-160f, WorldBounds.y, 160f, 2400f, PalaceSurface.Wall);
            Ground(0f, 360f, 1300f);
            AddPlatform(1240f, 240f, 520f, 40f);
            AddPlatform(1700f, 100f, 520f, 40f);
            AddPlatform(2160f, -40f, 560f, 40f);
            AddPlatform(2680f, -180f, 600f, 40f);
            AddPlatform(3220f, -340f, 2720f, 40f);
            AddTimedLaser(4300f, -340f);
            AddOperationGate(5280f, -340f);
            AddPlatform(5940f, WorldBounds.y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
        }
    }
}
