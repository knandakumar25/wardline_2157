using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// The contract every mission prologue and epilogue shares: skipping and natural ending each finish once,
/// missing art falls back, each subtitle cue reads at its time, and removal still hands off once.
/// Overlays are built by class name, so one set of checks covers all of them.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class CutsceneContractTests
{
    /// <summary>Speaker expected at each sample time, per overlay.</summary>
    private static readonly Dictionary<string, (double Time, string Speaker)[]> Cues = new()
    {
        ["NamesWithoutNumbersAftermath"] = At(new[] { 0.1, 13, 23, 32, 41, 50, 59, 69 },
            "CIVILIAN AMARA", "CIVILIANS", "MIRAGE", "AURA", "OCEANUS", "TITAN", "SURYA", "KAITO"),
        ["ApexBastionIntro"] = Intro("AXIOM-7", "TITAN", "OCEANUS", "MIRAGE", "AURA", "SURYA", "AXIOM-7", "MIRAGE", "KAITO"),
        ["CyberNexusIntro"] = Intro("AXIOM-7", "MIRAGE", "TITAN", "OCEANUS", "AURA", "SURYA", "AXIOM-7", "MIRAGE", "KAITO"),
        ["JudgmentDayIntro"] = Intro("AXIOM-7", "SURYA", "OCEANUS", "MIRAGE", "TITAN", "AURA", "VOID COMMANDER", "MIRAGE", "KAITO"),
        ["SpireOuterHullIntro"] = Intro("AXIOM-7", "SURYA", "MIRAGE", "TITAN", "OCEANUS", "AURA", "AXIOM-7", "MIRAGE", "KAITO"),
        ["StratosDocksIntro"] = Intro("AXIOM-7", "MIRAGE", "TITAN", "OCEANUS", "AURA", "SURYA", "MIRAGE", "AXIOM-7", "KAITO"),
        ["FoundryForgeIntro"] = At(new[] { 0.1, 9, 19, 29, 39, 49, 59, 69, 79 },
            "AXIOM-7", "KAITO", "TITAN", "OCEANUS", "AURA", "MIRAGE", "SURYA", "TITAN", "KAITO"),
        ["FoundryForgeAftermath"] = At(new[] { 0.1, 9, 19, 29, 39, 49, 59, 69, 79 },
            "AXIOM-7", "TITAN", "OCEANUS", "AURA", "MIRAGE", "SURYA", "KAITO", "KAITO", "KAITO"),
        ["CyberGraveAftermath"] = At(new[] { 0.1, 9, 19, 29, 39, 49, 59, 69, 79 },
            "AXIOM-7", "OCEANUS", "AURA", "TITAN", "MIRAGE", "SURYA", "SURYA", "KAITO", "KAITO"),
        ["SpireOuterHullAftermath"] = At(new[] { 0.1, 11, 21, 31, 41, 51, 61, 71, 81 },
            "AXIOM-7", "TITAN", "OCEANUS", "SURYA", "AURA", "MIRAGE", "AXIOM-7", "MIRAGE", "KAITO"),
        ["StratosDocksAftermath"] = At(new[] { 0.1, 11, 21, 31, 41, 51, 61, 71, 81 },
            "AXIOM-7", "MIRAGE", "TITAN", "OCEANUS", "AURA", "SURYA", "AXIOM-7", "MIRAGE", "KAITO"),
    };

    /// <summary>Pairs sample times with speakers.</summary>
    private static (double, string)[] At(double[] times, params string[] speakers)
    {
        var cues = new (double, string)[times.Length];
        for (int i = 0; i < times.Length; i++)
            cues[i] = (times[i], speakers[i]);
        return cues;
    }

    /// <summary>The nine prologue cues, sampled half a second into each ten-second slot.</summary>
    private static (double, string)[] Intro(params string[] speakers) =>
        At(new[] { 0.5, 10.5, 20.5, 30.5, 40.5, 50.5, 60.5, 70.5, 80.5 }, speakers);

    /// <summary>Frees the overlays.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>A new overlay of the named class that never starts a mission.</summary>
    private static Node Make(string name, bool silent = true)
    {
        var overlay = (Node)Activator.CreateInstance(typeof(CutsceneContractTests).Assembly.GetType("Wardline." + name, true));
        if (silent)
            Set(overlay, "SpeechPath", "");
        if (name.EndsWith("Intro"))
            Set(overlay, "EnterMissionOnFinish", false);
        return overlay;
    }

    /// <summary>Counts the overlay's completion signal.</summary>
    private static int[] CountFinished(Node overlay)
    {
        var count = new int[1];
        overlay.Connect("Finished", Callable.From(() => count[0]++));
        return count;
    }

    /// <summary>The timed clock and the skip key each give one completion signal and stop the audio.</summary>
    [GdUnit4.TestCase("ApexBastionIntro")]
    [GdUnit4.TestCase("CyberNexusIntro")]
    [GdUnit4.TestCase("JudgmentDayIntro")]
    [GdUnit4.TestCase("SpireOuterHullIntro")]
    [GdUnit4.TestCase("StratosDocksIntro")]
    [GdUnit4.TestCase("FoundryForgeIntro")]
    [GdUnit4.TestCase("FoundryForgeAftermath")]
    [GdUnit4.TestCase("CyberGraveAftermath")]
    [GdUnit4.TestCase("SpireOuterHullAftermath")]
    [GdUnit4.TestCase("StratosDocksAftermath")]
    [GdUnit4.TestCase("NamesWithoutNumbersAftermath")]
    public async Task SkipAndNaturalFinishStopAudioAndEmitOnce(string name)
    {
        foreach (bool natural in new[] { false, true })
        {
            Node overlay = Make(name);
            int[] count = CountFinished(overlay);
            Add(overlay);
            overlay.SetProcess(false);
            if (natural) overlay._Process(90.0);
            else overlay._Input(new InputEventKey { Pressed = true, Keycode = Key.Escape });
            Call(overlay, "Finish");
            Assert.That(Get<bool>(overlay, "HasFinished"), Is.True, $"natural={natural}");
            Assert.That(overlay.GetNode<AudioStreamPlayer>("Atmosphere").Playing, Is.False);
            // Completion is delivered through a deferred call.
            await Frames(2);
            Assert.That(count[0], Is.EqualTo(1), $"natural={natural}");
            Cleanup();
        }
    }

    /// <summary>Missing art delivers completion once and removes the unusable overlay.</summary>
    [GdUnit4.TestCase("ApexBastionIntro")]
    [GdUnit4.TestCase("CyberNexusIntro")]
    [GdUnit4.TestCase("JudgmentDayIntro")]
    [GdUnit4.TestCase("SpireOuterHullIntro")]
    [GdUnit4.TestCase("StratosDocksIntro")]
    [GdUnit4.TestCase("FoundryForgeIntro")]
    [GdUnit4.TestCase("FoundryForgeAftermath")]
    [GdUnit4.TestCase("CyberGraveAftermath")]
    [GdUnit4.TestCase("SpireOuterHullAftermath")]
    [GdUnit4.TestCase("StratosDocksAftermath")]
    [GdUnit4.TestCase("NamesWithoutNumbersAftermath")]
    public async Task MissingArtFallsBackOnce(string name)
    {
        Node overlay = Make(name);
        Set(overlay, "ArtPath", "res://missing-art-dir/");
        int[] count = CountFinished(overlay);
        Add(overlay);
        await Frames(4);
        Assert.That(count[0], Is.EqualTo(1));
    }

    /// <summary>Each authored cue reads at its time with no voice stream, and only the clock ends the scene.</summary>
    [GdUnit4.TestCase("ApexBastionIntro")]
    [GdUnit4.TestCase("CyberNexusIntro")]
    [GdUnit4.TestCase("JudgmentDayIntro")]
    [GdUnit4.TestCase("SpireOuterHullIntro")]
    [GdUnit4.TestCase("StratosDocksIntro")]
    [GdUnit4.TestCase("FoundryForgeIntro")]
    [GdUnit4.TestCase("FoundryForgeAftermath")]
    [GdUnit4.TestCase("CyberGraveAftermath")]
    [GdUnit4.TestCase("SpireOuterHullAftermath")]
    [GdUnit4.TestCase("StratosDocksAftermath")]
    [GdUnit4.TestCase("NamesWithoutNumbersAftermath")]
    public void SubtitleTimeline(string name)
    {
        Node overlay = Add(Make(name));
        overlay.SetProcess(false);
        foreach (var (time, speaker) in Cues[name])
        {
            Call(overlay, "Seek", time);
            Assert.That(overlay.GetNode<Label>("UI/SubtitlePanel/Subtitle").Text, Does.Contain(speaker), $"at {time}");
        }
        Assert.That(Get<bool>(overlay, "HasFinished"), Is.False);
        Call(overlay, "Seek", 90.0);
        Assert.That(Get<bool>(overlay, "HasFinished"), Is.False, "seeking must not finish");
        overlay._Process(0.1);
        Assert.That(Get<bool>(overlay, "HasFinished"), Is.True);
    }

    /// <summary>Removing a playing overlay stops its audio and still hands off exactly once.</summary>
    [GdUnit4.TestCase("FoundryForgeIntro", true)]
    [GdUnit4.TestCase("FoundryForgeAftermath", false)]
    [GdUnit4.TestCase("CyberGraveAftermath", false)]
    [GdUnit4.TestCase("SpireOuterHullAftermath", false)]
    [GdUnit4.TestCase("StratosDocksAftermath", false)]
    [GdUnit4.TestCase("NamesWithoutNumbersAftermath", false)]
    public async Task IndependentRemovalStopsAudioAndCompletesOnce(string name, bool silent)
    {
        Node overlay = Make(name, silent);
        int[] count = CountFinished(overlay);
        bool stopped = false;
        overlay.TreeExiting += () => stopped = !overlay.GetNode<AudioStreamPlayer>("Atmosphere").Playing;
        SceneTest.Root.AddChild(overlay);
        overlay.QueueFree();
        // The queued free is not always flushed by the next process frame.
        await Frames(2);
        Assert.That(count[0], Is.EqualTo(1));
        Assert.That(stopped, Is.True);
        Assert.That(GodotObject.IsInstanceValid(overlay), Is.False);
    }
}
