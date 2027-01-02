using System;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>Open-world movement, top-down combat actions, the electric bike and the utility boat.</summary>
public partial class ExplorationPlayer : CharacterBody2D
{
    /// <summary>Raised once when health reaches zero; restoring vitals re-arms it.</summary>
    [Signal] public delegate void DefeatedEventHandler();

    /// <summary>Screen scale and the dodge's length.</summary>
    public const float PixelsPerMetre = 16f, GroundAngle = 0.65f, DodgeSeconds = 0.2f;

    private const float DodgeSpeed = 16f;
    private static readonly string[] AtlasOrder = { "Cyber Shogun", "Oceanus", "Apex Titan", "Aura Phoenicia", "Mirage Blade", "Surya Prime" };

    /// <summary>The city walked in; decides where water is.</summary>
    public WorldDefinition City { get; set; } = WorldCatalog.Definition;

    /// <summary>Movement and mount state.</summary>
    public bool MovementEnabled, IsRidingBike, IsRidingBoat, InInterior;

    /// <summary>Facing, one of eight steps.</summary>
    public int Facing;

    /// <summary>Vitals.</summary>
    public double CurrentHealth = 100.0, MaxHealth = 100.0, CurrentShield = 50.0, MaxShield = 50.0;

    /// <summary>Combat state and timers.</summary>
    public bool IsAttacking, IsDefending;

    /// <summary>Seconds left on timers.</summary>
    public double AttackCooldown, DodgeCooldown, ShieldRegenTimer;

    private double _dodgeTimer;
    private Vector2 _dodgeDirection;
    private bool _defeatRaised;
    private Sprite2D _sprite, _bikeSprite, _boatSprite;
    private AudioStreamPlayer2D _bikeEngine;
    private string _operative = "";
    private double _stride;

    /// <summary>True during the dodge burst, when damage is ignored.</summary>
    public bool IsDodging => _dodgeTimer > 0.0;

    /// <summary>The jump and ground pound under way.</summary>
    public JumpArc Air { get; } = new();

    /// <summary>Raised when a ground pound hits the street.</summary>
    public event Action PoundLanded;

    /// <summary>Leaves the ground; false while mounted, dodging, in the air or just after a pound.</summary>
    public bool ExecuteJump()
    {
        if (IsRidingBike || IsRidingBoat || IsDodging || !Air.Jump())
            return false;
        IsDefending = false;
        return true;
    }

    /// <summary>From the air, drops and slams the ground; false on the ground or just after a pound.</summary>
    public bool ExecuteGroundPound()
    {
        if (!Air.Pound())
            return false;
        IsDefending = false;
        return true;
    }

