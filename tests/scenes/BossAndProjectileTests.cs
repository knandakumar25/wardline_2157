using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Boss phase gates, defeat and projectile reflection. Flight against a live player is not covered.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class BossAndProjectileTests
{
    /// <summary>Frees bosses and shots.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>Damage a boss by a huge amount.</summary>
    private static void Smash(Node boss, int times = 1)
    {
        for (int i = 0; i < times; i++)
            Call(boss, "TakeDamage", 100000f);
    }

    /// <summary>A boss value as a number.</summary>
    private static double Number(Node boss, string name) => System.Convert.ToDouble(Get<object>(boss, name));

    /// <summary>Each projectile keeps its own defaults, and a boss can override them.</summary>
    [GdUnit4.TestCase]
    public void ProjectileDefaultsAndOverride()
    {
        var missile = Own(new AeroMissile2D());
        Assert.That(Number(missile, "Speed"), Is.EqualTo(480.0));
        Assert.That(Number(Own(new VoidPlasmaSlash2D()), "Damage"), Is.EqualTo(32.0));
        missile.Speed = 550;
        Add(missile);
        Assert.That(Number(missile, "Speed"), Is.EqualTo(550.0));
        Assert.That(missile.IsInGroup("aero_projectiles"), Is.True);
    }

    /// <summary>Reflecting turns a shot toward its boss and speeds it up.</summary>
    [GdUnit4.TestCase]
    public void ReflectPointsAtTheBoss()
    {
        var boss = Add(new NexusOverseerBoss2D());
        boss.SetPhysicsProcess(false);
        boss.GlobalPosition = new Vector2(300, 0);
        var shot = new NexusPulseBolt2D { OwningBoss = boss, Direction = Vector2.Left };
        Add(shot);
        shot.GlobalPosition = Vector2.Zero;
        shot.Reflect();
        Assert.That(Get<bool>(shot, "Reflected"), Is.True);
        Assert.That(shot.Direction.DistanceTo(Vector2.Right), Is.LessThan(0.02f));
        Assert.That(Number(shot, "Speed"), Is.EqualTo(680.0));
    }

    /// <summary>With a dying boss, reflecting cancels the shot.</summary>
    [GdUnit4.TestCase]
    public void ReflectCancelsWhenTheBossIsDying()
    {
        var boss = new IgnisColossusBoss2D();
        Set(boss, "IsDying", true);
        Add(boss);
        var shot = Add(new FoundrySlagBall2D { OwningBoss = boss });
        shot.Reflect();
        Assert.That(Get<bool>(shot, "Reflected"), Is.False);
        Assert.That(Get<bool>(shot, "_cancelled"), Is.True);
    }

    /// <summary>Damage stops at each phase boundary.</summary>
    [GdUnit4.TestCase]
    public void PhaseBoundaries()
    {
        var boss = Add(new AeroCenturionBoss2D());
        Smash(boss);
        Assert.That(Number(boss, "CurrentPhase"), Is.EqualTo(2));
        Assert.That(Number(boss, "CurrentHealth"), Is.EqualTo(Number(boss, "MaxHealth") * 0.70).Within(0.01));
        Smash(boss);
        Assert.That(Number(boss, "CurrentPhase"), Is.EqualTo(3));
        Assert.That(Number(boss, "CurrentHealth"), Is.EqualTo(Number(boss, "MaxHealth") * 0.35).Within(0.01));
    }

    /// <summary>Living defenders block the next phase until the mission accepts it.</summary>
    [GdUnit4.TestCase]
    public void DefendersBlockThePhase()
    {
        var boss = Add(new AeroCenturionBoss2D());
        bool open = false;
        boss.PhaseAcceptance = _ => open;
        Smash(boss);
        Assert.That(boss.PhaseBlocked, Is.True);
        Assert.That(Number(boss, "CurrentPhase"), Is.EqualTo(1));
        open = true;
        boss.TakeDamage(0);
        Assert.That(boss.PhaseBlocked, Is.False);
        Assert.That(Number(boss, "CurrentPhase"), Is.EqualTo(2));
    }

    /// <summary>Defeat is signalled once and further damage is ignored.</summary>
    [GdUnit4.TestCase]
    public void DefeatEmitsOnce()
    {
        var boss = Add(new AeroCenturionBoss2D());
        int defeated = 0;
        boss.BossDefeated += () => defeated++;
        Smash(boss, 4);
        Assert.That(Get<bool>(boss, "IsDying"), Is.True);
        Assert.That(defeated, Is.EqualTo(1));
        boss.TakeDamage(50);
        Assert.That(defeated, Is.EqualTo(1));
    }

    /// <summary>Ignis and Spire keep their own health.</summary>
    [GdUnit4.TestCase]
    public void PerBossHealth()
    {
        Assert.That(Number(Own(new IgnisColossusBoss2D()), "MaxHealth"), Is.EqualTo(450.0));
        Assert.That(Number(Own(new SpireSentinelBoss2D()), "MaxHealth"), Is.EqualTo(520.0));
    }

    /// <summary>The gliding bosses keep their own phase floors and cancel their shots on defeat.</summary>
    [GdUnit4.TestCase]
    public void GlidingBosses()
    {
        var nexus = Add(new NexusOverseerBoss2D());
        var praetor = Add(new BastionPraetorBoss2D());
        var commander = Add(new VoidCommanderBoss2D());
        Smash(nexus);
        Smash(praetor);
        Assert.That(Number(nexus, "CurrentHealth"), Is.EqualTo(Number(nexus, "MaxHealth") * 0.66).Within(0.01));
        Assert.That(Number(praetor, "CurrentHealth"), Is.EqualTo(Number(praetor, "MaxHealth") * 0.70).Within(0.01));
        // The Praetor's shield turns on at phase 2; the Commander's blades thicken at phase 3.
        Assert.That(((CanvasItem)praetor.FindChild("EnergyShield", true, false)).Visible, Is.True);
        Smash(commander, 2);
        Assert.That(Get<Line2D>(commander, "_bladeRight").Width, Is.EqualTo(6.5f));
        var shot = Add(new NexusPulseBolt2D { OwningBoss = nexus });
        Smash(nexus, 4);
        Assert.That(Get<bool>(nexus, "IsDying"), Is.True);
        Assert.That(Get<bool>(shot, "_cancelled"), Is.True);
    }
}
