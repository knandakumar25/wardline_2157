using System.Collections.Generic;
using Godot;

namespace Wardline;

/// <summary>
/// Layout of Missions 7 to 12, generated from the 2D missions so positions and text match them. Positions are
/// in 2D pixels; <see cref="LaterStreet"/> turns 80 of them into a metre.
/// </summary>
public static class LaterMissions
{
    /// <summary>The layout of a mission, with a fresh record of its progress.</summary>
    public static LaterSpec Get(int mission) => mission switch
    {
        7 => Mission7(), 8 => Mission8(), 9 => Mission9(), 10 => Mission10(), 11 => Mission11(), 12 => Mission12(),
        _ => throw new System.ArgumentOutOfRangeException(nameof(mission), mission, "only Missions 7 to 12"),
    };

    /// <summary>Mission 7, from <see cref="FoundryForgeMission"/>.</summary>
    private static LaterSpec Mission7()
    {
        var p = new FoundryProgress();
        return new LaterSpec
        {
            Number = 7, Width = 26500,
            Rules = new LaterRules(p.Has, p.CanComplete, p.Complete, p.CanStartFormation, p.Reward, p.ResetArena, () => p.CanExtract, FoundryProgress.Objectives, FoundryProgress.Formations),
            Intro = ("CYBER_FORGE_INTRO", "AXIOM-7: Sub-surface industrial rift reached. Ambient temperature 4,000 K. Sever primary coolant loops and breach the core."),
            Completion = "THE FOUNDRY FORGE OVERLOADED // PLANETARY SKY-SHIELDS SHATTERED",
            FragmentKey = "CYBER_FORGE_FRAGMENT_",
            Fragments = new[] { (3600, "DATA SLATE 01 // GEOTHERMAL TELEMETRY: Plasma core channeling 14,000 gigawatts into the Citadel Spire's orbital emitter array."), (14200, "DATA SLATE 02 // CONTAINMENT FAULT: Cryo-coolant pressure dropping. High-voltage magnetic conduits cannot withstand thermal runaway."), (19200, "DATA SLATE 03 // EMERGENCY PROTOCOL: In event of core breach, planetary sky-shields will collapse across all municipal sectors.") },
            Shrines = new (float, string)[] { (500, null), (5500, "ingress_breach"), (11000, "turbines_overloaded"), (16500, "conduits_severed"), (20500, "core_overlook_breach"), (24500, "boss_phase:3") },
            Sectors = new (float, string)[] { (400, "SEC.01 // BASALT RIFT INGRESS"), (4800, "SEC.02 // CRYO-COOLANT TURBINE LOOPS"), (10500, "SEC.03 // MAGNETIC INDUCTION CONDUITS"), (15500, "SEC.04 // PRIMARY CONTAINMENT OVERLOOK"), (20200, "SEC.05 // CORE GUARDIAN // IGNIS-COLOSSUS"), (24200, "SEC.06 // CRITICAL OVERLOAD EXTRACTION") },
            SectorColour = new Color(1.0f, 0.5f, 0.1f),
            Gates = new[] { ("CoolantVentGate", StreetGate.Kinds.Fire, 4500f, "coolant_douse"), ("PressureValveBulkhead", StreetGate.Kinds.Rubble, 8500f, "valve_shatter"), ("SonicLockGate", StreetGate.Kinds.Sonic, 14500f, "resonance_disable") },
            Heat = (17800, "radiation_bulwark"),
            Vents = new (float, float)[] { (6400, 0.0f), (7800, 1.2f) },
            Laser = (13200, 28, "arc_phase"),
            Groups = new (string, float, float, bool, bool)[]
            {
                ("ingress1", 1700, 2000, true, false),
                ("ingress2", 3200, 3500, true, true),
                ("coolant1", 5700, 6000, false, true),
                ("coolant2", 7200, 7500, true, false),
                ("coolant3", 9300, 9600, true, true),
                ("induction1", 12000, 12300, true, false),
                ("induction2", 13500, 13800, true, true),
                ("induction3", 15200, 15500, false, true),
                ("containment1", 17300, 17600, true, false),
                ("containment2", 18600, 18900, true, true),
                ("containment3", 19900, 20200, true, false),
                ("boss1", 21200, 21500, true, false),
                ("boss2", 22100, 22400, true, true),
                ("boss3", 23100, 23400, true, false),
            },
            Waves = new[] { "boss1", "boss2", "boss3" },
            Boss = new GuardianStats("IgnisColossus", 450.0f, 0.70f, 0.35f, 480.0f, 2.0f, 1.4f, 0.95f),
            BossPrefix = "boss_phase",
            Terminals = new float[] { 24800 },
            TerminalObjective = null,
            Exit = 25900,
            Texts = new Dictionary<string, string>
            {
                ["ingress_breach"] = "Breach volcanic rift perimeter",
                ["coolant_douse"] = "Douse superheated steam jet with Oceanus",
                ["valve_shatter"] = "Shatter heavy pressure valve with Titan",
                ["turbines_overloaded"] = "Overload cryo-coolant turbine loops",
                ["arc_phase"] = "Phase through magnetic arc with Mirage",
                ["resonance_disable"] = "Bypass ultrasonic frequency lock with Aura",
                ["conduits_severed"] = "Sever high-voltage induction conduits",
                ["radiation_bulwark"] = "Cross radiation bridge under Surya Bulwark",
                ["core_overlook_breach"] = "Breach primary reactor containment overlook",
                ["boss_phase:1"] = "Defeat IGNIS-COLOSSUS mortar artillery",
                ["boss_phase:2"] = "Shatter IGNIS-COLOSSUS magnetic armor",
                ["boss_phase:3"] = "Destroy IGNIS-COLOSSUS core to collapse sky-shields",
                ["extract"] = "Sprint to evacuation gantry // ACT II FINALE",
            },
        };
    }

