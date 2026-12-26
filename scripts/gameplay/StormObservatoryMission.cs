using Godot;

namespace Wardline;

/// <summary>
/// Storm Observatory Raid: an optional side mission built on the shared beacon template. The player crosses the route, destroys the
/// control beacon to open the gate and leaves through it. Only the layout and text are specific to this operation.
/// </summary>
public partial class StormObservatoryMission : BeaconOperationMission
{
    /// <summary>Matches the operation id the city's catalog generates for this level.</summary>
    protected override string OperationId => "side_op_storm_observatory";
    /// <inheritdoc/>
    protected override string CityOperationTitle => "Storm Observatory Raid";
    /// <inheritdoc/>
    protected override Rect2I WorldBounds => new(0, -1300, 6000, 2120);
    /// <inheritdoc/>
    protected override Vector2 StartPosition => new(220f, 360f - FeetOffset);
    /// <inheritdoc/>
    protected override Vector2 BeaconPosition => new(4900f, -340f);
    /// <inheritdoc/>
    protected override Vector2 ExitPosition => new(5650f, -340f);
    /// <inheritdoc/>
    protected override string ApproachObjective => "Climb to the observatory";
    /// <inheritdoc/>
    protected override string BeaconObjective => "Destroy the observatory's control beacon";
    /// <inheritdoc/>
    protected override float BeaconZoneX => 3800f;
    /// <inheritdoc/>
    protected override string CompletionLine => "OPERATION COMPLETE  /  STORM OBSERVATORY RAID";
    /// <inheritdoc/>
    protected override string IntroLine() => "AXIOM-7: The dome is aiming a weather weapon at the city. Climb to the roof and cut the control beacon.";

    /// <summary>Builds the west wall, the ground, the platforms up to the beacon deck, the gate and the east wall.</summary>
    protected override void BuildGeometry()
    {
        AddPlatform(-160f, WorldBounds.Position.Y, 160f, 2400f, PalaceSurface.Wall);
        Ground(0f, 360f, 1300f);
        AddPlatform(1240f, 240f, 520f, 40f);
        AddPlatform(1700f, 100f, 520f, 40f);
        AddPlatform(2160f, -40f, 560f, 40f);
        AddPlatform(2680f, -180f, 600f, 40f);
        AddPlatform(3220f, -340f, 2720f, 40f);
        AddTimedLaser(4300f, -340f);
        AddOperationGate(5280f, -340f);
        AddPlatform(5940f, WorldBounds.Position.Y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
    }

    /// <summary>Four sentries along the route; they drop onto the platforms below them.</summary>
    protected override void SpawnEnemies()
    {
        var at = new[] { new Vector2(800, 60), new Vector2(2400, -340), new Vector2(3700, -640), new Vector2(4600, -640) };
        for (int i = 0; i < at.Length; i++) AddSentry($"Sentry{i + 1:00}", at[i], i >= 2 ? 90f : 70f);
    }
}
