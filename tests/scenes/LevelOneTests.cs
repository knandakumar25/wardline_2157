using System;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Mission 1 as a platformer: its world, real gravity and jumping, the shielded beacon and checkpoints.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class LevelOneTests
{
    /// <summary>Releases input and frees the level.</summary>
    [GdUnit4.AfterTest]
    public void After()
    {
        Input.ActionRelease("jump");
        Cleanup();
    }

    /// <summary>A clean Mission 1 and its player.</summary>
    private static (Node Level, CharacterBody2D Player) Mission()
    {
        CampaignProgress.PrepareMission(1);
        Node level = Load("res://scenes/gameplay/level1.tscn");
        return (level, level.GetNode<CharacterBody2D>("Actors/CyberShogun"));
    }

    private static bool Flag(Node node, string name) => Get<bool>(node, name);
    private static void Parry(Node player) => player.EmitSignal("ParryDeflected", player);

    /// <summary>The level builds its camera, HUD, geometry and objectives, with a backdrop only when painted.</summary>
    [GdUnit4.TestCase]
    public async Task LoadsThePlatformerWorld()
    {
        var (level, player) = Mission();
        await Frames();
        Assert.That(player.GetNodeOrNull("Camera2D"), Is.Not.Null);
        Assert.That(level.HasNode("BackdropLayer/PalaceGardenBackdrop"),
            Is.EqualTo(ResourceLoader.Exists("res://assets/images/level1/palace_garden_painted.png")));
        foreach (string node in new[]
        {
            "CyberCombatHud", "CanvasLayer/PauseMenu", "PalaceGeometry/DojoGate", "PalaceGeometry/SkyFerry",
            "Actors/DemolitionBeacon", "Actors/DataBlade", "Actors/ExtractionGate",
        })
            Assert.That(level.GetNodeOrNull(node), Is.Not.Null, node);
        Assert.That(Get<int>(level, "FragmentTotal"), Is.EqualTo(3));
    }

    /// <summary>The player lands under gravity and can jump.</summary>
    [GdUnit4.TestCase]
    public async Task PlayerLandsAndJumps()
    {
        var (_, player) = Mission();
        await Physics(30);
        Assert.That(player.IsOnFloor(), Is.True);
        float ground = player.GlobalPosition.Y;
        Input.ActionPress("jump");
        await Physics(6);
        Input.ActionRelease("jump");
        Assert.That(player.GlobalPosition.Y, Is.LessThan(ground - 20));
    }

    /// <summary>Every operative keeps its registry profile in the controller.</summary>
    [GdUnit4.TestCase]
    public void EveryOperativeKeepsItsProfile()
    {
        var (_, player) = Mission();
        foreach (string operative in new[] { "Cyber Shogun", "Oceanus", "Surya Prime", "Mirage Blade", "Apex Titan", "Aura Phoenicia" })
        {
            Call(player, "ApplyOperativeProfile", operative);
            Assert.That(Get<string>(Get<object>(player, "ActiveProfile"), "DisplayName"), Is.EqualTo(operative));
        }
    }

    /// <summary>Two parried shots drop the beacon's shield; destroying it opens the gate and frees the Data Blade.</summary>
    [GdUnit4.TestCase]
    public async Task BeaconOpensTheGateAndUnlocksTheBlade()
    {
        var (level, player) = Mission();
        var beacon = level.GetNode<Node2D>("Actors/DemolitionBeacon");
        var blade = level.GetNode<Node2D>("Actors/DataBlade");
        Node gate = level.GetNode("PalaceGeometry/DojoGate");
        Assert.That(Flag(gate, "IsOpen"), Is.False);
        player.GlobalPosition = blade.GlobalPosition + new Vector2(0, -60);
        Call(level, "CollectNearbyObjectives");
        Assert.That(Flag(level, "DataBladeRecovered"), Is.False);
        Call(beacon, "TakeDamage", 1000f);
        Assert.That(Flag(level, "BeaconNeutralized"), Is.False);
        Assert.That(Flag(beacon, "Shielded"), Is.True);
        player.GlobalPosition = beacon.GlobalPosition + new Vector2(-200, -50);
        Parry(player);
        Parry(player);
        Assert.That(Flag(beacon, "Shielded"), Is.False);
        Call(beacon, "TakeDamage", 1000f);
        Assert.That(Flag(level, "BeaconNeutralized"), Is.True);
        Assert.That(Flag(gate, "IsOpen"), Is.True);
        player.GlobalPosition = blade.GlobalPosition + new Vector2(0, -60);
        Call(level, "CollectNearbyObjectives");
        Assert.That(Flag(level, "DataBladeRecovered"), Is.True);
        // The signal fires before that frame's processing, so the text needs a second frame.
        await Physics(2);
        Assert.That(Get<string>(level, "CurrentObjective"), Does.Contain("extraction"));
    }

    /// <summary>A parry far from the beacon does not count.</summary>
    [GdUnit4.TestCase]
    public void DistantParryDoesNotCount()
    {
        var (level, player) = Mission();
        player.GlobalPosition = new Vector2(300, 550);
        Parry(player);
        Assert.That(Flag(level.GetNode("Actors/DemolitionBeacon"), "Shielded"), Is.True);
    }

    /// <summary>Shogun is alone, and the parry lesson completes when the ability is used.</summary>
    [GdUnit4.TestCase]
    public async Task ParryLessonWithASoloSquad()
    {
        var (level, player) = Mission();
        var lesson = level.GetNode<Node2D>("Actors/ParryLesson");
        Assert.That(OperativeRoster.Current.Unlocked().Count, Is.EqualTo(1));
        Assert.That(Flag(lesson, "Triggered"), Is.False);
        player.GlobalPosition = lesson.GlobalPosition + new Vector2(0, -50);
        await Physics(2);
        Assert.That(Flag(lesson, "Triggered"), Is.True);
        Assert.That(Get<string>(level, "PromptText"), Does.Contain("KINETIC PARRY"));
        Call(player, "TriggerSignatureAbility");
        Assert.That(Flag(lesson, "Completed"), Is.True);
        Assert.That(Get<string>(level, "PromptText"), Is.EqualTo(""));
    }

    /// <summary>A chasm fall returns the player to the checkpoint.</summary>
    [GdUnit4.TestCase]
    public async Task ChasmFallRecoversAtTheCheckpoint()
    {
        var (level, player) = Mission();
        var checkpoint = Get<Vector2>(level, "CheckpointPosition");
        player.GlobalPosition = new Vector2(1300, 1200);
        await Physics(3);
        Assert.That(player.GlobalPosition.Y, Is.LessThan(900));
        Assert.That(player.GlobalPosition.DistanceTo(checkpoint), Is.LessThan(200));
    }

    /// <summary>A shrine becomes the new respawn point.</summary>
    [GdUnit4.TestCase]
    public async Task ShrineUpdatesTheCheckpoint()
    {
        var (level, player) = Mission();
        var shrine = level.GetNode<Node2D>("Actors/ShrineGorge");
        player.GlobalPosition = shrine.GlobalPosition + new Vector2(0, -50);
        await Physics(2);
        Assert.That(Flag(shrine, "Activated"), Is.True);
        Assert.That(Math.Abs(Get<Vector2>(level, "CheckpointPosition").X - shrine.GlobalPosition.X), Is.LessThan(5));
    }
}
