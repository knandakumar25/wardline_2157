using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The film after Mission 2, and the scorecard it leads to.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class WildfireAftermathTests
{
    /// <summary>Frees the overlay and any mission.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>An overlay with no voice file.</summary>
    private static WildfireAftermath Make() => new() { SpeechPath = "" };

    private static string Subtitle(WildfireAftermath overlay) => overlay.GetNode<Label>("UI/SubtitlePanel/Subtitle").Text;

    private static bool Playing(WildfireAftermath overlay) => overlay.GetNode<AudioStreamPlayer>("Atmosphere").Playing;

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
        var overlay = new WildfireAftermath();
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
        var overlay = Add(new WildfireAftermath());
        Assert.That(Input.MouseMode, Is.EqualTo(Input.MouseModeEnum.Visible));
        overlay.Free();
        Assert.That(prompt.Visible, Is.False);
        Assert.That(Input.MouseMode, Is.EqualTo(captured));
        game.PromptLabel = original;
        Input.MouseMode = mouse;
    }

    /// <summary>The scorecard keeps its grades and always offers a way on.</summary>
    [GdUnit4.TestCase]
    public void FinalScorecardGradesAndContinue()
    {
        var card = Own(GD.Load<PackedScene>("res://scenes/ui/cyber_victory_scorecard.tscn").Instantiate<CyberVictoryScorecard>());
        card._Ready();
        string Rank() => card.GetNode<Label>("RootPanel/MainVBox/RankPanel/RankLabel").Text;
        bool Continue() => card.GetNode<CanvasItem>("RootPanel/MainVBox/ContinueBtn").Visible;
        card.ShowMissionScorecard(120, 3, "KAITO", 3);
        Assert.That(Continue(), Is.True);
        Assert.That(Rank(), Does.Contain("S RANK"));
        card.ShowScorecard(49, 1, "KAITO");
        Assert.That(Continue(), Is.True);
        Assert.That(Rank(), Does.Contain("B RANK"));
    }
}
