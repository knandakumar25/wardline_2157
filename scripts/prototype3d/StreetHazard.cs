using Godot;

namespace Wardline;

/// <summary>
/// A laser barrier or surge plate across part of the street: it hurts while lit, switches on and off on a
/// cycle (or stays on). A dodge roll, a jump or Phase Blink passes
/// it, except a curtain only Phase Blink can cross.
/// </summary>
public partial class StreetHazard : Node3D
{
    private const float HurtEvery = 0.8f;

    /// <summary>The hero it can hurt.</summary>
    public StreetHero Hero;

    /// <summary>Area covered on the ground, width along the street then across it.</summary>
    public Vector2 Size = new(0.6f, 6);

    /// <summary>Height of the lit part above the ground.</summary>
    public float Height = 1.6f;

    /// <summary>Damage per touch.</summary>
    public float Damage = 15;

    /// <summary>Seconds lit and dark; a dark time of zero means always lit.</summary>
    public float OnSeconds = 2, OffSeconds;

    /// <summary>Turns back anyone not phasing, even mid-roll.</summary>
    public bool PhaseOnly;

    /// <summary>Seconds into the cycle at the start.</summary>
    public float Offset;

    /// <summary>Seconds before lighting that an amber strip on the ground warns of it.</summary>
    public float WarningSeconds;

    /// <summary>Switched off for good by the mission.</summary>
    public bool Offline;

    /// <summary>True while it can hurt.</summary>
    public bool Active => !Offline && (OffSeconds <= 0 || (_time + Offset) % (OnSeconds + OffSeconds) < OnSeconds);

    private MeshInstance3D _light, _warning;
    private float _time, _hurt;

    /// <summary>Seconds it has run; online, a game takes this from the server so both light together.</summary>
    public float Clock
    {
        get => _time;
        set => _time = value;
    }

    /// <summary>Builds the lit box.</summary>
    public override void _Ready()
    {
        var material = NeonCity.Glow(new Color(1.0f, 0.2f, 0.45f, 0.55f));
        material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        _light = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(Size.X, Height, Size.Y) }, MaterialOverride = material, Position = new Vector3(0, Height / 2, 0) };
        AddChild(_light);
        _warning = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(Size.X, 0.08f, Size.Y) }, MaterialOverride = NeonCity.Glow(new Color(1.0f, 0.7f, 0.2f)), Position = new Vector3(0, 0.06f, 0), Visible = false };
        AddChild(_warning);
    }

    /// <summary>Cycles and hurts the hero inside it.</summary>
    public override void _PhysicsProcess(double delta)
    {
        _time += (float)delta;
        _hurt -= (float)delta;
        _light.Visible = Active;
        float cycle = OnSeconds + OffSeconds;
        _warning.Visible = !Offline && !Active && WarningSeconds > 0 && cycle - (_time + Offset) % cycle <= WarningSeconds;
        if (!Active)
            return;
        bool ready = _hurt <= 0;
        foreach (StreetHero hero in Hero.Party)
        {
            Vector3 to = hero.Position - Position;
            if (hero.Phased || (hero.Vaulting && !PhaseOnly) || Mathf.Abs(to.X) >= Size.X / 2 + 0.3f || Mathf.Abs(to.Z) >= Size.Y / 2 + 0.3f)
                continue;
            if (PhaseOnly)
                hero.Position = new Vector3(Position.X + (to.X < 0 ? -1 : 1) * (Size.X / 2 + 0.4f), hero.Position.Y, hero.Position.Z);
            // A practice beam or vent does no harm and leaves the shield recharging.
            if (ready && Damage > 0)
            {
                hero.TakeDamage(Damage);
                _hurt = HurtEvery;
            }
        }
    }
}
