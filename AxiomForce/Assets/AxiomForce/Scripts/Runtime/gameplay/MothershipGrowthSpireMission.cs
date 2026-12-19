#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// the Mothership's growth spire core. Climb the route, destroy the control beacon and leave through the gate.
    /// Uses the shared <see cref="BeaconOperationMission"/> rules; only the layout and text are specific to this operation.
    /// </summary>
    public sealed class MothershipGrowthSpireMission : BeaconOperationMission
    {
        /// <summary>Matches the operation id the city's <see cref="CitySpec"/> generates.</summary>
        protected override string OperationId => "op_mothership_2";
        /// <summary>Playable rectangle of the level, in level units.</summary>
        protected override RectInt WorldBounds => new(0, -1300, 6000, 2120);
        /// <summary>Where the player starts, on the opening ground.</summary>
        protected override Vector2 StartPosition => new(220f, 320f);
        /// <summary>Where the control beacon stands.</summary>
        protected override Vector2 BeaconPosition => new(4850f, -300f);
        /// <summary>Where the exit gate stands.</summary>
        protected override Vector2 ExitPosition => new(5650f, -300f);
        /// <summary>Objective text shown while approaching the beacon.</summary>
        protected override string ApproachObjective => "Climb the growth spire";
        /// <summary>Objective text shown at the beacon.</summary>
        protected override string BeaconObjective => "Destroy the spire's control beacon";
        /// <summary>Horizontal position where the beacon objective starts.</summary>
        protected override float BeaconZoneX => 3750f;
        /// <summary>Banner shown when the operation is finished.</summary>
        protected override string CompletionLine => "OPERATION COMPLETE  /  THE GROWTH SPIRE CORE";
        /// <summary>Opening briefing line.</summary>
        protected override string IntroLine() => "AXIOM-7: The spire feeds the Collective's engines. Climb through the garden decks and cut the control beacon.";

        /// <summary>Builds the walls, ground and platforms of this level.</summary>
        protected override void BuildGeometry()
        {
            AddPlatform(-160f, WorldBounds.y, 160f, 2400f, PalaceSurface.Wall);
            Ground(0f, 360f, 1500f);
            AddPlatform(1440f, 220f, 640f, 40f);
            AddPlatform(2020f, 60f, 640f, 40f);
            AddPlatform(2600f, -100f, 640f, 40f);
            AddPlatform(3180f, -300f, 2760f, 40f);
            AddTimedLaser(4200f, -300f);
            AddOperationGate(5280f, -300f);
            AddPlatform(5940f, WorldBounds.y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
        }
    }
}
