using Godot;

namespace Wardline;

/// <summary>
/// The Cedar Depot: an optional side mission built on the shared beacon template. The player crosses the route, destroys the
/// control beacon to open the gate and leaves through it. Only the layout and text are specific to this operation.
/// </summary>
public partial class BeirutCedarDepotMission : BeaconOperationMission
{
    /// <summary>Matches the operation id the city's catalog generates for this level.</summary>
    protected override string OperationId => "op_beirut_2";
    /// <inheritdoc/>
    protected override string CityOperationTitle => "The Cedar Depot";
    /// <inheritdoc/>
    protected override Rect2I WorldBounds => new(0, -1300, 6000, 2120);
    /// <inheritdoc/>
    protected override Vector2 StartPosition => new(220f, 340f - FeetOffset);
    /// <inheritdoc/>
    protected override Vector2 BeaconPosition => new(4800f, -60f);
    /// <inheritdoc/>
    protected override Vector2 ExitPosition => new(5650f, -60f);
    /// <inheritdoc/>
    protected override string ApproachObjective => "Cross the cedar depot";
    /// <inheritdoc/>
    protected override string BeaconObjective => "Destroy the depot's control beacon";
    /// <inheritdoc/>
    protected override float BeaconZoneX => 3700f;
    /// <inheritdoc/>
    protected override string CompletionLine => "OPERATION COMPLETE  /  THE CEDAR DEPOT";
    /// <inheritdoc/>
    protected override string IntroLine() => "AXIOM-7: They are hiding stolen supplies in this depot. Work through the yard and cut the control beacon.";

    /// <summary>Builds the west wall, the ground, the platforms up to the beacon deck, the gate and the east wall.</summary>
    protected override void BuildGeometry()
    {
        AddPlatform(-160f, WorldBounds.Position.Y, 160f, 2400f, PalaceSurface.Wall);
        Ground(0f, 340f, 1900f);
        AddPlatform(1840f, 200f, 760f, 40f);
        AddPlatform(2540f, 60f, 760f, 40f);
        AddPlatform(3240f, -60f, 2700f, 40f);
        AddOperationGate(5280f, -60f);
        AddPlatform(5940f, WorldBounds.Position.Y, 100f, 2600f, PalaceSurface.Wall, false, "EastWall");
    }

    /// <summary>Four sentries along the route; they drop onto the platforms below them.</summary>
    protected override void SpawnEnemies()
    {
        var at = new[] { new Vector2(1000, 40), new Vector2(2200, -100), new Vector2(3700, -360), new Vector2(4400, -360) };
        for (int i = 0; i < at.Length; i++) AddSentry($"Sentry{i + 1:00}", at[i], i >= 2 ? 90f : 70f);
    }
}
