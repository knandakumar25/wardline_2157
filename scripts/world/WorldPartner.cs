using Godot;

namespace Wardline;

/// <summary>
/// Player 2 in the open world: walks and attacks beside player 1, and rides along while player 1 is in a
/// vehicle. Player 1 leads: player 2 is brought back when left too far behind, and drones go for player 1 only.
/// </summary>
public partial class WorldPartner : CharacterBody2D
{
    /// <summary>The furthest player 2 can be from player 1, in metres.</summary>
    public const double Tether = 14;

    /// <summary>The world being played.</summary>
    public NeoKyotoWorld World;

    /// <summary>Player 1.</summary>
    public ExplorationPlayer Lead;

    /// <summary>The drones.</summary>
    public WorldEncounterController Encounter;

    /// <summary>Which way player 2 looks, as <see cref="ExplorationPlayer.Facing"/>.</summary>
    public int Facing { get; private set; }

    /// <summary>Player 2's operative.</summary>
    public string Operative { get; private set; } = "";

    /// <summary>True during a swing.</summary>
    public bool Attacking => _swing > 0;

    /// <summary>Player 2's jump and ground pound.</summary>
    public JumpArc Air { get; } = new();

    private WorldPoint _at;
    private bool _in, _attackWas, _swapWas, _jumpWas, _dodgeWas;
    private double _swing;

    /// <summary>Collides with walls only.</summary>
    public override void _Ready()
    {
        MotionMode = MotionModeEnum.Floating;
        CollisionLayer = 0;
        CollisionMask = 1;
        AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = 5f } });
        Visible = false;
    }

    /// <summary>Follows player 2's controller.</summary>
    public override void _PhysicsProcess(double delta)
    {
        _swing = Mathf.Max(0, _swing - delta);
        if (!CoOp.Active)
        {
            _in = Visible = false;
            Air.Reset();
            return;
        }
        if (!_in)
        {
            _in = true;
            _at = World.PositionMetres;
            Operative = CoOp.NextOperative("", OperativeRoster.Current.Active);
        }
        bool attack = CoOp.Held("world_attack"), swap = CoOp.Held("world_swap");
        bool jump = CoOp.Held("world_jump"), dodge = CoOp.Held("world_dodge");
        if (Air.Tick((float)delta))
            Encounter.ResolvePound(_at, OperativeRegistry.GetProfile(Operative).MeleePrimaryDamage * JumpArc.PoundPower);
        WorldPoint lead = World.PositionMetres;
        Visible = !Lead.IsRidingBike && !Lead.IsRidingBoat;
        if (!Visible || _at.Layer != lead.Layer || _at.Distance(lead) > Tether)
            _at = lead;
        // Positions are kept in metres, so the world's floating origin can move under them.
        Position = World.CanvasOf(_at);
        if (Visible && Lead.MovementEnabled)
        {
            if (jump && !_jumpWas)
                Air.Jump();
            // Player 2 has no dodge here; in the air the button pounds.
            if (dodge && !_dodgeWas)
                Air.Pound();
            Vector2 stick = Air.Rooted ? Vector2.Zero : CoOp.Stick();
            float speed = CoOp.Held("world_run") ? 8f : 4f;
            Velocity = new Vector2(stick.X, stick.Y * ExplorationPlayer.GroundAngle) * (speed * ExplorationPlayer.PixelsPerMetre);
            MoveAndSlide();
            if (stick != Vector2.Zero)
                Facing = (Mathf.RoundToInt(Mathf.Atan2(-stick.X, stick.Y) / (Mathf.Pi / 4f)) + 8) % 8;
            _at = World.MetresOf(Position);
            if (swap && !_swapWas)
                Operative = CoOp.NextOperative(Operative, OperativeRoster.Current.Active);
            if (attack && !_attackWas && _swing <= 0 && !Air.Rooted)
            {
                _swing = 0.45;
                Encounter.ResolveAttack(_at, Facing, OperativeRegistry.GetProfile(Operative).MeleePrimaryDamage);
            }
        }
        else
            Velocity = Vector2.Zero;
        (_attackWas, _swapWas, _jumpWas, _dodgeWas) = (attack, swap, jump, dodge);
    }
}
