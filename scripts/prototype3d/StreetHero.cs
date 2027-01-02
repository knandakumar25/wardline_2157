using Godot;

namespace Wardline;

/// <summary>
/// The prototype's player: moves on the ground plane, faces where it walks, rolls to dodge, jumps and
/// swings a sword, parries shots and can be hurt. Uses the existing world_* actions, so keyboard and Xbox or
/// PlayStation pads work. Health, shield and ability follow the active operative's profile; a mission can
/// let the squad swap, sharing one health and shield ratio so swapping never heals.
/// </summary>
public partial class StreetHero : CharacterBody3D
{
    private const float WalkSpeed = 3.5f, RunSpeed = 7.0f, DodgeSpeed = 13.0f;
    private const float DodgeSeconds = 0.3f, DodgeCooldown = 0.6f;
    private const float AttackSeconds = 0.45f, HitAfter = 0.18f;

    /// <summary>How far a swing reaches, in metres.</summary>
    public const float Reach = 2.2f;

    /// <summary>
    /// How one operative fights: weapon model (null for bare hands) and whether there is one in each hand,
    /// swing animation and timing, reach in metres, how far to the side a swing lands (-1 is all around),
    /// damage as a share of the profile's, and what the signature ability does to enemies around the hero.
    /// </summary>
    private sealed record Style(string Weapon, bool Pair, string Swing, float Seconds, float HitAfter, float Reach,
        float Arc, float Power, float BurstDamage = 0, float BurstRadius = 0, float Shove = 0);

    /// <summary>Kaito's sword and parry, and Oceanus's sword and water bolt; the rest differ from them.</summary>
    private static readonly Style Sword = new("weapon-sword", false, "attack-melee-right", AttackSeconds, HitAfter, Reach, 0.3f, 1);

    private static Style StyleOf(string operative) => operative switch
    {
        // A long, narrow spear thrust; raising the Bulwark burns what stands close.
        "Surya Prime" => new("weapon-spear", false, "attack-melee-right", 0.55f, 0.24f, 3.2f, 0.75f, 1, 25, 3.5f),
        // A slow blow that hits everything around; the slam throws a damaging shockwave.
        "Apex Titan" => new("shield-rectangle", false, "attack-kick-right", 0.75f, 0.35f, 2.6f, -1, 1, 45, 4.0f, 1.0f),
        // A wide wave of sound from further off; the pulse pushes enemies away.
        "Aura Phoenicia" => new(null, false, "interact-right", 0.6f, 0.25f, 3.6f, 0, 0.7f, 20, 5.0f, 3.0f),
        // Two quick blades; the blink cuts whatever it passes through.
        "Mirage Blade" => new("weapon-sword", true, "attack-melee-right", 0.26f, 0.1f, 1.9f, 0.3f, 0.65f, 40, 1.4f),
        _ => Sword,
    };

    private Style _style = Sword;

    /// <summary>1 for the person who leads, 2 for the second player, who is read from their own controller.</summary>
    public int Player = 1;

    /// <summary>On player 1's hero: player 2's, or null.</summary>
    public StreetHero Partner;

    private readonly System.Collections.Generic.HashSet<string> _down = new();

    /// <summary>Online, on the server: this hero's player's controls, in place of anything local.</summary>
    public NetInput Remote;

    /// <summary>Online, in a game: the server moves this hero; here it is only shown.</summary>
    public bool Puppet;

    /// <summary>Which way the model is turned, roll included.</summary>
    public Vector3 Turn => _body.Rotation;

    /// <summary>The animation playing, or "".</summary>
    public string Animation => _animation.CurrentAnimation;

    /// <summary>Puts a puppet where the server has it.</summary>
    public void Show(Vector3 position, Vector3 turn, string animation, string operative)
    {
        if (operative != Profile.DisplayName)
            Become(operative);
        // A puppet's jump arrives as the height of its position.
        Position = new Vector3(position.X, 0, position.Z);
        _air.Show(position.Y);
        _body.Position = new Vector3(0, position.Y, 0);
        _body.Rotation = turn;
        if (animation.Length > 0 && _animation.CurrentAnimation != animation && _animation.HasAnimation(animation))
            _animation.Play(animation, 0.12f);
    }

    /// <summary>Takes on the health and shield the server has for a puppet.</summary>
    public void ShowVitals(float health, float shield) => (Health, Shield) = (health, shield);

    /// <summary>True while this hero's player holds an action.</summary>
    private bool Held(string action) => Remote?.Held(action) ?? (Player == 2 ? CoOp.Held(action) : Input.IsActionPressed(action));

