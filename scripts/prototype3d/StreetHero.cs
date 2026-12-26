using Godot;

namespace Wardline;

/// <summary>
/// The prototype's player: moves on the ground plane, faces where it walks, rolls to dodge and swings a
/// sword, parries shots and can be hurt. Uses the existing world_* actions, so keyboard and Xbox or
/// PlayStation pads work. Health and shield match Cyber Shogun.
/// </summary>
public partial class StreetHero : CharacterBody3D
{
    private const float WalkSpeed = 3.5f, RunSpeed = 7.0f, DodgeSpeed = 13.0f;
    private const float DodgeSeconds = 0.3f, DodgeCooldown = 0.6f;
    private const float AttackSeconds = 0.45f, HitAfter = 0.18f;

    /// <summary>How far a swing reaches, in metres.</summary>
    public const float Reach = 2.2f;

    /// <summary>Full health and shield.</summary>
    public const float MaxHealth = 100, MaxShield = 50;

    /// <summary>Damage of one sword hit.</summary>
    public const float SwordDamage = 35;

    private const float ParrySeconds = 0.35f, ParryCooldown = 0.6f, RegenDelay = 4, RegenPerSecond = 10;

    /// <summary>Health left.</summary>
    public float Health { get; private set; } = MaxHealth;

    /// <summary>Shield left; it takes damage first and refills after a quiet spell.</summary>
    public float Shield { get; private set; } = MaxShield;

    /// <summary>True during the short window in which a shot is turned back.</summary>
    public bool Parrying => _parry > 0;

    /// <summary>True once health has run out, until <see cref="Restore"/>.</summary>
    public bool Defeated => Health <= 0;

    /// <summary>Raised once when health runs out.</summary>
    public event System.Action Fell;

    private float _parry, _parryCooldown, _sinceHurt;

    /// <summary>True while a dodge roll is carrying the hero.</summary>
    public bool Dodging => _dodge > 0;

    private Node3D _body;
    private AnimationPlayer _animation;
    private float _dodge, _cooldown, _attack;
    private bool _hit;

