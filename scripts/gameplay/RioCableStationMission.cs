using Godot;

namespace Wardline;

/// <summary>
/// The Cable Car Station: the replayable operation of a late-game place. The player crosses the route, destroys the control
/// beacon to open the gate and leaves through it. Uses the shared beacon template; only the layout and text are specific.
/// </summary>
public partial class RioCableStationMission : BeaconOperationMission
{
    /// <summary>Matches the operation id the city's catalog generates for this level.</summary>
    protected override string OperationId => "op_rio";
    /// <inheritdoc/>
    protected override string CityOperationTitle => "The Cable Car Station";
    /// <inheritdoc/>
    protected override Rect2I WorldBounds => new(0, -1300, 6000, 2120);
    /// <inheritdoc/>
    protected override Vector2 StartPosition => new(220f, 360f - FeetOffset);
    /// <inheritdoc/>
    protected override Vector2 BeaconPosition => new(4800f, -280f);
    /// <inheritdoc/>
    protected override Vector2 ExitPosition => new(5650f, -280f);
    /// <inheritdoc/>
    protected override string ApproachObjective => "Climb the cable car station";
    /// <inheritdoc/>
    protected override string BeaconObjective => "Destroy the station's control beacon";
    /// <inheritdoc/>
    protected override float BeaconZoneX => 3700f;
    /// <inheritdoc/>
    protected override string CompletionLine => "OPERATION COMPLETE  /  THE CABLE CAR STATION";
    /// <inheritdoc/>
    protected override string IntroLine() => "AXIOM-7: The occupation is running the hill's cable cars from this station. Get to the top and cut the control beacon.";

    /// <summary>Builds the west wall, the ground, the platforms up to the beacon deck, the gate and the east wall.</summary>
    protected override void BuildGeometry()
    {
        AddPlatform(-160f, WorldBounds.Position.Y, 160f, 2400f, PalaceSurface.Wall);
        Ground(0f, 360f, 1600f);
        AddPlatform(1560f, 200f, 780f, 40f);
        AddPlatform(2280f, 40f, 860f, 40f);
        AddPlatform(3080f, -160f, 860f, 40f);
        AddPlatform(3880f, -240f, 2060f, 40f);
        AddOperationGate(5280f, -240f);
        AddPlatform(5940f, WorldBounds.Position.Y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
    }

    /// <summary>Four sentries along the route; they drop onto the platforms below them.</summary>
    protected override void SpawnEnemies()
    {
        var at = new[] { new Vector2(900, 60), new Vector2(2000, -100), new Vector2(3500, -460), new Vector2(4400, -540) };
        for (int i = 0; i < at.Length; i++) AddSentry($"Sentry{i + 1:00}", at[i], i >= 2 ? 90f : 70f);
    }
}
