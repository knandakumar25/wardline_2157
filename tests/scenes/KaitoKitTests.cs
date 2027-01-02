using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Kaito's kit from docs/HERO_DESIGN.md, called by hand in Mission 7.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class KaitoKitTests
{
    private LaterStreet _mission;

    /// <summary>Removes the mission and puts time back to normal.</summary>
    [GdUnit4.AfterTest]
    public void Unload()
    {
        _mission?.Free();
        _mission = null;
        Engine.TimeScale = 1;
        Cleanup();
    }

    /// <summary>Loads Mission 7 with Cyber Shogun and a tough, still sentry just ahead.</summary>
    private async Task<(StreetHero, SentryRobot)> Setup()
    {
        _mission = GD.Load<PackedScene>(LevelCatalog.ScenePath(7)).Instantiate<LaterStreet>();
        Root.AddChild(_mission);
        await Frames(2);
        StreetHero hero = _mission.Hero;
        hero.Become("Cyber Shogun");
        hero.Restore(new Vector3(2, 0, 0));
        return (hero, AddSentry(new Vector3(4, 0, 0)));
    }

    /// <summary>A sentry that does not act and survives everything.</summary>
    private SentryRobot AddSentry(Vector3 position)
    {
        var sentry = new SentryRobot { Hero = _mission.Hero, Position = position, ProcessMode = Node.ProcessModeEnum.Disabled };
        _mission.AddChild(sentry);
        sentry.Health = 1000;
        return sentry;
    }

    /// <summary>Kaito's model has the animations and arm bones the game uses, stands at human height.</summary>
    [GdUnit4.TestCase]
    public void ModelHasWhatTheGamePlays()
    {
        var parent = Add(new Node3D());
        AnimationPlayer animation = CharacterModel.Add(parent, StreetHero.ModelOf("Cyber Shogun"));
        foreach (string name in new[] { "idle", "walk", "sprint", "die", "holding-right", "holding-right-shoot",
            "attack-melee-right", "attack-kick-right", "interact-right", "emote-yes", "emote-no", "jump", "crouch", "drive", "pound-fall", "pound-land" })
            Assert.That(animation.HasAnimation(name), Is.True, name);
        var skeleton = (Skeleton3D)parent.FindChildren("*", nameof(Skeleton3D), true, false)[0];
        Assert.That(skeleton.FindBone("arm-right"), Is.Not.EqualTo(-1));
        var mesh = (MeshInstance3D)parent.FindChildren("kaito-body", nameof(MeshInstance3D), true, false)[0];
        Assert.That(mesh.GetAabb().Size.Y, Is.InRange(1.7f, 2.0f));
        var toon = (StandardMaterial3D)mesh.GetSurfaceOverrideMaterial(0);
        Assert.That(toon.DiffuseMode, Is.EqualTo(BaseMaterial3D.DiffuseModeEnum.Toon));
        Assert.That(toon.NextPass, Is.Not.Null);
    }

    /// <summary>The wave hurts every sentry in its line once, then has to recharge.</summary>
    [GdUnit4.TestCase]
    public async Task BladeWavePassesThrough()
    {
        var (hero, near) = await Setup();
        SentryRobot far = AddSentry(new Vector3(7, 0, 0));
        hero.BladeWaveSkill();
        Assert.That(hero.WaveReady, Is.False);
        await Physics(60);
        Assert.That(near.Health, Is.EqualTo(970));
        Assert.That(far.Health, Is.EqualTo(970));
    }

    /// <summary>The ultimate does nothing uncharged; charged, it marks, waits and cuts, then time is normal.</summary>
    [GdUnit4.TestCase]
    public async Task AncestralStrikeNeedsChargeAndCutsMarks()
    {
        var (hero, sentry) = await Setup();
        hero.AncestralStrike();
        Assert.That(hero.Striking, Is.False);
        // Flash on two sentries gives 30 charge and 148 damage taken gives 74, without falling.
        SentryRobot other = AddSentry(new Vector3(5, 0, 0));
        hero.UseSpecial();
        hero.TakeDamage(148);
        Assert.That(hero.UltimateReady, Is.True);
        float before = sentry.Health, second = other.Health;
        hero.AncestralStrike();
        Assert.That(hero.Striking, Is.True);
        Assert.That(Engine.TimeScale, Is.LessThan(1));
        float health = hero.Health;
        hero.TakeDamage(1000);
        Assert.That(hero.Health, Is.EqualTo(health));
        await Physics(90);
        Assert.That(hero.Striking, Is.False);
        Assert.That(Engine.TimeScale, Is.EqualTo(1));
        Assert.That(sentry.Health, Is.LessThan(before));
        Assert.That(other.Health, Is.LessThan(second));
        Assert.That(hero.Charge, Is.Zero);
    }

    /// <summary>A parry at the start of the window staggers nearby sentries and raises damage.</summary>
    [GdUnit4.TestCase]
    public async Task PerfectParryStaggersAndAddsDamage()
    {
        var (hero, sentry) = await Setup();
        hero.Parry();
        hero.ShotParried();
        Assert.That(sentry.Staggered, Is.True);
        Assert.That(hero.DamageBonus, Is.EqualTo(1.1f).Within(0.001f));
    }

    /// <summary>The heavy cut does double damage.</summary>
    [GdUnit4.TestCase]
    public async Task DrawCutHitsHard()
    {
        var (hero, sentry) = await Setup();
        hero.HeavyAttack();
        await Physics(60);
        Assert.That(sentry.Health, Is.EqualTo(1000 - 2 * hero.Profile.MeleePrimaryDamage));
    }

    /// <summary>Last Stand doubles the parry window only once earned and only when badly hurt.</summary>
    [GdUnit4.TestCase(false, false)]
    [GdUnit4.TestCase(true, true)]
    public async Task LastStandLengthensParry(bool unlocked, bool stillParrying)
    {
        var (hero, _) = await Setup();
        hero.LastStandUnlocked = unlocked;
        // 50 shield and 100 health, so this leaves 20 health.
        hero.TakeDamage(130);
        hero.Parry();
        await Physics(30);
        Assert.That(hero.Parrying, Is.EqualTo(stillParrying));
    }
}
