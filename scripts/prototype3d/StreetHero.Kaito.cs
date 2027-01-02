using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Cyber Shogun's (Kaito's) kit from docs/HERO_DESIGN.md: a three-hit combo, the Draw Cut heavy attack, a
/// perfect parry, the Blade Wave, the Ancestral Strike ultimate and the Discipline and Last Stand passives.
/// Shogun's Flash is in StreetHero.Specials.cs. The other operatives are not affected.
/// </summary>
public partial class StreetHero
{
    /// <summary>Seconds Shogun's Flash and the Blade Wave take to recharge.</summary>
    public const float FlashCooldown = 5, WaveCooldown = 3;

    /// <summary>Ultimate charge needed to use Ancestral Strike.</summary>
    public const float FullCharge = 100;

    /// <summary>Most targets Ancestral Strike marks, and how far from the hero they can be.</summary>
    public const int MaxMarks = 8;

    private const float MarkRange = 12, UltimateDamage = 150;
    // In game time; time runs slow meanwhile, so it lasts about a second on screen.
    private const float UltimateWindup = 0.3f, UltimateTimeScale = 0.3f;
    // Damage dealt fills the ultimate by one point per 6, damage taken by one point per 2.
    private const float ChargePerDealt = 1f / 6, ChargePerTaken = 0.5f;
    private const float ComboWindow = 0.5f, HoldForHeavy = 0.35f;
    private const float HeavySeconds = 0.75f, HeavyHitAfter = 0.35f, HeavyReach = 3.0f, HeavyArc = -0.2f;
    private const float PerfectParry = 0.15f, StaggerRadius = 4, StaggerSeconds = 1.2f;
    private const float WaveDamage = 30, FinisherPower = 1.5f, HeavyPower = 2;

    private float _flashCooldown, _waveCooldown, _ultimate, _sinceSwing, _attackHeld;
    private int _combo, _discipline;
    private bool _heavy, _queued, _heldSpent;
    private readonly List<IStrikeable> _marked = new();
    private readonly List<Node3D> _marks = new();

    /// <summary>True while Cyber Shogun is the active operative.</summary>
    public bool IsKaito => Profile.DisplayName == "Cyber Shogun";

    /// <summary>Which hit of the combo was started last: 1, 2 or 3; 0 before the first.</summary>
    public int ComboStep => _combo;

    /// <summary>Ultimate charge, from 0 to <see cref="FullCharge"/>.</summary>
    public float Charge { get; private set; }

    /// <summary>True during Ancestral Strike's wind-up, while nothing can hurt the hero.</summary>
    public bool Striking => _ultimate > 0;

    /// <summary>True when the Blade Wave can be used.</summary>
    public bool WaveReady => IsKaito && _waveCooldown <= 0 && !Defeated;

    /// <summary>True when Ancestral Strike is charged.</summary>
    public bool UltimateReady => IsKaito && Charge >= FullCharge && !Defeated;

    /// <summary>
    /// Whether Last Stand has been earned. Discipline comes with Kaito; Last Stand two missions later,
    /// after Mission 3. Settable so tests need no save file.
    /// </summary>
    public bool LastStandUnlocked { get; set; } = (Global.Instance?.UnlockedLevels ?? 1) > 3;

    /// <summary>Discipline: 10% more damage for each perfect parry, up to 50%.</summary>
    public float DamageBonus => 1 + 0.1f * _discipline;

    /// <summary>Length of the parry window; Last Stand doubles it below a quarter of full health.</summary>
    private float ParryWindow => IsKaito && LastStandUnlocked && Health < MaxHealth * 0.25f ? ParrySeconds * 2 : ParrySeconds;

    /// <summary>Hurts a target with Kaito's bonus applied, and charges the ultimate.</summary>
    private void Hit(IStrikeable target, float damage)
    {
        damage *= DamageBonus;
        target.TakeHit(damage);
        AddCharge(damage * ChargePerDealt);
    }

    /// <summary>Adds ultimate charge, which only Kaito collects.</summary>
    private void AddCharge(float amount)
    {
        if (IsKaito)
            Charge = Mathf.Min(FullCharge, Charge + amount);
    }

    /// <summary>Reads Kaito's buttons; holding Attack turns into a heavy attack.</summary>
    private void ReadKaito(float step)
    {
        if (Pressed("world_attack"))
        {
            _heldSpent = false;
            Attack();
        }
        _attackHeld = Held("world_attack") ? _attackHeld + step : 0;
        if (Pressed("street_heavy"))
            HeavyAttack();
        else if (_attackHeld >= HoldForHeavy && !_heldSpent && _attack <= 0)
        {
            _heldSpent = true;
            HeavyAttack();
        }
        if (Pressed("street_skill3"))
            BladeWaveSkill();
        if (Pressed("street_ultimate"))
            AncestralStrike();
    }

    /// <summary>Draw Cut: a slower, wider and longer cut that does double damage.</summary>
    public void HeavyAttack()
    {
        if (!IsKaito || _attack > 0 || _dodge > 0 || Striking || Defeated)
            return;
        StartSwing(HeavySeconds, HeavyHitAfter, HeavyReach);
        _heavy = true;
        _combo = 0;
        // Played slowly, as the blade is drawn.
        _animation.Play(_style.Swing, -1, 0.8f);
    }

