using Godot;

namespace Wardline;

/// <summary>
/// A barrier across the whole street: a fire that hurts until Oceanus douses it (it relights after a while
/// unless secured), rubble that only Apex Titan's slam breaks, a
/// lock that only Aura's pulse opens, or a membrane the mission opens.
/// </summary>
public partial class StreetGate : Node3D, IAbilityTarget
{
    /// <summary>The kinds of barrier.</summary>
    public enum Kinds { Fire, Rubble, Membrane, Sonic }

    private const float Relight = 8, HurtEvery = 0.45f, FireDamage = 30, Width = 13;

    /// <summary>Which barrier this is.</summary>
    public Kinds Kind;

    /// <summary>Metres along the street that it covers.</summary>
    public float Depth = 1.5f;

    /// <summary>The hero a fire can hurt.</summary>
    public StreetHero Hero;

    /// <summary>True while doused, broken or opened.</summary>
    public bool Cleared { get; private set; }

    /// <summary>True once a doused fire can no longer relight.</summary>
    public bool Secured { get; set; }

    /// <summary>True while it blocks movement and shots.</summary>
    public bool Solid => Kind != Kinds.Fire && !Cleared;

    /// <summary>When set, the ability works only while this is true.</summary>
    public System.Func<bool> Accepts;

    /// <summary>Raised each time it is cleared.</summary>
    public event System.Action Opened;

    /// <inheritdoc/>
    public string Tag => Kind switch { Kinds.Fire => LevelCatalog.Douse, Kinds.Rubble => LevelCatalog.Slam, Kinds.Sonic => LevelCatalog.Resonate, _ => "" };

    /// <inheritdoc/>
    public bool Alive => Kind == Kinds.Fire ? !Secured : !Cleared;

    private readonly Node3D _look = new();
    private CollisionShape3D _shape;
    private float _relight, _hurt, _time;

    /// <summary>Builds the flames, blocks or bars, and the collider of a solid barrier.</summary>
    public override void _Ready()
    {
        AddToGroup(IAbilityTarget.Group);
        AddChild(_look);
        if (Kind == Kinds.Fire)
        {
            var flame = NeonCity.Glow(new Color(1.0f, 0.42f, 0.18f, 0.8f));
            flame.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            for (int i = 0; i < 18; i++)
                _look.AddChild(new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = 0.45f, Height = 1.2f + i % 3 * 0.4f },
                    MaterialOverride = flame,
                    Position = new Vector3((i % 2 == 0 ? -0.25f : 0.25f) * Depth, 0.6f, -6 + i * 0.7f),
                });
            return;
        }
        var body = new StaticBody3D();
        _shape = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(Depth, 4, Width + 1) }, Position = new Vector3(0, 2, 0) };
        body.AddChild(_shape);
        AddChild(body);
        if (Kind is Kinds.Membrane or Kinds.Sonic)
        {
            var bars = NeonCity.Glow(Kind == Kinds.Sonic ? new Color(0.45f, 0.7f, 1.0f) : new Color(1.0f, 0.25f, 0.75f));
            for (float z = -6; z <= 6; z += 1.0f)
                _look.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.2f, 4, 0.2f) }, MaterialOverride = bars, Position = new Vector3(0, 2, z) });
            return;
        }
        var stone = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.34f, 0.4f) };
        for (int i = 0; i < 16; i++)
            _look.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(Depth * 0.8f, 0.9f + i % 3 * 0.3f, 1.5f) },
                MaterialOverride = stone,
                Position = new Vector3(i % 2 * 0.2f, i < 8 ? 0.6f : 1.6f, -5.6f + i % 8 * 1.6f),
                RotationDegrees = new Vector3(0, i * 23 % 30 - 15, i * 17 % 20 - 10),
            });
    }

    /// <summary>Burns, hurts and relights.</summary>
    public override void _PhysicsProcess(double delta)
    {
        if (Kind != Kinds.Fire || Hero.Puppet)
            return;
        float step = (float)delta;
        _time += step;
        _hurt -= step;
        if (Cleared && !Secured)
        {
            _relight -= step;
            if (_relight <= 0)
                Cleared = false;
        }
        _look.Visible = !Cleared;
        _look.Scale = new Vector3(1, 0.85f + 0.15f * Mathf.Sin(_time * 9), 1);
        if (!Cleared && _hurt <= 0)
            foreach (StreetHero hero in Hero.Party)
                if (Mathf.Abs(hero.Position.X - Position.X) < Depth / 2)
                {
                    hero.TakeDamage(FireDamage);
                    _hurt = HurtEvery;
                }
    }

    /// <inheritdoc/>
    public float DistanceFrom(Vector3 point) => Mathf.Max(0, Mathf.Abs(point.X - Position.X) - Depth / 2);

    /// <inheritdoc/>
    public void Affect()
    {
        if (Accepts?.Invoke() == false)
            return;
        _relight = Relight;
        if (Cleared)
            return;
        Cleared = true;
        _look.Visible = false;
        _shape?.SetDeferred(CollisionShape3D.PropertyName.Disabled, true);
        Opened?.Invoke();
    }

    /// <summary>Opens a membrane.</summary>
    public void Open() => Affect();

    /// <summary>Online, in a game: open or shut as the server has it.</summary>
    public void Show(bool cleared, bool secured)
    {
        Secured = secured;
        if (cleared == Cleared)
            return;
        Cleared = cleared;
        _look.Visible = !cleared;
        _shape?.SetDeferred(CollisionShape3D.PropertyName.Disabled, cleared);
    }

    /// <summary>Shuts an opened membrane again.</summary>
    public void Close()
    {
        Cleared = false;
        _look.Visible = true;
        _shape?.SetDeferred(CollisionShape3D.PropertyName.Disabled, false);
    }
}