    /// <summary>Mission 8, from <see cref="StratosDocksMission"/>.</summary>
    private static LaterSpec Mission8()
    {
        var p = new StratosProgress();
        return new LaterSpec
        {
            Number = 8, Width = 26500,
            Rules = new LaterRules(p.Has, p.CanComplete, p.Complete, p.CanStartFormation, p.Reward, p.ResetArena, () => p.CanExtract, StratosProgress.Objectives, StratosProgress.Formations),
            Intro = ("STRATOS_DOCKS_INTRO", "AXIOM-7: Elevation 1,200m. Storm wind shear at maximum. Infiltrate the perimeter and commandeer the Bay 4 VTOL."),
            Completion = "STRATOS DOCKS SECURED // VTOL GUNSHIP COMMANDEERED // ASCENDING TO THE CITADEL SPIRE",
            FragmentKey = "STRATOS_DOCKS_FRAGMENT_",
            Fragments = new[] { (3600, "DATA SLATE 01 // AVIATION MANIFEST: Citadel Air Corps operates at 1,200m. Patrols maintain tight containment corridors across municipal sectors."), (14200, "DATA SLATE 02 // CRYO-HYDROGEN RESERVES: Heavy military gunship in Bay 4 spooled with supercharged hydrogen fuel cells."), (19200, "DATA SLATE 03 // AIRSPACE INTERCEPT PROTOCOL: Aero-Centurion flight-deck mechanoid authorized to deploy overdrive micro-missiles against invaders.") },
            Shrines = new (float, string)[] { (500, null), (5500, "perimeter_ingress"), (11000, "fuel_conduits_secured"), (16500, "scanner_array_cleared"), (20500, "hangar_overlook_breach"), (24500, "aero_guardian_phase:3") },
            Sectors = new (float, string)[] { (400, "SEC.01 // PERIMETER GANTRY CATWALKS"), (4800, "SEC.02 // CRYO-FUEL DEPOT & CONDUITS"), (10500, "SEC.03 // FLIGHT DECK SCANNER ARRAYS"), (15500, "SEC.04 // AIR TRAFFIC CONTROL GANTRY"), (20200, "SEC.05 // FLIGHT DECK GUARDIAN // AERO-CENTURION"), (24200, "SEC.06 // BAY 4 VTOL COMMAND INTERLOCK") },
            SectorColour = new Color(0.25f, 0.95f, 1.0f),
            Gates = new[] { ("CryoFuelGate", StreetGate.Kinds.Fire, 4500f, "cryo_fuel_douse"), ("TitanClampBulkhead", StreetGate.Kinds.Rubble, 8500f, "titan_clamp_shatter"), ("RadarSonicLockGate", StreetGate.Kinds.Sonic, 14500f, "radar_resonance_disable") },
            Heat = (17800, "flak_bulwark_breach"),
            Vents = new (float, float)[] { (6400, 0.0f), (7800, 1.2f) },
            Laser = (13200, 28, "scanner_grid_phase"),
            Groups = new (string, float, float, bool, bool)[]
            {
                ("catwalk1", 1700, 2000, true, false),
                ("catwalk2", 3200, 3500, true, true),
                ("fuel1", 5700, 6000, false, true),
                ("fuel2", 7200, 7500, true, false),
                ("fuel3", 9300, 9600, true, true),
                ("scanner1", 12000, 12300, true, false),
                ("scanner2", 13500, 13800, true, true),
                ("scanner3", 15200, 15500, false, true),
                ("gantry1", 17300, 17600, true, false),
                ("gantry2", 18600, 18900, true, true),
                ("gantry3", 19900, 20200, true, false),
                ("hangar1", 21200, 21500, true, false),
                ("hangar2", 22100, 22400, true, true),
                ("hangar3", 23100, 23400, true, false),
            },
            Waves = new[] { "hangar1", "hangar2", "hangar3" },
            Boss = new GuardianStats("AeroCenturion", 480.0f, 0.70f, 0.35f, 480.0f, 2.2f, 1.5f, 1.0f),
            BossPrefix = "aero_guardian_phase",
            Terminals = new float[] { 24800 },
            TerminalObjective = null,
            Exit = 25900,
            Texts = new Dictionary<string, string>
            {
                ["perimeter_ingress"] = "Infiltrate perimeter gantry catwalks",
                ["cryo_fuel_douse"] = "Douse cryogenic hydrogen fuel leak with Oceanus",
                ["titan_clamp_shatter"] = "Shatter magnetic titan-clamp with Titan Slam",
                ["fuel_conduits_secured"] = "Secure fuel gantry defense corridor",
                ["scanner_grid_phase"] = "Phase through radar scanner grid with Mirage",
                ["radar_resonance_disable"] = "Bypass acoustic radar lock with Aura Resonate",
                ["scanner_array_cleared"] = "Clear flight deck scanner defense array",
                ["flak_bulwark_breach"] = "Cross flak artillery corridor under Surya Bulwark",
                ["hangar_overlook_breach"] = "Breach Flight Deck Bay 4 outer defense perimeter",
                ["aero_guardian_phase:1"] = "Neutralize Aero-Centurion plasma repeaters",
                ["aero_guardian_phase:2"] = "Survive Aero-Centurion overdrive missile salvos",
                ["aero_guardian_phase:3"] = "Neutralize Aero-Centurion flight-deck mechanoid",
                ["extract"] = "Board Bay 4 heavy VTOL gunship // COMMENCE CITADEL ASSAULT",
            },
        };
    }

