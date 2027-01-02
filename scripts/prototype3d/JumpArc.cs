using Godot;

namespace Wardline;

/// <summary>
/// The height of one hero's jump and ground pound, shared by the missions, the open world, its buildings and
/// player 2. It only tracks height and timers; the owner lifts its model, and deals the pound's damage.
/// </summary>
public sealed class JumpArc
{
    private const float JumpSpeed = 9.5f, Gravity = 26, PoundSpeed = 18;
    // Above this the hero is clear of shots, floor hazards and ground strikes.
    private const float ClearHeight = 0.6f;
    private const float Recovery = 0.55f, Cooldown = 1.5f;
    // How far a model without its own slam animation leans forward on landing, in radians.
    private const float BendAngle = 0.6f;

    /// <summary>How far around the landing spot a pound hits, in metres.</summary>
    public const float PoundRadius = 3.5f;

    /// <summary>A pound's damage as a multiple of one melee hit.</summary>
    public const float PoundPower = 1.5f;

    private float _rise, _landing, _cooldown;

    /// <summary>How far off the ground the hero is, in metres.</summary>
    public float Height { get; private set; }

    /// <summary>True while a ground pound is on its way down.</summary>
    public bool Pounding { get; private set; }

    /// <summary>True from take-off until landing.</summary>
    public bool Airborne => Height > 0 || _rise > 0;

    /// <summary>True while high enough for shots and ground attacks to pass underneath.</summary>
    public bool Vaulting => Height > ClearHeight;

    /// <summary>True just after a pound, while the hero is still bent over the blade.</summary>
    public bool Recovering => _landing > 0;

    /// <summary>True while a pound or its landing holds the hero still.</summary>
    public bool Rooted => Pounding || Recovering;

    /// <summary>Leaves the ground; false in the air or while recovering.</summary>
    public bool Jump()
    {
        if (Airborne || Recovering)
            return false;
        _rise = JumpSpeed;
        return true;
    }

    /// <summary>Starts a ground pound; false on the ground, already pounding or just after one.</summary>
    public bool Pound()
    {
        if (!Airborne || Pounding || _cooldown > 0)
            return false;
        Pounding = true;
        _rise = -PoundSpeed;
        return true;
    }

    /// <summary>Gives up a pound, leaving the hero to fall normally.</summary>
    public void CancelPound() => Pounding = false;

    /// <summary>Moves up or down by one step; true on the step a pound hits the ground.</summary>
    public bool Tick(float step)
    {
        _cooldown = Mathf.Max(0, _cooldown - step);
        _landing = Mathf.Max(0, _landing - step);
        if (!Airborne)
            return false;
        _rise = Pounding ? -PoundSpeed : _rise - Gravity * step;
        Height = Mathf.Max(0, Height + _rise * step);
        if (Height > 0 || _rise > 0)
            return false;
        _rise = 0;
        if (!Pounding)
            return false;
        Pounding = false;
        _landing = Recovery;
        _cooldown = Cooldown;
        return true;
    }

    /// <summary>Takes the height the server has, for a puppet.</summary>
    public void Show(float height) => Height = height;

    /// <summary>Puts the hero back on the ground at once.</summary>
    public void Reset()
    {
        Height = _rise = _landing = _cooldown = 0;
        Pounding = false;
    }

    /// <summary>The model's own animation of a name, or the stand-in every character has.</summary>
    public static string Clip(AnimationPlayer animation, string own, string fallback) =>
        animation.HasAnimation(own) ? own : fallback;

    /// <summary>How far to lean a model forward on landing: only for one with no slam animation.</summary>
    public float Bend(AnimationPlayer animation) => Recovering && !animation.HasAnimation("pound-land") ? BendAngle : 0;
}