    /// <summary>Loads the character, puts a sword in its right hand and adds its collider.</summary>
    public override void _Ready()
    {
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.45f, Height = 1.8f }, Position = new Vector3(0, 0.9f, 0) });
        _body = new Node3D();
        AddChild(_body);
        _animation = CharacterModel.Add(_body, "character-male-a");

        var skeleton = (Skeleton3D)_body.FindChildren("*", nameof(Skeleton3D), true, false)[0];
        var hand = new BoneAttachment3D { BoneName = "arm-right" };
        skeleton.AddChild(hand);
        var sword = GD.Load<PackedScene>("res://assets/3d/kenney/mini_characters/weapon-sword.glb").Instantiate<Node3D>();
        sword.Position = new Vector3(-0.14f, -0.06f, 0.03f);
        sword.RotationDegrees = new Vector3(90, 0, 0);
        hand.AddChild(sword);
        _animation.Play("idle");
    }

    /// <summary>Reads the controls, moves, and lands a pending hit.</summary>
    public override void _PhysicsProcess(double delta)
    {
        float step = (float)delta;
        _cooldown = Mathf.Max(0, _cooldown - step);
        _parry = Mathf.Max(0, _parry - step);
        _parryCooldown = Mathf.Max(0, _parryCooldown - step);
        _sinceHurt += step;
        if (Defeated)
            return;
        if (_sinceHurt > RegenDelay)
            Shield = Mathf.Min(MaxShield, Shield + RegenPerSecond * step);
        Vector2 stick = Input.GetVector("world_left", "world_right", "world_up", "world_down");
        var wish = new Vector3(stick.X, 0, stick.Y);

        if (Input.IsActionJustPressed("world_dodge"))
            Dodge(wish);
        if (Input.IsActionJustPressed("world_attack"))
            Attack();
        if (Input.IsActionJustPressed("world_defend"))
            Parry();

        if (_dodge > 0)
        {
            _dodge = Mathf.Max(0, _dodge - step);
            _body.Rotation = new Vector3(_dodge > 0 ? Mathf.Tau * (1 - _dodge / DodgeSeconds) : 0, _body.Rotation.Y, 0);
        }
        else if (_attack > 0)
        {
            _attack = Mathf.Max(0, _attack - step);
            Velocity = Vector3.Zero;
            if (!_hit && _attack <= AttackSeconds - HitAfter)
            {
                _hit = true;
                Strike();
            }
        }
        else
        {
            bool run = Input.IsActionPressed("world_run");
            Velocity = wish * (run ? RunSpeed : WalkSpeed);
            if (wish.LengthSquared() > 0.01f)
            {
                Face(wish);
                Play(run ? "sprint" : "walk");
            }
            else
                Play("idle");
        }
        MoveAndSlide();
    }

    /// <summary>Left click also attacks.</summary>
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            Attack();
    }

    /// <summary>Rolls toward the held direction, or straight ahead when none is held.</summary>
    public void Dodge(Vector3 wish)
    {
        if (_cooldown > 0)
            return;
        if (wish.LengthSquared() > 0.01f)
            Face(wish);
        Velocity = _body.Basis.Z * DodgeSpeed;
        _dodge = DodgeSeconds;
        _cooldown = DodgeCooldown;
        _attack = 0;
        Play("crouch");
    }

    /// <summary>Opens the parry window.</summary>
    public void Parry()
    {
        if (_parryCooldown > 0 || Defeated)
            return;
        _parry = ParrySeconds;
        _parryCooldown = ParryCooldown;
        _animation.Stop();
        _animation.Play("holding-right", -1, 2.0f);
    }

    /// <summary>Hurts the hero, shield first. A dodge roll avoids everything.</summary>
    public void TakeDamage(float damage)
    {
        if (Defeated || Dodging)
            return;
        _sinceHurt = 0;
        float absorbed = Mathf.Min(Shield, damage);
        Shield -= absorbed;
        Health = Mathf.Max(0, Health - (damage - absorbed));
        if (Defeated)
        {
            _animation.Play("die");
            Fell?.Invoke();
        }
    }

    /// <summary>Stands the hero up at a checkpoint with full health and shield.</summary>
    public void Restore(Vector3 position)
    {
        Position = position;
        Velocity = Vector3.Zero;
        Health = MaxHealth;
        Shield = MaxShield;
        _dodge = _attack = _parry = 0;
        _body.Rotation = new Vector3(0, Mathf.Pi / 2, 0);
        _animation.Play("idle");
    }

    /// <summary>Starts a swing, turning toward the nearest target when one is close.</summary>
    public void Attack()
    {
        if (_attack > 0 || _dodge > 0 || Defeated)
            return;
        _attack = AttackSeconds;
        _hit = false;
        IStrikeable nearest = null;
        foreach (IStrikeable target in Targets())
            if (Position.DistanceTo(target.Position) <= Reach + 0.8f
                && (nearest == null || Position.DistanceTo(target.Position) < Position.DistanceTo(nearest.Position)))
                nearest = target;
        if (nearest != null)
            Face(nearest.Position - Position);
        _animation.Stop();
        _animation.Play("attack-melee-right", -1, 1.4f);
    }

    /// <summary>Damages every target within reach and in front.</summary>
    private void Strike()
    {
        foreach (IStrikeable target in Targets())
        {
            Vector3 to = target.Position - Position;
            if (to.Length() <= Reach && _body.Basis.Z.Dot(to.Normalized()) > 0.3f)
                target.TakeHit(SwordDamage);
        }
    }

    /// <summary>The living things a swing could hit.</summary>
    private System.Collections.Generic.IEnumerable<IStrikeable> Targets()
    {
        foreach (Node node in GetTree().GetNodesInGroup(IStrikeable.Group))
            if (node is IStrikeable { Alive: true } target)
                yield return target;
    }

    /// <summary>Turns the model to look along a ground direction; Kenney characters face +Z.</summary>
    private void Face(Vector3 direction) => _body.Rotation = new Vector3(0, Mathf.Atan2(direction.X, direction.Z), 0);

    /// <summary>Changes animation without restarting one that is already playing.</summary>
    private void Play(string name)
    {
        if (_animation.CurrentAnimation != name)
            _animation.Play(name, 0.12f);
    }
}
