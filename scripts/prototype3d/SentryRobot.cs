using Godot;

namespace Wardline;

/// <summary>
/// The 3D sentry: waits until the hero is near, closes to firing range, shows a red line as a warning, then
/// fires an <see cref="EnergyBolt"/> along it. Touching it also hurts.
/// </summary>
public partial class SentryRobot : CharacterBody3D, IStrikeable
{
    private const float Speed = 2.6f, Sight = 15, FiringRange = 8, Windup = 0.8f, Cooldown = 2.4f;
    private const float ContactRange = 1.3f, ContactDamage = 14, ContactEvery = 1.1f;

    /// <summary>The hero it hunts.</summary>
    public StreetHero Hero;

    /// <summary>Health left; two sword hits destroy a sentry at the default.</summary>
    public float Health = 70;

    /// <summary>Scales the damage it does, by touch and by shot.</summary>
    public float Power = 1;

    /// <summary>A gunner stands its ground and fires three lighter shots after a longer warning.</summary>
    public bool Gunner;

    /// <summary>Online, in a game: the server runs this sentry; here it is only shown.</summary>
    public bool Puppet;

    /// <summary>Which way the model is turned.</summary>
    public Vector3 Turn => _body.Rotation;

    /// <summary>The animation playing, or "".</summary>
    public string Animation => _animation.CurrentAnimation;

    /// <summary>True while the red line warns of a shot.</summary>
    public bool Warning => _warning.Visible;

    /// <summary>Puts a puppet where the server has it.</summary>
    public void Show(Vector3 position, Vector3 turn, string animation, bool warning, bool alive)
    {
        if (Alive && !alive)
        {
            Health = 0;
            NeonCity.PlayOnce(GetParent(), StandInAssets.Explosion, -10);
        }
        Position = position;
        _body.Rotation = turn;
        _warning.Visible = warning;
        if (animation.Length > 0 && _animation.CurrentAnimation != animation && _animation.HasAnimation(animation))
            _animation.Play(animation, 0.12f);
    }

    private int _burst;
    private float _between, _stagger;

    /// <summary>True while a perfect parry or Ancestral Strike holds it still.</summary>
    public bool Staggered => _stagger > 0;

    /// <summary>Stops the sentry for a while and cancels the shot it was lining up.</summary>
    public void Stagger(float seconds)
    {
        if (!Alive)
            return;
        _stagger = Mathf.Max(_stagger, seconds);
        _windup = 0;
        _burst = 0;
        _warning.Visible = false;
        _animation.Play("emote-no", -1, 1.0f);
    }

    /// <inheritdoc/>
    public bool Alive => Health > 0;

    /// <summary>Raised when destroyed.</summary>
    public event System.Action Destroyed;

    /// <summary>Raised with each shot fired, so the mission can watch for parries.</summary>
    public event System.Action<EnergyBolt> Fired;

    private AnimationPlayer _animation;
    private Node3D _body;
    private MeshInstance3D _warning;
    private float _cooldown = 1.2f, _windup, _contact, _hurt, _gone = 1.0f;
    private Vector3 _aim;

    /// <summary>Loads the robot, its collider and the warning line.</summary>
    public override void _Ready()
    {
        AddToGroup(IStrikeable.Group);
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.45f, Height = 1.8f }, Position = new Vector3(0, 0.9f, 0) });
        _body = new Node3D { Rotation = new Vector3(0, -Mathf.Pi / 2, 0) };
        AddChild(_body);
        _animation = CharacterModel.Add(_body, "character-robot");
        _warning = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.08f, 0.04f, FiringRange + 2) },
            MaterialOverride = NeonCity.Glow(new Color(1.0f, 0.15f, 0.2f)),
            Position = new Vector3(0, 0.9f, (FiringRange + 2) / 2),
            Visible = false,
        };
        _body.AddChild(_warning);
        _animation.Play("idle");
        if (Gunner)
            _body.Scale = new Vector3(1.15f, 0.8f, 1.15f);
    }

    /// <summary>Approaches, warns, fires and bumps.</summary>
    public override void _PhysicsProcess(double delta)
    {
        if (Puppet)
            return;
        float step = (float)delta;
        if (!Alive)
        {
            _gone -= step;
            if (_gone <= 0)
                QueueFree();
            return;
        }
        _cooldown -= step;
        _contact -= step;
        _hurt -= step;
        // A staggered sentry neither moves, shoots nor bumps.
        if (_stagger > 0)
        {
            _stagger -= step;
            return;
        }
        // A decoy draws the sentry's eye and aim; only the real hero can be bumped.
        StreetHero foe = Hero.Nearest(Position);
        Vector3 to = (foe.Lure ?? foe.Position) - Position;
        to.Y = 0;
        float distance = to.Length();
        Velocity = Vector3.Zero;
        Vector3 real = foe.Position - Position;

        if (new Vector2(real.X, real.Z).Length() < ContactRange && _contact <= 0 && !foe.Defeated)
        {
            foe.TakeDamage(ContactDamage * Power);
            _contact = ContactEvery;
        }
        if (_burst > 0)
        {
            _between -= step;
            if (_between <= 0)
                Fire();
        }
        else if (_windup > 0)
        {
            _windup -= step;
            if (_windup <= 0)
            {
                _burst = Gunner ? 3 : 1;
                Fire();
            }
        }
        else if (distance < Sight && !foe.Defeated)
        {
            _body.Rotation = new Vector3(0, Mathf.Atan2(to.X, to.Z), 0);
            if (distance > FiringRange - 1 && !Gunner)
            {
                Velocity = to.Normalized() * Speed;
                Play("walk");
            }
            else
            {
                Play("idle");
                if (_cooldown <= 0 && distance <= FiringRange + 2)
                {
                    // Aim locks during the warning, so the hero can step or roll out of the way.
                    _aim = to.Normalized();
                    _windup = Gunner ? 1.1f : Windup;
                    _warning.Visible = true;
                    Play("holding-right-shoot");
                }
            }
        }
        else if (_hurt <= 0)
            Play("idle");
        MoveAndSlide();
    }

    /// <inheritdoc/>
    public void TakeHit(float damage)
    {
        if (!Alive)
            return;
        Health -= damage;
        _hurt = 0.3f;
        if (Alive)
        {
            _animation.Play("emote-no", -1, 2.0f);
            return;
        }
        _warning.Visible = false;
        _burst = 0;
        _animation.Play("die");
        NeonCity.PlayOnce(GetParent(), StandInAssets.Explosion, -10);
        GameAchievements.Instance?.EnemyDefeated();
        Destroyed?.Invoke();
    }

    /// <summary>Shoots along the locked aim.</summary>
    private void Fire()
    {
        _warning.Visible = false;
        _cooldown = Cooldown;
        _burst--;
        _between = 0.22f;
        var bolt = new EnergyBolt { Position = Position + Vector3.Up * 0.9f + _aim * 0.8f, Direction = _aim, Hero = Hero, Damage = Gunner ? 12 : 18 };
        GetParent().AddChild(bolt);
        NeonCity.PlayOnce(GetParent(), StandInAssets.BeamShot, -12);
        bolt.Damage *= Power;
        Fired?.Invoke(bolt);
    }

    /// <summary>Changes animation without restarting one that is already playing.</summary>
    private void Play(string name)
    {
        if (_animation.CurrentAnimation != name && _hurt <= 0)
            _animation.Play(name, 0.12f);
    }
}
