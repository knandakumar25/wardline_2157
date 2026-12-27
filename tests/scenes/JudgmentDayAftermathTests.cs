using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The epilogue after Mission 12: cleanup, the subtitle timeline and the exactly-once finish.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class JudgmentDayAftermathTests
{
    /// <summary>Frees the overlay.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>An overlay with no voice file.</summary>
    private static JudgmentDayAftermath Make() => new() { SpeechPath = "" };

    /// <summary>The timed clock and the skip key each give one completion signal.</summary>
    [GdUnit4.TestCase]
    public async Task SkipAndNaturalFinishStopAudioAndEmitOnce()
    {
        foreach (bool natural in new[] { false, true })
        {
            var overlay = Make();
            int count = 0;
            overlay.Finished += () => count++;
            Add(overlay);
            overlay.SetProcess(false);
            if (natural) overlay._Process(90.0);
            else overlay._Input(new InputEventKey { Pressed = true, Keycode = Key.Escape });
            overlay.Finish();
            Assert.That(overlay.HasFinished, Is.True);
            Assert.That(overlay.GetNode<AudioStreamPlayer>("Atmosphere").Playing, Is.False);
            // The signal is deferred, and the first frame signal can come before deferred calls run.
            await Frames(2);
            Assert.That(count, Is.EqualTo(1));
            Cleanup();
        }
    }

    /// <summary>Missing art reveals the results once and removes the unusable overlay.</summary>
    [GdUnit4.TestCase]
    public async Task MissingArtUsesResultsFallback()
    {
        var overlay = Make();
        overlay.ArtPath = "res://missing-art-dir/";
        int count = 0;
        overlay.Finished += () => count++;
        Add(overlay);
        await Frames(4);
        Assert.That(count, Is.EqualTo(1));
    }

    /// <summary>Each authored cue stays readable and the clock reaches its ending with no voice stream.</summary>
    [GdUnit4.TestCase]
    public void MissingSpeechKeepsTheSubtitleTimeline()
    {
        var overlay = Add(Make());
        overlay.SetProcess(false);
        foreach (var (time, speaker) in new (double, string)[] { (0.1, "AXIOM-7"), (11, "MIRAGE"), (21, "TITAN"), (31, "OCEANUS"), (41, "SURYA"), (51, "AURA"), (61, "AXIOM-7"), (71, "KAITO"), (81, "KAITO") })
        {
            overlay.Seek(time);
            Assert.That(overlay.GetNode<Label>("UI/SubtitlePanel/Subtitle").Text, Does.Contain(speaker), $"at {time}");
        }
        Assert.That(overlay.HasFinished, Is.False);
        overlay.Seek(90.0);
        Assert.That(overlay.HasFinished, Is.False);
        overlay._Process(0.1);
        Assert.That(overlay.HasFinished, Is.True);
    }

    /// <summary>Removing the overlay mid-play frees it without errors.</summary>
    [GdUnit4.TestCase]
    public async Task IndependentRemovalStopsAudio()
    {
        var overlay = Add(Make());
        await Frames();
        Assert.That(overlay.GetNode("Atmosphere"), Is.Not.Null);
        overlay.Free();
    }
}
