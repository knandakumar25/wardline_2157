using System.Collections.Generic;
using Godot;

namespace Wardline;

/// <summary>
/// Kaito's Blade Wave: a crescent of light that flies straight, passes through every sentry and boss it
/// meets, hitting each once, and stops at a wall or after <see cref="Range"/> metres.
/// </summary>
public partial class BladeWave : Node3D
{
    /// <summary>How far it flies, in metres.</summary>
    public const float Range = 12;

    private const float Speed = 16, SentryRadius = 1.4f, BossRadius = 2.0f;

    /// <summary>Unit direction of flight on the ground.</summary>
    public Vector3 Direction;

    /// <summary>Colour of the crescent.</summary>
    public Color Color = Colors.Cyan;

    /// <summary>Called once for each target the wave passes through; the thrower applies the damage.</summary>
    public System.Action<IStrikeable> OnHit;

    private readonly HashSet<IStrikeable> _hit = new();
    private float _flown;

    /// <summary>A thin glowing bar across the line of flight.</summary>
    public override void _Ready()
    {
        Rotation = new Vector3(0, Mathf.Atan2(Direction.X, Direction.Z), 0);
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(2.2f, 0.12f, 0.35f) },
            MaterialOverride = NeonCity.Glow(Color),
        });
    }

    /// <summary>Flies on.</summary>
    public override void _PhysicsProcess(double delta) => Tick((float)delta);

    /// <summary>Moves for a span of time, hitting what it passes, then stops at a wall or fades.</summary>
    public void Tick(float delta)
    {
        if (IsQueuedForDeletion())
            return;
        Vector3 from = Position;
        Position += Direction * Speed * delta;
        _flown += Speed * delta;
        foreach (Node node in GetTree().GetNodesInGroup(IStrikeable.Group))
        {
            if (node is not IStrikeable { Alive: true } target || target is not (SentryRobot or IReflectable) || _hit.Contains(target))
                continue;
            // Measured to the whole step, so a long frame cannot jump over a target.
            Vector3 flat = new(target.Position.X, from.Y, target.Position.Z);
            if (Geometry3D.GetClosestPointToSegment(flat, from, Position).DistanceTo(flat) > (target is SentryRobot ? SentryRadius : BossRadius))
                continue;
            _hit.Add(target);
            OnHit?.Invoke(target);
        }
        var ray = PhysicsRayQueryParameters3D.Create(from, Position);
        if (_flown >= Range || GetWorld3D().DirectSpaceState.IntersectRay(ray) is { Count: > 0 } wall && wall["collider"].AsGodotObject() is StaticBody3D)
            QueueFree();
    }
}
