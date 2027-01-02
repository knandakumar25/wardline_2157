using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Each operative's special move: a large attack on a cooldown, apart from the signature ability that
/// opens barriers. Shogun's Flash has its own short cooldown; the other five share a longer one, so changing
/// among them does not give another one.
/// </summary>
public partial class StreetHero
{
    /// <summary>Seconds between special moves.</summary>
    public const float SpecialCooldown = 12;

    /// <summary>Seconds Mirage Blade's decoy stands.</summary>
    public const float DecoySeconds = 5;

    private float _specialCooldown, _decoy;
    private Vector3 _decoyAt;
    private Node3D _decoyModel;

    /// <summary>True when a special move can be used.</summary>
    public bool SpecialReady => (IsKaito ? _flashCooldown : _specialCooldown) <= 0 && !Defeated;

    /// <summary>Where sentries should aim instead of at the hero, while the decoy stands.</summary>
    public Vector3? Lure => _decoy > 0 ? _decoyAt : null;

    /// <summary>Raised with the move's name when a special is used.</summary>
    public event System.Action<string> SpecialUsed;

    /// <summary>The name of an operative's special move, as listed in their profile.</summary>
    public static string SpecialNameOf(OperativeProfile profile) =>
        profile.DisplayName == "Cyber Shogun" ? profile.PrimaryAbilityName : profile.SecondaryAbilityName;

    /// <summary>Uses the active operative's special move, if it is ready.</summary>
    public void UseSpecial()
    {
        if (!SpecialReady || _dodge > 0 || Striking)
            return;
        if (IsKaito)
            _flashCooldown = FlashCooldown;
        else
            _specialCooldown = SpecialCooldown;
        _animation.Stop();
        _animation.Play(_style.Swing, -1, 1.2f);
        switch (Profile.DisplayName)
        {
            case "Oceanus":
                // A whirlpool ahead drags enemies into it.
                Vector3 pool = Position + _body.Basis.Z * 4;
                foreach (IStrikeable target in Within(pool, 5))
                {
                    Drag(target, pool, 0.5f);
                    target.TakeHit(45);
                }
                Ring(pool, 5);
                break;
            case "Surya Prime":
                // A wide solar blast, then the shield stays up.
                foreach (IStrikeable target in Within(Position, 6))
                    target.TakeHit(60);
                _bulwark = 3;
                Ring(Position, 6);
                break;
            case "Apex Titan":
                // Magnetism hauls enemies in from further than any swing reaches.
                foreach (IStrikeable target in Within(Position, 9))
                {
                    Drag(target, Position, 1.8f);
                    target.TakeHit(40);
                }
                Ring(Position, 9);
                break;
            case "Aura Phoenicia":
                Pulse(4);
                Tween pulses = CreateTween();
                foreach (float radius in new[] { 6f, 8f })
                {
                    pulses.TweenInterval(0.3f);
                    pulses.TweenCallback(Callable.From(() => Pulse(radius)));
                }
                break;
            case "Mirage Blade":
                PlaceDecoy();
                break;
            default:
                // Shogun's Flash: a long rush that cuts everything along the way. Walls still stop it.
                Vector3 from = Position;
                MoveAndCollide(_body.Basis.Z * 7);
                foreach (IStrikeable target in Targets().ToList())
                    if (target.Position.DistanceTo(Geometry3D.GetClosestPointToSegment(target.Position, from, Position)) <= 1.8f)
                        Hit(target, 90);
                Ring(Position, 2);
                break;
        }
        SpecialUsed?.Invoke(SpecialNameOf(Profile));
    }

    /// <summary>Counts the special's cooldown and the decoy down.</summary>
    private void TickSpecial(float step)
    {
        _specialCooldown = Mathf.Max(0, _specialCooldown - step);
        if (_decoy <= 0)
            return;
        _decoy -= step;
        if (_decoy <= 0)
            RemoveDecoy();
    }

    /// <summary>Clears the cooldown and any decoy, for a return to a checkpoint.</summary>
    private void ResetSpecial()
    {
        _specialCooldown = _decoy = 0;
        RemoveDecoy();
    }

    /// <summary>Living targets within a distance of a point, measured along the ground.</summary>
    private List<IStrikeable> Within(Vector3 point, float radius) =>
        Targets().Where(t => new Vector2(t.Position.X - point.X, t.Position.Z - point.Z).Length() <= radius).ToList();

    /// <summary>Pulls a sentry toward a point, stopping short of it. Bosses do not move.</summary>
    private static void Drag(IStrikeable target, Vector3 to, float stopAt)
    {
        if (target is not SentryRobot sentry)
            return;
        Vector3 way = to - sentry.Position;
        way.Y = 0;
        if (way.Length() > stopAt)
            sentry.MoveAndCollide(way.Normalized() * (way.Length() - stopAt));
    }

    /// <summary>One of Prism Reverberation's waves: hurts and pushes away.</summary>
    private void Pulse(float radius)
    {
        foreach (IStrikeable target in Within(Position, radius))
        {
            target.TakeHit(30);
            Vector3 away = target.Position - Position;
            away.Y = 0;
            if (target is SentryRobot sentry && away.LengthSquared() > 0.01f)
                sentry.MoveAndCollide(away.Normalized() * 1.5f);
        }
        Ring(Position, radius);
    }

    /// <summary>Leaves a copy of Mirage Blade where they stand, which sentries shoot at.</summary>
    private void PlaceDecoy()
    {
        RemoveDecoy();
        _decoy = DecoySeconds;
        _decoyAt = Position;
        _decoyModel = new Node3D { Position = Position, Rotation = _body.Rotation };
        GetParent().AddChild(_decoyModel);
        CharacterModel.Add(_decoyModel, ModelOf(Profile.DisplayName)).Play("idle");
        foreach (Node mesh in _decoyModel.FindChildren("*", nameof(MeshInstance3D), true, false))
            ((MeshInstance3D)mesh).Transparency = 0.5f;
    }

    /// <summary>Takes the decoy away.</summary>
    private void RemoveDecoy()
    {
        _decoyModel?.QueueFree();
        _decoyModel = null;
    }
}
