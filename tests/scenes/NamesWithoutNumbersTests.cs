using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Mission 5 played in its scene: consoles, the defense stages, the records and the ending.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class NamesWithoutNumbersTests
{
    /// <summary>Unpauses and frees the mission.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    private static NamesWithoutNumbersMission Mission() => Load<NamesWithoutNumbersMission>("res://scenes/gameplay/level5.tscn");

    private static CyberShogun Player(Node mission) => mission.GetNode<CyberShogun>("Actors/CyberShogun");

    private static RecoveryTerminal Terminal(Node mission, string id) => mission.GetNode<RecoveryTerminal>("Actors/Terminal" + id);

    private static WildfireEncounter Formation(Node mission, string id) => mission.GetNode<WildfireEncounter>("Actors/Formation" + id);

    private static void Defeat(NamesWithoutNumbersMission mission, params string[] ids)
    {
        foreach (string id in ids) mission.TryCompleteCombatEvent("encounter:" + id);
    }

    private static void AdvanceToArchive(NamesWithoutNumbersMission mission)
    {
        Defeat(mission, "service1", "service2");
        mission.CommitObjective("phase");
        Defeat(mission, "hall1", "hall2", "hall3");
        mission.CommitObjective("signal");
        Defeat(mission, "utility1", "utility2", "utility3");
        mission.CommitObjective("coolant");
        mission.CommitObjective("maintenance");
    }

    private static void AdvanceToCore(NamesWithoutNumbersMission mission)
    {
        AdvanceToArchive(mission);
        for (int record = 1; record <= 3; record++)
        {
            Defeat(mission, $"archive{record}a", $"archive{record}b");
            mission.CommitObjective($"record:{record}");
        }
    }

    /// <summary>Surya is not fielded, records cannot be damaged and the title card names the act.</summary>
    [GdUnit4.TestCase]
    public void SuryaUnavailableAndRecordsHaveNoHurtbox()
    {
        var mission = Mission();
        Assert.That(Player(mission).SwapOperative("Surya Prime"), Is.False);
        for (int index = 1; index <= 3; index++)
        {
            var terminal = Terminal(mission, $"record_{index}");
            Assert.That(terminal.HasMethod("TakeDamage"), Is.False);
            Assert.That(terminal.TryInteract(), Is.False);
        }
        Assert.That(mission.FragmentTotal, Is.EqualTo(3));
        var card = mission.GetNode("MissionHUD/HUDRoot/TitleCard");
        Assert.That(card.GetNode<Label>("ActHeading").Text, Does.Contain("ACT II"));
        Assert.That(card.GetNode<Label>("MissionHeading").Text, Does.Contain("NAMES WITHOUT NUMBERS"));
    }

    /// <summary>A console needs the player beside it and its defenders beaten.</summary>
    [GdUnit4.TestCase]
    public void ConsolesNeedProximityAndDefeatedDefenders()
    {
        var mission = Mission();
        var terminal = Terminal(mission, "isolate");
        Assert.That(terminal.TryInteract(), Is.False);
        AdvanceToCore(mission);
        Assert.That(terminal.TryInteract(), Is.False);
        Player(mission).Position = terminal.Position + new Vector2(0, -46);
        Assert.That(terminal.TryInteract(), Is.True);
        Assert.That(terminal.TryInteract(), Is.False);
        Assert.That(mission.CommitObjective("defense:2") || mission.CommitObjective("extract"), Is.False);
    }

    /// <summary>A click or touch works only once the player is beside the console.</summary>
    [GdUnit4.TestCase]
    public void PointerAndTouchOperateOnlyANearbyConsole()
    {
        foreach (bool touch in new[] { false, true })
        {
            var mission = Mission();
            AdvanceToCore(mission);
            var terminal = Terminal(mission, "isolate");
            var point = terminal.GetGlobalTransformWithCanvas() * new Vector2(0, -60);
            InputEvent press = touch ? new InputEventScreenTouch { Pressed = true, Position = point }
                : new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.Left, Position = point };
            terminal._Input(press);
            Assert.That(mission.HasObjective("isolate"), Is.False);
            Player(mission).Position = terminal.Position + new Vector2(0, -46);
            terminal._Input(press);
            terminal._Input(press);
            Assert.That(mission.HasObjective("isolate"), Is.True);
            Cleanup();
        }
    }

    /// <summary>Dying restarts only the current defense stage.</summary>
    [GdUnit4.TestCase]
    public async Task DefenseStageResetsButKeepsEarlierStages()
    {
        for (int stage = 1; stage <= 3; stage++)
        {
            var mission = Mission();
            AdvanceToCore(mission);
            var player = Player(mission);
            player.Position = new Vector2(19800, 554);
            mission._PhysicsProcess(0.016);
            mission.CommitObjective("isolate");
            for (int previous = 1; previous < stage; previous++)
            {
                Defeat(mission, $"core{previous}");
                mission.CommitObjective($"defense:{previous}");
            }
            mission._PhysicsProcess(0.016);
            var formation = Formation(mission, $"core{stage}");
            Assert.That(formation.Active, Is.True);
            player.TakeDamage(99999f, Vector2.Zero);
            await Seconds(1.2);
            Assert.That(mission.HasObjective("record:3"), Is.True);
            for (int previous = 1; previous < stage; previous++)
                Assert.That(mission.HasObjective($"defense:{previous}"), Is.True);
            Assert.That(mission.HasObjective($"defense:{stage}"), Is.False);
            Assert.That(player.Position.X, Is.EqualTo(19800f).Within(8f));
            Assert.That(player.Position.Y, Is.EqualTo(550f).Within(10f));
            Assert.That(formation.LivingMembers, Is.EqualTo(3));
            Cleanup();
        }
    }

    /// <summary>No archive defender spawns inside solid stairs or galleries.</summary>
    [GdUnit4.TestCase]
    public void ArchiveDefendersSpawnAboveSolidGeometry()
    {
        var mission = Mission();
        AdvanceToArchive(mission);
        for (int record = 1; record <= 3; record++)
        {
            foreach (string suffix in new[] { "a", "b" })
            {
                var formation = Formation(mission, $"archive{record}{suffix}");
                formation.Activate();
                Assert.That(formation.LivingMembers, Is.EqualTo(3));
                foreach (var enemy in formation.GetChildren().OfType<Node2D>())
                {
                    foreach (var platform in mission.GetNode("PalaceGeometry").GetChildren().OfType<PalacePlatform>().Where(p => !p.OneWay))
                        Assert.That(new Rect2(platform.Position, platform.Size).HasPoint(enemy.GlobalPosition + new Vector2(0, -1)), Is.False,
                            $"{formation.Name} in {platform.Name}");
                    enemy.Call("TakeDamage", 1000f);
                }
            }
            Assert.That(mission.CommitObjective($"record:{record}"), Is.True);
        }
    }

    /// <summary>Nothing advances while paused.</summary>
    [GdUnit4.TestCase]
    public void PauseBlocksProgress()
    {
        var mission = Mission();
        SceneTest.Tree.Paused = true;
        Assert.That(mission.CommitObjective("phase"), Is.False);
        mission._PhysicsProcess(0.016);
        Assert.That(mission.HasObjective("phase"), Is.False);
        SceneTest.Tree.Paused = false;
    }

    /// <summary>The epilogue plays before the results, which show the captured score.</summary>
    [GdUnit4.TestCase]
    public async Task EpiloguePrecedesResults()
    {
        var mission = Mission();
        AdvanceToCore(mission);
        mission.CommitObjective("isolate");
        for (int stage = 1; stage <= 3; stage++)
        {
            Defeat(mission, $"core{stage}");
            mission.CommitObjective($"defense:{stage}");
        }
        Assert.That((mission.CommitObjective("commit"), mission.CommitObjective("extract"), mission.CommitObjective("extract")),
            Is.EqualTo((true, true, false)));
        await Frames(2);
        var overlay = mission.GetNode("NamesWithoutNumbersAftermath");
        var panel = mission.GetNode<CanvasItem>("CyberVictoryScorecard/RootPanel");
        Assert.That(Player(mission).CanProcess() || panel.Visible, Is.False);
        int points = mission.GetNode<LevelScoreManager>("GameManager").Points;
        Call(overlay, "Finish");
        await Frames(2);
        var card = mission.GetNode("CyberVictoryScorecard/RootPanel/MainVBox");
        Assert.That(panel.Visible, Is.True);
        Assert.That(card.GetNode<Label>("TitleLabel").Text, Is.EqualTo("MISSION COMPLETE"));
        Assert.That(card.GetNode<Label>("StatsGrid/ScoreLabel").Text, Is.EqualTo($"FINAL SCORE: {points} PTS"));
        Assert.That(card.GetNode<Button>("ContinueBtn").Visible, Is.True);
        Assert.That(card.GetNode<Button>("ContinueBtn").Text, Is.EqualTo(TranslationServer.Translate("Return to Neo-Los Angeles").ToString()));
        Assert.That(card.GetNode<CanvasItem>("PreviewBtn").Visible, Is.False);
        foreach (string button in new[] { "ReplayBtn", "LevelSelectBtn", "MainMenuBtn" })
            Assert.That(card.GetNode<CanvasItem>("ButtonsHBox/" + button).Visible, Is.True, button);
        Assert.That(mission.GetNode<Label>("PalaceGeometry/AccessStatus").Text, Does.Contain("ACCEPTED"));
    }
}
