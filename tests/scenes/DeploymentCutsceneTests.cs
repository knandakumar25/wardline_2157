using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The deployment film: timeline, subtitles, skipping and narration.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class DeploymentCutsceneTests
{
    private const string ScenePath = "res://scenes/main_menu/deployment_cutscene.tscn";

    /// <summary>Frees the film.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>The film, not yet in the tree and with no navigation at the end.</summary>
    private static DeploymentCutscene Make()
    {
        var film = GD.Load<PackedScene>(ScenePath).Instantiate<DeploymentCutscene>();
        film.TransitionToBriefing = false;
        return film;
    }

    /// <summary>The film playing silently under test control.</summary>
    private static DeploymentCutscene Silent()
    {
        var film = Make();
        film.NarrationPath = "";
        Add(film);
        film.SetProcess(false);
        return film;
    }

    private static AudioStreamPlayer Narrator(DeploymentCutscene film) => film.GetNode<AudioStreamPlayer>("Narrator");

    /// <summary>Finishing a film outside the tree is harmless.</summary>
    [GdUnit4.TestCase]
    public void StandaloneFinishDoesNotTouchTheTree()
    {
        var film = Own(Make());
        film.SeekVisuals(14.0);
        film.Finish();
        Call(film, "StopAudio");
        Assert.That(film.Transitioning, Is.False);
    }

    /// <summary>The subtitle cues are ordered and fit the forty seconds.</summary>
    [GdUnit4.TestCase]
    public void SubtitlesFitInsideTheFilm()
    {
        var film = Own(Make());
        double previous = 0;
        foreach (var (from, to, _) in Get<(double From, double To, string Line)[]>(typeof(DeploymentCutscene), "Cues"))
        {
            Assert.That(from, Is.GreaterThanOrEqualTo(previous));
            Assert.That(to, Is.GreaterThan(from).And.LessThanOrEqualTo(40.0));
            Assert.That(film.SubtitleAt(from), Is.Not.Empty);
            Assert.That(film.SubtitleAt(to), Is.Empty);
            previous = to;
        }
    }

    /// <summary>With no voice the film still ends on its own.</summary>
    [GdUnit4.TestCase]
    public void MissingVoiceReachesNaturalCompletion()
    {
        var film = Silent();
        film.SeekVisuals(39.9);
        film._Process(0.2);
        Assert.That((film.Elapsed, film.Transitioning), Is.EqualTo((40.0, true)));
        Assert.That(Narrator(film).Playing, Is.False);
    }

    /// <summary>Key, pad and button skips complete once, early, middle and late.</summary>
    [GdUnit4.TestCase]
    public void EarlyMidLateAndRepeatedSkip()
    {
        foreach (double time in new[] { 0.2, 22.0, 38.5 })
        {
            var film = Silent();
            film.SeekVisuals(time);
            int calls = 0;
            film.Completed += () => calls++;
            if (time < 1) film._UnhandledInput(new InputEventKey { Keycode = Key.Escape, Pressed = true });
            else if (time < 30) film._UnhandledInput(new InputEventJoypadButton { ButtonIndex = JoyButton.Start, Pressed = true });
            else film.GetNode<BaseButton>("UI/Skip").EmitSignal(BaseButton.SignalName.Pressed);
            film.Finish();
            Assert.That(calls, Is.EqualTo(1), $"at {time}");
            Assert.That(Narrator(film).Playing, Is.False);
            Cleanup();
        }
    }

    /// <summary>Leaving the tree stops the narration.</summary>
    [GdUnit4.TestCase]
    public void ExitTreeStopsNarration()
    {
        var film = Add(Make());
        Root.RemoveChild(film);
        Assert.That(Narrator(film).Playing, Is.False);
    }

    /// <summary>The hero and the transmission show in their own shots.</summary>
    [GdUnit4.TestCase]
    public void ShotsHaveReadableActionStates()
    {
        var film = Silent();
        var stage = film.GetNode<DeploymentStage>("Frame/Screen/World/Stage");
        foreach (double time in new[] { 5.0, 15.0, 22.0, 25.4, 27.1, 28.7, 35.0 })
        {
            film.SeekVisuals(time);
            Assert.That(Get<CanvasItem>(stage, "_hero").Visible, Is.EqualTo(time >= 10 && time < 32), $"hero at {time}");
            Assert.That(Get<CanvasItem>(stage, "_transmission").Visible, Is.EqualTo(time >= 32), $"transmission at {time}");
            if (time == 25.4) Assert.That(Get<Node2D>(stage, "_hero").Position.Y, Is.LessThan(600f));
            if (time == 28.7) Assert.That(Get<CanvasItem>(stage, "_ghost").Visible, Is.True);
        }
    }

    /// <summary>A touch skips only inside the skip button.</summary>
    [GdUnit4.TestCase]
    public void TouchSkipsOnlyInsideTheButton()
    {
        var film = Silent();
        var touch = new InputEventScreenTouch { Pressed = true, Position = new Vector2(700, 500) };
        film._Input(touch);
        Assert.That(film.Transitioning, Is.False);
        touch.Position = film.GetNode<Control>("UI/Skip").GetGlobalRect().GetCenter();
        film._Input(touch);
        film._Input(touch);
        Assert.That(film.Transitioning, Is.True);
    }

    /// <summary>The narration plays on the voice bus at its table gain.</summary>
    [GdUnit4.TestCase]
    public void NarrationPlaysOnVoiceBusWithItsTableGain()
    {
        var table = Json.ParseString(Godot.FileAccess.GetFileAsString("res://assets/audio/voice_gain.json")).AsGodotDictionary();
        var files = table["files"].AsGodotDictionary();
        var film = Add(Make());
        Assert.That(files.ContainsKey(film.NarrationPath), Is.True);
        float gain = (float)files[film.NarrationPath].AsGodotDictionary()["gain_db"].AsDouble();
        Assert.That(Math.Abs(gain), Is.GreaterThan(0.01f));
        Assert.That(Narrator(film).Bus.ToString(), Is.EqualTo("Voice"));
        Assert.That(Narrator(film).VolumeDb, Is.EqualTo(gain).Within(0.01f));
    }
}