    /// <summary>Player 1's hero and, in co-op, player 2's.</summary>
    public System.Collections.Generic.IEnumerable<StreetHero> Party => Partner == null ? new[] { this } : new[] { this, Partner };

    /// <summary>The nearest hero still standing, for enemies to go for; this one when nobody is.</summary>
    public StreetHero Nearest(Vector3 from) => Partner is { Defeated: false }
        && (Defeated || from.DistanceSquaredTo(Partner.Position) < from.DistanceSquaredTo(Position)) ? Partner : this;

    /// <summary>True on the frame this hero's player presses either action.</summary>
    private bool Pressed(string action, string other = null)
    {
        if (Player == 1 && Remote == null)
            return Input.IsActionJustPressed(action) || (other != null && Input.IsActionJustPressed(other));
        bool held = Held(action) || (other != null && Held(other));
        bool was = _down.Contains(action);
        if (held)
            _down.Add(action);
        else
            _down.Remove(action);
        return held && !was;
    }

    /// <summary>The active operative.</summary>
    public OperativeProfile Profile { get; private set; } = OperativeRegistry.GetProfile("Cyber Shogun");

    /// <summary>Full health of the active operative.</summary>
    public float MaxHealth => Profile.MaxHealth;

    /// <summary>Full shield of the active operative.</summary>
    public float MaxShield => Profile.MaxShield;

    /// <summary>Raised with the ability tag when the operative uses their signature ability.</summary>
    public event System.Action<string> AbilityUsed;

    /// <summary>Damage of one sword hit.</summary>
    public const float SwordDamage = 35;

    private const float ParrySeconds = 0.35f, ParryCooldown = 0.6f, RegenDelay = 4, SwapCooldown = 0.8f;

    /// <summary>How far the abilities that act on barriers reach, in metres.</summary>
    public const float AbilityReach = 4.0f;

    private const float BlinkDistance = 2.25f;

    /// <summary>Health left.</summary>
    public float Health { get; private set; } = 100;

    /// <summary>Shield left; it takes damage first and refills after a quiet spell.</summary>
    public float Shield { get; private set; } = 50;

    /// <summary>True during the short window in which a shot is turned back.</summary>
    public bool Parrying => _parry > 0;

    /// <summary>True once health has run out, until <see cref="Restore"/>.</summary>
    public bool Defeated => Health <= 0;

    /// <summary>Raised once when health runs out.</summary>
    public event System.Action Fell;

    private float _parry, _parryCooldown, _sinceHurt, _swapCooldown, _abilityCooldown, _phase, _bulwark;

    /// <summary>True for a moment after Phase Blink, while hazards pass through.</summary>
    public bool Phased => _phase > 0;

    /// <summary>True while Solar Bulwark absorbs everything.</summary>
    public bool Bulwarked => _bulwark > 0;

    /// <summary>Where the last Phase Blink started.</summary>
    public Vector3 BlinkedFrom { get; private set; }

    /// <summary>True while a dodge roll is carrying the hero.</summary>
    public bool Dodging => _dodge > 0;

    private Node3D _body;
    private AnimationPlayer _animation;
    private float _dodge, _cooldown, _attack;
    private bool _hit;
    // Length of the swing under way and how far into it the hit lands; heavy swings differ.
    private float _swingSeconds, _swingHitAfter;

