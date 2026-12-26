using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The film before Mission 3, and how the mission freezes and resumes around it.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class NeonRustIntroTests
{
    /// <summary>Frees the overlay and any mission.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>An overlay with no voice file.</summary>
    private static NeonRustIntro Make() => new() { SpeechPath = "" };

    private static string Subtitle(NeonRustIntro overlay) => overlay.GetNode<Label>("UI/SubtitlePanel/Subtitle").Text;

    private static bool Playing(NeonRustIntro overlay) => overlay.GetNode<AudioStreamPlayer>("Atmosphere").Playing;

    /// <summary>Seeking is repeatable, and every way of ending gives one deferred signal.</summary>
    [GdUnit4.TestCase]
    public async Task EarlyMiddleLateAndNaturalFinishEmitOnce()
    {
        foreach (double seconds in new[] { 0.1, 37.0, 74.8, 75.0 })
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
            if (seconds == 75.0) overlay._Process(0.1);
            else if (seconds < 1) overlay._Input(new InputEventKey { Pressed = true, Keycode = Key.Escape });
            else if (seconds < 50) overlay._Input(new InputEventJoypadButton { Pressed = true, ButtonIndex = JoyButton.Start });
            else overlay.GetNode<BaseButton>("UI/Skip").EmitSignal(BaseButton.SignalName.Pressed);
            overlay.Finish();
            Assert.That(count, Is.EqualTo(0), $"at {seconds}");
            Assert.That(Playing(overlay), Is.False);
            await Frames(2);
            Assert.That(count, Is.EqualTo(1), $"at {seconds}");
            Cleanup();
        }
    }

    /// <summary>Each keyboard and pad skip is consumed once.</summary>
    [GdUnit4.TestCase]
    public async Task EveryKeyAndPadSkipCompletesOnce()
    {
        InputEvent[] presses = { new InputEventKey { Keycode = Key.Escape, Pressed = true }, new InputEventKey { Keycode = Key.Space, Pressed = true },
            new InputEventKey { Keycode = Key.Enter, Pressed = true }, new InputEventJoypadButton { ButtonIndex = JoyButton.Start, Pressed = true },
            new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = true } };
        foreach (var press in presses)
        {
            var overlay = Add(Make());
            overlay.SetProcess(false);
            int count = 0;
            overlay.Finished += () => count++;
            overlay._Input(press);
            overlay.Finish();
            Assert.That(count, Is.EqualTo(0));
            Assert.That(Playing(overlay), Is.False);
            await Frames(2);
            Assert.That(count, Is.EqualTo(1), press.AsText());
            Cleanup();
        }
    }

    /// <summary>Missing art goes straight on, once.</summary>
    [GdUnit4.TestCase]
    public async Task MissingArtConverges()
    {
        var overlay = Make();
        overlay.ArtPath = "res://missing-breach-art/";
        int count = 0;
        overlay.Finished += () => count++;
        Add(overlay);
        await Frames(2);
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
            await Frames(2);
            InputEvent Press(Vector2 at) => touch ? new InputEventScreenTouch { Pressed = true, Position = at }
                : new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.Left, Position = at };
            overlay._Input(Press(new Vector2(-20, -20)));
            Assert.That(overlay.HasFinished, Is.False);
            overlay._Input(Press(overlay.GetNode<Control>("UI/Skip").GetGlobalRect().GetCenter()));
            Assert.That(overlay.HasFinished, Is.True);
            Cleanup();
        }
    }

    /// <summary>Removing the overlay does not report completion.</summary>
    [GdUnit4.TestCase]
    public async Task TeardownDoesNotEmit()
    {
        var overlay = new NeonRustIntro();
        int count = 0;
        overlay.Finished += () => count++;
        Add(overlay);
        overlay.Free();
        await Frames(2);
        Assert.That(count, Is.EqualTo(0));
    }

    /// <summary>The overlay shows the cursor while open and puts the cursor and control prompt back.</summary>
    [GdUnit4.TestCase]
    public void TeardownRestoresCursorAndPrompt()
    {
        var game = Autoload<Global>("Global");
        var original = game.PromptLabel;
        var prompt = Add(new CanvasLayer());
        var label = new Label();
        prompt.AddChild(label);
        game.PromptLabel = label;
        var mouse = Input.MouseMode;
        game.SetControlPromptVisible(false);
        Input.MouseMode = Input.MouseModeEnum.Hidden;
        var captured = Input.MouseMode;
        var overlay = Add(new NeonRustIntro());
        Assert.That(Input.MouseMode, Is.EqualTo(Input.MouseModeEnum.Visible));
        overlay.Free();
        Assert.That(prompt.Visible, Is.False);
        Assert.That(Input.MouseMode, Is.EqualTo(captured));
        game.PromptLabel = original;
        Input.MouseMode = mouse;
    }

    private const string Level = "res://scenes/gameplay/level3.tscn";

    private static bool Arrival(Node mission) => Get<bool>(mission, "ArrivalActive");

    private static bool CanRun(Node mission, string path) => mission.GetNode(path).CanProcess();

    /// <summary>The mission is frozen behind the film and resumes once, with its opening dialogue intact.</summary>
    [GdUnit4.TestCase]
    public async Task ArrivalFreezesTheMissionAndRestoresOnce()
    {
        var mission = Load<NeonRustMission>(Level);
        var overlay = mission.GetNode<NeonRustIntro>("NeonRustIntro");
        overlay.SetProcess(false);
        var player = mission.GetNode<CyberShogun>("Actors/CyberShogun");
        var score = mission.GetNode<LevelScoreManager>("GameManager");
        var position = player.Position;
        float health = player.CurrentHealth;
        int points = score.Points;
        Assert.That(OperativeRoster.Current.Unlocked().Count, Is.EqualTo(3));
        Assert.That(position, Is.EqualTo(new Vector2(200, 554)));
        Assert.That(Arrival(mission), Is.True);
        Assert.That(mission.GetNode<CanvasLayer>("MissionHUD").Visible, Is.False);
        foreach (Node node in mission.FindChildren("*", "", true, false))
            if (node != overlay && !overlay.IsAncestorOf(node))
                Assert.That(node.CanProcess(), Is.False, node.GetPath().ToString());
        await Physics(5);
        Assert.That((player.Position, player.CurrentHealth, score.Points), Is.EqualTo((position, health, points)));
        Assert.That(Get<int>(mission, "MemoryFragmentsFound"), Is.EqualTo(0));
        Assert.That(mission.CommsBlackedOut, Is.False);
        Assert.That(Get<bool>(mission, "MissionComplete"), Is.False);
        Input.ActionPress("jump");
        overlay._Input(new InputEventKey { Pressed = true, Keycode = Key.Space, PhysicalKeycode = Key.Space });
        overlay.Finish();
        Assert.That(Arrival(mission), Is.True);
        Assert.That(Input.IsActionPressed("jump"), Is.False);
        await Frames(2);
        Assert.That(Arrival(mission), Is.False);
        Assert.That(player.CanProcess() && CanRun(mission, "CanvasLayer/PauseMenu"), Is.True);
        Assert.That(mission.GetNode<CanvasLayer>("MissionHUD").Visible, Is.True);
        Assert.That(mission.GetNode<CanvasLayer>("CyberCombatHud").Visible, Is.True);
        var music = mission.GetNode<AudioStreamPlayer>("AudioStreamPlayer");
        Assert.That((music.StreamPaused, music.Playing), Is.EqualTo((false, true)));
        // The film must not use up any of the opening line's window, which lasts as long as its recording.
        var line = Get<Label>(mission, "_dialogueLabel");
        Assert.That(line.Text, Does.StartWith("AXIOM-7: Comm towers"));
        var voice = Get<AudioStreamPlayer>(Get<Node>(mission, "Speech"), "_player");
        float remaining = Get<float>(mission, "_dialogueRemaining");
        Assert.That(remaining, Is.EqualTo((float)voice.Stream.GetLength() + 0.2f).Within(0.25f));
        mission._Process(remaining - 0.1f);
        Assert.That(line.GetParent<CanvasItem>().Visible, Is.True);
        mission._Process(0.3);
        Assert.That(line.GetParent<CanvasItem>().Visible, Is.False);
    }

    /// <summary>Removing the film releases the mission, and recovering from a fall does not replay it.</summary>
    [GdUnit4.TestCase]
    public async Task TeardownRestoresAndRecoveryDoesNotReplay()
    {
        var mission = Load<NeonRustMission>(Level);
        mission.GetNode("NeonRustIntro").Free();
        await Frames(2);
        Assert.That(Arrival(mission), Is.False);
        var player = mission.GetNode<CyberShogun>("Actors/CyberShogun");
        player.Position = new Vector2(player.Position.X, 3000);
        await Physics(3);
        Assert.That(mission.HasNode("NeonRustIntro"), Is.False);
        Assert.That(player.Position.Y, Is.LessThan(1000f));
    }

    /// <summary>A hidden HUD, paused music and unusual process modes come back as they were.</summary>
    [GdUnit4.TestCase]
    public async Task SnapshotKeepsUnusualStates()
    {
        var mission = Add(new NeonRustSnapshotProbe());
        var overlay = mission.GetNode<NeonRustIntro>("NeonRustIntro");
        Assert.That(CanRun(mission, "ExplicitAlways"), Is.False);
        overlay.Finish();
        await Frames(2);
        Assert.That(mission.GetNode<CanvasLayer>("MissionHUD").Visible, Is.False);
        Assert.That(mission.GetNode<CanvasLayer>("CyberCombatHud").Visible, Is.True);
        Assert.That(mission.GetNode<AudioStreamPlayer>("AudioStreamPlayer").StreamPaused, Is.True);
        Assert.That((mission.GetNode("ExplicitAlways").ProcessMode, mission.GetNode("ExplicitAlways/ExplicitDisabled").ProcessMode, mission.GetNode("ExplicitPausable").ProcessMode),
            Is.EqualTo((Node.ProcessModeEnum.Always, Node.ProcessModeEnum.Disabled, Node.ProcessModeEnum.Pausable)));
    }
}
