using Godot;

namespace Wardline;

/// <summary>
/// Reservoir Sluice Defense: an optional side mission built on the shared beacon template. The player crosses the route, destroys the
/// control beacon to open the gate and leaves through it. Only the layout and text are specific to this operation.
/// </summary>
public partial class ReservoirSluiceMission : BeaconOperationMission
{
    /// <summary>Matches the operation id the city's catalog generates for this level.</summary>
    protected override string OperationId => "side_op_floodgate_sluice";
    /// <inheritdoc/>
    protected override string CityOperationTitle => "Reservoir Sluice Defense";
    /// <inheritdoc/>
    protected override Rect2I WorldBounds => new(0, -1300, 6000, 2120);
    /// <inheritdoc/>
    protected override Vector2 StartPosition => new(220f, 360f - FeetOffset);
    /// <inheritdoc/>
    protected override Vector2 BeaconPosition => new(4850f, -100f);
    /// <inheritdoc/>
    protected override Vector2 ExitPosition => new(5650f, -100f);
    /// <inheritdoc/>
    protected override string ApproachObjective => "Cross the sluice walkway";
    /// <inheritdoc/>
    protected override string BeaconObjective => "Destroy the sluice control beacon";
    /// <inheritdoc/>
    protected override float BeaconZoneX => 3700f;
    /// <inheritdoc/>
    protected override string CompletionLine => "OPERATION COMPLETE  /  RESERVOIR SLUICE DEFENSE";
    /// <inheritdoc/>
    protected override string IntroLine() => "AXIOM-7: The occupation is draining the reservoir through this sluice. Cross the walkway and cut the control beacon.";

    /// <summary>Builds the west wall, the ground, the platforms up to the beacon deck, the gate and the east wall.</summary>
    protected override void BuildGeometry()
    {
        AddPlatform(-160f, WorldBounds.Position.Y, 160f, 2400f, PalaceSurface.Wall);
        Ground(0f, 360f, 1500f);
        AddPlatform(1440f, 260f, 600f, 40f);
        AddPlatform(1980f, 120f, 640f, 40f);
        AddPlatform(2560f, 0f, 700f, 40f);
        AddPlatform(3200f, -100f, 2740f, 40f);
        AddOperationGate(5280f, -100f);
        AddPlatform(5940f, WorldBounds.Position.Y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
    }

    /// <summary>Four sentries along the route; they drop onto the platforms below them.</summary>
    protected override void SpawnEnemies()
    {
        var at = new[] { new Vector2(900, 60), new Vector2(2300, -180), new Vector2(3700, -340), new Vector2(4300, -340) };
        for (int i = 0; i < at.Length; i++) AddSentry($"Sentry{i + 1:00}", at[i], i >= 2 ? 90f : 70f);
    }
}
