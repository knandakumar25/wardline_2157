using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Mission 3 played by calling its pieces: targets, encounters, recruits, recovery and the ending.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class NeonRustGameplayTests
{
    /// <summary>Frees the mission.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    private static CyberShogun Player(Node mission) => mission.GetNode<CyberShogun>("Actors/CyberShogun");

    private static Node2D Actor(Node mission, string name) => mission.GetNode<Node2D>("Actors/" + name);

    private static WildfireEncounter Group(Node mission, string id) => mission.GetNode<WildfireEncounter>("Actors/Encounter_" + id);

    /// <summary>Kills everything an encounter has spawned.</summary>
    private static void Defeat(Node mission, string id)
    {
        var encounter = Group(mission, id);
        encounter.Activate();
        foreach (Node enemy in encounter.GetChildren())
            if (enemy.HasMethod("TakeDamage")) enemy.Call("TakeDamage", 1000f);
    }

    private static bool Ability(Node2D target, string tag, Vector2 origin) => (bool)Call(target, "ReceiveAbility", tag, origin, 1f);

    private static void Step(Node node, double delta = 0.016) => node._PhysicsProcess(delta);

    private static int Rounds() => SceneTest.Tree.GetNodesInGroup("wildfire_rounds").Count;

    private static void Fall(Node mission) => Player(mission).Position = new Vector2(Player(mission).Position.X, 3000);

    private static int Points(Node mission) => mission.GetNode<LevelScoreManager>("GameManager").Points;

    private static bool Flag(Node node, string name) => Get<bool>(node, name);

    private static NeonRustMission Mission()
    {
        var mission = Load<NeonRustMission>("res://scenes/gameplay/level3.tscn");
        mission.GetNode<NeonRustIntro>("NeonRustIntro").Finish();
        return mission;
    }

    private static void Complete(NeonRustMission mission, params string[] ids)
    {
        foreach (string id in ids)
            mission.TryCompleteCombatEvent(id);
    }

    private static readonly string[] Objectives = { "shipment:freight", "shipment:runoff", "recruit:aura", "lesson:aura",
        "shipment:harmonic", "uplink:west", "uplink:east", "coupler:west", "coupler:east" };

    /// <summary>Everything up to the central relay.</summary>
    private static void SeedToRelay(NeonRustMission mission)
    {
        foreach (string id in new[] { "s2-4", "s3-3", "s5-4", "s6-5", "s7-1", "s7-2", "s7-3" })
            Complete(mission, "encounter:" + id);
        Complete(mission, "barrier:insertion");
        Complete(mission, Objectives);
        Complete(mission, "encounter:s7-4", "encounter:s7-5");
    }

    /// <summary>A defended shipment refuses the wrong ability, and refuses early.</summary>
    [GdUnit4.TestCase]
    public async Task DefendedTargetsRejectWrongAndPrematureAbilities()
    {
        var mission = Mission();
        var shipment = Actor(mission, "FreightShipment");
        Assert.That(Ability(shipment, "slam", shipment.Position), Is.False);
        await Frames();
        Assert.That(Ability(shipment, "douse", shipment.Position), Is.False);
        Assert.That(Ability(shipment, "slam", shipment.Position), Is.False);
        Defeat(mission, "s2-4");
        Assert.That(Ability(shipment, "slam", shipment.Position + new Vector2(-160, -46)), Is.True);
        Assert.That(Ability(shipment, "slam", shipment.Position), Is.False);
        Assert.That(mission.HasCombatEvent("shipment:freight"), Is.True);
        Assert.That(mission.HasCombatEvent("encounter:s2-1"), Is.False);
    }

    /// <summary>Only so many groups wake, a finished group stays finished and rewards pay once.</summary>
    [GdUnit4.TestCase]
    public async Task CapFiniteCompletionAndDuplicateRewards()
    {
        var mission = Mission();
        await Frames();
        var first = Group(mission, "s1-1");
        var second = Group(mission, "s1-2");
        first.Activate();
        second.Activate();
        Assert.That(second.Active, Is.False);
        first.GetChild(0).Call("TakeDamage", 1000f);
        int score = Points(mission);
        first.ResetIncomplete();
        first.Activate();
        first.GetChildren().First(child => !child.IsQueuedForDeletion()).Call("TakeDamage", 1000f);
        Assert.That(Points(mission), Is.EqualTo(score));
        Defeat(mission, "s1-1");
        Assert.That(first.Completed, Is.True);
        first.ResetIncomplete();
        first.Activate();
        Assert.That(first.Active, Is.False);
    }

    /// <summary>A recruit appears only once the objectives before them are done.</summary>
    [GdUnit4.TestCase]
    public async Task RecruitPrerequisites()
    {
        var mission = Mission();
        await Frames();
        var aura = mission.GetNode<RecruitBeat>("Actors/PhoeniciaJoins");
        aura.Trigger();
        Assert.That(aura.Triggered, Is.False);
        SeedToRelay(mission);
        aura.Trigger();
        var mirage = mission.GetNode<RecruitBeat>("Actors/MirageJoins");
        mirage.Trigger();
        Assert.That(mirage.Triggered, Is.False);
    }

    /// <summary>Falling keeps completed objectives.</summary>
    [GdUnit4.TestCase]
    public async Task RecoveryKeepsObjectives()
    {
        var mission = Mission();
        await Frames();
        var player = Player(mission);
        SeedToRelay(mission);
        foreach (string id in Objectives.Where(id => id != "recruit:aura"))
        {
            player.Position = new Vector2(200, 3000);
            Step(mission);
            Assert.That(mission.HasCombatEvent(id), Is.True, id);
            Assert.That(player.Position.Y, Is.LessThan(1000f));
            Assert.That(mission.GameplaySuspended, Is.False);
        }
        Assert.That(mission.CommsBlackedOut, Is.False);
    }

    /// <summary>Death suspends the hazards and clears the rounds, then the mission resumes.</summary>
    [GdUnit4.TestCase]
    public async Task DeathSuspendsHazardsAndClearsRounds()
    {
        var mission = Mission();
        await Frames();
        Defeat(mission, "s1-1");
        var encounter = Group(mission, "s1-2");
        encounter.Activate();
        mission.LaunchRound(new Vector2(200, 400), Vector2.Right, (WildfireGunner)null);
        Player(mission).TakeDamage(10000f, Vector2.Zero);
        Assert.That(mission.GameplaySuspended, Is.True);
        Assert.That(Actor(mission, "MiragePracticeBeam").CanProcess(), Is.False);
        await Seconds(1.1);
        Assert.That(mission.GameplaySuspended, Is.False);
        Assert.That(Actor(mission, "MiragePracticeBeam").CanProcess(), Is.True);
        Assert.That(Rounds(), Is.EqualTo(0));
        Assert.That(encounter.Active, Is.False);
    }

    /// <summary>A harmless practice beam, seven shrines and thirty encounters.</summary>
    [GdUnit4.TestCase]
    public void PracticeBeamAndLandmarks()
    {
        var mission = Mission();
        Assert.That(Get<float>(Actor(mission, "MiragePracticeBeam"), "Damage"), Is.EqualTo(0f));
        var names = mission.GetNode("Actors").GetChildren().Select(child => child.Name.ToString()).ToList();
        Assert.That(names.Count(name => name.StartsWith("Shrine")), Is.EqualTo(7));
        Assert.That(names.Count(name => name.StartsWith("Encounter_")), Is.EqualTo(30));
    }

    /// <summary>Aura's lesson completes only when the practice lock opens.</summary>
    [GdUnit4.TestCase]
    public async Task AuraLessonRequiresOpeningTheLock()
    {
        var mission = Mission();
        await Frames();
        foreach (var (sector, groups) in new[] { (2, 4), (3, 3) })
            for (int group = 1; group <= groups; group++)
                Complete(mission, $"encounter:s{sector}-{group}");
        Complete(mission, "shipment:freight", "shipment:runoff");
        var aura = mission.GetNode<RecruitBeat>("Actors/PhoeniciaJoins");
        aura.Trigger();
        Step(mission);
        var player = Player(mission);
        player.SwapOperative("Aura Phoenicia");
        Call(player, "TriggerSignatureAbility");
        Assert.That(aura.Completed, Is.False);
        player.ResetAtCheckpoint(new Vector2(19300, 554));
        Set(player, "AbilityCooldownTimer", 0f);
        Call(player, "TriggerSignatureAbility");
        Assert.That(Flag(Actor(mission, "AuraPracticeLock"), "Cleared"), Is.True);
        Assert.That(aura.Completed, Is.True);
    }

    /// <summary>Mirage's lesson needs the actual crossing, and survives a fall.</summary>
    [GdUnit4.TestCase]
    public async Task MirageLessonRequiresTheCrossing()
    {
        var mission = Mission();
        await Frames();
        SeedToRelay(mission);
        var relay = Actor(mission, "CommRelay");
        Ability(relay, "resonate", relay.Position);
        var recruit = mission.GetNode<RecruitBeat>("Actors/MirageJoins");
        recruit.Trigger();
        var player = Player(mission);
        player.SwapOperative("Mirage Blade");
        Step(mission);
        Call(player, "TriggerSignatureAbility");
        Assert.That(recruit.Completed, Is.False);
        player.ResetAtCheckpoint(new Vector2(40390, -546));
        Step(mission);
        Set(player, "AbilityCooldownTimer", 0f);
        Call(player, "TriggerSignatureAbility");
        Step(mission);
        Assert.That(mission.HasCombatEvent("lesson:mirage"), Is.True);
        Assert.That(recruit.Completed, Is.True);
        player.Position = new Vector2(200, 3000);
        Step(mission);
        Assert.That(mission.HasCombatEvent("lesson:mirage"), Is.True);
        Assert.That(mission.CommsBlackedOut, Is.True);
    }

    /// <summary>A fall restarts only the unfinished reinforcement group, without paying twice.</summary>
    [GdUnit4.TestCase]
    public async Task ReinforcementRecoveryRestartsOnlyTheIncompleteGroup()
    {
        var mission = Mission();
        await Frames();
        int[] groups = { 3, 4, 3, 2, 4, 5, 3 };
        for (int sector = 1; sector <= 7; sector++)
            for (int group = 1; group <= groups[sector - 1]; group++)
                Complete(mission, $"encounter:s{sector}-{group}");
        Complete(mission, Objectives);
        Defeat(mission, "s7-4");
        var second = Group(mission, "s7-5");
        second.Activate();
        second.GetChild(0).Call("TakeDamage", 1000f);
        int score = Points(mission);
        for (int attempt = 0; attempt < 2; attempt++)
        {
            Player(mission).Position = new Vector2(200, 3000);
            Step(mission);
            await Frames();
        }
        Assert.That(mission.HasCombatEvent("encounter:s7-4"), Is.True);
        Assert.That(mission.HasCombatEvent("encounter:s7-5"), Is.False);
        second.Activate();
        second.GetChild(0).Call("TakeDamage", 1000f);
        Assert.That(Points(mission), Is.EqualTo(score));
        Assert.That(mission.CommsBlackedOut, Is.False);
    }

    /// <summary>Extraction needs the escape, and the ending is frozen with the captured score.</summary>
    [GdUnit4.TestCase]
    public async Task AftermathIsFrozenAndExtractionRequiresEscape()
    {
        var mission = Mission();
        await Frames();
        SeedToRelay(mission);
        Complete(mission, "relay:central");
        var player = Player(mission);
        player.Position = new Vector2(47700, 554);
        Step(mission);
        Assert.That(Flag(mission, "MissionComplete"), Is.False);
        Complete(mission, "recruit:mirage", "lesson:mirage");
        Step(mission);
        Step(mission);
        Assert.That(Flag(mission, "MissionComplete"), Is.True);
        Assert.That(player.CanProcess(), Is.False);
        Assert.That(Actor(mission, "MiragePracticeBeam").CanProcess(), Is.False);
        Assert.That(mission.GetNode<CanvasLayer>("MissionHUD").Visible, Is.False);
        await Frames();
        var aftermath = mission.GetNode("NeonRustAftermath");
        Assert.That(mission.FindChildren("NeonRustAftermath", "", true, false).Count, Is.EqualTo(1));
        var card = mission.GetNode<CanvasItem>("CyberVictoryScorecard/RootPanel");
        Assert.That(card.Visible, Is.False);
        int score = Points(mission);
        mission.GetNode<LevelScoreManager>("GameManager").Points = score + 999;
        player.SwapOperative("Oceanus");
        Call(aftermath, "Finish");
        Call(aftermath, "Finish");
        await Frames(2);
        Assert.That(card.Visible, Is.True);
        Assert.That(card.GetNode<Label>("MainVBox/StatsGrid/ScoreLabel").Text, Is.EqualTo($"FINAL SCORE: {score} PTS"));
        Assert.That(card.GetNode<Label>("MainVBox/StatsGrid/OperativeLabel").Text, Does.Contain("KAITO"));
        Assert.That(card.GetNode<Button>("MainVBox/ContinueBtn").Text, Is.EqualTo(TranslationServer.Translate("Return to Neo-Los Angeles").ToString()));
        foreach (string button in new[] { "ReplayBtn", "LevelSelectBtn", "MainMenuBtn" })
            Assert.That(card.GetNode<CanvasItem>("MainVBox/ButtonsHBox/" + button).Visible, Is.True, button);
    }
}
