#nullable enable
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// the palace vault reclamation. Climb the route, destroy the control beacon and leave through the gate.
    /// Uses the shared <see cref="BeaconOperationMission"/> rules; only the layout and text are specific to this operation.
    /// </summary>
    public sealed class PalaceVaultMission : BeaconOperationMission
    {
        /// <summary>Matches the operation id the city's <see cref="CitySpec"/> generates.</summary>
        protected override string OperationId => "side_op_palace_vault";
        /// <summary>Playable rectangle of the level, in level units.</summary>
        protected override RectInt WorldBounds => new(0, -1300, 6000, 2120);
        /// <summary>Where the player starts, on the opening ground.</summary>
        protected override Vector2 StartPosition => new(220f, 320f);
        /// <summary>Where the control beacon stands.</summary>
        protected override Vector2 BeaconPosition => new(4750f, -180f);
        /// <summary>Where the exit gate stands.</summary>
        protected override Vector2 ExitPosition => new(5650f, -180f);
        /// <summary>Objective text shown while approaching the beacon.</summary>
        protected override string ApproachObjective => "Descend into the vault";
        /// <summary>Objective text shown at the beacon.</summary>
        protected override string BeaconObjective => "Destroy the vault's control beacon";
        /// <summary>Horizontal position where the beacon objective starts.</summary>
        protected override float BeaconZoneX => 3600f;
        /// <summary>Banner shown when the operation is finished.</summary>
        protected override string CompletionLine => "OPERATION COMPLETE  /  PALACE VAULT RECLAMATION";
        /// <summary>Opening briefing line.</summary>
        protected override string IntroLine() => "AXIOM-7: The vault holds what they took from the old palace. Work through the galleries and cut the control beacon.";

        /// <summary>Builds the walls, ground and platforms of this level.</summary>
        protected override void BuildGeometry()
        {
            AddPlatform(-160f, WorldBounds.y, 160f, 2400f, PalaceSurface.Wall);
            Ground(0f, 200f, 1400f);
            AddPlatform(1340f, 120f, 700f, 40f, PalaceSurface.Wall);
            AddPlatform(2000f, 40f, 800f, 40f);
            AddPlatform(2760f, -60f, 700f, 40f);
            AddPlatform(3420f, -180f, 2520f, 40f);
            AddOperationGate(5280f, -180f);
            AddPlatform(5940f, WorldBounds.y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
        }
    }
}
