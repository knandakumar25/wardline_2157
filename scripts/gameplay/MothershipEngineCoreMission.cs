using Godot;

namespace Wardline;

/// <summary>
/// The Singularity Engine: the replayable operation of a late-game place. The player crosses the route, destroys the control
/// beacon to open the gate and leaves through it. Uses the shared beacon template; only the layout and text are specific.
/// </summary>
public partial class MothershipEngineCoreMission : BeaconOperationMission
{
    /// <summary>Matches the operation id the city's catalog generates for this level.</summary>
    protected override string OperationId => "op_mothership";
    /// <inheritdoc/>
    protected override string CityOperationTitle => "The Singularity Engine";
    /// <inheritdoc/>
    protected override Rect2I WorldBounds => new(0, -1300, 6000, 2120);
    /// <inheritdoc/>
    protected override Vector2 StartPosition => new(220f, 360f - FeetOffset);
    /// <inheritdoc/>
    protected override Vector2 BeaconPosition => new(4900f, -120f);
    /// <inheritdoc/>
    protected override Vector2 ExitPosition => new(5650f, -120f);
    /// <inheritdoc/>
    protected override string ApproachObjective => "Cross the engine gantry";
    /// <inheritdoc/>
    protected override string BeaconObjective => "Destroy the engine's control beacon";
    /// <inheritdoc/>
    protected override float BeaconZoneX => 3600f;
    /// <inheritdoc/>
    protected override string CompletionLine => "OPERATION COMPLETE  /  THE SINGULARITY ENGINE";
    /// <inheritdoc/>
    protected override string IntroLine() => "AXIOM-7: The core is the Collective's heart. Cross the gantry and cut the control beacon before it collapses.";

    /// <summary>Builds the west wall, the ground, the platforms up to the beacon deck, the gate and the east wall.</summary>
    protected override void BuildGeometry()
    {
        AddPlatform(-160f, WorldBounds.Position.Y, 160f, 2400f, PalaceSurface.Wall);
        Ground(0f, 360f, 2200f);
        AddPlatform(2140f, 260f, 800f, 40f);
        AddPlatform(2860f, 100f, 900f, 40f);
        AddPlatform(3680f, -80f, 2260f, 40f);
        AddOperationGate(5280f, -80f);
        AddPlatform(5940f, WorldBounds.Position.Y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
    }

    /// <summary>Four sentries along the route; they drop onto the platforms below them.</summary>
    protected override void SpawnEnemies()
    {
        var at = new[] { new Vector2(1100, 60), new Vector2(2500, -40), new Vector2(3900, -380), new Vector2(4500, -380) };
        for (int i = 0; i < at.Length; i++) AddSentry($"Sentry{i + 1:00}", at[i], i >= 2 ? 90f : 70f);
    }
}
