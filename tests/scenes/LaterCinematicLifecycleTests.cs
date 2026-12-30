using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Every later cutscene finishes exactly once by any Skip route or removal.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class LaterCinematicLifecycleTests
{
    private static readonly string[] Prefixes = { "CyberGrave", "FoundryForge", "StratosDocks", "SpireOuterHull", "CyberNexus", "ApexBastion", "JudgmentDay" };

    /// <summary>Frees anything left over.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>An overlay with no automatic navigation or speech.</summary>
    private static CanvasLayer Overlay(string name, bool missingArt = false)
    {
        var type = typeof(CyberGraveIntro).Assembly.GetType("Wardline." + name, true)!;
        var overlay = (CanvasLayer)Activator.CreateInstance(type)!;
        Set(overlay, "SpeechPath", "");
        if (name.EndsWith("Intro")) Set(overlay, "EnterMissionOnFinish", false);
        if (missingArt) Set(overlay, "ArtPath", "res://missing-essential-art/");
        return overlay;
    }

    /// <summary>The press for one Skip route.</summary>
    private static async Task<InputEvent> Press(string route, CanvasLayer overlay)
    {
        switch (route)
        {
            case "escape": return new InputEventKey { Pressed = true, Keycode = Key.Escape };
            case "space": return new InputEventKey { Pressed = true, Keycode = Key.Space };
            case "enter": return new InputEventKey { Pressed = true, Keycode = Key.Enter };
            case "start": return new InputEventJoypadButton { Pressed = true, ButtonIndex = JoyButton.Start };
            case "a": return new InputEventJoypadButton { Pressed = true, ButtonIndex = JoyButton.A };
            case "b": return new InputEventJoypadButton { Pressed = true, ButtonIndex = JoyButton.B };
        }
        var button = (overlay.FindChild("Skip", true, false) ?? overlay.FindChild("SkipButton", true, false)) as Button;
        Assert.That(button, Is.Not.Null, "skip button");
        await Frames(2);
        Vector2 centre = button!.GetGlobalRect().GetCenter();
        return route == "mouse" ? new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.Left, Position = centre }
            : new InputEventScreenTouch { Pressed = true, Position = centre };
    }

    /// <summary>Keyboard, pad, mouse and touch all skip, release held actions and finish once.</summary>
    [GdUnit4.TestCase]
    public async Task EveryOverlayConsumesEverySkipRoute()
    {
        foreach (string prefix in Prefixes)
            foreach (string suffix in new[] { "Intro", "Aftermath" })
                foreach (string route in new[] { "escape", "space", "enter", "start", "a", "b", "mouse", "touch" })
                {
                    string label = $"{prefix}{suffix} {route}";
                    var overlay = Overlay(prefix + suffix);
                    int count = 0;
                    overlay.Connect("Finished", Callable.From(() => count++));
                    Add(overlay);
                    overlay.SetProcess(false);
                    var press = await Press(route, overlay);
                    Input.ActionPress("attack");
                    overlay._Input(press);
                    Assert.That(Get<bool>(overlay, "HasFinished"), Is.True, label);
                    Assert.That(Input.IsActionPressed("attack"), Is.False, label);
                    Call(overlay, "Finish");
                    await Frames(2);
                    Assert.That(count, Is.EqualTo(1), label);
                    Assert.That(GodotObject.IsInstanceValid(overlay), Is.False, label);
                }
    }

    /// <summary>Missing art and removal from outside both release the waiting results once.</summary>
    [GdUnit4.TestCase]
    public async Task MissingArtAndIndependentRemovalDeliverOnce()
    {
        foreach (string prefix in Prefixes)
            foreach (string suffix in new[] { "Intro", "Aftermath" })
                foreach (bool missingArt in new[] { false, true })
                {
                    string label = $"{prefix}{suffix} missing art {missingArt}";
                    var overlay = Overlay(prefix + suffix, missingArt);
                    int count = 0;
                    overlay.Connect("Finished", Callable.From(() => count++));
                    Add(overlay);
                    if (!missingArt) overlay.QueueFree();
                    await Frames(4);
                    Assert.That(count, Is.EqualTo(1), label);
                    Assert.That(GodotObject.IsInstanceValid(overlay), Is.False, label);
                }
    }

    /// <summary>Scrubbing the visuals leaves speech playing; explicit playback scrubbing moves it.</summary>
    [GdUnit4.TestCase]
    public async Task VisualSamplingDoesNotRestartSpeech()
    {
        foreach (string name in new[] { "SpireOuterHullIntro", "CyberNexusAftermath" })
        {
            var type = typeof(CyberGraveIntro).Assembly.GetType("Wardline." + name, true)!;
            var overlay = (CanvasLayer)Activator.CreateInstance(type)!;
            if (name.EndsWith("Intro")) Set(overlay, "EnterMissionOnFinish", false);
            Add(overlay);
            overlay.SetProcess(false);
            var speech = overlay.GetChildren().OfType<AudioStreamPlayer>().LastOrDefault(player => player.Bus == "SFX");
            Assert.That(speech, Is.Not.Null, name);
            Assert.That(speech!.Playing, Is.True, name);
            Call(overlay, "Seek", 40.0);
            await Seconds(0.05);
            Assert.That(speech.GetPlaybackPosition(), Is.LessThan(2.0f), name);
            Call(overlay, "SeekPlayback", 40.0);
            await Seconds(0.05);
            Assert.That(speech.GetPlaybackPosition(), Is.GreaterThan(39.0f), name);
            overlay.Free();
            await Frames();
        }
    }
}