    /// <summary>Loads the character, puts a sword in its right hand and adds its collider.</summary>
    public override void _Ready()
    {
        AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = 0.45f, Height = 1.8f }, Position = new Vector3(0, 0.9f, 0) });
        _body = new Node3D();
        AddChild(_body);
        BuildModel();
    }

    /// <summary>The character model of an operative.</summary>
    public static string ModelOf(string operative) => operative switch
    {
        "Oceanus" => "character-female-b",
        "Apex Titan" => "character-male-d",
        "Aura Phoenicia" => "character-female-d",
        "Mirage Blade" => "character-male-e",
        "Surya Prime" => "character-male-f",
        _ => CharacterModel.Kaito,
    };

    /// <summary>
    /// The model of the active operative, with its weapon in its hand. Kaito's model has its own blade, so
    /// nothing is attached to it.
    /// </summary>
    private void BuildModel()
    {
        foreach (Node child in _body.GetChildren())
        {
            _body.RemoveChild(child);
            child.QueueFree();
        }
        _animation = CharacterModel.Add(_body, ModelOf(Profile.DisplayName));

        _style = StyleOf(Profile.DisplayName);
        if (_style.Weapon != null && ModelOf(Profile.DisplayName) != CharacterModel.Kaito)
        {
            var skeleton = (Skeleton3D)_body.FindChildren("*", nameof(Skeleton3D), true, false)[0];
            foreach (string arm in _style.Pair ? new[] { "arm-right", "arm-left" } : new[] { "arm-right" })
            {
                var hand = new BoneAttachment3D { BoneName = arm };
                skeleton.AddChild(hand);
                var weapon = GD.Load<PackedScene>($"res://assets/3d/kenney/mini_characters/{_style.Weapon}.glb").Instantiate<Node3D>();
                weapon.Position = new Vector3(arm == "arm-right" ? -0.14f : 0.14f, -0.06f, 0.03f);
                weapon.RotationDegrees = new Vector3(90, 0, 0);
                hand.AddChild(weapon);
            }
        }
        _animation.Play("idle");
    }

    /// <summary>Reads the controls, moves, and lands a pending hit.</summary>
    public override void _PhysicsProcess(double delta)
    {
        if (Puppet)
            return;
        float step = (float)delta;
        _cooldown = Mathf.Max(0, _cooldown - step);
        _parry = Mathf.Max(0, _parry - step);
        _parryCooldown = Mathf.Max(0, _parryCooldown - step);
        _swapCooldown = Mathf.Max(0, _swapCooldown - step);
        _abilityCooldown = Mathf.Max(0, _abilityCooldown - step);
        _phase = Mathf.Max(0, _phase - step);
        _bulwark = Mathf.Max(0, _bulwark - step);
        _sinceHurt += step;
        TickSpecial(step);
        TickKaito(step);
        TickAir(step);
        if (Defeated)
            return;
        if (_sinceHurt > RegenDelay)
            Shield = Mathf.Min(MaxShield, Shield + Profile.ShieldRegenRate * step);
        Vector2 stick = Remote != null ? Remote.Stick : Player == 2 ? CoOp.Stick() : Input.GetVector("world_left", "world_right", "world_up", "world_down");
        var wish = new Vector3(stick.X, 0, stick.Y);
        // Ancestral Strike roots the hero until it lands.
        if (Striking)
            return;

        // A ground pound and its landing root the hero.
        if (_air.Rooted)
        {
            Velocity = Vector3.Zero;
            return;
        }

        if (Pressed("world_jump"))
            Jump();
        if (Pressed("street_dodge"))
        {
            if (Airborne)
                GroundPound();
            else
                Dodge(wish);
        }
        // Kaito reads pad X as the heavy attack; for the others it stays a second attack button.
        if (IsKaito)
            ReadKaito(step);
        else if (Pressed("world_attack", "street_attack"))
            Attack();
        if (Pressed("world_defend"))
            UseAbility();
        if (Pressed("street_special"))
            UseSpecial();
        if (Pressed("world_swap"))
            Swap();

        if (_dodge > 0)
        {
            _dodge = Mathf.Max(0, _dodge - step);
            _body.Rotation = new Vector3(_dodge > 0 ? Mathf.Tau * (1 - _dodge / DodgeSeconds) : 0, _body.Rotation.Y, 0);
        }
        else if (_attack > 0)
        {
            _attack = Mathf.Max(0, _attack - step);
            // A swing roots the hero on the ground but not in the air.
            Velocity = Airborne ? wish * WalkSpeed * (Profile.MoveSpeed / 400) : Vector3.Zero;
            if (!_hit && _attack <= _swingSeconds - _swingHitAfter)
            {
                _hit = true;
                Strike();
            }
            // A press during a swing chains the next hit of the combo.
            if (_attack <= 0 && _queued)
                Attack();
        }
        else
        {
            bool run = Held("world_run");
            Velocity = wish * (run ? RunSpeed : WalkSpeed) * (Profile.MoveSpeed / 400);
            if (wish.LengthSquared() > 0.01f)
            {
                Face(wish);
                Play(Airborne ? "jump" : run ? "sprint" : "walk");
            }
            else
                Play(Airborne ? "jump" : "idle");
        }
        MoveAndSlide();
    }

    /// <summary>Left click also attacks; a screen touch, which Godot also reports as a click, does not.</summary>
    public override void _UnhandledInput(InputEvent @event)
    {
        if (Player == 1 && Remote == null && !Puppet && @event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click
            && click.Device != Godot.InputEvent.DeviceIdEmulation && !TouchControls.IsActive)
            Attack();
    }

    /// <summary>Rolls toward the held direction, or straight ahead when none is held.</summary>
    public void Dodge(Vector3 wish)
    {
        if (_cooldown > 0 || Airborne)
            return;
        if (wish.LengthSquared() > 0.01f)
            Face(wish);
        Velocity = _body.Basis.Z * DodgeSpeed;
        _dodge = DodgeSeconds;
        _cooldown = DodgeCooldown;
        _attack = 0;
        _queued = false;
        Play("crouch");
        // The roll is the 3D form of a dash; only Mirage Blade's count.
        GameAchievements.Instance?.Dashed(Profile.DisplayName);
    }

    /// <summary>Swaps to the next operative who has joined; false when there is none or the hero cannot.</summary>
    public bool Swap()
    {
        if (_swapCooldown > 0 || _attack > 0 || _dodge > 0 || Striking || Defeated)
            return false;
        if (Player == 2)
        {
            // Player 2 changes among the others without touching player 1's choice.
            string other = CoOp.NextOperative(Profile.DisplayName, ((Mission3D)GetParent()).Hero.Profile.DisplayName);
            if (other == Profile.DisplayName)
                return false;
            Become(other);
            _swapCooldown = SwapCooldown;
            return true;
        }
        OperativeRoster roster = OperativeRoster.Current;
        string before = Profile.DisplayName;
        roster.SetActive(before);
        string next = roster.Cycle(1);
        if (next == before)
            return false;
        Become(next);
        _swapCooldown = SwapCooldown;
        return true;
    }

    /// <summary>Takes on another operative's profile and model, keeping the health and shield ratios.</summary>
    public void Become(string operative)
    {
        float health = Health / MaxHealth, shield = Shield / MaxShield;
        Profile = OperativeRegistry.GetProfile(operative);
        Health = health * MaxHealth;
        Shield = shield * MaxShield;
        BuildModel();
    }

    /// <summary>Uses the signature ability: parry, douse, slam, Aura's pulse, Mirage's blink or Surya's Bulwark.</summary>
    public void UseAbility()
    {
        string tag = OperativeRoster.AbilityTagOf(Profile.DisplayName);
        if (tag == LevelCatalog.Parry)
        {
            Parry();
            return;
        }
        if (_abilityCooldown > 0 || Defeated)
            return;
        _abilityCooldown = tag == LevelCatalog.Douse ? 0.3f : tag == LevelCatalog.Bulwark ? 3.0f : tag is LevelCatalog.Slam or LevelCatalog.Resonate ? 2.5f : 2.0f;
        if (tag == LevelCatalog.Bulwark)
            _bulwark = 1.4f;
        if (tag == LevelCatalog.Phase)
        {
            // Walls still stop the blink.
            BlinkedFrom = Position;
            _phase = 0.8f;
            MoveAndCollide(_body.Basis.Z * BlinkDistance);
        }
        _animation.Stop();
        _animation.Play(tag == LevelCatalog.Slam ? "attack-kick-right" : "holding-right-shoot", -1, 1.4f);
        foreach (Node node in GetTree().GetNodesInGroup(IAbilityTarget.Group))
            if (node is IAbilityTarget { Alive: true } target && target.Tag == tag && target.DistanceFrom(Position) <= AbilityReach)
                target.Affect();
        if (tag == LevelCatalog.Douse)
            Shoot();
        Burst(tag == LevelCatalog.Phase ? BlinkedFrom : Position);
        AbilityUsed?.Invoke(tag);
    }

    /// <summary>
    /// Fires Oceanus's water bolt at the nearest sentry or boss in range and roughly ahead or to the side,
    /// else straight ahead.
    /// </summary>
    private void Shoot()
    {
        Vector3 ahead = _body.Basis.Z, aim = ahead;
        float nearest = WaterBolt.Range;
        foreach (IStrikeable target in Targets())
        {
            if (target is not (SentryRobot or IReflectable))
                continue;
            Vector3 to = target.Position - Position;
            to.Y = 0;
            if (to.Length() > nearest || to.LengthSquared() < 0.01f || ahead.Dot(to.Normalized()) < -0.2f)
                continue;
            nearest = to.Length();
            aim = to.Normalized();
        }
        Face(aim);
        GetParent().AddChild(new WaterBolt { Position = Position + Vector3.Up * 0.9f, Direction = aim });
    }

    /// <summary>
    /// The combat half of an ability: hurts, and may push away, every enemy within the style's radius of the line
    /// from a point to the hero (a single spot unless the hero just blinked), and flashes a ring of that size.
    /// </summary>
    private void Burst(Vector3 from)
    {
        if (_style.BurstRadius <= 0)
            return;
        foreach (IStrikeable target in new System.Collections.Generic.List<IStrikeable>(Targets()))
        {
            Vector3 near = Geometry3D.GetClosestPointToSegment(target.Position, from, Position);
            Vector3 away = target.Position - near;
            away.Y = 0;
            if (away.Length() > _style.BurstRadius)
                continue;
            target.TakeHit(_style.BurstDamage);
            if (_style.Shove > 0 && target is SentryRobot sentry && away.LengthSquared() > 0.01f)
                sentry.MoveAndCollide(away.Normalized() * _style.Shove);
        }
        Ring(Position, _style.BurstRadius);
    }

    /// <summary>Flashes a ring in the operative's colour, growing to a radius around a point.</summary>
    private void Ring(Vector3 at, float radius)
    {
        var ring = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.85f, OuterRadius = 1 },
            MaterialOverride = NeonCity.Glow(Profile.ThemeColor),
            Position = at + Vector3.Up * 0.2f,
            Scale = Vector3.One * 0.3f,
        };
        GetParent().AddChild(ring);
        Tween tween = ring.CreateTween();
        tween.TweenProperty(ring, "scale", Vector3.One * radius, 0.25);
        tween.TweenCallback(Callable.From(ring.QueueFree));
    }

    /// <summary>Opens the parry window.</summary>
    public void Parry()
    {
        if (_parryCooldown > 0 || Defeated)
            return;
        _parry = ParryWindow;
        _parryCooldown = ParryCooldown;
        _animation.Stop();
        _animation.Play("holding-right", -1, 2.0f);
        AbilityUsed?.Invoke(LevelCatalog.Parry);
    }

    /// <summary>Hurts the hero, shield first. A dodge roll avoids everything.</summary>
    public void TakeDamage(float damage)
    {
        if (Puppet || Defeated || Dodging || Bulwarked || Striking)
            return;
        _sinceHurt = 0;
        GameAchievements.Instance?.PlayerDamaged();
        damage *= 1 - Profile.DamageReduction;
        AddCharge(damage * ChargePerTaken);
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
        _dodge = _attack = _parry = _phase = _bulwark = _abilityCooldown = 0;
        ResetSpecial();
        ResetKaito();
        ResetJump();
        _body.Rotation = new Vector3(0, Mathf.Pi / 2, 0);
        _animation.Play("idle");
    }

    /// <summary>
    /// Starts a swing. For Kaito it is the next hit of a three-hit combo, and a press during a swing
    /// is kept for when it ends.
    /// </summary>
    public void Attack()
    {
        if (IsKaito && _attack > 0 && !_heavy)
            _queued = true;
        if (_attack > 0 || _dodge > 0 || Striking || Defeated)
            return;
        _combo = _combo < 3 && _sinceSwing <= ComboWindow ? _combo + 1 : 1;
        _heavy = _queued = false;
        StartSwing(_style.Seconds, _style.HitAfter, _style.Reach);
        _animation.Play(_style.Swing, -1, 1.4f);
    }

    /// <summary>Begins a swing of a given length, turning toward the nearest target when one is close.</summary>
    private void StartSwing(float seconds, float hitAfter, float reach)
    {
        _attack = _swingSeconds = seconds;
        _swingHitAfter = hitAfter;
        _sinceSwing = 0;
        _hit = false;
        IStrikeable nearest = null;
        foreach (IStrikeable target in Targets())
            if (Position.DistanceTo(target.Position) <= reach + 0.8f
                && (nearest == null || Position.DistanceTo(target.Position) < Position.DistanceTo(nearest.Position)))
                nearest = target;
        if (nearest != null)
            Face(nearest.Position - Position);
        _animation.Stop();
    }

    /// <summary>Damages every target within reach and in front.</summary>
    private void Strike()
    {
        if (IsKaito)
        {
            KaitoStrike();
            return;
        }
        foreach (IStrikeable target in Targets())
        {
            Vector3 to = target.Position - Position;
            if (to.Length() <= _style.Reach && (_style.Arc <= -1 || _body.Basis.Z.Dot(to.Normalized()) > _style.Arc))
                target.TakeHit(Profile.MeleePrimaryDamage * _style.Power);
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
        // The jump plays once and holds its last pose, rather than starting again near the top.
        if (_animation.CurrentAnimation != name && !(name == "jump" && _animation.AssignedAnimation == name))
            _animation.Play(name, 0.12f);
    }
}
