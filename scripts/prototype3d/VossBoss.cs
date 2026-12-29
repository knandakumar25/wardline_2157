using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Voss, Mission 4's boss. He hovers out of reach, fires a volley, then marks and strikes a lane, and drops to
/// the street with his core exposed. His 300 health falls in three phases; the second raises two power pylons
/// that shield him until destroyed, and the third fires three shots at once. A parried shot also hurts him.
/// </summary>
public partial class VossBoss : Node3D, IReflectable
{
    /// <summary>Full health.</summary>
    public const float MaxHealth = 300;

    private const float Pixel = 1 / 80f, Hover = 3.6f, StrikeHalfWidth = 210 * Pixel, StrikeDamage = 20, ShotDamage = 13;

    /// <summary>The hero he hunts.</summary>
    public StreetHero Hero;

    /// <summary>Health left.</summary>
    public float Health { get; private set; } = MaxHealth;

    /// <summary>1 to 3.</summary>
    public int Phase { get; private set; } = 1;

    /// <summary>Aim, missiles, warning, strike, lockdown or recovery.</summary>
    public string Stage { get; private set; } = "aim";

    /// <summary>True while a standing pylon protects him.</summary>
    public bool Shielded => Phase >= 2 && _pylons.Exists(p => p.Alive);

    /// <summary>True while he is on the street and can be struck.</summary>
    public bool Exposed => Stage == "recovery" && !Shielded;

    /// <summary>The power pylons of the second phase.</summary>
    public IReadOnlyList<ShieldBeacon> Pylons => _pylons;

    /// <inheritdoc/>
    public bool Alive => Health > 0;

    /// <summary>Raised when beaten.</summary>
    public event System.Action Defeated;

    /// <summary>Raised on reaching phase 2 or 3.</summary>
    public event System.Action<int> PhaseChanged;

    /// <summary>Online, in a game: the server runs him; here he is only shown.</summary>
    public bool Puppet;

    /// <summary>The ring that marks him as open to attack.</summary>
    public bool RingShown => _ring.Visible;

    /// <summary>The marker for his strike.</summary>
    public bool LaneShown => _lane.Visible;

    /// <summary>Where the strike marker lies.</summary>
    public Vector3 LanePosition => _lane.Position;

    /// <summary>Puts a puppet where the server has him.</summary>
    public void Show(Vector3 position, bool alive, bool ring, bool lane, Vector3 lanePosition)
    {
        Position = position;
        _ring.Visible = ring;
        _lane.Visible = lane;
        _lane.Position = lanePosition;
        if (Alive && !alive)
        {
            Health = 0;
            _animation.Play("die");
            NeonCity.PlayOnce(GetParent(), StandInAssets.Explosion, -4);
        }
    }

    private readonly List<ShieldBeacon> _pylons = new();
    private readonly List<EnergyBolt> _shots = new();
    private MeshInstance3D _lane, _ring;
    private AnimationPlayer _animation;
    private float _clock, _markedX, _strikeWait, _exposedX;
    private int _lanes;

