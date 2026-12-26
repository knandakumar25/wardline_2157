using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The endgame catalogs, mastery ranks, accessibility scaling, the performance budget and the final district era.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class EndgameTests
{
    private static readonly string[] Operatives = { "Cyber Shogun", "Surya Prime", "Oceanus", "Mirage Blade", "Apex Titan", "Aura Phoenicia" };

    /// <summary>Sixteen reconstruction tasks, one per region.</summary>
    [GdUnit4.TestCase]
    public void SixteenReconstructionTasks()
    {
        var tasks = EndgameContentCatalog.ReconstructionTasks;
        Assert.That(tasks.Count, Is.EqualTo(16));
        foreach (var task in tasks)
        {
            Assert.That(task.Id, Does.StartWith("recon_"));
            Assert.That(new[] { task.Name, task.Description, task.LeadFaction }, Has.None.Empty);
            Assert.That(Math.Min(task.SparksReward, task.CreditsReward), Is.GreaterThan(0), task.Id);
            Assert.That(task.UnlockedAmenity, Does.StartWith("service_"));
        }
        Assert.That(tasks.Select(task => task.RegionId), Is.SupersetOf(Enumerable.Range(0, 16)));
    }

    /// <summary>Eight remnant incidents with valid operatives and threat levels.</summary>
    [GdUnit4.TestCase]
    public void EightRemnantIncidents()
    {
        Assert.That(EndgameContentCatalog.RemnantIncidents.Count, Is.EqualTo(8));
        foreach (var incident in EndgameContentCatalog.RemnantIncidents)
        {
            Assert.That(incident.Id, Does.StartWith("remnant_"));
            Assert.That(incident.ThreatLevel, Is.InRange(1, 5));
            Assert.That(Math.Min(incident.SparksReward, incident.CreditsReward), Is.GreaterThan(0), incident.Id);
            Assert.That(Operatives, Does.Contain(incident.RecommendedOperative));
        }
    }

    /// <summary>Six archive simulations covering every operative.</summary>
    [GdUnit4.TestCase]
    public void SixArchiveSimulations()
    {
        var simulations = EndgameContentCatalog.ArchiveSimulations;
        Assert.That(simulations.Count, Is.EqualTo(6));
        foreach (var simulation in simulations)
        {
            Assert.That(simulation.Id, Does.StartWith("sim_"));
            Assert.That(new[] { simulation.Name, simulation.Description, simulation.MutatorRule }, Has.None.Empty);
            Assert.That(simulation.CreditsReward, Is.GreaterThanOrEqualTo(500));
        }
        Assert.That(simulations.Select(simulation => simulation.OperativeId), Is.SupersetOf(Operatives));
    }

    /// <summary>Five modifiers, each raising the score.</summary>
    [GdUnit4.TestCase]
    public void FiveChallengeModifiers()
    {
        var modifiers = EndgameContentCatalog.Modifiers.ToDictionary(modifier => modifier.Id);
        Assert.That(modifiers.Keys, Is.EquivalentTo(new[] { "op_mod_ironman", "op_mod_overclocked", "op_mod_glass_vanguard", "op_mod_emp_atmosphere", "op_mod_axiom_protocol" }));
        foreach (var modifier in modifiers.Values)
        {
            Assert.That(modifier.ScoreMultiplier, Is.GreaterThan(1.0));
            Assert.That(modifier.Description, Is.Not.Empty);
        }
        Assert.That(modifiers["op_mod_axiom_protocol"].ScoreMultiplier, Is.EqualTo(2.0));
    }

    /// <summary>Bronze to platinum ranks, credits, cosmetics and score growth.</summary>
    [GdUnit4.TestCase]
    public void MasteryRanksAndMultipliers()
    {
        const string op = "side_op_harbor_slipway";
        var bronze = EndgameContentCatalog.EvaluateMastery(op, 300, 120, Array.Empty<string>(), true);
        Assert.That((bronze.Rank, bronze.CreditsAwarded), Is.EqualTo((OperationMasteryRank.Bronze, 300)));
        Assert.That(bronze.UnlockedCosmetic, Is.Empty);
        var silver = EndgameContentCatalog.EvaluateMastery(op, 150, 120, Array.Empty<string>(), true);
        Assert.That((silver.Rank, silver.CreditsAwarded), Is.EqualTo((OperationMasteryRank.Silver, 500)));
        var gold = EndgameContentCatalog.EvaluateMastery(op, 110, 120, new[] { "op_mod_overclocked" }, true);
        Assert.That((gold.Rank, gold.CreditsAwarded), Is.EqualTo((OperationMasteryRank.Gold, 800)));
        Assert.That(gold.UnlockedCosmetic, Does.StartWith("livery_gold_"));
        Assert.That(gold.FinalScore, Is.GreaterThan(gold.BaseScore));
        var platinum = EndgameContentCatalog.EvaluateMastery(op, 100, 120, new[] { "op_mod_ironman", "op_mod_glass_vanguard" }, false);
        Assert.That((platinum.Rank, platinum.CreditsAwarded, platinum.FactionReputationAwarded), Is.EqualTo((OperationMasteryRank.Platinum, 1200, 75)));
        Assert.That(platinum.UnlockedCosmetic, Does.StartWith("skin_platinum_"));
        Assert.That(platinum.FinalScore, Is.GreaterThan(gold.FinalScore));
        Assert.That(platinum.BaseScore, Is.InRange(1099, 1100));
    }

    /// <summary>Accessibility settings clamp and scale.</summary>
    [GdUnit4.TestCase]
    public void AccessibilityClampsAndScales()
    {
        var profile = new AccessibilityProfile();
        Assert.That(profile.HighContrastTelegraphs, Is.False);
        Assert.That((profile.ParryTimingWindowScale, profile.ScreenShakeScale), Is.EqualTo((1.0, 1.0)));
        Assert.That(profile.PuzzleAssist, Is.EqualTo(PuzzleAssistance.Standard));
        Assert.That(profile.GlyphStyle, Is.EqualTo(PromptTypes.GlyphStyle.AutoDetect));
        profile.ParryTimingWindowScale = 0.5;
        Assert.That(profile.ParryTimingWindowScale, Is.EqualTo(1.0));
        profile.ParryTimingWindowScale = 3.0;
        Assert.That(profile.ParryTimingWindowScale, Is.EqualTo(2.5));
        Assert.That(profile.CalculateParryWindow(0.2), Is.EqualTo(0.5).Within(0.001));
        profile.ScreenShakeScale = -0.5;
        Assert.That(profile.ScreenShakeScale, Is.EqualTo(0.0));
        profile.ScreenShakeScale = 1.5;
        Assert.That(profile.ScreenShakeScale, Is.EqualTo(1.0));
        profile.ScreenShakeScale = 0.0;
        Assert.That(profile.CalculateScreenShake(10.0), Is.EqualTo(0.0));
    }

    /// <summary>The entity and frame-time limits.</summary>
    [GdUnit4.TestCase]
    public void PerformanceBudgetThresholds()
    {
        Assert.That(WorldPerformanceBudget.IsWithinBudget(16, 8, 4) && WorldPerformanceBudget.IsWithinBudget(10, 5, 2), Is.True);
        Assert.That(WorldPerformanceBudget.IsWithinBudget(17, 8, 4) || WorldPerformanceBudget.IsWithinBudget(16, 9, 4) || WorldPerformanceBudget.IsWithinBudget(16, 8, 5), Is.False);
        Assert.That(WorldPerformanceBudget.IsAcceptableFrameInterval(16.6) && WorldPerformanceBudget.IsAcceptableFrameInterval(33.0), Is.True);
        Assert.That(WorldPerformanceBudget.IsAcceptableFrameInterval(35.0), Is.False);
    }

    /// <summary>Every region is liberated after Mission 12.</summary>
    [GdUnit4.TestCase]
    public void AllRegionsLiberatedAfterMissionTwelve()
    {
        for (int region = 0; region < 16; region++)
            Assert.That(DistrictState.DetermineEra(region, 13), Is.EqualTo(DistrictEra.Liberated));
    }
}