    /// <summary>Mission 9, from <see cref="SpireOuterHullMission"/>.</summary>
    private static LaterSpec Mission9()
    {
        var p = new SpireProgress();
        return new LaterSpec
        {
            Number = 9, Width = 28000,
            Rules = new LaterRules(p.Has, p.CanComplete, p.Complete, p.CanStartFormation, p.Reward, p.ResetArena, () => p.CanExtract, SpireProgress.Objectives, SpireProgress.Formations),
            Intro = ("", "SECTOR 09 // SPIRE OUTER HULL // ELEVATION 2,500M"),
            Completion = "SPIRE OUTER HULL BREACHED // CYBER-NEXUS AIRLOCK UNLOCKED",
            FragmentKey = "SPIRE_OUTER_HULL_FRAGMENT_",
            Fragments = new[] { (3600, "DATA SLATE 01 // EXTERIOR MAINTENANCE LOG: Gantry 42 elevation 2,500m. Gale-force shears require magnetic boot solenoids."), (14200, "DATA SLATE 02 // EXHAUST MANIFOLD OVERHEAT: Cryogenic louvers vent excess reactor heat directly through exterior armor seams."), (19200, "DATA SLATE 03 // SPIRE SENTINEL PROTOCOL: Automated aerial defense mechanoid V-9 authorized to fire overdrive plasma salvos.") },
            Shrines = new (float, string)[] { (400, null), (5000, "gantry_ingress"), (11000, "exhaust_conduits_cleared"), (16500, "battery_deck_cleared"), (20500, "elevator_ascent_breach"), (24500, "spire_sentinel_phase:3") },
            Sectors = new (float, string)[] { (400, "SEC.01 // GANTRY 42 EXTERIOR INSERTION"), (4800, "SEC.02 // CRYOGENIC HEAT EXHAUST CONDUITS"), (10500, "SEC.03 // FLUID-COUPLING FLAK BATTERY DECK"), (15500, "SEC.04 // CARGO ELEVATOR & STRUCTURAL PYLONS"), (20200, "SEC.05 // SUMMIT CATWALK // SPIRE SENTINEL"), (24200, "SEC.06 // CYBER-NEXUS INTAKE AIRLOCK") },
            SectorColour = new Color(0.25f, 0.95f, 1.0f),
            Gates = new[] { ("CryoShaftGate", StreetGate.Kinds.Fire, 4600f, "coolant_shaft_douse"), ("TitanBraceBulkhead", StreetGate.Kinds.Rubble, 8600f, "clamp_brace_shatter"), ("DroneRelaySonicGate", StreetGate.Kinds.Sonic, 18600f, "relay_resonance_disable") },
            Heat = (14600, "flak_barrier_deflect"),
            Vents = new (float, float)[] { (6500, 0.0f), (7800, 1.6f) },
            Laser = (10400, 35, "laser_grid_phase"),
            Groups = new (string, float, float, bool, bool)[]
            {
                ("gantry1", 1600, 1900, true, false),
                ("gantry2", 3100, 3400, true, true),
                ("exhaust1", 5400, 5800, false, true),
                ("exhaust2", 7200, 7500, true, false),
                ("exhaust3", 9200, 9500, true, true),
                ("flak1", 11900, 12200, true, false),
                ("flak2", 13400, 13700, true, true),
                ("flak3", 15100, 15400, false, true),
                ("shaft1", 17300, 17600, true, false),
                ("shaft2", 18500, 18800, true, true),
                ("shaft3", 19800, 20100, true, false),
                ("summit1", 21100, 21400, true, false),
                ("summit2", 22100, 22400, true, true),
                ("summit3", 23100, 23400, true, false),
            },
            Waves = new[] { "summit1", "summit2", "summit3" },
            Boss = new GuardianStats("SpireSentinelBoss", 520.0f, 0.70f, 0.35f, 520.0f, 2.0f, 1.4f, 0.95f),
            BossPrefix = "spire_sentinel_phase",
            Terminals = new float[] { 25200 },
            TerminalObjective = null,
            Exit = 26800,
            Texts = new Dictionary<string, string>
            {
                ["gantry_ingress"] = "Infiltrate exterior gantry catwalks",
                ["coolant_shaft_douse"] = "Douse cryogenic coolant vent with Oceanus",
                ["clamp_brace_shatter"] = "Shatter heavy hull clamp brace with Titan Slam",
                ["exhaust_conduits_cleared"] = "Clear cryogenic exhaust conduit sector",
                ["laser_grid_phase"] = "Phase through flak laser grid with Mirage",
                ["flak_barrier_deflect"] = "Deflect flak barrage corridor under Surya Bulwark",
                ["battery_deck_cleared"] = "Clear flak battery mounting deck",
                ["relay_resonance_disable"] = "Bypass drone acoustic relay with Aura Resonate",
                ["elevator_ascent_breach"] = "Breach summit cargo elevator shaft",
                ["spire_sentinel_phase:1"] = "Engage Spire Sentinel aerial mechanoid",
                ["spire_sentinel_phase:2"] = "Survive Spire Sentinel overdrive plasma barrages",
                ["spire_sentinel_phase:3"] = "Destroy Spire Sentinel aerial mechanoid",
                ["extract"] = "Breach central Cyber-Nexus airlock // ENTER THE CITADEL CORE",
            },
        };
    }

