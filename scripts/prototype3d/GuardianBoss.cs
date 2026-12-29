using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// The boss of Missions 7 to 12: a large robot that sweeps along the street and fires one, two or three slow
/// shots by phase. A phase ends at a share of its health, and it stays there until the mission accepts the
/// change, which needs that phase's sentry wave beaten. The signature attacks of the 2D bosses are not ported.
/// </summary>
public partial class GuardianBoss : Node3D, IReflectable
{
    private const float Pixel = 1 / 80f;

    /// <summary>Lengthens the 2D pause between volleys; eased after the first play test.</summary>
    private const float Ease = 1.35f;

    /// <summary>Its numbers.</summary>
    public GuardianStats Stats;

    /// <summary>The hero it shoots at.</summary>
    public StreetHero Hero;

    /// <summary>Records the end of a phase; false while that is not yet due.</summary>
    public System.Func<int, bool> Advance;

    /// <summary>Health left.</summary>
    public float Health { get; private set; }

    /// <summary>1 to 3.</summary>
    public int Phase { get; private set; } = 1;

    /// <inheritdoc/>
    public bool Alive { get; private set; } = true;

    /// <summary>True while he is at the end of a phase and waits, not firing, for its sentries to fall.</summary>
    public bool Waiting => Alive && Health <= Floor;

    /// <summary>The name shown with its health.</summary>
    public string Title => System.Text.RegularExpressions.Regex.Replace(Stats.Name.Replace("Boss", ""), "(?<=[a-z])(?=[A-Z])", " ").ToUpperInvariant();

    /// <summary>Online, in a game: the server runs this boss; here it is only shown.</summary>
    public bool Puppet;

    /// <summary>Puts a puppet where the server has it.</summary>
    public void Show(Vector3 position, bool alive)
    {
        Position = position;
        if (Alive && !alive)
        {
            Alive = false;
            _animation.Play("die");
            NeonCity.PlayOnce(GetParent(), StandInAssets.Explosion, -4);
        }
    }

    private readonly List<EnergyBolt> _shots = new();
    private AnimationPlayer _animation;
    private float _clock, _sinceShot, _origin;

    /// <summary>The health at which the current phase ends.</summary>
    private float Floor => Phase == 1 ? Stats.Health * Stats.FirstFloor : Phase == 2 ? Stats.Health * Stats.SecondFloor : 0;

    /// <summary>Starts again at a phase already reached, with the health that phase began with.</summary>
    public void Resume(int phase)
    {
        Phase = phase;
        Health = phase == 2 ? Stats.Health * Stats.FirstFloor : phase == 3 ? Stats.Health * Stats.SecondFloor : Stats.Health;
    }

    /// <summary>A large robot.</summary>
    public override void _Ready()
    {
        AddToGroup(IStrikeable.Group);
        Health = Stats.Health;
        _origin = Position.X;
        var body = new Node3D { Scale = Vector3.One * 2.4f, Rotation = new Vector3(0, -Mathf.Pi / 2, 0) };
        AddChild(body);
        _animation = CharacterModel.Add(body, "character-robot");
        _animation.Play("walk");
    }

    /// <summary>Sweeps and shoots.</summary>
    public override void _PhysicsProcess(double delta) => Tick((float)delta);

    /// <summary>Moves, shoots and ends a phase that is due.</summary>
    public void Tick(float delta)
    {
        if (Puppet || !Alive || Hero.Nearest(Position).Defeated)
            return;
        _clock += delta;
        _sinceShot += delta;
        Position = new Vector3(_origin + Mathf.Sin(_clock * 0.7f) * Stats.Patrol * Pixel, 0, -1);
        if (!Waiting && _sinceShot >= (Phase == 1 ? Stats.First : Phase == 2 ? Stats.Second : Stats.Third) * Ease)
            Volley();
        if (Health > Floor || Advance?.Invoke(Phase) != true)
            return;
        ClearShots();
        if (Phase < 3)
        {
            Phase++;
            return;
        }
        Alive = false;
        _animation.Play("die");
        NeonCity.PlayOnce(GetParent(), StandInAssets.Explosion, -4);
    }

    /// <inheritdoc/>
    public void TakeHit(float damage)
    {
        if (Alive && damage > 0)
            Health = Mathf.Max(Floor, Health - damage);
    }

    /// <inheritdoc/>
    public void TakeReflected(float damage) => TakeHit(damage);

    /// <summary>Removes it and its shots, to start the fight again.</summary>
    public void Withdraw()
    {
        ClearShots();
        QueueFree();
    }

    /// <summary>One shot, or a spread of two or three in later phases.</summary>
    private void Volley()
    {
        _sinceShot = 0;
        Vector3 aim = Hero.Nearest(Position).Position - Position;
        aim.Y = 0;
        aim = aim.LengthSquared() > 0.01f ? aim.Normalized() : Vector3.Left;
        for (int i = 0; i < Phase; i++)
        {
            var shot = new EnergyBolt { Position = new Vector3(Position.X, 0.9f, Position.Z), Direction = aim.Rotated(Vector3.Up, (i - (Phase - 1) * 0.5f) * 0.22f), Hero = Hero, Speed = (340 + 30 * Phase) * Pixel, Life = 4, Damage = 11 + 2 * Phase };
            GetParent().AddChild(shot);
            _shots.Add(shot);
        }
        NeonCity.PlayOnce(GetParent(), StandInAssets.BeamShot, -8);
    }

    /// <summary>Removes shots still in the air.</summary>
    private void ClearShots()
    {
        foreach (EnergyBolt shot in _shots.Where(IsInstanceValid))
            shot.QueueFree();
        _shots.Clear();
    }
}
