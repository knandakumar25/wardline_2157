using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The film before Mission 2, and how the mission freezes and resumes around it.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class ConcreteWildfireIntroTests
{
    /// <summary>Frees the overlay and any mission.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>An overlay with no voice file.</summary>
    private static ConcreteWildfireIntro Make() => new() { SpeechPath = "" };

    private static string Subtitle(ConcreteWildfireIntro overlay) => overlay.GetNode<Label>("UI/SubtitlePanel/Subtitle").Text;

    /// <summary>Seeking is repeatable, and every way of ending gives one signal.</summary>
    [GdUnit4.TestCase]
    public void EarlyMiddleLateAndNaturalFinishEmitOnce()
    {
        foreach (double seconds in new[] { 0.1, 30.0, 59.8, 60.0 })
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
            if (seconds == 60.0) overlay._Process(0.1);
            else if (seconds < 1) overlay._Input(new InputEventKey { Pressed = true, Keycode = Key.Escape });
            else if (seconds < 40) overlay._Input(new InputEventJoypadButton { Pressed = true, ButtonIndex = JoyButton.Start });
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

    private const string Level = "res://scenes/gameplay/level2.tscn";

    private static bool Arrival(ConcreteWildfireMission mission) => Get<bool>(mission, "ArrivalActive");

    /// <summary>The mission is frozen behind the film and resumes once, unchanged.</summary>
    [GdUnit4.TestCase]
    public async Task InitialFreezeAndExactRestoration()
    {
        var mission = Load<ConcreteWildfireMission>(Level);
        var overlay = mission.GetNode<ConcreteWildfireIntro>("ConcreteWildfireIntro");
        overlay.SetProcess(false);
        var player = mission.GetNode<CyberShogun>("Actors/CyberShogun");
        var score = mission.GetNode<LevelScoreManager>("GameManager");
        var position = player.Position;
        float health = player.CurrentHealth;
        int points = score.Points;
        Assert.That(Arrival(mission), Is.True);
        Assert.That(mission.GetNode<CanvasLayer>("MissionHUD").Visible, Is.False);
        foreach (Node node in mission.FindChildren("*", "", true, false))
            if (node != overlay && !overlay.IsAncestorOf(node))
                Assert.That(node.CanProcess(), Is.False, node.GetPath().ToString());
        await Physics(5);
        Assert.That((player.Position, player.CurrentHealth, score.Points), Is.EqualTo((position, health, points)));
        Assert.That(mission.SpiresDisabled, Is.EqualTo(0));
        Assert.That(Get<int>(mission, "MemoryFragmentsFound"), Is.EqualTo(0));
        Assert.That(Get<bool>(mission, "MissionComplete"), Is.False);
        overlay.Finish();
        overlay.Finish();
        Assert.That(Arrival(mission), Is.False);
        Assert.That(player.CanProcess() && mission.GetNode("CanvasLayer/PauseMenu").CanProcess(), Is.True);
        Assert.That(mission.GetNode<CanvasLayer>("MissionHUD").Visible, Is.True);
        Assert.That(mission.GetNode<CanvasLayer>("CyberCombatHud").Visible, Is.True);
        var music = mission.GetNode<AudioStreamPlayer>("AudioStreamPlayer");
        Assert.That((music.StreamPaused, music.Playing), Is.EqualTo((false, true)));
        Assert.That(OperativeRoster.Current.Unlocked().Count, Is.EqualTo(1));
    }

    /// <summary>Falling after the film recovers without playing it again.</summary>
    [GdUnit4.TestCase]
    public async Task TeardownAndCheckpointRecoveryDoNotReplay()
    {
        var mission = Load<ConcreteWildfireMission>(Level);
        mission.GetNode<ConcreteWildfireIntro>("ConcreteWildfireIntro").Finish();
        await Frames(2);
        var player = mission.GetNode<CyberShogun>("Actors/CyberShogun");
        player.Position = new Vector2(player.Position.X, 3000);
        await Physics(3);
        Assert.That(Arrival(mission), Is.False);
        Assert.That(mission.GetNodeOrNull("ConcreteWildfireIntro"), Is.Null);
        Assert.That(player.Position.Y, Is.LessThan(1000f));
        Cleanup();
        Add(new ConcreteWildfireIntro()).Free();
    }

    /// <summary>A missing-art fallback releases the mission through the same callback.</summary>
    [GdUnit4.TestCase]
    public async Task MissingArtRestoresTheMission()
    {
        var mission = Load<ConcreteWildfireMission>(Level);
        var original = mission.GetNode<ConcreteWildfireIntro>("ConcreteWildfireIntro");
        var fallback = Make();
        fallback.ArtPath = "res://absent-arrival/";
        fallback.Finished += () => original.Finish();
        mission.AddChild(fallback);
        await Frames(2);
        Assert.That(Arrival(mission), Is.False);
        Assert.That(mission.GetNode("Actors/CyberShogun").CanProcess(), Is.True);
        Assert.That(mission.GetNode<CanvasLayer>("MissionHUD").Visible, Is.True);
    }
}