    /// <summary>Mission 10, from <see cref="CyberNexusMission"/>.</summary>
    private static LaterSpec Mission10()
    {
        var p = new NexusProgress();
        return new LaterSpec
        {
            Number = 10, Width = 28000,
            Rules = new LaterRules(p.Has, p.CanComplete, p.Complete, p.CanStartFormation, p.Reward, p.ResetArena, () => p.CanExtract, NexusProgress.Objectives, NexusProgress.Formations),
            Intro = ("", "SECTOR 10 // THE CYBER-NEXUS // CITADEL SPIRE CORE"),
            Completion = "CYBER-NEXUS MAIN CORE NEUTRALIZED // APEX BASTION ASCENT UNLOCKED",
            FragmentKey = "CYBER_NEXUS_FRAGMENT_",
            Fragments = new[] { (3600, "DATA SLATE 01 // QUANTUM MAINFRAME ARCHITECTURE: The Cyber-Nexus processes city-wide biometric tracking and combat drone subroutines."), (14200, "DATA SLATE 02 // SUB-ZERO COOLANT SYSTEM: Liquid helium manifolds keep the central quantum core from thermal meltdown under maximum processing load."), (19200, "DATA SLATE 03 // NEXUS OVERSEER DEFENSE DIRECTIVE: Primary mainframe security guardian authorized to purge unauthorized bio-signatures.") },
            Shrines = new (float, string)[] { (400, null), (5000, "ingress_confirmed"), (11000, "cooling_vaults_secured"), (16500, "optical_conduits_secured"), (20500, "neural_substation_breached"), (24500, "quantum_nodes_overridden") },
            Sectors = new (float, string)[] { (400, "SEC.01 // MAIN INGRESS GANTRY"), (4800, "SEC.02 // LIQUID HELIUM COOLING VAULTS"), (10500, "SEC.03 // OPTICAL DATA STREAM CONDUITS"), (15500, "SEC.04 // NEURAL MATRIX SUB-STATION"), (20200, "SEC.05 // QUANTUM CORE ARENA // NEXUS OVERSEER"), (24200, "SEC.06 // QUANTUM NODES & APEX ASCENT LIFT") },
            SectorColour = new Color(0.25f, 0.95f, 1.0f),
            Gates = new[] { ("HeliumLeakGate", StreetGate.Kinds.Fire, 4600f, "helium_manifold_doused"), ("ServerBracketBulkhead", StreetGate.Kinds.Rubble, 8600f, "server_bracket_shattered"), ("NeuralCipherSonicGate", StreetGate.Kinds.Sonic, 18600f, "cipher_resonance_bypassed") },
            Heat = (14600, "biometric_firewall_absorbed"),
            Vents = new (float, float)[] { (6500, 0.0f), (7800, 1.6f) },
            Laser = (10400, 35, "laser_firewall_phased"),
            Groups = new (string, float, float, bool, bool)[]
            {
                ("ingress1", 1600, 1900, true, false),
                ("ingress2", 3100, 3400, true, true),
                ("coolant1", 5400, 5800, false, true),
                ("coolant2", 7200, 7500, true, false),
                ("coolant3", 9200, 9500, true, true),
                ("data1", 11900, 12200, true, false),
                ("data2", 13400, 13700, true, true),
                ("data3", 15100, 15400, false, true),
                ("neural1", 17300, 17600, true, false),
                ("neural2", 18500, 18800, true, true),
                ("neural3", 19800, 20100, true, false),
                ("core1", 21100, 21400, true, false),
                ("core2", 22100, 22400, true, true),
                ("core3", 23100, 23400, true, false),
            },
            Waves = new[] { "core1", "core2", "core3" },
            Boss = new GuardianStats("NexusOverseerBoss", 560.0f, 0.66f, 0.33f, 560.0f, 2.4f, 1.8f, 1.2f),
            BossPrefix = "nexus_overseer_phase",
            Terminals = new float[] { 24800, 25400, 26000 },
            TerminalObjective = "quantum_nodes_overridden",
            Exit = 26800,
            Texts = new Dictionary<string, string>
            {
                ["ingress_confirmed"] = "Infiltrate Main Ingress Gantry",
                ["helium_manifold_doused"] = "Douse liquid helium vent with Oceanus",
                ["server_bracket_shattered"] = "Shatter reinforced server bracket with Titan Slam",
                ["cooling_vaults_secured"] = "Secure Liquid Helium Cooling Vaults",
                ["laser_firewall_phased"] = "Phase through optical firewall with Mirage",
                ["biometric_firewall_absorbed"] = "Absorb biometric scanner firewall with Surya Bulwark",
                ["optical_conduits_secured"] = "Clear Optical Data Stream Conduits",
                ["cipher_resonance_bypassed"] = "Bypass neural cipher with Aura Resonate",
                ["neural_substation_breached"] = "Breach Neural Matrix Sub-station",
                ["nexus_overseer_phase:1"] = "Engage Nexus Overseer in Quantum Core",
                ["nexus_overseer_phase:2"] = "Survive Nexus Overseer overdrive pulse barrages",
                ["nexus_overseer_phase:3"] = "Destroy Nexus Overseer mechanoid",
                ["quantum_nodes_overridden"] = "Override all 3 Quantum Processing Nodes (Alpha, Beta, Gamma)",
                ["extract"] = "Board central express ascent lift // ASCEND TO THE APEX BASTION",
            },
        };
    }

