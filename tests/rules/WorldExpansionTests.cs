using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
using static Wardline.SaveStore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace AxiomForce.Tests;

/// <summary>
/// Comprehensive acceptance test suite for Neo-Kyoto's Living Resistance World (Phase 0 and Phase 1).
/// Verifies content catalogs, quests, residents, vehicles, typed progression limits, and atomic transactions.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class WorldExpansionTests
{
    /// <summary>
    /// Verifies the presence of all 64 activity pockets across 16 regions, with Old Kyoto and
    /// Concrete Wards authored in full detail.
    /// </summary>
    [GdUnit4.TestCase]
    public void PocketsAndInteriorsMatchSpecification()
    {
        Assert.That(WorldContentCatalog.Pockets.Count, Is.EqualTo(64), "Must have 64 activity pockets across the 16 regions.");

        var okPockets = WorldContentCatalog.Pockets.Where(p => p.RegionId == 5).ToList();
        Assert.That(okPockets.Count, Is.EqualTo(4), "Old Kyoto must have 4 pockets (arrival hub + 3 satellites).");
        Assert.That(okPockets.Any(p => p.Id == "ok_pocket_hub" && p.IsSafeZone), Is.True);
        Assert.That(okPockets.Any(p => p.Id == "ok_pocket_lantern_market" && p.IsSafeZone), Is.True);
        Assert.That(okPockets.Any(p => p.Id == "ok_pocket_palace_investigation" && !p.IsSafeZone), Is.True, "Palace perimeter is a hostile pocket.");
        Assert.That(okPockets.Any(p => p.Id == "ok_pocket_moonbridge" && p.IsSafeZone), Is.True);

        var cwPockets = WorldContentCatalog.Pockets.Where(p => p.RegionId == 9).ToList();
        Assert.That(cwPockets.Count, Is.EqualTo(4), "Concrete Wards must have 4 pockets.");
        Assert.That(cwPockets.Any(p => p.Id == "cw_pocket_hub" && p.IsSafeZone), Is.True);
        Assert.That(cwPockets.Any(p => p.Id == "cw_pocket_courtyard" && !p.IsSafeZone), Is.True);

        // Safehouses
        var okSafehouse = WorldContentCatalog.Interiors.FirstOrDefault(i => i.Id == "safehouse_old_kyoto");
        Assert.That(okSafehouse, Is.Not.Null);
        Assert.That(okSafehouse!.ProvidedServices, Does.Contain("tactical_loadout"));

        var cwSafehouse = WorldContentCatalog.Interiors.FirstOrDefault(i => i.Id == "safehouse_concrete_wards");
        Assert.That(cwSafehouse, Is.Not.Null);
        Assert.That(cwSafehouse!.ProvidedServices, Does.Contain("medical_clinic"));
    }

    /// <summary>
    /// Verifies that all 6 named residents for Old Kyoto and Concrete Wards exist with authored schedules.
    /// </summary>
    [GdUnit4.TestCase]
    public void NamedResidentsHaveAuthoredSchedulesAndDialog()
    {
        Assert.That(WorldContentCatalog.Residents.Count, Is.GreaterThanOrEqualTo(6));

        string[] expected = { "npc_sora", "npc_gen", "npc_ren", "npc_maya_chen", "npc_barik", "npc_yuki" };
        foreach (var id in expected)
        {
            var resident = WorldContentCatalog.Residents.FirstOrDefault(r => r.Id == id);
            Assert.That(resident, Is.Not.Null, $"Resident {id} must exist in catalog.");
            Assert.That(resident!.GreetingDialogue, Is.Not.Empty);
            Assert.That(resident.DialogGraphId, Is.Not.Empty);
            Assert.That(WorldCatalog.Definition.InBounds(resident.DayLocation), Is.True);
            Assert.That(WorldCatalog.Definition.InBounds(resident.EveningLocation), Is.True);
        }
    }

    /// <summary>
    /// Verifies the 8 authored quests: prerequisites, objectives, and branch tradeoffs.
    /// </summary>
    [GdUnit4.TestCase]
    public void QuestsAndBranchesMatchNarrativeChain()
    {
        Assert.That(WorldContentCatalog.Quests.Count, Is.GreaterThanOrEqualTo(8));

        // Old Kyoto Chain
        var qOk1 = WorldContentCatalog.Quests.First(q => q.Id == "quest_ok_01");
        var qOk2 = WorldContentCatalog.Quests.First(q => q.Id == "quest_ok_02");
        var qOk3 = WorldContentCatalog.Quests.First(q => q.Id == "quest_ok_03");

        Assert.That(qOk1.MinCampaignMission, Is.EqualTo(1));
        Assert.That(qOk2.PrerequisiteQuestId, Is.EqualTo("quest_ok_01"));
        Assert.That(qOk3.PrerequisiteQuestId, Is.EqualTo("quest_ok_02"));
        Assert.That(qOk3.BranchChoices?.Count, Is.EqualTo(2), "The Moonbridge Promise must offer 2 consequential choices.");
        Assert.That(qOk3.BranchChoices?.Select(c => c.ChoiceId), Is.EquivalentTo(new[] { "choice_artisan_guild", "choice_wall_defenses" }));

        // Concrete Wards Chain
        var qCw1 = WorldContentCatalog.Quests.First(q => q.Id == "quest_cw_01");
        var qCw2 = WorldContentCatalog.Quests.First(q => q.Id == "quest_cw_02");
        var qCw3 = WorldContentCatalog.Quests.First(q => q.Id == "quest_cw_03");

        Assert.That(qCw1.MinCampaignMission, Is.EqualTo(2));
        Assert.That(qCw2.PrerequisiteQuestId, Is.EqualTo("quest_cw_01"));
        Assert.That(qCw3.PrerequisiteQuestId, Is.EqualTo("quest_cw_02"));
        Assert.That(qCw3.BranchChoices?.Count, Is.EqualTo(2));
        Assert.That(qCw3.BranchChoices?.Select(c => c.ChoiceId), Is.EquivalentTo(new[] { "choice_medical_clinic", "choice_workshop_expansion" }));

        // Operative Personal Episodes
        var qShogun = WorldContentCatalog.Quests.First(q => q.Id == "quest_op_shogun");
        Assert.That(qShogun.RequiredOperative, Is.EqualTo("Cyber Shogun"));

        var qOceanus = WorldContentCatalog.Quests.First(q => q.Id == "quest_op_oceanus");
        Assert.That(qOceanus.RequiredOperative, Is.EqualTo("Oceanus"));
    }

    /// <summary>
    /// Verifies regional challenges and replayable side operations.
    /// </summary>
    [GdUnit4.TestCase]
    public void ChallengesAndSideOperationsAreRegistered()
    {
        Assert.That(WorldContentCatalog.Challenges.Count, Is.GreaterThanOrEqualTo(6));
        Assert.That(WorldContentCatalog.Challenges.Count(c => c.RegionId == 5), Is.EqualTo(3));
        Assert.That(WorldContentCatalog.Challenges.Count(c => c.RegionId == 9), Is.EqualTo(3));

        Assert.That(WorldContentCatalog.SideOperations.Count, Is.GreaterThanOrEqualTo(2));
        Assert.That(WorldContentCatalog.SideOperations.Any(s => s.Id == "side_op_palace_vault" && s.RegionId == 5), Is.True);
        Assert.That(WorldContentCatalog.SideOperations.Any(s => s.Id == "side_op_viaduct_defense" && s.RegionId == 9), Is.True);
    }

    /// <summary>
    /// Verifies the starter electric bike traversal specifications and vehicle limitations.
    /// </summary>
    [GdUnit4.TestCase]
    public void StarterBikeMeetsTraversalRequirements()
    {
        var bike = WorldContentCatalog.Vehicles[0];
        Assert.That(bike.MaxSpeedMetresPerSec, Is.EqualTo(20.0f));
        Assert.That(bike.CanEnterWater, Is.False);
        Assert.That(bike.UnlockCostCredits, Is.EqualTo(0));
    }

    /// <summary>
    /// Verifies that typed tactical modifiers enforce the strict 20% passive bonus ceiling
    /// across health, shield, damage, and cooldown reduction.
    /// </summary>
    [GdUnit4.TestCase]
    public void ProgressionEnforcesTwentyPercentPassiveCeiling()
    {
        var progression = new CampaignProgressionState();
        var hero = progression.GetHero("Cyber Shogun");

        // Max out all upgrades to rank 5
        hero.Level = 10;
        hero.UpgradeRanks[0] = 5;
        hero.UpgradeRanks[1] = 5;
        hero.UpgradeRanks[2] = 5;

        // Equip modules
        hero.Loadout.ModuleSlot1 = "mod_kinetic_coil";
        hero.Loadout.ModuleSlot2 = "mod_thermal_sink";

        var modifiers = progression.GetEffectiveModifiers("Cyber Shogun");

        Assert.That(modifiers.HealthBonusPct, Is.LessThanOrEqualTo(CampaignProgressionState.PassiveStatCeiling + 0.0001f));
        Assert.That(modifiers.ShieldBonusPct, Is.LessThanOrEqualTo(CampaignProgressionState.PassiveStatCeiling + 0.0001f));
        Assert.That(modifiers.DamageBonusPct, Is.LessThanOrEqualTo(CampaignProgressionState.PassiveStatCeiling + 0.0001f));
        Assert.That(modifiers.CooldownReductionPct, Is.LessThanOrEqualTo(CampaignProgressionState.PassiveStatCeiling + 0.0001f));
    }

    /// <summary>
    /// Verifies that district era transitions correctly reflect campaign progress.
    /// </summary>
    [GdUnit4.TestCase(5, 1, DistrictEra.PreMission)]
    [GdUnit4.TestCase(5, 2, DistrictEra.Aftermath)]
    [GdUnit4.TestCase(5, 13, DistrictEra.Liberated)]
    [GdUnit4.TestCase(9, 2, DistrictEra.PreMission)]
    [GdUnit4.TestCase(9, 3, DistrictEra.Aftermath)]
    [GdUnit4.TestCase(9, 13, DistrictEra.Liberated)]
    public void DistrictEraTransitionsCorrectly(int regionId, int unlockedMission, DistrictEra expectedEra)
    {
        Assert.That(DistrictState.DetermineEra(regionId, unlockedMission), Is.EqualTo(expectedEra));
    }
}
