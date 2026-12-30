using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Hazard and Vanguard-X boss scenes, the player's combat sounds, and Mission 4's boss arena.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class HazardAndBossSceneTests
{
    private const string Gameplay = "res://scenes/gameplay/";

    /// <summary>Frees scenes.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>A scene instance outside the tree, checked to have the named nodes.</summary>
    private static Node Instance(string scene, params string[] nodes)
    {
        Node instance = Own(GD.Load<PackedScene>(Gameplay + scene + ".tscn").Instantiate());
        foreach (string node in nodes)
            Assert.That(instance.GetNodeOrNull(node), Is.Not.Null, $"{scene}: {node}");
        return instance;
    }

    private static double Number(Node node, string name) => Convert.ToDouble(Get<object>(node, name));

    /// <summary>The laser grid's parts and defaults.</summary>
    [GdUnit4.TestCase]
    public void LaserGridScene()
    {
        Node laser = Instance("cyber_laser_grid_2d", "BeamLine", "HazardArea", "HazardArea/CollisionShape2D", "GlowLight", "HumPlayer");
        Assert.That(Number(laser, "BeamLength"), Is.EqualTo(240.0));
        Assert.That(Number(laser, "Damage"), Is.EqualTo(25.0));
        Assert.That(Get<bool>(laser, "IsLaserActive"), Is.True);
    }

    /// <summary>The surge floor's parts and defaults.</summary>
    [GdUnit4.TestCase]
    public void HazardFloorScene()
    {
        Node floor = Instance("cyber_hazard_floor_2d", "FloorVisual", "HazardArea", "HazardArea/CollisionShape2D", "Sparks");
        Assert.That(Number(floor, "FloorWidth"), Is.EqualTo(200.0));
        Assert.That(Number(floor, "Damage"), Is.EqualTo(20.0));
        Assert.That(Get<bool>(floor, "IsSurging"), Is.True);
    }

    /// <summary>The player has its slash, clash, dash and shield sounds loaded.</summary>
    [GdUnit4.TestCase]
    public void PlayerCombatSounds()
    {
        Node shogun = Instance("cyber_shogun");
        shogun._Ready();
        var streams = shogun.FindChildren("", "AudioStreamPlayer2D", false, false).Cast<AudioStreamPlayer2D>()
            .Where(player => player.Stream != null).Select(player => player.Stream.ResourcePath).ToList();
        Assert.That(streams.Count, Is.GreaterThanOrEqualTo(4));
        foreach (string sound in new[] { "katana_slash", "blade_clash", "blade_dash", "shield_hit" })
            Assert.That(streams.Any(path => path.Contains(sound)), Is.True, sound);
    }

    /// <summary>Missions 2 to 4 build at least two hazards or gates under Actors.</summary>
    [GdUnit4.TestCase(2, "ConcreteWildfireIntro")]
    [GdUnit4.TestCase(3, "NeonRustIntro")]
    [GdUnit4.TestCase(4, "ShatteredAegisIntro")]
    public async Task LevelsContainHazards(int number, string intro)
    {
        Node level = Load($"{Gameplay}level{number}.tscn");
        Call(level.GetNode(intro), "Finish");
        await Frames(2);
        int hazards = level.GetNode("Actors").GetChildren().Count(node => node is CyberLaserGrid2D or CyberHazardFloor2D or AbilityGate);
        Assert.That(hazards, Is.GreaterThanOrEqualTo(2));
    }

    /// <summary>The boss sounds exist.</summary>
    [GdUnit4.TestCase]
    public void BossSoundsExist()
    {
        foreach (string name in new[] { "boss_cannon", "boss_alarm", "victory_jingle" })
            Assert.That(Godot.FileAccess.FileExists($"res://assets/audio/sfx/{name}.wav"), Is.True, name);
    }

    /// <summary>The mech's parts and defaults.</summary>
    [GdUnit4.TestCase]
    public void BossMechScene()
    {
        Node boss = Instance("cyber_boss_mech_2d", "Sprite2D", "CollisionShape2D", "EyeLight", "ThrusterSparks");
        Assert.That(Number(boss, "MaxHealth"), Is.EqualTo(300.0));
        Assert.That(Number(boss, "CurrentPhase"), Is.EqualTo(1));
        Assert.That(Number(boss, "PatrolDistance"), Is.EqualTo(400.0));
        Assert.That(Number(boss, "BaseSpeed"), Is.EqualTo(130.0));
        Assert.That(Number(boss, "PointValue"), Is.EqualTo(50));
    }

    /// <summary>Half health puts the mech into its second phase.</summary>
    [GdUnit4.TestCase]
    public void BossMechOverdrive()
    {
        Node boss = Instance("cyber_boss_mech_2d");
        boss._Ready();
        Assert.That(Number(boss, "CurrentPhase"), Is.EqualTo(1));
        Call(boss, "TakeDamage", 160f);
        Assert.That(Number(boss, "CurrentPhase"), Is.EqualTo(2));
    }

    /// <summary>The missile's parts and defaults.</summary>
    [GdUnit4.TestCase]
    public void BossMissileScene()
    {
        Node missile = Instance("cyber_boss_missile_2d", "CollisionShape2D", "CoreVisual", "Trail");
        Assert.That(Number(missile, "Damage"), Is.EqualTo(18.0));
        Assert.That(Number(missile, "Speed"), Is.EqualTo(420.0));
        Assert.That(Number(missile, "Lifetime"), Is.EqualTo(4.0));
    }

    /// <summary>The mech appears only when the squad enters the arena; the scorecard and boss HUD are ready.</summary>
    [GdUnit4.TestCase]
    public async Task MissionFourBossArena()
    {
        Node level = Load(Gameplay + "level4.tscn");
        Call(level.GetNode("ShatteredAegisIntro"), "Finish");
        await Frames(2);
        Assert.That(level.FindChild("CyberBossMech2D", true, false), Is.Null);
        var player = level.GetNode<Node2D>("Actors/CyberShogun");
        // The objective ledger is seeded; traversal and abilities are covered elsewhere.
        foreach (string step in new[]
        {
            "encounter:s1-3", "interlock:approach", "encounter:s2-1", "encounter:s2-2", "recruit:surya", "lesson:bulwark",
            "crossing:bulwark", "encounter:s3-3", "coolant:intake", "encounter:s4-3", "guns:western", "lesson:blink",
            "encounter:s5-3", "curtain:inner",
        })
            Call(level, "TryCompleteCombatEvent", step);
        player.GlobalPosition = new Vector2(22000, 540);
        await Physics(2);
        Assert.That(level.FindChild("CyberBossMech2D", true, false), Is.Not.Null);
        Assert.That(level.GetNodeOrNull("CyberVictoryScorecard"), Is.Not.Null);
        Assert.That(level.GetNodeOrNull("CyberCombatHud/RootControl/BossStatusContainer"), Is.Not.Null);
    }
}