    /// <summary>Creates the foot collider, sprites and camera.</summary>
    public override void _Ready()
    {
        MotionMode = MotionModeEnum.Floating;
        CollisionLayer = 2;
        CollisionMask = 1;
        AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = 5f } });
        _sprite = new Sprite2D { Hframes = 4, Vframes = 8, Offset = new Vector2(0, -23), Scale = Vector2.One * 0.65f };
        AddChild(_sprite);
        _bikeSprite = new Sprite2D
        {
            Name = "BikeMountSprite", Offset = new Vector2(0, -10), Scale = Vector2.One * 0.7f, Visible = false, ZIndex = -1,
        };
        AddChild(_bikeSprite);
        _bikeSprite.Texture = StandInAssets.Texture(StandInAssets.BikeTexture);
        if (_bikeSprite.Texture != null)
        {
            // Seen from above, so it turns with facing about its own centre.
            _bikeSprite.Offset = Vector2.Zero;
            _bikeSprite.Position = new Vector2(0, -10);
            _bikeSprite.Scale = Vector2.One * 0.45f;
        }
        else
        {
            _bikeSprite.AddChild(Polygon("BikeFrame", "4edee5", new Vector2(-18, -6), new Vector2(14, -12), new Vector2(20, -6), new Vector2(-12, 0)));
            _bikeSprite.AddChild(Polygon("BikeWheelRear", "1b2433", new Vector2(-24, -2), new Vector2(-16, -8), new Vector2(-8, -2), new Vector2(-16, 4)));
            _bikeSprite.AddChild(Polygon("BikeWheelFront", "1b2433", new Vector2(10, -2), new Vector2(18, -8), new Vector2(26, -2), new Vector2(18, 4)));
        }
        _bikeEngine = StandInAssets.AddPlayer(this, StandInAssets.BikeEngine, -14f, true);
        _boatSprite = new Sprite2D
        {
            Name = "BoatMountSprite", Offset = new Vector2(0, -5), Scale = Vector2.One * 0.8f, Visible = false, ZIndex = -1,
        };
        AddChild(_boatSprite);
        AddChild(new Camera2D { Position = new Vector2(0, -40), PositionSmoothingEnabled = false, Zoom = Vector2.One * 0.8f });
        RefreshOperative();
    }

    /// <summary>A filled polygon for the bike's fallback shapes.</summary>
    private static Polygon2D Polygon(string name, string colorHex, params Vector2[] points) =>
        new() { Name = name, Color = new Color(colorHex), Polygon = points };

    /// <summary>
    /// Loads the active operative's atlas. Health and shield carry over as fractions, so swapping
    /// neither loses nor gains them; the first load is full.
    /// </summary>
    public void RefreshOperative()
    {
        string active = OperativeRoster.Current.Active;
        if (_operative == active || _sprite == null)
            return;
        double healthFraction = _operative.Length == 0 || MaxHealth <= 0.0 ? 1.0 : CurrentHealth / MaxHealth;
        double shieldFraction = _operative.Length == 0 || MaxShield <= 0.0 ? 1.0 : CurrentShield / MaxShield;
        _operative = active;
        OperativeProfile profile = OperativeRegistry.GetProfile(active);
        MaxHealth = profile.MaxHealth;
        MaxShield = profile.MaxShield;
        CurrentHealth = MaxHealth * healthFraction;
        CurrentShield = MaxShield * shieldFraction;
        string path = $"res://assets/world/operative_{Math.Max(0, Array.IndexOf(AtlasOrder, active))}.png";
        if (ResourceLoader.Exists(path))
            _sprite.Texture = GD.Load<Texture2D>(path);
    }

    /// <summary>The saved id of the car.</summary>
    public const string CarId = "veh_city_car";

    /// <summary>True while driving the car; IsRidingBike is then true as well, as for any land vehicle.</summary>
    public bool IsDriving { get; private set; }

    private float _carSpeed;

    /// <summary>The paint of the vehicle being ridden.</summary>
    public int Paint { get; private set; }

    /// <summary>Gets into a car or onto a motorbike, facing the way it was parked.</summary>
    public bool Mount(bool car, int paint, int facing, WorldPoint metres)
    {
        if (IsRidingBike || !ToggleBikeAt(metres))
            return false;
        (IsDriving, Paint, Facing, _carSpeed) = (car, paint, facing, 0f);
        UpdateBikeHeading();
        return true;
    }

    /// <summary>Gets on or off the motorbike; getting off leaves the car too. Not indoors, in water or on the boat.</summary>

    public bool ToggleBikeAt(WorldPoint metres)
    {
        if (IsRidingBike)
        {
            IsRidingBike = false;
            IsDriving = false;
            if (_bikeSprite != null)
                _bikeSprite.Visible = false;
            _bikeEngine?.Stop();
            return true;
        }
        if (InInterior || IsRidingBoat || Air.Airborne || City.Water(metres))
            return false;
        IsRidingBike = true;
        Paint = 0;
        IsDefending = false;
        if (_bikeSprite != null)
            _bikeSprite.Visible = true;
        UpdateBikeHeading();
        StandInAssets.Play(_bikeEngine);
        return true;
    }

    /// <summary>Points the top-down art along the facing; the fallback shapes must not rotate.</summary>
    private void UpdateBikeHeading()
    {
        if (_bikeSprite?.Texture != null)
            _bikeSprite.Rotation = Facing * Mathf.Pi / 4f + Mathf.Pi;
    }

    /// <summary>Toggles the boat: only on water, outdoors and off the bike.</summary>
    public bool ToggleBoatAt(WorldPoint metres)
    {
        if (IsRidingBoat)
        {
            IsRidingBoat = false;
            if (_boatSprite != null)
                _boatSprite.Visible = false;
            return true;
        }
        if (InInterior || IsRidingBike || Air.Airborne || !City.Water(metres))
            return false;
        IsRidingBoat = true;
        if (_boatSprite != null)
            _boatSprite.Visible = true;
        return true;
    }

    /// <summary>A light attack; false while busy or mounted.</summary>
    public bool ExecuteAttack()
    {
        if (IsAttacking || AttackCooldown > 0.0 || IsRidingBike || IsRidingBoat || Air.Rooted)
            return false;
        IsAttacking = true;
        AttackCooldown = 0.45;
        ShieldRegenTimer = 3.0;
        return true;
    }

    /// <summary>Guard stance; false while mounted.</summary>
    public bool ExecuteDefend(bool active)
    {
        if (IsRidingBike || IsRidingBoat)
        {
            IsDefending = false;
            return false;
        }
        IsDefending = active;
        return true;
    }

    /// <summary>Evasive dash; false on cooldown or mounted.</summary>
    public bool ExecuteDodge()
    {
        if (DodgeCooldown > 0.0 || IsRidingBike || IsRidingBoat || Air.Airborne || Air.Recovering)
            return false;
        DodgeCooldown = 1.0;
        _dodgeTimer = DodgeSeconds;
        Vector2 input = MovementEnabled ? Input.GetVector("world_left", "world_right", "world_up", "world_down") : Vector2.Zero;
        // With no direction held, dodge along the facing.
        float angle = Facing * Mathf.Pi / 4f;
        _dodgeDirection = input.LengthSquared() > 0f ? input.Normalized() : new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle));
        return true;
    }

    /// <summary>Applies damage after armour (halved while guarding); the shield absorbs first.</summary>
    public void TakeDamage(double rawDamage)
    {
        // A jump carries the hero over a drone's ground strike.
        if (IsDodging || Air.Vaulting || _defeatRaised)
            return;
        double mitigated = rawDamage * (1.0 - OperativeRegistry.GetProfile(_operative).DamageReduction);
        if (IsDefending)
            mitigated *= 0.5;
        if (CurrentShield > 0.0)
        {
            double absorbed = Math.Min(CurrentShield, mitigated);
            CurrentShield -= absorbed;
            mitigated -= absorbed;
        }
        CurrentHealth = Math.Max(0.0, CurrentHealth - mitigated);
        ShieldRegenTimer = 4.0;
        if (CurrentHealth <= 0.0)
        {
            _defeatRaised = true;
            EmitSignal(SignalName.Defeated);
        }
    }

    /// <summary>Full health and shield; re-arms defeat.</summary>
    public void RestoreFullVitals()
    {
        CurrentHealth = MaxHealth;
        CurrentShield = MaxShield;
        _defeatRaised = false;
        Air.Reset();
    }

    /// <summary>Moves at 4 m/s, 8 sprinting, 20 on the bike, up to 32 in the car or 14 on the boat.</summary>
    public override void _PhysicsProcess(double delta)
    {
        if (!IsInsideTree())
            return;
        if (AttackCooldown > 0.0)
        {
            AttackCooldown = Math.Max(0.0, AttackCooldown - delta);
            if (AttackCooldown == 0.0)
                IsAttacking = false;
        }
        if (DodgeCooldown > 0.0)
            DodgeCooldown = Math.Max(0.0, DodgeCooldown - delta);
        if (Air.Tick((float)delta) && !_defeatRaised)
            PoundLanded?.Invoke();
        if (ShieldRegenTimer > 0.0)
            ShieldRegenTimer -= delta;
        else if (CurrentShield < MaxShield)
            CurrentShield = Math.Min(MaxShield, CurrentShield + OperativeRegistry.GetProfile(_operative).ShieldRegenRate * delta);

        Vector2 direction = MovementEnabled ? Input.GetVector("world_left", "world_right", "world_up", "world_down") : Vector2.Zero;
        float speed;
        if (_dodgeTimer > 0.0)
        {
            // The burst replaces movement and stops if the world pauses play.
            _dodgeTimer = Math.Max(0.0, _dodgeTimer - delta);
            direction = MovementEnabled ? _dodgeDirection : Vector2.Zero;
            speed = DodgeSpeed;
        }
        else
        {
            // The car picks up speed from a slow start and loses it when let go.
            _carSpeed = direction == Vector2.Zero ? 0f : Mathf.MoveToward(Mathf.Max(_carSpeed, 10f), 32f, 16f * (float)delta);
            speed = IsDriving ? _carSpeed : IsRidingBike ? 20f : IsRidingBoat ? 14f : Input.IsActionPressed("world_run") ? 8f : 4f;
        }
        // A ground pound and its landing hold the hero still.
        if (Air.Rooted)
            direction = Vector2.Zero;
        Velocity = new Vector2(direction.X, direction.Y * GroundAngle) * (speed * PixelsPerMetre);
        MoveAndSlide();
        bool moving = direction.LengthSquared() > 0f;
        if (moving)
        {
            // Atlas rows rotate the south-facing rig clockwise.
            Facing = (Mathf.RoundToInt(Mathf.Atan2(-direction.X, direction.Y) / (Mathf.Pi / 4f)) + 8) % 8;
            UpdateBikeHeading();
            _stride += delta * (speed >= 8f ? 12.0 : 7.0);
        }
        if (_sprite != null)
            _sprite.Frame = Facing * 4 + (moving ? 1 + (int)_stride % 3 : 0);
    }

    /// <summary>Projects a small local offset onto the angled ground.</summary>
    public static Vector2 Project(double x, double y) => new((float)(x * PixelsPerMetre), (float)(y * PixelsPerMetre * GroundAngle));
}
