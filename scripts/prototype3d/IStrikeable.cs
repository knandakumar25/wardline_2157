using Godot;

namespace Wardline;

/// <summary>Something the 3D hero's sword can hit. Members are in the group <see cref="Group"/>.</summary>
public interface IStrikeable
{
    /// <summary>Scene group every strikeable node joins.</summary>
    const string Group = "strikeable3d";

    /// <summary>Position on the street.</summary>
    Vector3 Position { get; }

    /// <summary>False once it can no longer be hit.</summary>
    bool Alive { get; }

    /// <summary>Takes one sword hit.</summary>
    void TakeHit(float damage);
}
