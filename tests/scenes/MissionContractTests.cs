using System.Collections.Generic;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// Runtime contracts of Missions 6 to 12: the full squad deploys, the hazards and exit exist, and
/// extraction stays blocked until every objective has been committed in order.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class MissionContractTests
{
    /// <summary>
    /// What one mission must contain. <paramref name="Steps"/> is a space-separated script: a word starting
    /// with '!' commits that objective; any other word completes the combat event "encounter:word".
    /// </summary>
    private sealed record Contract(string Heading, string Vent, string Exit, string[] Props, string Steps);

    private static readonly Dictionary<int, Contract> Contracts = new()
    {
        [6] = new("CYBER-GRAVE LABS", "Vent1", "ExtractionLift", new[] { "Pod1" },
            "sump1 sump2 !sump_breach incubate1 incubate2 incubate3 !pod:1 !pod:2 !incubation_cleared coolant1 coolant2 "
            + "!coolant_override resonance1 resonance2 !resonance_bypass laser1 !grid_phase siphon1 siphon2 !siphon_contain "
            + "core1 !core_defense:1 core2 !core_defense:2 core3 !core_defense:3 !vault_override"),
        [7] = new("THE FOUNDRY FORGE", "Vent1", "ExtractionGantry", new[] { "InductionLaserGrid", "CoreTerminal" },
            "ingress1 ingress2 !ingress_breach coolant1 !coolant_douse coolant2 !valve_shatter coolant3 !turbines_overloaded "
            + "induction1 !arc_phase induction2 !resonance_disable induction3 !conduits_severed containment1 containment2 "
            + "!radiation_bulwark containment3 !core_overlook_breach boss1 !boss_phase:1 boss2 !boss_phase:2 boss3 !boss_phase:3"),
        [8] = new("STRATOS DOCKS", "CryoVent1", "VtolBoardingRampTrigger", new[] { "FlightDeckLaserGrid", "VtolTerminal" },
            "catwalk1 catwalk2 !perimeter_ingress fuel1 !cryo_fuel_douse fuel2 !titan_clamp_shatter fuel3 !fuel_conduits_secured "
            + "scanner1 !scanner_grid_phase scanner2 !radar_resonance_disable scanner3 !scanner_array_cleared gantry1 gantry2 "
            + "!flak_bulwark_breach gantry3 !hangar_overlook_breach hangar1 !aero_guardian_phase:1 hangar2 "
            + "!aero_guardian_phase:2 hangar3 !aero_guardian_phase:3"),
        [9] = new("SPIRE OUTER HULL", "CryoVent1", "AirlockBreachTrigger", new[] { "FlakPerimeterLaser", "AirlockTerminal" },
            "gantry1 gantry2 !gantry_ingress exhaust1 !coolant_shaft_douse exhaust2 !clamp_brace_shatter exhaust3 "
            + "!exhaust_conduits_cleared flak1 !laser_grid_phase flak2 !flak_barrier_deflect flak3 !battery_deck_cleared "
            + "shaft1 shaft2 !relay_resonance_disable shaft3 !elevator_ascent_breach summit1 !spire_sentinel_phase:1 summit2 "
            + "!spire_sentinel_phase:2 summit3 !spire_sentinel_phase:3"),
        [10] = new("THE CYBER-NEXUS", "CryoVent1", "ApexAscentTrigger",
            new[] { "OpticalFirewallLaser", "NodeAlpha", "NodeBeta", "NodeGamma" },
            "ingress1 ingress2 !ingress_confirmed coolant1 !helium_manifold_doused coolant2 !server_bracket_shattered coolant3 "
            + "!cooling_vaults_secured data1 !laser_firewall_phased data2 !biometric_firewall_absorbed data3 "
            + "!optical_conduits_secured neural1 neural2 !cipher_resonance_bypassed neural3 !neural_substation_breached core1 "
            + "!nexus_overseer_phase:1 core2 !nexus_overseer_phase:2 core3 !nexus_overseer_phase:3 !quantum_nodes_overridden"),
        [11] = new("THE APEX BASTION", "FlakCoolantVent1", "ThroneRoomAscentTrigger",
            new[] { "RedoubtLaserGrid", "CitadelBreachTerminal" },
            "summit1 summit2 !staging_secured flak1 !flak_coolant_doused flak2 !titan_clamp_shattered flak3 "
            + "!flak_battery_neutralized redoubt1 !laser_curtain_phased redoubt2 !thermal_vent_absorbed redoubt3 "
            + "!lower_redoubt_cleared praetorian1 !acoustic_lock_resonated praetorian2 !elevator_shaft_scaled arena1 "
            + "!bastion_praetor_phase:1 arena2 !bastion_praetor_phase:2 arena3 !bastion_praetor_phase:3 breach1 "
            + "!citadel_blast_doors_breached"),
        [12] = new("JUDGMENT DAY", "SiphonCoolantVent1", "ExtractionGate",
            new[] { "VoidBarrierLaserGrid", "CoreContainmentTerminal" },
            "ingress1 ingress2 !ingress_secured siphon1 !siphon_coolant_doused siphon2 !siphon_clamp_shattered siphon3 "
            + "!siphon_grid_neutralized barrier1 !laser_curtain_phased barrier2 !cosmic_vent_absorbed barrier3 "
            + "!barrier_corridor_cleared vault1 !harmonic_lock_resonated vault2 !cathedral_vault_scaled boss1 "
            + "!void_commander_phase:1 boss2 !void_commander_phase:2 boss3 !void_commander_phase:3 citadel_remnant1 "
            + "!core_containment_initiated"),
    };

    /// <summary>Frees the mission.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>A clean mission instance, outside any saved session.</summary>
    private static Node Mission(int level)
    {
        CampaignProgress.PrepareMission(level);
        return Load($"res://scenes/gameplay/level{level}.tscn");
    }

    /// <summary>The six operatives are unlocked and the title card names the mission.</summary>
    [GdUnit4.TestCase(6)]
    [GdUnit4.TestCase(7)]
    [GdUnit4.TestCase(8)]
    [GdUnit4.TestCase(9)]
    [GdUnit4.TestCase(10)]
    [GdUnit4.TestCase(11)]
    [GdUnit4.TestCase(12)]
    public void DeploysTheFullSquadUnderItsHeading(int level)
    {
        Node mission = Mission(level);
        Assert.That(OperativeRoster.Current.Unlocked().Count, Is.EqualTo(6));
        foreach (string operative in new[] { "Cyber Shogun", "Surya Prime", "Oceanus", "Apex Titan", "Aura Phoenicia", "Mirage Blade" })
            Assert.That(OperativeRoster.Current.IsUnlocked(operative), Is.True, operative);
        Assert.That(Get<int>(mission, "FragmentTotal"), Is.EqualTo(3));
        Assert.That(mission.GetNode<Label>("MissionHUD/HUDRoot/TitleCard/MissionHeading").Text, Does.Contain(Contracts[level].Heading));
    }

    /// <summary>The vent can be neutralised and the mission's props and exit are present.</summary>
    [GdUnit4.TestCase(6)]
    [GdUnit4.TestCase(7)]
    [GdUnit4.TestCase(8)]
    [GdUnit4.TestCase(9)]
    [GdUnit4.TestCase(10)]
    [GdUnit4.TestCase(11)]
    [GdUnit4.TestCase(12)]
    public void HazardsAndObjectivesAreRegistered(int level)
    {
        Node mission = Mission(level);
        Contract contract = Contracts[level];
        foreach (string prop in contract.Props)
            Assert.That(mission.GetNodeOrNull("Actors/" + prop), Is.Not.Null, prop);
        Assert.That(mission.GetNodeOrNull("Actors/" + contract.Exit), Is.Not.Null, contract.Exit);
        // Mission 6's pod cannot be freed before its fight is won.
        if (level == 6)
            Assert.That((bool)Call(mission.GetNode("Actors/Pod1"), "TryLiberate"), Is.False);
        Node vent = mission.GetNode("Actors/" + contract.Vent);
        Assert.That(Get<bool>(vent, "IsNeutralized"), Is.False);
        Call(vent, "Neutralize");
        Assert.That(Get<bool>(vent, "IsNeutralized"), Is.True);
    }

    /// <summary>Extraction is blocked at the start and opens after every objective is committed.</summary>
    [GdUnit4.TestCase(6)]
    [GdUnit4.TestCase(7)]
    [GdUnit4.TestCase(8)]
    [GdUnit4.TestCase(9)]
    [GdUnit4.TestCase(10)]
    [GdUnit4.TestCase(11)]
    [GdUnit4.TestCase(12)]
    public void ExtractionOpensOnlyAfterEveryObjective(int level)
    {
        Node mission = Mission(level);
        Assert.That(Get<bool>(mission, "CanExtract"), Is.False);
        foreach (string step in Contracts[level].Steps.Split(' '))
        {
            if (step.StartsWith('!')) Call(mission, "CommitObjective", step[1..]);
            else Call(mission, "TryCompleteCombatEvent", "encounter:" + step);
        }
        Assert.That(Get<bool>(mission, "CanExtract"), Is.True);
    }
}
