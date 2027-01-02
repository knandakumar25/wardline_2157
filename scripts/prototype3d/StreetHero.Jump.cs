using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Jumping and the ground pound in the 3D missions, for all six operatives; the height itself is
/// <see cref="JumpArc"/>. A jump lifts only the model: the body that collides stays on the street, so nobody
/// can hop over a gate, a wall or an enemy. While high enough, enemy shots and floor hazards pass underneath.
/// Attacks work in the air; Dodge in the air slams the weapon into the ground.
/// </summary>
public partial class StreetHero
{
    private const float PoundShove = 1, PoundStagger = 1;

    private readonly JumpArc _air = new();

    /// <summary>How far off the ground the hero is, in metres.</summary>
    public float Height => _air.Height;

    /// <summary>True from take-off until landing.</summary>
    public bool Airborne => _air.Airborne;

    /// <summary>True while high enough for shots and floor hazards to pass underneath.</summary>
    public bool Vaulting => _air.Vaulting;

    /// <summary>True while a ground pound is on its way down.</summary>
    public bool Pounding => _air.Pounding;

    /// <summary>Leaves the ground, cutting off any swing. Does nothing in the air, mid-roll or after a pound.</summary>
    public void Jump()
    {
        if (_dodge > 0 || Striking || Defeated || !_air.Jump())
            return;
        _attack = 0;
        _queued = false;
        _animation.Stop();
        _animation.Play("jump");
    }

    /// <summary>From the air, drops straight down and hits everything around where the hero lands.</summary>
    public void GroundPound()
    {
        if (Striking || Defeated || !_air.Pound())
            return;
        _attack = 0;
        _queued = _heavy = false;
        _animation.Stop();
        _animation.Play(JumpArc.Clip(_animation, "pound-fall", "crouch"));
    }

    /// <summary>Moves the model up or down and lands a pound.</summary>
    private void TickAir(float step)
    {
        if (_air.Tick(step))
            Land();
        _body.Position = new Vector3(0, _air.Height, 0);
        // The lean of a model with no slam animation comes off again with the recovery.
        if (_dodge <= 0 && !Defeated)
            _body.Rotation = new Vector3(_air.Bend(_animation), _body.Rotation.Y, 0);
    }

    /// <summary>The end of a ground pound: hurts, staggers and pushes back every enemy around.</summary>
    private void Land()
    {
        if (Defeated)
            return;
        _animation.Stop();
        _animation.Play(JumpArc.Clip(_animation, "pound-land", "crouch"));
        foreach (IStrikeable target in Targets().ToList())
        {
            Vector3 away = target.Position - Position;
            away.Y = 0;
            if (away.Length() > JumpArc.PoundRadius)
                continue;
            float damage = Profile.MeleePrimaryDamage * JumpArc.PoundPower;
            if (IsKaito)
                Hit(target, damage);
            else
                target.TakeHit(damage);
            if (target is SentryRobot sentry && away.LengthSquared() > 0.01f)
            {
                sentry.MoveAndCollide(away.Normalized() * PoundShove);
                sentry.Stagger(PoundStagger);
            }
        }
        Ring(Position, JumpArc.PoundRadius);
        NeonCity.PlayOnce(GetParent(), StandInAssets.Explosion, -14);
    }

    /// <summary>Puts the hero back on the ground at once, for a return to a checkpoint.</summary>
    private void ResetJump()
    {
        _air.Reset();
        _body.Position = Vector3.Zero;
    }
}
