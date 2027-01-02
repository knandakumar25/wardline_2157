using Godot;

namespace Wardline;

/// <summary>A sentry's shot. A parry turns it back at the sentries; a dodge roll lets it pass.</summary>
public partial class EnergyBolt : Node3D
{
    private const float HitRadius = 0.8f;

    /// <summary>Metres a second, and seconds before it fades.</summary>
    public float Speed = 13, Life = 2.5f;

    /// <summary>Flight direction on the ground plane.</summary>
    public Vector3 Direction;

    /// <summary>Damage to the hero.</summary>
    public float Damage = 18;

    /// <summary>The hero it threatens.</summary>
    public StreetHero Hero;

    /// <summary>True once a parry has turned it round.</summary>
    public bool Deflected { get; private set; }

    /// <summary>Raised when the hero parries this shot.</summary>
    public event System.Action Parried;

    /// <summary>Online, in a game: the server flies this shot; here it is only shown.</summary>
    public bool Puppet;

    /// <summary>Puts a puppet where the server has it.</summary>
    public void Show(Vector3 position, bool deflected)
    {
        Position = position;
        if (deflected && !Deflected)
            _material.AlbedoColor = _material.Emission = new Color(0.3f, 1.0f, 0.9f);
        Deflected = deflected;
    }

    private float _age;
    private StandardMaterial3D _material;

    /// <summary>A glowing sphere.</summary>
    public override void _Ready()
    {
        _material = NeonCity.Glow(new Color(1.0f, 0.25f, 0.35f));
        AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.22f, Height = 0.44f }, MaterialOverride = _material });
    }

    /// <summary>Flies, and hits the hero or, once deflected, a sentry.</summary>
    public override void _PhysicsProcess(double delta)
    {
        if (Puppet)
            return;
        Position += Direction * Speed * (float)delta;
        _age += (float)delta;
        if (_age > Life)
        {
            QueueFree();
            return;
        }
        foreach (Node node in GetTree().GetNodesInGroup(IAbilityTarget.Group))
            if (node is StreetGate { Solid: true } gate && gate.DistanceFrom(Position) < 0.2f)
            {
                QueueFree();
                return;
            }
        if (!Deflected)
        {
            StreetHero foe = null;
            foreach (StreetHero hero in Hero.Party)
                if (Flat(hero.Position - Position).Length() <= HitRadius && !hero.Defeated && !hero.Dodging && (!hero.Vaulting || hero.Parrying))
                {
                    foe = hero;
                    break;
                }
            if (foe == null)
                return;
            if (foe.Parrying)
            {
                Deflected = true;
                Direction = -Direction;
                _age = 0;
                _material.AlbedoColor = _material.Emission = new Color(0.3f, 1.0f, 0.9f);
                foe.ShotParried();
                Parried?.Invoke();
                GameAchievements.Instance?.ParryLanded();
            }
            else
            {
                foe.TakeDamage(Damage);
                QueueFree();
            }
            return;
        }
        foreach (Node node in GetTree().GetNodesInGroup(IStrikeable.Group))
            if (node is IReflectable { Alive: true } boss && Flat(((Node3D)boss).Position - Position).Length() <= HitRadius * 2)
            {
                boss.TakeReflected(StreetHero.SwordDamage);
                QueueFree();
                return;
            }
        foreach (Node node in GetTree().GetNodesInGroup(IStrikeable.Group))
            if (node is SentryRobot { Alive: true } sentry && Flat(sentry.Position - Position).Length() <= HitRadius)
            {
                sentry.TakeHit(StreetHero.SwordDamage);
                QueueFree();
                return;
            }
    }

    /// <summary>The ground-plane part of a vector.</summary>
    private static Vector3 Flat(Vector3 v) => new(v.X, 0, v.Z);
}
