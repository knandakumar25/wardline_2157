using Godot;

namespace Wardline;

/// <summary>Something an operative's signature ability acts on. Members are in the group <see cref="Group"/>.</summary>
public interface IAbilityTarget
{
    /// <summary>Scene group every ability target joins.</summary>
    const string Group = "ability3d";

    /// <summary>The ability tag that works on it.</summary>
    string Tag { get; }

    /// <summary>False once dealt with.</summary>
    bool Alive { get; }

    /// <summary>Metres from a point on the street to its nearest part.</summary>
    float DistanceFrom(Vector3 point);

    /// <summary>Applies the ability.</summary>
    void Affect();
}
