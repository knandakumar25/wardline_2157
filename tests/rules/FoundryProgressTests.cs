using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
namespace AxiomForce.Tests;

/// <summary>
/// Verifies Mission 7 (The Foundry Forge - Act II Finale) narrative gating, formation prerequisites,
/// turbine overrides, arc phase clearance, boss encounter progression, and extraction conditions in pure NUnit.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class FoundryProgressTests
{
    /// <summary>Premature objectives and unknown events must be rejected on a fresh ledger.</summary>
    [GdUnit4.TestCase("coolant_douse")]
    [GdUnit4.TestCase("valve_shatter")]
    [GdUnit4.TestCase("turbines_overloaded")]
    [GdUnit4.TestCase("arc_phase")]
    [GdUnit4.TestCase("resonance_disable")]
    [GdUnit4.TestCase("conduits_severed")]
    [GdUnit4.TestCase("radiation_bulwark")]
    [GdUnit4.TestCase("core_overlook_breach")]
    [GdUnit4.TestCase("boss_phase:1")]
    [GdUnit4.TestCase("boss_phase:2")]
    [GdUnit4.TestCase("boss_phase:3")]
    [GdUnit4.TestCase("extract")]
    [GdUnit4.TestCase("encounter:unknown")]
    public void RejectsPrematureEvents(string id) => Assert.That(new FoundryProgress().Complete(id), Is.False);

    /// <summary>The full objective chain succeeds in order when prerequisites and encounters are resolved.</summary>
    [GdUnit4.TestCase]
    public void CompleteChainRequiresExactDefendersAndRejectsDuplicates()
    {
        var progress = new FoundryProgress();
        foreach (string objective in FoundryProgress.Objectives)
        {
            foreach (string formation in FoundryProgress.Formations)
            {
                if (progress.CanStartFormation(formation))
                    Assert.That(progress.Complete("encounter:" + formation), Is.True);
            }
            Assert.That(progress.Complete(objective), Is.True, $"Failed to complete {objective}");
            Assert.That(progress.Complete(objective), Is.False, $"Should reject duplicate {objective}");
        }
        Assert.That(progress.CanExtract, Is.True);
        Assert.That(new FoundryProgress().CanExtract, Is.False, "Fresh ledger should not permit extraction");
    }

    /// <summary>Formation clearance cannot be skipped.</summary>
    [GdUnit4.TestCase]
    public void FormationClearanceCannotBeSkipped()
    {
        var progress = new FoundryProgress();
        Assert.That(progress.Complete("ingress_breach"), Is.False);
        Assert.That(progress.Complete("encounter:ingress1"), Is.True);
        Assert.That(progress.Complete("ingress_breach"), Is.False);
        Assert.That(progress.Complete("encounter:ingress2"), Is.True);
        Assert.That(progress.Complete("ingress_breach"), Is.True);

        Assert.That(progress.Complete("coolant_douse"), Is.False);
        Assert.That(progress.Complete("encounter:coolant1"), Is.True);
        Assert.That(progress.Complete("coolant_douse"), Is.True);

        Assert.That(progress.Complete("conduits_severed"), Is.False);
    }

    /// <summary>Rewards for slot kills are awarded exactly once per authored slot.</summary>
    [GdUnit4.TestCase]
    public void RetryRewardsAreBoundedToAuthoredSlots()
    {
        var progress = new FoundryProgress();
        Assert.That(progress.Reward("ingress1:0"), Is.True);
        Assert.That(progress.Reward("ingress1:0"), Is.False);
        Assert.That(progress.Reward("ingress1:4"), Is.False);
        Assert.That(progress.Reward("unknown:0"), Is.False);
        Assert.That(progress.Reward("ingress1:1"), Is.True);
    }

    /// <summary>Confirms LevelCatalog registers Mission 7 and all 6 operatives are available.</summary>
    [GdUnit4.TestCase]
    public void LevelCatalogRegistersMission7AndEnablesAllOperatives()
    {
        Assert.That(LevelCatalog.Count, Is.GreaterThanOrEqualTo(7));
        var entry = LevelCatalog.GetEntry(7);
        Assert.That(entry.Number, Is.EqualTo(7));
        Assert.That(entry.Title, Is.EqualTo("The Foundry Forge"));
        Assert.That(entry.ScenePath, Is.EqualTo("res://scenes/prototype3d/mission7.tscn"));

        var roster = OperativeRoster.ForLevelStart(7);
        Assert.That(roster.Unlocked().Count, Is.EqualTo(6));
        Assert.That(roster.Available().Count, Is.EqualTo(6));
        Assert.That(roster.IsAvailable("Surya Prime"), Is.True, "Surya should be available in Mission 7");
        Assert.That(roster.IsAvailable("Oceanus"), Is.True, "Oceanus should be available in Mission 7");
        Assert.That(roster.IsAvailable("Apex Titan"), Is.True, "Titan should be available in Mission 7");
    }
}
