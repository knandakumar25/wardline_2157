using Godot;

namespace Wardline;

/// <summary>
/// Solar Substation Purge: an optional side mission built on the shared beacon template. The player crosses the route, destroys the
/// control beacon to open the gate and leaves through it. Only the layout and text are specific to this operation.
/// </summary>
public partial class SolarSubstationMission : BeaconOperationMission
{
    /// <summary>Matches the operation id the city's catalog generates for this level.</summary>
    protected override string OperationId => "side_op_solar_station_purge";
    /// <inheritdoc/>
    protected override string CityOperationTitle => "Solar Substation Purge";
    /// <inheritdoc/>
    protected override Rect2I WorldBounds => new(0, -1300, 6000, 2120);
    /// <inheritdoc/>
    protected override Vector2 StartPosition => new(220f, 340f - FeetOffset);
    /// <inheritdoc/>
    protected override Vector2 BeaconPosition => new(4950f, -260f);
    /// <inheritdoc/>
    protected override Vector2 ExitPosition => new(5650f, -260f);
    /// <inheritdoc/>
    protected override string ApproachObjective => "Cross the solar field";
    /// <inheritdoc/>
    protected override string BeaconObjective => "Destroy the substation's control beacon";
    /// <inheritdoc/>
    protected override float BeaconZoneX => 3900f;
    /// <inheritdoc/>
    protected override string CompletionLine => "OPERATION COMPLETE  /  SOLAR SUBSTATION PURGE";
    /// <inheritdoc/>
    protected override string IntroLine() => "AXIOM-7: Drones are taking over the substation. Cross the panel field and cut the control beacon.";

    /// <summary>Builds the west wall, the ground, the platforms up to the beacon deck, the gate and the east wall.</summary>
    protected override void BuildGeometry()
    {
        AddPlatform(-160f, WorldBounds.Position.Y, 160f, 2400f, PalaceSurface.Wall);
        Ground(0f, 340f, 1700f);
        AddPlatform(1640f, 220f, 800f, 40f);
        AddPlatform(2380f, 80f, 700f, 40f);
        AddTimedLaser(2900f, 80f);
        AddPlatform(3020f, -100f, 700f, 40f);
        AddPlatform(3660f, -260f, 2280f, 40f);
        AddOperationGate(5280f, -260f);
        AddPlatform(5940f, WorldBounds.Position.Y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
    }

    /// <summary>Four sentries along the route; they drop onto the platforms below them.</summary>
    protected override void SpawnEnemies()
    {
        var at = new[] { new Vector2(900, 40), new Vector2(2000, -80), new Vector2(3400, -400), new Vector2(4400, -560) };
        for (int i = 0; i < at.Length; i++) AddSentry($"Sentry{i + 1:00}", at[i], i >= 2 ? 90f : 70f);
    }
}
