using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The film after Mission 1, and the mission's results built from a snapshot.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class TokyoRemembersTests
{
    /// <summary>Frees the overlay and any mission.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>An overlay with no voice file.</summary>
    private static TokyoRemembers Make() => new() { SpeechPath = "" };

    private static string Subtitle(TokyoRemembers overlay) => overlay.GetNode<Label>("UI/SubtitlePanel/Subtitle").Text;

    /// <summary>Seeking is repeatable, and every way of ending gives one signal.</summary>
    [GdUnit4.TestCase]
    public void EarlyMiddleLateAndNaturalFinishEmitOnce()
    {
        foreach (double seconds in new[] { 0.1, 20.0, 39.8, 40.0 })
        {
            var overlay = Make();
            int count = 0;
            overlay.Finished += () => count++;
            Add(overlay);
            overlay.SetProcess(false);
            overlay.Seek(seconds);
            string first = Subtitle(overlay);
            overlay.Seek(5.0);
            overlay.Seek(seconds);
            Assert.That(Subtitle(overlay), Is.EqualTo(first));
            if (seconds == 40.0) overlay._Process(0.1);
            else if (seconds < 1) overlay._Input(new InputEventKey { Pressed = true, Keycode = Key.Escape });
            else if (seconds < 30) overlay._Input(new InputEventJoypadButton { Pressed = true, ButtonIndex = JoyButton.Start });
            else overlay.GetNode<BaseButton>("UI/Skip").EmitSignal(BaseButton.SignalName.Pressed);
            overlay.Finish();
            Assert.That(count, Is.EqualTo(1), $"at {seconds}");
            Assert.That(overlay.GetNode<AudioStreamPlayer>("Atmosphere").Playing, Is.False);
            Cleanup();
        }
    }

    /// <summary>Missing art goes straight on, once.</summary>
    [GdUnit4.TestCase]
    public async Task MissingArtConverges()
    {
        var overlay = Make();
        overlay.ArtPath = "res://missing-art/";
        int count = 0;
        overlay.Finished += () => count++;
        Add(overlay);
        await Frames(2); // the overlay finishes through a deferred call
        Assert.That(count, Is.EqualTo(1));
    }

    /// <summary>A click or touch skips only inside the skip button.</summary>
    [GdUnit4.TestCase]
    public async Task PointerAndTouchSkipOnlyInsideTheButton()
    {
        foreach (bool touch in new[] { true, false })
        {
            var overlay = Add(Make());
            overlay.SetProcess(false);
            await Frames();
            InputEvent Press(Vector2 at) => touch ? new InputEventScreenTouch { Pressed = true, Position = at }
                : new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.Left, Position = at };
            overlay._Input(Press(new Vector2(-20, -20)));
            Assert.That(overlay.HasFinished, Is.False);
            overlay._Input(Press(overlay.GetNode<Control>("UI/Skip").GetGlobalRect().GetCenter()));
            Assert.That(overlay.HasFinished, Is.True);
            Cleanup();
        }
    }

    /// <summary>Kills the beacon and walks the player through the data blade and the exit.</summary>
    private static void Extract(PalaceMission mission)
    {
        var player = mission.GetNode<CyberShogun>("Actors/CyberShogun");
        var beacon = mission.GetNode<Node2D>("Actors/DemolitionBeacon");
        player.GlobalPosition = beacon.GlobalPosition + new Vector2(-200, -50);
        player.EmitSignal(CyberShogun.SignalName.ParryDeflected, player);
        player.EmitSignal(CyberShogun.SignalName.ParryDeflected, player);
        beacon.Call("TakeDamage", 1000f);
        player.GlobalPosition = mission.GetNode<Node2D>("Actors/DataBlade").GlobalPosition + new Vector2(0, -60);
        mission.CollectNearbyObjectives();
        player.GlobalPosition = mission.GetNode<Node2D>("Actors/ExtractionGate").GlobalPosition + new Vector2(0, -80);
        mission.CollectNearbyObjectives();
    }

    /// <summary>Extraction freezes the mission, and the results use the values captured then.</summary>
    [GdUnit4.TestCase]
    public async Task ExtractionFreezesMissionAndResultsUseSnapshot()
    {
        var mission = Load<PalaceMission>("res://scenes/gameplay/level1.tscn");
        var score = mission.GetNode<LevelScoreManager>("GameManager");
        var player = mission.GetNode<CyberShogun>("Actors/CyberShogun");
        score.Points = 150;
        player.EmitSignal(CyberShogun.SignalName.ComboChanged, 4);
        Extract(mission);
        await Frames();
        var overlay = mission.GetNode<TokyoRemembers>("TokyoRemembers");
        overlay.SetProcess(false);
        Assert.That(Get<bool>(mission, "MissionComplete"), Is.True);
        Assert.That(player.CanProcess(), Is.False);
        Assert.That(mission.GetNode("CanvasLayer/PauseMenu").CanProcess(), Is.False);
        Assert.That(Autoload<Node>("Global").Get("UnlockedLevels").AsInt32(), Is.GreaterThanOrEqualTo(2));
        var position = player.Position;
        float health = player.CurrentHealth;
        await Physics(5);
        Assert.That((player.Position, score.Points, player.CurrentHealth), Is.EqualTo((position, 150, health)));
        score.Points = 999;
        player.EmitSignal(CyberShogun.SignalName.ComboChanged, 20);
        mission.CollectNearbyObjectives();
        Assert.That(mission.FindChildren("TokyoRemembers", "", false, false).Count, Is.EqualTo(1));
        overlay.Finish();
        overlay.Finish();
        var card = mission.GetNode("CyberVictoryScorecard");
        string Stat(string name) => card.GetNode<Label>("RootPanel/MainVBox/StatsGrid/" + name).Text;
        Assert.That(card.GetNode<CanvasItem>("RootPanel").Visible, Is.True);
        Assert.That(Stat("ScoreLabel"), Does.Contain("150 PTS"));
        Assert.That(Stat("ComboLabel"), Does.Contain("4x STRIKE"));
        Assert.That(Stat("OperativeLabel"), Does.Contain("KAITO"));
        Assert.That(card.GetNode<CanvasItem>("RootPanel/MainVBox/ContinueBtn").Visible, Is.True);
    }

    /// <summary>The scorecard keeps its grades and always offers a way on.</summary>
    [GdUnit4.TestCase]
    public void FinalScorecardGradesAndContinue()
    {
        var card = Own(GD.Load<PackedScene>("res://scenes/ui/cyber_victory_scorecard.tscn").Instantiate<CyberVictoryScorecard>());
        card._Ready();
        string Rank() => card.GetNode<Label>("RootPanel/MainVBox/RankPanel/RankLabel").Text;
        bool Continue() => card.GetNode<CanvasItem>("RootPanel/MainVBox/ContinueBtn").Visible;
        card.ShowMissionScorecard(120, 3, "KAITO", 2);
        Assert.That(Continue(), Is.True);
        Assert.That(Rank(), Does.Contain("S RANK"));
        card.ShowScorecard(49, 1, "KAITO");
        Assert.That(Continue(), Is.True);
        Assert.That(Rank(), Does.Contain("B RANK"));
    }
}
