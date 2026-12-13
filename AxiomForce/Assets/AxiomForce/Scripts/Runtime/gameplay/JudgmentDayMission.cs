#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 12: Judgment Day - Campaign Finale with VOID-COMMANDER.</summary>
    public sealed class JudgmentDayMission : StandardLaterMission<JudgmentDayProgress, VoidCommanderBoss2D>
    {
        protected override int MissionNumber => 12;
        protected override RectInt WorldBounds => new RectInt(0, -1800, 28500, 2600);
        protected override SkylinePalette SkylinePalette => SkylinePalette.Citadel;
        protected override Color PlatformTint => new Color(0.14f, 0.08f, 0.24f);
        protected override string TitleCardTitle(string narrativeTitle) => "JUDGMENT DAY";
        protected override string IntroLine() => "SECTOR 12 // JUDGMENT DAY // CITADEL THRONE ROOM";
        protected override string CompletionLine => "VOID-COMMANDER SHATTERED // WARDLINE 2157 LIBERATION COMPLETE";

        protected override string BossName => "VoidCommander";
        protected override Vector2 BossSpawnPosition => new Vector2(23000f, 450f);
        protected override float ArenaExitX => 24700f;
        protected override float ArenaEntryX => 21000f;
        protected override string BossPhasePrefix => "void_commander_phase";
        protected override string[] BossFormations => new[] { "boss1", "boss2", "boss3" };

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("ThroneIngress", new Vector2(500f, 600f)), ("SiphonGrid", new Vector2(5500f, 600f)),
            ("BarrierCorridor", new Vector2(11500f, 600f)), ("CathedralVault", new Vector2(17000f, 600f)),
            ("VoidCommanderArena", new Vector2(21000f, 600f)), ("LiberationBeacon", new Vector2(26200f, 600f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(3600f, 440f), new Vector2(14200f, 440f), new Vector2(19800f, 440f)
        };

        protected override void BuildGeometry()
        {
            AddPlatform(-100f, -1800f, 100f, 2800f, PalaceSurface.Wall);
            AddPlatform(0f, 600f, 28500f, 900f, PalaceSurface.Concrete, false, "CitadelSummitFoundation");
            AddPlatform(28500f, -1800f, 100f, 2800f, PalaceSurface.Wall);

            // Wall-jump columns and one-way catwalks, as in the original mission; 160 px stays clear beneath the columns.
            foreach (float wx in new[] { 1600f, 1850f, 6500f, 8800f, 12500f, 15000f, 20000f, 24500f })
                AddPlatform(wx, 240f, 24f, 200f, PalaceSurface.Wall, false);
            AddPlatform(800f, 440f, 450f, 22f, PalaceSurface.Steel, true);
            AddPlatform(1400f, 360f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(2000f, 440f, 450f, 22f, PalaceSurface.Steel, true);
            AddPlatform(2700f, 360f, 480f, 22f, PalaceSurface.Steel, true);
            AddPlatform(3400f, 440f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(4600f, 430f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(5300f, 360f, 440f, 22f, PalaceSurface.Steel, true);
            AddPlatform(6100f, 440f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(7000f, 360f, 480f, 22f, PalaceSurface.Steel, true);
            AddPlatform(8000f, 430f, 460f, 22f, PalaceSurface.Steel, true);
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

            AddObjectiveGate("PowerSiphonCoolantGate", GateKind.FireVent, new Vector2(4800f, 600f), "siphon_coolant_doused");
            AddObjectiveGate("SiphonMooringClampGate", GateKind.RubbleWall, new Vector2(8800f, 600f), "siphon_clamp_shattered");
            AddObjectiveGate("CosmicRadiationVentGate", GateKind.HeatVent, new Vector2(14800f, 600f), "cosmic_vent_absorbed");
            AddObjectiveGate("HarmonicAcousticLockGate", GateKind.SonicLock, new Vector2(18800f, 600f), "harmonic_lock_resonated");
        }

        protected override void BuildObjectives()
        {
            // Coolant vents at the original mission's positions (the original builds these in BuildObjectives).
            AddCoolantVent("SiphonCoolantVent1", new Vector2(6600f, 600f), 0.0f);
            AddCoolantVent("SiphonCoolantVent2", new Vector2(7900f, 600f), 1.5f);
            var laser = AddLaserField(new Vector2(11800f, 360f), 240f, 28f);
            laser.name = "VoidBarrierLaserGrid";
            TrackPhaseBoundary(laser, "laser_curtain_phased");

            var termGo = new GameObject("CoreContainmentTerminal");
            termGo.transform.SetParent(Actors, false);
            CoreTerminal = termGo.AddComponent<PalaceObjective>();
            CoreTerminal.Kind = "Memory";
            CoreTerminal.SetSpawnPosition(new Vector2(27200f, 600f));

            var exitGo = new GameObject("ExtractionGate");
            exitGo.transform.SetParent(Actors, false);
            ExitTrigger = exitGo.AddComponent<PalaceObjective>();
            ExitTrigger.Kind = "Exit";
            ExitTrigger.SetSpawnPosition(new Vector2(28000f, 600f));
        }

        protected override void SpawnEnemies()
        {
            // Sector 1: Singularity Ingress Gantry encounters
            AddEncounter("ingress1", new Rect(1200f, 200f, 1000f, 500f), new[] { (new Vector2(1400f, 554f), true), (new Vector2(1700f, 554f), false) });
            AddEncounter("ingress2", new Rect(2400f, 200f, 1000f, 500f), new[] { (new Vector2(2600f, 554f), true), (new Vector2(2900f, 554f), true) });
            // Sector 2: Power Siphon Trench encounters
            AddEncounter("siphon1", new Rect(4800f, 200f, 1000f, 500f), new[] { (new Vector2(5000f, 554f), false), (new Vector2(5300f, 554f), true) });
            AddEncounter("siphon2", new Rect(6000f, 200f, 1000f, 500f), new[] { (new Vector2(6200f, 554f), true), (new Vector2(6500f, 554f), false) });
            AddEncounter("siphon3", new Rect(7600f, 200f, 1000f, 500f), new[] { (new Vector2(7800f, 554f), true), (new Vector2(8100f, 554f), true) });
            // Sector 3: Void Barrier & Gravitational Corridor encounters
            AddEncounter("barrier1", new Rect(10000f, 200f, 1000f, 500f), new[] { (new Vector2(10200f, 554f), true), (new Vector2(10500f, 554f), false) });
            AddEncounter("barrier2", new Rect(11400f, 200f, 1000f, 500f), new[] { (new Vector2(11600f, 554f), true), (new Vector2(11900f, 554f), true) });
            // These defenders unlock after the heat crossing, so they occupy its safe exit rather than the earlier corridor.
            AddEncounter("barrier3", new Rect(14950f, 200f, 850f, 500f), new[] { (new Vector2(15200f, 554f), false), (new Vector2(15500f, 554f), true) });
            // Sector 4: Cathedral Vaulted Ascent encounters
            AddEncounter("vault1", new Rect(16000f, 200f, 1000f, 500f), new[] { (new Vector2(16200f, 554f), true), (new Vector2(16500f, 554f), false) });
            AddEncounter("vault2", new Rect(18200f, 200f, 1000f, 500f), new[] { (new Vector2(18400f, 554f), true), (new Vector2(18700f, 554f), true) });
            // Sector 5: Grand Throne Dais boss support waves
            AddEncounter("boss1", new Rect(21600f, 200f, 1000f, 500f), new[] { (new Vector2(21800f, 554f), true), (new Vector2(22100f, 554f), false) });
            AddEncounter("boss2", new Rect(22600f, 200f, 1000f, 500f), new[] { (new Vector2(22800f, 554f), true), (new Vector2(23100f, 554f), true) });
            AddEncounter("boss3", new Rect(23600f, 200f, 1000f, 500f), new[] { (new Vector2(23800f, 554f), true), (new Vector2(24100f, 554f), false) });
            // Sector 6: Singularity Core Remnant encounter
            AddEncounter("citadel_remnant1", new Rect(26200f, 200f, 1000f, 500f), new[] { (new Vector2(26400f, 554f), true), (new Vector2(26700f, 554f), true) });
        }

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) => !GameplaySuspended && (shrine.name switch
        {
            "ThroneIngress" => true,
            "SiphonGrid" => Progress.Has("ingress_secured"),
            "BarrierCorridor" => Progress.Has("siphon_grid_neutralized"),
            "CathedralVault" => Progress.Has("barrier_corridor_cleared"),
            "VoidCommanderArena" => Progress.Has("cathedral_vault_scaled"),
            "LiberationBeacon" => Progress.Has("void_commander_phase:3"),
            _ => false
        });

        /// <summary>The objective box's line for the step the mission is on.</summary>
        protected override string ComputeObjective() => Progress.Current switch
        {
            "ingress_secured" => "Secure Singularity Ingress Gantry",
            "siphon_coolant_doused" => "Douse power siphon coolant manifold with Oceanus",
            "siphon_clamp_shattered" => "Shatter dark-matter siphon clamp with Titan Slam",
            "siphon_grid_neutralized" => "Neutralize geothermal power siphon grid",
            "laser_curtain_phased" => "Phase through void barrier laser curtain with Mirage",
            "cosmic_vent_absorbed" => "Absorb cosmic radiation vent with Surya Bulwark",
            "barrier_corridor_cleared" => "Clear Void Barrier Corridor",
            "harmonic_lock_resonated" => "Resonate harmonic acoustic lock with Aura",
            "cathedral_vault_scaled" => "Scale cathedral vaulted elevator to Grand Throne Dais",
            "void_commander_phase:1" => "Engage The Void Commander",
            "void_commander_phase:2" => "Survive Void Commander blink teleportation and crescent slashes",
            "void_commander_phase:3" => "Defeat The Void Commander in Singularity Overdrive",
            "core_containment_initiated" => "Initiate Singularity Core containment override",
            "extract" => "Enter Liberation Threshold // CAMPAIGN COMPLETE",
            _ => "Mission complete"
        };
    }
}
