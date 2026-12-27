using Godot;

namespace Wardline;

/// <summary>
/// Base for optional side-scrolling operations launched from a city. Reuses <see cref="CodeLevel"/>'s level
/// building but finishes on <see cref="OperationResults"/>. Campaign progress is never touched.
/// </summary>
public abstract partial class CityOperationMission : CodeLevel
{
    /// <summary>ID of this operation in its city's content.</summary>
    protected abstract string OperationId { get; }
    /// <inheritdoc/>
    protected override bool IsCityOperation => true;
    /// <summary>Operations have no campaign slot; 0 is never a valid <see cref="LevelCatalog"/> entry.</summary>
    protected override int MissionNumber => 0;

    /// <summary>Freezes the level and shows the results panel, which stores the reward.</summary>
    protected override void OnCityOperationFinished(int score)
    {
        Actors.ProcessMode = ProcessModeEnum.Disabled;
        World.ProcessMode = ProcessModeEnum.Disabled;
        Callable.From(() => { if (IsInsideTree()) AddChild(new OperationResults { OperationId = OperationId }); }).CallDeferred();
    }
}
