using Godot;

namespace Wardline;

/// <summary>
/// Oceanus's ranged shot in the 3D missions: flies straight, stops at a wall and hurts the first sentry or boss
/// it meets. Consoles, beacons and pylons are not affected.
/// </summary>
public partial class WaterBolt : Node3D
{
    /// <summary>How far it flies, in metres.</summary>
    public const float Range = 16;

    /// <summary>Damage it does; a sword hit does more.</summary>
    public const float Damage = 20;

    private const float Speed = 18, SentryRadius = 0.8f, BossRadius = 1.6f;

    /// <summary>Unit direction of flight on the ground.</summary>
    public Vector3 Direction;

    private float _flown;

    /// <summary>A glowing blue ball.</summary>
    public override void _Ready() => AddChild(new MeshInstance3D
    {
        Mesh = new SphereMesh { Radius = 0.25f, Height = 0.5f },
        MaterialOverride = NeonCity.Glow(new Color(0, 0.92f, 0.85f)),
    });

    /// <summary>Flies on.</summary>
    public override void _PhysicsProcess(double delta) => Tick((float)delta);

    /// <summary>Moves for a span of time, then hits, stops or fades.</summary>
    public void Tick(float delta)
    {
        if (IsQueuedForDeletion())
            return;
        Vector3 from = Position;
        Position += Direction * Speed * delta;
        _flown += Speed * delta;
        foreach (Node node in GetTree().GetNodesInGroup(IStrikeable.Group))
        {
            if (node is not IStrikeable { Alive: true } target || target is not (SentryRobot or IReflectable))
                continue;
            Vector3 to = target.Position - Position;
            to.Y = 0;
            if (to.Length() > (target is SentryRobot ? SentryRadius : BossRadius))
                continue;
            target.TakeHit(Damage);
            QueueFree();
            return;
        }
        var ray = PhysicsRayQueryParameters3D.Create(from, Position);
        if (_flown >= Range || GetWorld3D().DirectSpaceState.IntersectRay(ray) is { Count: > 0 } wall && wall["collider"].AsGodotObject() is StaticBody3D)
            QueueFree();
    }
}
