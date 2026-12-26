using Godot;

namespace Wardline;

/// <summary>The smallest concrete code-built level, for testing the defaults of the base class.</summary>
public partial class BareLevel : CodeLevel
{
    /// <summary>No campaign mission.</summary>
    protected override int MissionNumber => 0;

    /// <summary>Unused.</summary>
    protected override Vector2 StartPosition => Vector2.Zero;

    /// <summary>Builds nothing.</summary>
    protected override void BuildGeometry() { }
}
