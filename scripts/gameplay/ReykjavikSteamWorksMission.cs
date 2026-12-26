using Godot;

namespace Wardline;

/// <summary>
/// The Steam Works: the replayable operation of a late-game place. The player crosses the route, destroys the control
/// beacon to open the gate and leaves through it. Uses the shared beacon template; only the layout and text are specific.
/// </summary>
public partial class ReykjavikSteamWorksMission : BeaconOperationMission
{
    /// <summary>Matches the operation id the city's catalog generates for this level.</summary>
    protected override string OperationId => "op_reykjavik";
    /// <inheritdoc/>
    protected override string CityOperationTitle => "The Steam Works";
    /// <inheritdoc/>
    protected override Rect2I WorldBounds => new(0, -1300, 6000, 2120);
    /// <inheritdoc/>
    protected override Vector2 StartPosition => new(220f, 360f - FeetOffset);
    /// <inheritdoc/>
    protected override Vector2 BeaconPosition => new(4850f, -320f);
    /// <inheritdoc/>
    protected override Vector2 ExitPosition => new(5650f, -320f);
    /// <inheritdoc/>
    protected override string ApproachObjective => "Cross the steam works";
    /// <inheritdoc/>
    protected override string BeaconObjective => "Destroy the works' control beacon";
    /// <inheritdoc/>
    protected override float BeaconZoneX => 3750f;
    /// <inheritdoc/>
    protected override string CompletionLine => "OPERATION COMPLETE  /  THE STEAM WORKS";
    /// <inheritdoc/>
    protected override string IntroLine() => "AXIOM-7: They are bleeding the field's heat into something we cannot see. Reach the control tower and cut the beacon.";

    /// <summary>Builds the west wall, the ground, the platforms up to the beacon deck, the gate and the east wall.</summary>
    protected override void BuildGeometry()
    {
        AddPlatform(-160f, WorldBounds.Position.Y, 160f, 2400f, PalaceSurface.Wall);
        Ground(0f, 360f, 2000f);
        AddPlatform(1920f, 220f, 700f, 40f);
        AddPlatform(2540f, 60f, 760f, 40f);
        AddPlatform(3220f, -120f, 700f, 40f);
        AddPlatform(3840f, -280f, 2100f, 40f);
        AddOperationGate(5280f, -280f);
        AddPlatform(5940f, WorldBounds.Position.Y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
    }

    /// <summary>Four sentries along the route; they drop onto the platforms below them.</summary>
    protected override void SpawnEnemies()
    {
        var at = new[] { new Vector2(1000, 60), new Vector2(2300, -100), new Vector2(3700, -440), new Vector2(4500, -580) };
        for (int i = 0; i < at.Length; i++) AddSentry($"Sentry{i + 1:00}", at[i], i >= 2 ? 90f : 70f);
    }
}
