using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The intro before Mission 6: cleanup, the subtitle timeline and the exactly-once finish.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class CyberGraveIntroTests
{
    /// <summary>Frees the overlay.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>An overlay with no voice file.</summary>
    private static CyberGraveIntro Make() => new() { EnterMissionOnFinish = false, SpeechPath = "" };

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
            if (natural) overlay._Process(120.0);
            else overlay._Input(new InputEventKey { Pressed = true, Keycode = Key.Escape });
            overlay.Finish();
            Assert.That(overlay.HasFinished, Is.True);
            Assert.That(overlay.GetNode<AudioStreamPlayer>("Atmosphere").Playing, Is.False);
            await Frames(2);
            Assert.That(count, Is.EqualTo(1));
            Cleanup();
        }
    }

    /// <summary>Each authored cue stays readable and the clock reaches its ending with no voice stream.</summary>
    [GdUnit4.TestCase]
    public void MissingSpeechKeepsTheSubtitleTimeline()
    {
        var overlay = Add(Make());
        overlay.SetProcess(false);
        foreach (var (time, speaker) in new (double, string)[] { (2, "AXIOM-7"), (16, "KAITO"), (29, "AURA"), (42, "OCEANUS"), (55, "TITAN"), (70, "MIRAGE"), (84, "SURYA"), (95, "OCEANUS"), (104, "KAITO") })
        {
            overlay.Seek(time);
            Assert.That(overlay.GetNode<Label>("UI/SubtitlePanel/Subtitle").Text, Does.Contain(speaker), $"at {time}");
        }
        Assert.That(overlay.HasFinished, Is.False);
        overlay.Seek(120.0);
        Assert.That(overlay.HasFinished, Is.False);
        overlay._Process(0.1);
        Assert.That(overlay.HasFinished, Is.True);
    }

    /// <summary>Removing the overlay mid-play frees it without errors.</summary>
    [GdUnit4.TestCase]
    public async Task IndependentRemovalCompletesSafely()
    {
        var overlay = Add(Make());
        await Frames();
        overlay.Free();
        await Frames();
        Assert.That(GodotObject.IsInstanceValid(overlay), Is.False);
    }
}