    /// <summary>Mission 11, from <see cref="ApexBastionMission"/>.</summary>
    private static LaterSpec Mission11()
    {
        var p = new ApexBastionProgress();
        return new LaterSpec
        {
            Number = 11, Width = 28500,
            Rules = new LaterRules(p.Has, p.CanComplete, p.Complete, p.CanStartFormation, p.Reward, p.ResetArena, () => p.CanExtract, ApexBastionProgress.Objectives, ApexBastionProgress.Formations),
            Intro = ("", "SECTOR 11 // THE APEX BASTION // STRATOSPHERIC SUMMIT 4,000M"),
            Completion = "APEX BASTION DEFENSES SHATTERED // CITADEL THRONE ROOM BREACHED",
            FragmentKey = "APEX_BASTION_FRAGMENT_",
            Fragments = new[] { (3800, "DATA SLATE 01 // PRAETORIAN DOCTRINE: The Citadel's elite guard mechanoids are programmed to fight to complete destruction."), (13500, "DATA SLATE 02 // SUMMIT POWER MATRIX: The Void Commander channels stratospheric lightning directly into the upper throne room spire."), (19800, "DATA SLATE 03 // BASTION PRAETOR DIRECTIVE: Supreme mechanoid guardian granted autonomous tactical command over all Citadel flak batteries.") },
            Shrines = new (float, string)[] { (400, null), (5500, "staging_secured"), (10500, "flak_battery_neutralized"), (16000, "lower_redoubt_cleared"), (21000, "elevator_shaft_scaled"), (26000, "citadel_blast_doors_breached") },
            Sectors = new (float, string)[] { (400, "SEC.01 // STRATOSPHERIC SUMMIT GANTRY"), (4900, "SEC.02 // FLAK BATTERY TRENCHES & COOLANT CONDUITS"), (10600, "SEC.03 // LOWER REDOUBT & LASER DEFENSE CORRIDOR"), (15600, "SEC.04 // PRAETORIAN HYDRAULIC ELEVATOR SHAFT"), (20400, "SEC.05 // GRAND BASTION REDOUBT // BASTION PRAETOR"), (24600, "SEC.06 // THRONE ROOM EMBANKMENT & CITADEL BREACH") },
            SectorColour = new Color(0.25f, 0.95f, 1.0f),
            Gates = new[] { ("FlakCoolantGate", StreetGate.Kinds.Fire, 4800f, "flak_coolant_doused"), ("MooringClampGate", StreetGate.Kinds.Rubble, 8800f, "titan_clamp_shattered"), ("AcousticLockGate", StreetGate.Kinds.Sonic, 18800f, "acoustic_lock_resonated") },
            Heat = (14800, "thermal_vent_absorbed"),
            Vents = new (float, float)[] { (6600, 0.0f), (7900, 1.5f) },
            Laser = (10400, 35, "laser_curtain_phased"),
            Groups = new (string, float, float, bool, bool)[]
            {
                ("summit1", 1600, 1900, true, false),
                ("summit2", 3100, 3400, true, true),
                ("flak1", 5400, 5800, false, true),
                ("flak2", 7200, 7500, true, false),
                ("flak3", 9200, 9500, true, true),
                ("redoubt1", 11900, 12200, true, false),
                ("redoubt2", 13400, 13700, true, true),
                ("redoubt3", 15100, 15400, false, true),
                ("praetorian1", 17300, 17600, true, false),
                ("praetorian2", 18800, 19200, true, true),
                ("arena1", 21100, 21400, true, false),
                ("arena2", 22100, 22400, true, true),
                ("arena3", 23100, 23400, true, false),
                ("breach1", 25500, 25800, true, true),
            },
            Waves = new[] { "arena1", "arena2", "arena3" },
            Boss = new GuardianStats("BastionPraetorBoss", 620.0f, 0.70f, 0.35f, 580.0f, 2.5f, 1.8f, 1.2f),
            BossPrefix = "bastion_praetor_phase",
            Terminals = new float[] { 26500 },
            TerminalObjective = "citadel_blast_doors_breached",
            Exit = 27800,
            Texts = new Dictionary<string, string>
            {
                ["staging_secured"] = "Secure Stratospheric Summit Gantry",
                ["flak_coolant_doused"] = "Douse flak battery coolant pipe with Oceanus",
                ["titan_clamp_shattered"] = "Shatter magnetic mooring clamp with Titan Slam",
                ["flak_battery_neutralized"] = "Neutralize perimeter flak batteries",
                ["laser_curtain_phased"] = "Phase through redoubt laser curtain with Mirage",
                ["thermal_vent_absorbed"] = "Absorb plasma thermal vents with Surya Bulwark",
                ["lower_redoubt_cleared"] = "Clear Lower Fortress Redoubt",
                ["acoustic_lock_resonated"] = "Resonate acoustic security lock with Aura",
                ["elevator_shaft_scaled"] = "Scale hydraulic elevator shaft to Grand Redoubt",
                ["bastion_praetor_phase:1"] = "Engage Bastion Praetor war mechanoid",
                ["bastion_praetor_phase:2"] = "Survive Praetor twin-linked plasma flak bursts",
                ["bastion_praetor_phase:3"] = "Destroy Bastion Praetor war mechanoid",
                ["citadel_blast_doors_breached"] = "Breach Grand Citadel Throne Room blast doors",
                ["extract"] = "Enter Citadel Throne Room // PREPARE FOR JUDGMENT DAY",
            },
        };
    }

