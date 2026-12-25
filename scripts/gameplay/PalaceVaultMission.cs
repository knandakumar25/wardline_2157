using Godot;

namespace Wardline;

/// <summary>
/// Palace Vault Reclamation: an optional side mission built on the shared beacon template. The player crosses the route, destroys the
/// control beacon to open the gate and leaves through it. Only the layout and text are specific to this operation.
/// </summary>
public partial class PalaceVaultMission : BeaconOperationMission
{
    /// <summary>Matches the operation id the city's catalog generates for this level.</summary>
    protected override string OperationId => "side_op_palace_vault";
    /// <inheritdoc/>
    protected override string CityOperationTitle => "Palace Vault Reclamation";
    /// <inheritdoc/>
    protected override Rect2I WorldBounds => new(0, -1300, 6000, 2120);
    /// <inheritdoc/>
    protected override Vector2 StartPosition => new(220f, 200f - FeetOffset);
    /// <inheritdoc/>
    protected override Vector2 BeaconPosition => new(4750f, -180f);
    /// <inheritdoc/>
    protected override Vector2 ExitPosition => new(5650f, -180f);
    /// <inheritdoc/>
    protected override string ApproachObjective => "Descend into the vault";
    /// <inheritdoc/>
    protected override string BeaconObjective => "Destroy the vault's control beacon";
    /// <inheritdoc/>
    protected override float BeaconZoneX => 3600f;
    /// <inheritdoc/>
    protected override string CompletionLine => "OPERATION COMPLETE  /  PALACE VAULT RECLAMATION";
    /// <inheritdoc/>
    protected override string IntroLine() => "AXIOM-7: The vault holds what they took from the old palace. Work through the galleries and cut the control beacon.";

    /// <summary>Builds the west wall, the ground, the platforms up to the beacon deck, the gate and the east wall.</summary>
    protected override void BuildGeometry()
    {
        AddPlatform(-160f, WorldBounds.Position.Y, 160f, 2400f, PalaceSurface.Wall);
        Ground(0f, 200f, 1400f);
        AddPlatform(1340f, 120f, 700f, 40f, PalaceSurface.Wall);
        AddPlatform(2000f, 40f, 800f, 40f);
        AddPlatform(2760f, -60f, 700f, 40f);
        AddPlatform(3420f, -180f, 2520f, 40f);
        AddOperationGate(5280f, -180f);
        AddPlatform(5940f, WorldBounds.Position.Y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
    }

    /// <summary>Four sentries along the route; they drop onto the platforms below them.</summary>
    protected override void SpawnEnemies()
    {
        var at = new[] { new Vector2(800, -100), new Vector2(2300, -260), new Vector2(3800, -480), new Vector2(4400, -480) };
        for (int i = 0; i < at.Length; i++) AddSentry($"Sentry{i + 1:00}", at[i], i >= 2 ? 90f : 70f);
    }
}