    /// <summary>Lands the pending sword hit: combo hits as a normal swing, the third harder and wider.</summary>
    private void KaitoStrike()
    {
        bool finisher = !_heavy && _combo == 3;
        float reach = _heavy ? HeavyReach : _style.Reach;
        float arc = _heavy || finisher ? HeavyArc : _style.Arc;
        float power = _heavy ? HeavyPower : finisher ? FinisherPower : 1;
        foreach (IStrikeable target in Targets().ToList())
        {
            Vector3 to = target.Position - Position;
            if (to.Length() <= reach && _body.Basis.Z.Dot(to.Normalized()) > arc)
                Hit(target, Profile.MeleePrimaryDamage * power);
        }
        if (_heavy || finisher)
            Ring(Position, reach);
    }

    /// <summary>Throws a crescent that passes through every sentry and boss in its path.</summary>
    public void BladeWaveSkill()
    {
        if (!WaveReady || _dodge > 0 || Striking)
            return;
        _waveCooldown = WaveCooldown;
        _animation.Stop();
        _animation.Play(_style.Swing, -1, 1.6f);
        GetParent().AddChild(new BladeWave
        {
            Position = Position + Vector3.Up * 0.9f,
            Direction = _body.Basis.Z,
            Color = Profile.ThemeColor,
            OnHit = target => Hit(target, WaveDamage),
        });
        SpecialUsed?.Invoke("Blade Wave");
    }

    /// <summary>
    /// Ancestral Strike: marks up to <see cref="MaxMarks"/> nearby targets, slows time, then cuts them all.
    /// Nothing is spent when there is no target.
    /// </summary>
    public void AncestralStrike()
    {
        if (!UltimateReady || Striking)
            return;
        _marked.AddRange(Targets().Where(t => Position.DistanceTo(t.Position) <= MarkRange)
            .OrderBy(t => Position.DistanceSquaredTo(t.Position)).Take(MaxMarks));
        if (_marked.Count == 0)
            return;
        Charge = 0;
        _ultimate = UltimateWindup;
        _dodge = _attack = 0;
        _queued = false;
        _air.CancelPound();
        Velocity = Vector3.Zero;
        _body.Rotation = new Vector3(0, _body.Rotation.Y, 0);
        foreach (IStrikeable target in _marked)
        {
            (target as SentryRobot)?.Stagger(UltimateWindup + 0.2f);
            var mark = new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.5f, OuterRadius = 0.65f },
                MaterialOverride = NeonCity.Glow(Profile.ThemeColor),
                Position = target.Position + Vector3.Up * 2.2f,
            };
            GetParent().AddChild(mark);
            _marks.Add(mark);
        }
        // Online the server's clock serves both players, so it is left alone there.
        if (Remote == null)
            Engine.TimeScale = UltimateTimeScale;
        _animation.Stop();
        _animation.Play("holding-right", -1, 1.0f);
        SpecialUsed?.Invoke("Ancestral Strike");
    }

    /// <summary>A shot has just been turned back; a perfect one staggers nearby sentries and feeds Discipline.</summary>
    public void ShotParried()
    {
        if (!IsKaito || ParryWindow - _parry > PerfectParry)
            return;
        _discipline = Mathf.Min(5, _discipline + 1);
        foreach (IStrikeable target in Within(Position, StaggerRadius))
            (target as SentryRobot)?.Stagger(StaggerSeconds);
        Ring(Position, StaggerRadius);
    }

    /// <summary>Counts Kaito's timers down and finishes Ancestral Strike.</summary>
    private void TickKaito(float step)
    {
        _flashCooldown = Mathf.Max(0, _flashCooldown - step);
        _waveCooldown = Mathf.Max(0, _waveCooldown - step);
        if (_attack <= 0)
            _sinceSwing += step;
        if (_ultimate <= 0)
            return;
        _ultimate -= step;
        if (_ultimate > 0)
            return;
        foreach (IStrikeable target in _marked.Where(t => t is GodotObject o && IsInstanceValid(o) && t.Alive))
        {
            // Not Hit: the ultimate does not recharge itself.
            target.TakeHit(UltimateDamage * DamageBonus);
            Ring(target.Position, 1.5f);
        }
        EndStrike();
    }

    /// <summary>Removes the marks and puts time back to normal.</summary>
    private void EndStrike()
    {
        if (_marked.Count > 0 && Remote == null)
            Engine.TimeScale = 1;
        _ultimate = 0;
        _marked.Clear();
        foreach (Node3D mark in _marks)
            mark.QueueFree();
        _marks.Clear();
    }

    /// <summary>Clears cooldowns, charge, combo and Discipline, for a return to a checkpoint.</summary>
    private void ResetKaito()
    {
        EndStrike();
        _flashCooldown = _waveCooldown = _attackHeld = Charge = 0;
        _combo = _discipline = 0;
        _queued = _heavy = false;
    }

    /// <summary>Restores normal time if the mission is left during Ancestral Strike.</summary>
    public override void _ExitTree()
    {
        if (_marked.Count > 0 && Remote == null)
            Engine.TimeScale = 1;
    }

    /// <summary>
    /// The head-up display's lines for the active operative's ready moves. <paramref name="binding"/> names
    /// the button bound to an action.
    /// </summary>
    public string SkillLines(System.Func<string, string> binding)
    {
        string lines = SpecialReady ? $"\nSpecial: {SpecialNameOf(Profile)} ({binding("street_special")})" : "";
        if (!IsKaito)
            return lines;
        if (WaveReady)
            lines += $"\nBlade Wave ({binding("street_skill3")})";
        lines += UltimateReady
            ? $"\nAncestral Strike ready ({binding("street_ultimate")})"
            : $"\nUltimate: {(int)Charge}%";
        return lines + $"\nHeavy: {binding("street_heavy")} or hold Attack";
    }
}
