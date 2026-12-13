#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 11: The Apex Bastion with BASTION-PRAETOR.</summary>
    public sealed class ApexBastionMission : StandardLaterMission<ApexBastionProgress, BastionPraetorBoss2D>
    {
        protected override int MissionNumber => 11;
        protected override RectInt WorldBounds => new RectInt(0, -1600, 28500, 2400);
        protected override SkylinePalette SkylinePalette => SkylinePalette.Citadel;
        protected override Color PlatformTint => new Color(0.18f, 0.22f, 0.32f);
        protected override string TitleCardTitle(string narrativeTitle) => "THE APEX BASTION";
        protected override string IntroLine() => "SECTOR 11 // THE APEX BASTION // STRATOSPHERIC SUMMIT 4,000M";
        protected override string CompletionLine => "APEX BASTION DEFENSES SHATTERED // CITADEL THRONE ROOM BREACHED";

        protected override string BossName => "BastionPraetor";
        protected override Vector2 BossSpawnPosition => new Vector2(23000f, 450f);
        protected override float ArenaExitX => 24700f;
        protected override float ArenaEntryX => 21000f;
        protected override string BossPhasePrefix => "bastion_praetor_phase";
        protected override string[] BossFormations => new[] { "arena1", "arena2", "arena3" };

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("BastionStaging", new Vector2(500f, 600f)), ("FlakBattery", new Vector2(5500f, 600f)),
            ("LowerRedoubt", new Vector2(11500f, 600f)), ("ElevatorShaft", new Vector2(17000f, 600f)),
            ("BastionPraetorArena", new Vector2(21000f, 600f)), ("ThroneThreshold", new Vector2(26200f, 600f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(3600f, 440f), new Vector2(14200f, 440f), new Vector2(19800f, 440f)
        };

        protected override void BuildGeometry()
        {
            AddPlatform(-100f, -1600f, 100f, 2600f, PalaceSurface.Wall);
            AddPlatform(0f, 600f, 28500f, 900f, PalaceSurface.Concrete, false, "BastionFoundation");
            AddPlatform(28500f, -1600f, 100f, 2600f, PalaceSurface.Wall);

            // Wall-jump columns and one-way catwalks, as in the original mission; 160 px stays clear beneath the columns.
            foreach (float wx in new[] { 1600f, 1850f, 6500f, 8800f, 12500f, 15000f, 20000f, 24500f })
                AddPlatform(wx, 240f, 24f, 200f, PalaceSurface.Wall, false);
            AddPlatform(800f, 440f, 450f, 22f, PalaceSurface.Steel, true);
            AddPlatform(2000f, 410f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(2700f, 440f, 400f, 22f, PalaceSurface.Steel, true);
            AddPlatform(3500f, 440f, 480f, 22f, PalaceSurface.Steel, true);
            AddPlatform(5800f, 430f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(7000f, 410f, 450f, 22f, PalaceSurface.Steel, true);
            AddPlatform(8200f, 430f, 480f, 22f, PalaceSurface.Steel, true);
            AddPlatform(11200f, 430f, 450f, 22f, PalaceSurface.Steel, true);
            AddPlatform(12600f, 360f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(14000f, 440f, 480f, 22f, PalaceSurface.Steel, true);
            AddPlatform(16800f, 440f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(17900f, 360f, 480f, 22f, PalaceSurface.Steel, true);
            AddPlatform(19000f, 440f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(20800f, 420f, 480f, 22f, PalaceSurface.Steel, true);
            AddPlatform(21600f, 340f, 520f, 22f, PalaceSurface.Steel, true);
            AddPlatform(22600f, 420f, 500f, 22f, PalaceSurface.Steel, true);
            AddPlatform(25000f, 440f, 500f, 22f, PalaceSurface.Steel, true);
            AddPlatform(26000f, 360f, 560f, 22f, PalaceSurface.Steel, true);

            AddObjectiveGate("FlakCoolantGate", GateKind.FireVent, new Vector2(4800f, 600f), "flak_coolant_doused");
            AddObjectiveGate("MooringClampGate", GateKind.RubbleWall, new Vector2(8800f, 600f), "titan_clamp_shattered");
            AddObjectiveGate("PlasmaRadiationGate", GateKind.HeatVent, new Vector2(14800f, 600f), "thermal_vent_absorbed");
            AddObjectiveGate("AcousticLockGate", GateKind.SonicLock, new Vector2(18800f, 600f), "acoustic_lock_resonated");
        }

        protected override void BuildObjectives()
        {
            // Coolant vents at the original mission's positions (the original builds these in BuildObjectives).
            AddCoolantVent("FlakCoolantVent1", new Vector2(6600f, 600f), 0.0f);
            AddCoolantVent("FlakCoolantVent2", new Vector2(7900f, 600f), 1.5f);
            var laser = AddLaserField(new Vector2(10400f, 360f), 240f, 28f);
            laser.name = "RedoubtLaserGrid";
            TrackPhaseBoundary(laser, "laser_curtain_phased");

            var termGo = new GameObject("CitadelBreachTerminal");
            termGo.transform.SetParent(Actors, false);
            CoreTerminal = termGo.AddComponent<PalaceObjective>();
            CoreTerminal.Kind = "Memory";
            CoreTerminal.SetSpawnPosition(new Vector2(26500f, 600f));

            var exitGo = new GameObject("ThroneRoomAscentTrigger");
            exitGo.transform.SetParent(Actors, false);
            ExitTrigger = exitGo.AddComponent<PalaceObjective>();
            ExitTrigger.Kind = "Exit";
            ExitTrigger.SetSpawnPosition(new Vector2(27800f, 600f));
        }

        protected override void SpawnEnemies()
        {
            // Sector 1: Stratospheric Summit Gantry encounters
            AddEncounter("summit1", new Rect(1200f, 200f, 1200f, 500f), new[] { (new Vector2(1600f, 554f), true), (new Vector2(1900f, 554f), false) });
            AddEncounter("summit2", new Rect(2800f, 200f, 1200f, 500f), new[] { (new Vector2(3100f, 554f), true), (new Vector2(3400f, 554f), true) });
            // Sector 2: Flak Battery Trenches encounters
            AddEncounter("flak1", new Rect(5000f, 200f, 1000f, 500f), new[] { (new Vector2(5400f, 554f), false), (new Vector2(5800f, 554f), true) });
            AddEncounter("flak2", new Rect(6800f, 200f, 1000f, 500f), new[] { (new Vector2(7200f, 554f), true), (new Vector2(7500f, 554f), false) });
            AddEncounter("flak3", new Rect(8800f, 200f, 1000f, 500f), new[] { (new Vector2(9200f, 554f), true), (new Vector2(9500f, 554f), true) });
            // Sector 3: Lower Redoubt & Laser Defense Corridor encounters
            AddEncounter("redoubt1", new Rect(11500f, 200f, 1000f, 500f), new[] { (new Vector2(11900f, 554f), true), (new Vector2(12200f, 554f), false) });
            AddEncounter("redoubt2", new Rect(13000f, 200f, 1000f, 500f), new[] { (new Vector2(13400f, 554f), true), (new Vector2(13700f, 554f), true) });
            AddEncounter("redoubt3", new Rect(14800f, 200f, 1000f, 500f), new[] { (new Vector2(15100f, 554f), false), (new Vector2(15400f, 554f), true) });
            // Sector 4: Praetorian Hydraulic Elevator Shaft encounters
            AddEncounter("praetorian1", new Rect(16900f, 200f, 1000f, 500f), new[] { (new Vector2(17300f, 554f), true), (new Vector2(17600f, 554f), false) });
            AddEncounter("praetorian2", new Rect(18500f, 200f, 1000f, 500f), new[] { (new Vector2(18800f, 554f), true), (new Vector2(19200f, 554f), true) });
            // Sector 5: Grand Bastion Redoubt boss support waves
            AddEncounter("arena1", new Rect(20800f, 200f, 1000f, 500f), new[] { (new Vector2(21100f, 554f), true), (new Vector2(21400f, 554f), false) });
            AddEncounter("arena2", new Rect(21800f, 200f, 1000f, 500f), new[] { (new Vector2(22100f, 554f), true), (new Vector2(22400f, 554f), true) });
            AddEncounter("arena3", new Rect(22800f, 200f, 1000f, 500f), new[] { (new Vector2(23100f, 554f), true), (new Vector2(23400f, 554f), false) });
            // Sector 6: Throne Room Embankment breach encounter
            AddEncounter("breach1", new Rect(25200f, 200f, 1000f, 500f), new[] { (new Vector2(25500f, 554f), true), (new Vector2(25800f, 554f), true) });
        }

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) => !GameplaySuspended && (shrine.name switch
        {
            "BastionStaging" => true,
            "FlakBattery" => Progress.Has("staging_secured"),
            "LowerRedoubt" => Progress.Has("flak_battery_neutralized"),
            "ElevatorShaft" => Progress.Has("lower_redoubt_cleared"),
            "BastionPraetorArena" => Progress.Has("elevator_shaft_scaled"),
            "ThroneThreshold" => Progress.Has("bastion_praetor_phase:3"),
            _ => false
        });

        /// <summary>The objective box's line for the step the mission is on.</summary>
        protected override string ComputeObjective() => Progress.Current switch
        {
            "staging_secured" => "Secure Stratospheric Summit Gantry",
            "flak_coolant_doused" => "Douse flak battery coolant pipe with Oceanus",
            "titan_clamp_shattered" => "Shatter magnetic mooring clamp with Titan Slam",
            "flak_battery_neutralized" => "Neutralize perimeter flak batteries",
            "laser_curtain_phased" => "Phase through redoubt laser curtain with Mirage",
            "thermal_vent_absorbed" => "Absorb plasma thermal vents with Surya Bulwark",
            "lower_redoubt_cleared" => "Clear Lower Fortress Redoubt",
            "acoustic_lock_resonated" => "Resonate acoustic security lock with Aura",
            "elevator_shaft_scaled" => "Scale hydraulic elevator shaft to Grand Redoubt",
            "bastion_praetor_phase:1" => "Engage Bastion Praetor war mechanoid",
            "bastion_praetor_phase:2" => "Survive Praetor twin-linked plasma flak bursts",
            "bastion_praetor_phase:3" => "Destroy Bastion Praetor war mechanoid",
            "citadel_blast_doors_breached" => "Breach Grand Citadel Throne Room blast doors",
            "extract" => "Enter Citadel Throne Room // PREPARE FOR JUDGMENT DAY",
            _ => "Mission complete"
        };
    }
}
