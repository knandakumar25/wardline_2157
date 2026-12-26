using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Mission ledger rules. Pure rules; nothing here plays a mission.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class MissionLedgerTests
{
    /// <summary>The Aegis objective chain is ordered and prerequisites include the chosen formations.</summary>
    [GdUnit4.TestCase]
    public void AegisOrderAndPrerequisites()
    {
        var progress = new AegisProgress();
        Assert.That(progress.Complete("recruit:surya"), Is.False);
        Assert.That(progress.Complete("interlock:approach"), Is.False);
        Assert.That(progress.Complete("encounter:s1-3"), Is.True);
        Assert.That(progress.Complete("encounter:s1-3"), Is.False);
        Assert.That(progress.Complete("interlock:approach"), Is.True);
        Assert.That(progress.CurrentObjective, Is.EqualTo("recruit:surya"));
        Assert.That(progress.Complete("not:an:id"), Is.False);
    }

    /// <summary>Extraction needs every objective, and there are fourteen formations.</summary>
    [GdUnit4.TestCase]
    public void AegisExtractAndCounts()
    {
        var progress = new AegisProgress();
        Assert.That(AegisProgress.Encounters.Count(), Is.EqualTo(14));
        Assert.That(progress.CanExtract, Is.False);
        Assert.That(progress.CurrentObjective, Is.EqualTo("interlock:approach"));
    }

    /// <summary>Only authored reward slots pay, once.</summary>
    [GdUnit4.TestCase]
    public void AegisRewardOnce()
    {
        var progress = new AegisProgress();
        Assert.That(progress.Reward("s1-1:0"), Is.True);
        Assert.That(progress.Reward("s1-1:0"), Is.False);
        Assert.That(progress.Reward("nonsense"), Is.False);
        Assert.That(progress.Reward("boss:voss"), Is.True);
    }

    /// <summary>Wildfire events need their prerequisites; rescued counts only completed groups.</summary>
    [GdUnit4.TestCase]
    public void WildfireLedger()
    {
        var progress = new WildfireProgress();
        Assert.That(progress.Complete("rescue:overpass"), Is.False);
        Assert.That(progress.Complete("encounter:overpass-exit"), Is.True);
        Assert.That(progress.Complete("route:overpass"), Is.True);
        Assert.That(progress.Complete("rescue:overpass"), Is.True);
        Assert.That((progress.Rescued, progress.CanExtract), Is.EqualTo((1, false)));
        Assert.That(progress.Reward("m1"), Is.True);
        Assert.That(progress.Reward("m1"), Is.False);
    }

    /// <summary>A protected left-to-right crossing counts once; retreat, expiry and teleports abandon it.</summary>
    [GdUnit4.TestCase]
    public void ProtectedCrossingRules()
    {
        var crossing = new ProtectedCrossing(100, 200, -50, 50, 40);
        foreach (float x in new[] { 80f, 110f, 150f, 190f })
            Assert.That(crossing.Sample(x, 0, true), Is.False);
        Assert.That(crossing.Sample(210, 0, true), Is.True);
        var lapsed = new ProtectedCrossing(100, 200, -50, 50, 40);
        lapsed.Sample(80, 0, true);
        lapsed.Sample(110, 0, true);
        lapsed.Sample(150, 0, false);
        Assert.That(lapsed.Sample(210, 0, true), Is.False);
        var teleport = new ProtectedCrossing(100, 200, -50, 50, 40);
        teleport.Sample(80, 0, true);
        teleport.Sample(110, 0, true);
        Assert.That(teleport.Sample(260, 0, true), Is.False);
    }

    /// <summary>Speech paths keep their shape.</summary>
    [GdUnit4.TestCase]
    public void SpeechPathShapes()
    {
        Assert.That(SpeechPaths.Briefing(2), Is.EqualTo("res://assets/speech/AXIOM-7/english/AXIOM-7-2.mp3"));
        Assert.That(SpeechPaths.CueResource("assets/x.ogg"), Is.EqualTo("res://assets/x.ogg"));
        Assert.That(SpeechPaths.BriefingLineCount, Is.EqualTo(4));
    }
}