    /// <summary>Mission 12, from <see cref="JudgmentDayMission"/>.</summary>
    private static LaterSpec Mission12()
    {
        var p = new JudgmentDayProgress();
        return new LaterSpec
        {
            Number = 12, Width = 28500,
            Rules = new LaterRules(p.Has, p.CanComplete, p.Complete, p.CanStartFormation, p.Reward, p.ResetArena, () => p.CanExtract, JudgmentDayProgress.Objectives, JudgmentDayProgress.Formations),
            Intro = ("", "AXIOM-7: CITADEL SUMMIT REACHED // ENGAGE THE VOID COMMANDER // LIBERATE THE MACHINE EMPIRE"),
            Completion = "MISSION 12 COMPLETE // SINGULARITY CONTAINED // LIBERATION ACHIEVED",
            FragmentKey = "JUDGMENT_DAY_FRAGMENT_",
            Fragments = new[] { (3800, "DATA SLATE 01 // SINGULARITY GENESIS: The dark matter reactor was engineered to consume planetary energy reserves to sustain the imperial elite."), (13500, "DATA SLATE 02 // IMPERIAL DECREE: All civilian identity registries slated for permanent eradication upon Singularity Core reaching 100% capacity."), (19800, "DATA SLATE 03 // THE DAWN OF AXIOM: Six operatives stood together when millions fell. Their names will be remembered across eternity.") },
            Shrines = new (float, string)[] { (400, null), (5500, "ingress_secured"), (10500, "siphon_grid_neutralized"), (16000, "barrier_corridor_cleared"), (21000, "cathedral_vault_scaled"), (26000, "core_containment_initiated") },
            Sectors = new (float, string)[] { (400, "SEC.01 // SINGULARITY INGRESS GANTRY"), (4900, "SEC.02 // POWER SIPHON TRENCH & DARK-MATTER SHUNTS"), (10600, "SEC.03 // VOID BARRIER & GRAVITATIONAL CORRIDOR"), (15600, "SEC.04 // CATHEDRAL VAULTED ASCENT & HARMONIC LOCKS"), (20400, "SEC.05 // GRAND THRONE DAIS // THE VOID COMMANDER"), (24600, "SEC.06 // SINGULARITY CORE OVERLOAD & LIBERATION") },
            SectorColour = new Color(0.25f, 0.95f, 1.0f),
            Gates = new[] { ("PowerSiphonCoolantGate", StreetGate.Kinds.Fire, 4800f, "siphon_coolant_doused"), ("SiphonMooringClampGate", StreetGate.Kinds.Rubble, 8800f, "siphon_clamp_shattered"), ("HarmonicAcousticLockGate", StreetGate.Kinds.Sonic, 18800f, "harmonic_lock_resonated") },
            Heat = (14800, "cosmic_vent_absorbed"),
            Vents = new (float, float)[] { (6600, 0.0f), (7900, 1.5f) },
            Laser = (11800, 35, "laser_curtain_phased"),
            Groups = new (string, float, float, bool, bool)[]
            {
                ("ingress1", 1400, 1700, true, false),
                ("ingress2", 2600, 2900, true, true),
                ("siphon1", 5000, 5300, false, true),
                ("siphon2", 6200, 6500, true, false),
                ("siphon3", 7800, 8100, true, true),
                ("barrier1", 10200, 10500, true, false),
                ("barrier2", 11600, 11900, true, true),
                ("barrier3", 15200, 15500, false, true),
                ("vault1", 16200, 16500, true, false),
                ("vault2", 18400, 18700, true, true),
                ("boss1", 21800, 22100, true, false),
                ("boss2", 22800, 23100, true, true),
                ("boss3", 23800, 24100, true, false),
                ("citadel_remnant1", 26400, 26700, true, true),
            },
            Waves = new[] { "boss1", "boss2", "boss3" },
            Boss = new GuardianStats("VoidCommanderBoss", 750.0f, 0.70f, 0.35f, 640.0f, 2.4f, 1.7f, 1.1f),
            BossPrefix = "void_commander_phase",
            Terminals = new float[] { 27200 },
            TerminalObjective = "core_containment_initiated",
            Exit = 28000,
            Texts = new Dictionary<string, string>
            {
                ["ingress_secured"] = "Secure Singularity Ingress Gantry",
                ["siphon_coolant_doused"] = "Douse power siphon coolant manifold with Oceanus",
                ["siphon_clamp_shattered"] = "Shatter dark-matter siphon clamp with Titan Slam",
                ["siphon_grid_neutralized"] = "Neutralize geothermal power siphon grid",
                ["laser_curtain_phased"] = "Phase through void barrier laser curtain with Mirage",
                ["cosmic_vent_absorbed"] = "Absorb cosmic radiation vent with Surya Bulwark",
                ["barrier_corridor_cleared"] = "Clear Void Barrier Corridor",
                ["harmonic_lock_resonated"] = "Resonate harmonic acoustic lock with Aura",
                ["cathedral_vault_scaled"] = "Scale cathedral vaulted elevator to Grand Throne Dais",
                ["void_commander_phase:1"] = "Engage The Void Commander",
                ["void_commander_phase:2"] = "Survive Void Commander blink teleportation and crescent slashes",
                ["void_commander_phase:3"] = "Defeat The Void Commander in Singularity Overdrive",
                ["core_containment_initiated"] = "Initiate Singularity Core containment override",
                ["extract"] = "Enter Liberation Threshold // CAMPAIGN COMPLETE",
            },
        };
    }
}
