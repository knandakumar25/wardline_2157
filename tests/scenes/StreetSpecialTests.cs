using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Each operative's special move in the 3D missions.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class StreetSpecialTests
{
    private LaterStreet _mission;

    /// <summary>Removes the mission.</summary>
    [GdUnit4.AfterTest]
    public void Unload()
    {
        _mission?.Free();
        _mission = null;
        Cleanup();
    }

    /// <summary>Loads Mission 7 and stands a tough, still sentry just ahead of the hero.</summary>
    private async Task<(StreetHero, SentryRobot)> Setup(string operative)
    {
        _mission = GD.Load<PackedScene>(LevelCatalog.ScenePath(7)).Instantiate<LaterStreet>();
        Root.AddChild(_mission);
        await Frames(2);
        StreetHero hero = _mission.Hero;
        hero.Become(operative);
        hero.Restore(new Vector3(2, 0, 0));
        var sentry = new SentryRobot { Hero = hero, Position = new Vector3(5, 0, 0), ProcessMode = Node.ProcessModeEnum.Disabled };
        _mission.AddChild(sentry);
        sentry.Health = 1000;
        return (hero, sentry);
    }

    /// <summary>Every attacking special hurts, is announced by name and then has to recharge.</summary>
    [GdUnit4.TestCase("Cyber Shogun", "Shogun's Flash")]
    [GdUnit4.TestCase("Oceanus", "Maelstrom Vortex")]
    [GdUnit4.TestCase("Surya Prime", "Aegis of the Sun")]
    [GdUnit4.TestCase("Apex Titan", "Magnetic Tether")]
    [GdUnit4.TestCase("Aura Phoenicia", "Prism Reverberation")]
    public async Task SpecialHurtsAndRecharges(string operative, string name)
    {
        var (hero, sentry) = await Setup(operative);
        string used = null;
        hero.SpecialUsed += move => used = move;
        hero.UseSpecial();
        Assert.That(used, Is.EqualTo(name));
        Assert.That(sentry.Health, Is.LessThan(1000));
        Assert.That(hero.SpecialReady, Is.False);
        float health = sentry.Health;
        hero.UseSpecial();
        Assert.That(sentry.Health, Is.EqualTo(health));
    }

    /// <summary>The decoy gives sentries somewhere else to aim until the hero is reset.</summary>
    [GdUnit4.TestCase]
    public async Task DecoyDrawsAim()
    {
        var (hero, _) = await Setup("Mirage Blade");
        hero.UseSpecial();
        Assert.That(hero.Lure, Is.EqualTo(hero.Position));
        hero.Restore(new Vector3(2, 0, 0));
        Assert.That(hero.Lure, Is.Null);
        Assert.That(hero.SpecialReady, Is.True);
    }
}
