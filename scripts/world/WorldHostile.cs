using System;
using Godot;

namespace Wardline;

/// <summary>Drone awareness.</summary>
public enum Awareness { Unaware, Investigating, Engaged }

/// <summary>
/// An open-world drone. Logic uses world metres and movement ignores terrain. Attacks wind up visibly,
/// so dodging or stepping away avoids them.
/// </summary>
public partial class WorldHostile : Node2D
{
    /// <summary>Tuning.</summary>
    public const double MaxHealth = 60.0, MoveSpeed = 5.0, AttackRange = 3.2, AttackDamage = 12.0,
        WindupSeconds = 0.7, RecoverySeconds = 1.6;

    private const double EngageRange = 12.0, InvestigateRange = 25.0;

    /// <summary>Position in metres.</summary>
    public double XMetres, YMetres;

    /// <summary>Health.</summary>
    public double Health = MaxHealth;

    /// <summary>Awareness.</summary>
    public Awareness State = Awareness.Unaware;

    private double _windup, _recovery, _animationTime;
    private AudioStreamPlayer2D _strikeSound;
    private AnimatedSprite2D _body;

    /// <summary>True while a strike is winding up.</summary>
    public bool WindingUp => _windup > 0.0;

    /// <summary>Adds the body and strike sound.</summary>
    public override void _Ready()
    {
        _strikeSound = StandInAssets.AddPlayer(this, StandInAssets.Strike, -9f);
        // The 256-pixel cell has its feet at y=224: offset -96 aligns them with the ground ring.
        _body = new AnimatedSprite2D
        {
            Name = "SpriteCookBody",
            SpriteFrames = OperativeVisuals.LoadFramesAt("res://assets/characters/rendered/vanguard.tres"),
            Animation = "idle", Scale = Vector2.One * 0.28f, Offset = new Vector2(0, -96),
            TextureFilter = TextureFilterEnum.Nearest, ShowBehindParent = true,
            Material = new CanvasItemMaterial { LightMode = CanvasItemMaterial.LightModeEnum.Unshaded },
        };
        AddChild(_body);
    }

    /// <summary>Eight-direction numbering: south=8, west=2, north=4, east=6.</summary>
    public int RobotDirection(double dx, double dy)
    {
        int facing = ((int)Math.Round(Math.Atan2(-dx, dy) / (Math.PI / 4.0), MidpointRounding.AwayFromZero) + 8) % 8;
        return facing == 0 ? 8 : facing;
    }

    /// <summary>Advances the idle cycle and faces the target.</summary>
    private void UpdateBody(double delta, double dx)
    {
        if (_body == null)
            return;
        _animationTime += delta;
        int frames = _body.SpriteFrames.GetFrameCount("idle");
        if (frames > 0)
            _body.Frame = (int)(_animationTime * _body.SpriteFrames.GetAnimationSpeed("idle")) % frames;
        _body.FlipH = dx < 0.0;
    }

    /// <summary>Sets the start before joining the tree.</summary>
    public void Spawn(double x, double y) => (XMetres, YMetres) = (x, y);

    /// <summary>Damages and alerts; true when this hit destroys it.</summary>
    public bool Hit(double damage)
    {
        if (Health <= 0.0)
            return false;
        Health -= damage;
        State = Awareness.Engaged;
        if (IsInsideTree())
            QueueRedraw();
        if (Health <= 0.0)
            StandInAssets.PlayDetached(this, StandInAssets.Explosion, -8f);
        return Health <= 0.0;
    }

    /// <summary>Perception, movement and attack; a landing attack calls strike with the damage.</summary>
    public void Tick(double delta, WorldPoint player, Vector3I origin, Action<double> strike)
    {
        double dx = player.X - XMetres, dy = player.Y - YMetres;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        if (distance < EngageRange)
            State = Awareness.Engaged;
        else if (State != Awareness.Engaged)
            State = distance < InvestigateRange ? Awareness.Investigating : Awareness.Unaware;
        if (_recovery > 0.0)
            _recovery = Math.Max(0.0, _recovery - delta);
        if (State == Awareness.Engaged)
        {
            if (_windup > 0.0)
            {
                _windup -= delta;
                if (_windup <= 0.0)
                {
                    _windup = 0.0;
                    _recovery = RecoverySeconds;
                    // Resolves on current distance, so moving away during the windup avoids it.
                    if (distance <= AttackRange)
                    {
                        strike(AttackDamage);
                        StandInAssets.Play(_strikeSound);
                    }
                    QueueRedraw();
                }
            }
            else if (distance <= AttackRange - 0.4)
            {
                if (_recovery <= 0.0)
                {
                    _windup = WindupSeconds;
                    QueueRedraw();
                }
            }
            else if (distance > 0.001)
            {
                double step = Math.Min(MoveSpeed * delta, distance);
                XMetres += dx / distance * step;
                YMetres += dy / distance * step;
            }
        }
        UpdateBody(delta, dx);
        Position = ExplorationPlayer.Project(XMetres - origin.X * 128, YMetres - origin.Y * 128);
    }

    /// <summary>The ground ring, windup range and health bar.</summary>
    public override void _Draw()
    {
        DrawArc(Vector2.Zero, 9f, 0f, Mathf.Tau, 16, new Color(0f, 0f, 0f, 0.5f), 2f);
        if (_windup > 0.0)
        {
            // Squashed like the ground, to show the real safe distance.
            DrawSetTransform(Vector2.Zero, 0f, new Vector2(1f, ExplorationPlayer.GroundAngle));
            DrawArc(Vector2.Zero, (float)AttackRange * ExplorationPlayer.PixelsPerMetre, 0f, Mathf.Tau, 32, new Color("ff3b30"), 2f);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
        DrawRect(new Rect2(-14, -44, (float)(28.0 * Math.Max(0.0, Health) / MaxHealth), 3), new Color("ff6b5e"));
    }
}
