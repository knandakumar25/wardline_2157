using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>World drone waves, hostile behaviour, operative visuals and the conversation panel.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class WorldEncounterTests
{
    /// <summary>Frees the controllers.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    private static WorldEncounterController Controller() => Own(new WorldEncounterController());

    /// <summary>A wave spawns its drones once and raises suspicion.</summary>
    [GdUnit4.TestCase]
    public void WaveSpawnsRequiredDronesOnce()
    {
        var controller = Controller();
        controller.StartWave("obj_a", new WorldPoint(1000, 1000), 3);
        Assert.That((controller.LiveCount, controller.WaveKey), Is.EqualTo((3, "obj_a")));
        controller.StartWave("obj_a", new WorldPoint(1000, 1000), 5);
        Assert.That((controller.LiveCount, controller.Alert), Is.EqualTo((3, AlertState.Suspicion)));
        controller.Clear();
        Assert.That(controller.Alert, Is.EqualTo(AlertState.None));
    }

    /// <summary>No more than eight hostiles.</summary>
    [GdUnit4.TestCase]
    public void SpawnRespectsTheHostileBudget()
    {
        var controller = Controller();
        for (int i = 0; i < 8; i++)
            Assert.That(controller.TrySpawn(0, i), Is.True);
        Assert.That(controller.TrySpawn(0, 99), Is.False);
        Assert.That(controller.LiveCount, Is.EqualTo(8));
        controller.Clear();
    }

    /// <summary>Attacks hit in front and within reach; enough kills clear the wave.</summary>
    [GdUnit4.TestCase]
    public void MeleeArcReachAndWaveClear()
    {
        var controller = Controller();
        var cleared = new List<string>();
        controller.WaveCleared += key => cleared.Add(key);
        var player = new WorldPoint(100, 100);
        foreach (var (x, y) in new[] { (100.0, 102.5), (100.5, 102.0), (100.0, 97.0), (100.0, 110.0) })
            controller.TrySpawn(x, y);
        Set(controller, "WaveKey", "w");
        Set(controller, "_required", 2);
        Assert.That(controller.ResolveAttack(player, 0, 30), Is.EqualTo(2), "two in front, one behind, one too far");
        Assert.That((controller.LiveCount, cleared.Count), Is.EqualTo((4, 0)));
        Assert.That(controller.ResolveAttack(player, 0, 30), Is.EqualTo(2));
        Assert.That(cleared, Is.EqualTo(new[] { "w" }));
        Assert.That(controller.LiveCount, Is.EqualTo(0), "a cleared wave removes every drone");
        controller.Clear();
    }

    /// <summary>Walking away ends the wave.</summary>
    [GdUnit4.TestCase]
    public void WaveEndsWhenThePlayerLeaves()
    {
        var controller = Controller();
        controller.StartWave("w", new WorldPoint(0, 0), 2);
        controller.Tick(0.1, new WorldPoint(500, 0), Vector3I.Zero, _ => { });
        Assert.That(controller.LiveCount, Is.EqualTo(0));
        Assert.That(controller.WaveKey, Is.Null.Or.Empty);
    }

    /// <summary>A hostile winds up before striking, and leaving range dodges it.</summary>
    [GdUnit4.TestCase]
    public void HostileWindupDodgeAndStrike()
    {
        var hostile = Own(new WorldHostile());
        hostile.Spawn(0, 0);
        var damage = new List<double>();
        var player = new WorldPoint(2, 0);
        hostile.Tick(0.1, player, Vector3I.Zero, damage.Add);
        Assert.That(hostile.State, Is.EqualTo(Awareness.Engaged));
        Assert.That(damage, Is.Empty, "no instant hit");
        hostile.Tick(0.8, player, Vector3I.Zero, damage.Add);
        Assert.That(damage, Is.EqualTo(new[] { 12.0 }));
        hostile.Tick(0.1, player, Vector3I.Zero, damage.Add);
        Assert.That(damage.Count, Is.EqualTo(1), "recovering");
        var second = Own(new WorldHostile());
        second.Spawn(0, 0);
        var dodged = new List<double>();
        second.Tick(0.1, player, Vector3I.Zero, dodged.Add);
        second.Tick(0.3, new WorldPoint(20, 0), Vector3I.Zero, dodged.Add);
        second.Tick(0.5, new WorldPoint(20, 0), Vector3I.Zero, dodged.Add);
        Assert.That(dodged, Is.Empty);
    }

    /// <summary>Awareness grows with proximity and damage; a drone dies once.</summary>
    [GdUnit4.TestCase]
    public void HostileAwarenessAndDeath()
    {
        var hostile = Own(new WorldHostile());
        hostile.Spawn(0, 0);
        hostile.Tick(0.1, new WorldPoint(40, 0), Vector3I.Zero, _ => { });
        Assert.That(hostile.State, Is.EqualTo(Awareness.Unaware));
        hostile.Tick(0.1, new WorldPoint(20, 0), Vector3I.Zero, _ => { });
        Assert.That(hostile.State, Is.EqualTo(Awareness.Investigating));
        Assert.That(hostile.Hit(30), Is.False);
        Assert.That(hostile.State, Is.EqualTo(Awareness.Engaged));
        Assert.That(hostile.Hit(40), Is.True);
        Assert.That(hostile.Hit(5), Is.False);
        Assert.That((hostile.RobotDirection(0, 1), hostile.RobotDirection(1, 0)), Is.EqualTo((8, 6)));
    }

    /// <summary>Missing frames give a placeholder with every animation.</summary>
    [GdUnit4.TestCase]
    public void OperativeVisualsPlaceholder()
    {
        var frames = OperativeVisuals.LoadFramesAt("res://nope.tres");
        foreach (string animation in OperativeVisuals.AnimationNames)
            Assert.That(frames.HasAnimation(animation), Is.True, animation);
        Assert.That(frames.GetAnimationLoopMode("hit"), Is.EqualTo(SpriteFrames.LoopMode.None));
        Assert.That(frames.GetAnimationLoopMode("idle"), Is.Not.EqualTo(SpriteFrames.LoopMode.None));
        Assert.That(OperativeVisuals.ResourcePath("Aura Phoenicia"), Does.EndWith("phoenicia.tres"));
    }

    /// <summary>Lines advance, a choice reports once and cancel fires once.</summary>
    [GdUnit4.TestCase]
    public async Task ConversationLinesChoicesAndCancel()
    {
        var panel = Add(new WorldConversationPanel());
        var picked = new List<string>();
        int cancelled = 0;
        var choice = new QuestBranchChoice("c1", "Title", "Desc", "Result", "");
        panel.Open("Speaker", new[] { "one", "two" }, new[] { choice }, picked.Add, () => cancelled++);
        Assert.That(panel.IsOpen, Is.True);
        async Task Press(string name)
        {
            Get<Node>(panel, "_actions").GetNode<BaseButton>(name).EmitSignal(BaseButton.SignalName.Pressed);
            await Frames();
        }
        await Press("ConversationContinue");
        await Press("ConversationContinue");
        await Press("Choice_c1");
        Assert.That(picked, Is.EqualTo(new[] { "c1" }));
        Assert.That(panel.IsOpen, Is.False);
        panel.Open("Speaker", new[] { "only" }, Array.Empty<QuestBranchChoice>(), picked.Add, () => cancelled++);
        panel.Cancel();
        panel.Cancel();
        Assert.That(cancelled, Is.EqualTo(1), "cancel fires once");
    }
}
