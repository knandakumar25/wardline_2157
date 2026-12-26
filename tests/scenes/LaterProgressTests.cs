using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The later-mission ledgers: premature events refused, the chain completes in order, rewards bounded.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class LaterProgressTests
{
    /// <summary>One fresh ledger of every mission. The classes share their members but no base type.</summary>
    private static object[] All() => new object[] { new NamesProgress(), new CyberGraveProgress(), new FoundryProgress(), new StratosProgress(),
        new SpireProgress(), new NexusProgress(), new ApexBastionProgress(), new JudgmentDayProgress() };

    /// <summary>On a fresh ledger every later objective and unknown events are refused.</summary>
    [GdUnit4.TestCase]
    public void FreshLedgerRefusesEverything()
    {
        foreach (dynamic progress in All())
        {
            var objectives = Get<IReadOnlyList<string>>((object)progress, "Objectives");
            foreach (string id in objectives.Skip(1))
                Assert.That((bool)progress.Complete(id), Is.False, id);
            Assert.That((bool)progress.Complete("encounter:unknown"), Is.False);
            Assert.That((bool)progress.Complete(""), Is.False);
            Assert.That((bool)progress.CanExtract, Is.False);
        }
    }

    /// <summary>The whole chain completes in order, starting every formation as it opens.</summary>
    [GdUnit4.TestCase]
    public void FullChainAndDuplicates()
    {
        foreach (dynamic progress in All())
        {
            foreach (string objective in Get<IReadOnlyList<string>>((object)progress, "Objectives"))
            {
                foreach (string formation in Get<IReadOnlyList<string>>((object)progress, "Formations"))
                    if ((bool)progress.CanStartFormation(formation))
                        Assert.That((bool)progress.Complete("encounter:" + formation), Is.True, formation);
                Assert.That((bool)progress.Complete(objective), Is.True, objective);
                Assert.That((bool)progress.Complete(objective), Is.False, objective);
            }
            Assert.That((bool)progress.CanExtract, Is.True);
            Assert.That((string)progress.Current, Is.EqualTo("complete"));
        }
    }

    /// <summary>A formation's defenders must be cleared before its objective can complete.</summary>
    [GdUnit4.TestCase]
    public void FormationClearanceCannotBeSkipped()
    {
        var progress = new CyberGraveProgress();
        (string, bool)[] steps = { ("sump_breach", false), ("encounter:sump1", true), ("sump_breach", false), ("encounter:sump2", true),
            ("sump_breach", true), ("pod:1", false), ("encounter:incubate1", true), ("pod:1", true), ("coolant_override", false) };
        foreach (var (id, accepted) in steps)
            Assert.That(progress.Complete(id), Is.EqualTo(accepted), id);
    }

    /// <summary>One reward per authored slot; unknown formations and slots outside the range pay nothing.</summary>
    [GdUnit4.TestCase]
    public void RewardBounds()
    {
        foreach (dynamic progress in All())
        {
            string formation = Get<IReadOnlyList<string>>((object)progress, "Formations")[0];
            int slots = (object)progress is NamesProgress or JudgmentDayProgress ? 3 : 4;
            Assert.That((bool)progress.Reward(formation + ":0"), Is.True);
            Assert.That((bool)progress.Reward(formation + ":0"), Is.False);
            Assert.That((bool)progress.Reward($"{formation}:{slots}"), Is.False);
            Assert.That((bool)progress.Reward("unknown:0"), Is.False);
            Assert.That((bool)progress.Reward(formation + ":01"), Is.False);
            Assert.That((bool)progress.Reward($"{formation}:{slots - 1}"), Is.True);
        }
    }

    /// <summary>Abandoning an arena forgets its unfinished phases but keeps reward receipts.</summary>
    [GdUnit4.TestCase]
    public void ResetArenaKeepsRewards()
    {
        var progress = new FoundryProgress();
        foreach (string objective in FoundryProgress.Objectives.TakeWhile(id => id != "boss_phase:1"))
        {
            foreach (string formation in FoundryProgress.Formations)
                if (progress.CanStartFormation(formation))
                    progress.Complete("encounter:" + formation);
            progress.Complete(objective);
        }
        progress.Complete("encounter:boss1");
        progress.Complete("boss_phase:1");
        progress.Reward("boss1:0");
        Assert.That(progress.Has("boss_phase:1"), Is.True);
        progress.ResetArena("boss_phase", new[] { "boss1", "boss2", "boss3" });
        Assert.That(progress.Has("boss_phase:1") || progress.Has("encounter:boss1"), Is.False);
        Assert.That(progress.Reward("boss1:0"), Is.False);
    }

    /// <summary>Judgment Day refuses extraction until containment, and has three slots per formation.</summary>
    [GdUnit4.TestCase]
    public void JudgmentExtractRule()
    {
        var progress = new JudgmentDayProgress();
        Assert.That(progress.Complete("extract"), Is.False);
        Assert.That(progress.Reward("ingress1:3"), Is.False);
        Assert.That(progress.Reward("ingress1:2"), Is.True);
    }

    /// <summary>Neon Rust's shipment chain needs its local defenders.</summary>
    [GdUnit4.TestCase]
    public void NeonRustChain()
    {
        var progress = new NeonRustProgress();
        Assert.That(progress.Complete("shipment:freight"), Is.False);
        Assert.That(progress.Objective.Key, Is.EqualTo("BREACH"));
        Assert.That(progress.Complete("barrier:insertion"), Is.True);
        Assert.That(progress.Complete("encounter:s2-4"), Is.True);
        Assert.That(progress.Complete("shipment:freight"), Is.True);
        Assert.That(progress.Complete("shipment:freight"), Is.False);
        Assert.That((progress.Shipments, progress.Objective.Key), Is.EqualTo((1, "RUNOFF")));
        Assert.That(NeonRustProgress.Encounters.Count(), Is.EqualTo(30));
        Assert.That(progress.CanExtract, Is.False);
        Assert.That(progress.Complete("encounter:s7-4"), Is.False, "reinforcements wait for their coupler");
    }
}