    /// <summary>A large robot, a marker for its strike and a ring shown while exposed.</summary>
    public override void _Ready()
    {
        AddToGroup(IStrikeable.Group);
        var body = new Node3D { Scale = Vector3.One * 2.2f, Rotation = new Vector3(0, -Mathf.Pi / 2, 0) };
        AddChild(body);
        _animation = CharacterModel.Add(body, "character-robot");
        _animation.Play("idle");
        var glow = NeonCity.Glow(new Color(0.45f, 0.95f, 1.0f));
        _ring = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 1.6f, OuterRadius = 1.8f }, MaterialOverride = glow, Position = new Vector3(0, 0.1f, 0), Visible = false };
        AddChild(_ring);
        var warning = NeonCity.Glow(new Color(1.0f, 0.4f, 0.15f, 0.35f));
        warning.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        _lane = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(StrikeHalfWidth * 2, 0.1f, 12) }, MaterialOverride = warning, Visible = false, TopLevel = true };
        AddChild(_lane);
    }

    /// <summary>Runs the current stage.</summary>
    public override void _PhysicsProcess(double delta) => Tick((float)delta);

    /// <summary>Moves and attacks for a span of time.</summary>
    public void Tick(float delta)
    {
        if (Puppet || !Alive || Hero.Nearest(Position).Defeated)
            return;
        _clock += delta;
        Position = Exposed ? new Vector3(_exposedX, 0, 0)
            : new Vector3(Mathf.Clamp(Hero.Position.X + 150 * Pixel, 21900 * Pixel, 24100 * Pixel), Hover, -1);
        switch (Stage)
        {
            case "aim":
                if (_clock >= 1.1f)
                {
                    Volley();
                    SetStage("missiles");
                }
                break;
            case "missiles":
                if (_clock >= 1.7f)
                {
                    ClearShots();
                    MarkStrike();
                }
                break;
            case "warning":
                if (_clock >= 1.4f)
                {
                    _strikeWait = 0;
                    SetStage("strike");
                }
                break;
            case "strike":
                _strikeWait -= delta;
                if (_strikeWait <= 0)
                    foreach (StreetHero hero in Hero.Party)
                        if (Mathf.Abs(hero.Position.X - _markedX) < StrikeHalfWidth)
                        {
                            hero.TakeDamage(StrikeDamage);
                            _strikeWait = 0.4f;
                        }
                if (_clock >= 0.3f)
                    SetStage(Shielded ? "lockdown" : "recovery");
                break;
            case "lockdown":
                if (!Shielded)
                    SetStage("recovery");
                else if (_clock >= 1.2f)
                    MarkStrike();
                break;
            case "recovery":
                if (_clock >= 5)
                    SetStage("aim");
                break;
        }
        _ring.Visible = Exposed;
        _lane.Visible = Stage is "warning" or "strike";
    }

    /// <inheritdoc/>
    public void TakeHit(float damage)
    {
        if (Exposed)
            Damage(damage);
    }

    /// <summary>A parried shot coming back; it lands whether or not he is exposed.</summary>
    public void TakeReflected(float damage) => Damage(damage);

    /// <summary>Lowers health no further than the end of the current phase.</summary>
    private void Damage(float damage)
    {
        if (damage <= 0 || Shielded || !Alive)
            return;
        float floor = Phase == 1 ? 200 : Phase == 2 ? 100 : 0;
        Health = Mathf.Max(floor, Health - damage);
        if (Health > floor)
            return;
        ClearShots();
        if (Phase == 3)
        {
            _lane.Visible = _ring.Visible = false;
            _animation.Play("die");
            NeonCity.PlayOnce(GetParent(), StandInAssets.Explosion, -4);
            Defeated?.Invoke();
            return;
        }
        Phase++;
        BeginPhase();
        PhaseChanged?.Invoke(Phase);
    }

    /// <summary>Starts again at a phase already reached; call once he is in the scene.</summary>
    public void Resume(int phase)
    {
        if (phase <= 1)
            return;
        Phase = phase;
        Health = MaxHealth - 100 * (phase - 1);
        BeginPhase();
    }

    /// <summary>Phase 2 raises the pylons behind a lockdown; the others begin by aiming.</summary>
    private void BeginPhase()
    {
        if (Phase != 2)
        {
            SetStage("aim");
            return;
        }
        foreach (float x in new[] { 22300f, 23800 })
        {
            var pylon = new ShieldBeacon { Name = "ArenaPylon" + _pylons.Count, Charges = 0, Integrity = 60, Position = new Vector3(x * Pixel, 0, -2.5f), Scale = Vector3.One * 0.6f };
            _pylons.Add(pylon);
            GetParent().AddChild(pylon);
        }
        SetStage("lockdown");
    }

    /// <summary>Removes the boss with his shots and pylons, to start the fight again.</summary>
    public void Withdraw()
    {
        ClearShots();
        foreach (ShieldBeacon pylon in _pylons.Where(IsInstanceValid))
            pylon.QueueFree();
        _pylons.Clear();
        QueueFree();
    }

    /// <summary>One slow shot at the hero, or a spread of three in the last phase.</summary>
    private void Volley()
    {
        Vector3 aim = Hero.Nearest(Position).Position - Position;
        aim.Y = 0;
        aim = aim.LengthSquared() > 0.01f ? aim.Normalized() : Vector3.Left;
        foreach (float angle in Phase == 3 ? new[] { -0.25f, 0, 0.25f } : new[] { 0f })
        {
            var shot = new EnergyBolt { Position = new Vector3(Position.X, 0.9f, Position.Z), Direction = aim.Rotated(Vector3.Up, angle), Hero = Hero, Speed = 360 * Pixel, Life = 4, Damage = ShotDamage };
            GetParent().AddChild(shot);
            _shots.Add(shot);
        }
        NeonCity.PlayOnce(GetParent(), StandInAssets.BeamShot, -8);
    }

    /// <summary>Picks the lane to strike: the hero's, or alternate fixed lanes while shielded.</summary>
    private void MarkStrike()
    {
        _markedX = Shielded ? (++_lanes % 2 == 0 ? 22500 : 23700) * Pixel : Mathf.Clamp(Hero.Position.X, 21700 * Pixel, 24300 * Pixel);
        _lane.Position = new Vector3(_markedX, 0.1f, 0);
        SetStage("warning");
    }

    /// <summary>Changes stage; he lands where he is when recovery starts.</summary>
    private void SetStage(string stage)
    {
        Stage = stage;
        _clock = 0;
        if (stage != "recovery")
            return;
        ClearShots();
        _exposedX = Position.X;
        Position = new Vector3(_exposedX, 0, 0);
    }

    /// <summary>Removes shots still in the air.</summary>
    private void ClearShots()
    {
        foreach (EnergyBolt shot in _shots.Where(IsInstanceValid))
            shot.QueueFree();
        _shots.Clear();
    }
}
