#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// the Xelthara Mothership's singularity engine core. Climb the route, destroy the control beacon and leave through the gate.
    /// Uses the shared <see cref="BeaconOperationMission"/> rules; only the layout and text are specific to this operation.
    /// </summary>
    public sealed class MothershipEngineCoreMission : BeaconOperationMission
    {
        /// <summary>Matches the operation id the city's <see cref="CitySpec"/> generates.</summary>
        protected override string OperationId => "op_mothership";
        /// <summary>Playable rectangle of the level, in level units.</summary>
        protected override RectInt WorldBounds => new(0, -1300, 6000, 2120);
        /// <summary>Where the player starts, on the opening ground.</summary>
        protected override Vector2 StartPosition => new(220f, 320f);
        /// <summary>Where the control beacon stands.</summary>
        protected override Vector2 BeaconPosition => new(4900f, -120f);
        /// <summary>Where the exit gate stands.</summary>
        protected override Vector2 ExitPosition => new(5650f, -120f);
        /// <summary>Objective text shown while approaching the beacon.</summary>
        protected override string ApproachObjective => "Cross the engine gantry";
        /// <summary>Objective text shown at the beacon.</summary>
        protected override string BeaconObjective => "Destroy the engine's control beacon";
        /// <summary>Horizontal position where the beacon objective starts.</summary>
        protected override float BeaconZoneX => 3600f;
        /// <summary>Banner shown when the operation is finished.</summary>
        protected override string CompletionLine => "OPERATION COMPLETE  /  THE SINGULARITY ENGINE";
        /// <summary>Opening briefing line.</summary>
        protected override string IntroLine() => "AXIOM-7: The core is the Collective's heart. Cross the gantry and cut the control beacon before it collapses.";

        /// <summary>Builds the walls, ground and platforms of this level.</summary>
        protected override void BuildGeometry()
        {
            AddPlatform(-160f, WorldBounds.y, 160f, 2400f, PalaceSurface.Wall);
            Ground(0f, 360f, 2200f);
            AddPlatform(2140f, 260f, 800f, 40f);
            AddPlatform(2860f, 100f, 900f, 40f);
            AddPlatform(3680f, -80f, 2260f, 40f);
            AddOperationGate(5280f, -80f);
            AddPlatform(5940f, WorldBounds.y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
        }
    }
}
