using Godot;

namespace Wardline;

/// <summary>
/// The Growth Spire Core: an optional side mission built on the shared beacon template. The player crosses the route, destroys the
/// control beacon to open the gate and leaves through it. Only the layout and text are specific to this operation.
/// </summary>
public partial class MothershipGrowthSpireMission : BeaconOperationMission
{
    /// <summary>Matches the operation id the city's catalog generates for this level.</summary>
    protected override string OperationId => "op_mothership_2";
    /// <inheritdoc/>
    protected override string CityOperationTitle => "The Growth Spire Core";
    /// <inheritdoc/>
    protected override Rect2I WorldBounds => new(0, -1300, 6000, 2120);
    /// <inheritdoc/>
    protected override Vector2 StartPosition => new(220f, 360f - FeetOffset);
    /// <inheritdoc/>
    protected override Vector2 BeaconPosition => new(4850f, -300f);
    /// <inheritdoc/>
    protected override Vector2 ExitPosition => new(5650f, -300f);
    /// <inheritdoc/>
    protected override string ApproachObjective => "Climb the growth spire";
    /// <inheritdoc/>
    protected override string BeaconObjective => "Destroy the spire's control beacon";
    /// <inheritdoc/>
    protected override float BeaconZoneX => 3750f;
    /// <inheritdoc/>
    protected override string CompletionLine => "OPERATION COMPLETE  /  THE GROWTH SPIRE CORE";
    /// <inheritdoc/>
    protected override string IntroLine() => "AXIOM-7: The spire feeds the Collective's engines. Climb through the garden decks and cut the control beacon.";

    /// <summary>Builds the west wall, the ground, the platforms up to the beacon deck, the gate and the east wall.</summary>
    protected override void BuildGeometry()
    {
        AddPlatform(-160f, WorldBounds.Position.Y, 160f, 2400f, PalaceSurface.Wall);
        Ground(0f, 360f, 1500f);
        AddPlatform(1440f, 220f, 640f, 40f);
        AddPlatform(2020f, 60f, 640f, 40f);
        AddPlatform(2600f, -100f, 640f, 40f);
        AddPlatform(3180f, -300f, 2760f, 40f);
        AddTimedLaser(4200f, -300f);
        AddOperationGate(5280f, -300f);
        AddPlatform(5940f, WorldBounds.Position.Y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
    }

    /// <summary>Four sentries along the route; they drop onto the platforms below them.</summary>
    protected override void SpawnEnemies()
    {
        var at = new[] { new Vector2(800, 60), new Vector2(2200, -240), new Vector2(3600, -600), new Vector2(4500, -600) };
        for (int i = 0; i < at.Length; i++) AddSentry($"Sentry{i + 1:00}", at[i], i >= 2 ? 90f : 70f);
    }
}
