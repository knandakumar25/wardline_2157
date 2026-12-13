#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 9: Spire Outer Hull with SPIRE-SENTINEL.</summary>
    public sealed class SpireOuterHullMission : StandardLaterMission<SpireProgress, SpireSentinelBoss2D>
    {
        protected override int MissionNumber => 9;
        protected override RectInt WorldBounds => new RectInt(0, -1600, 28000, 2400);
        protected override SkylinePalette SkylinePalette => SkylinePalette.Citadel;
        protected override Color PlatformTint => new Color(0.2f, 0.4f, 0.55f);
        protected override string TitleCardTitle(string narrativeTitle) => "SPIRE OUTER HULL";
        protected override string IntroLine() => "SECTOR 09 // SPIRE OUTER HULL // ELEVATION 2,500M";
        protected override string CompletionLine => "SPIRE OUTER HULL BREACHED // CYBER-NEXUS AIRLOCK UNLOCKED";

        protected override string BossName => "SpireSentinel";
        protected override Vector2 BossSpawnPosition => new Vector2(22800f, 450f);
        protected override float ArenaEntryX => 21000f;
        protected override string BossPhasePrefix => "spire_sentinel_phase";
        protected override string[] BossFormations => new[] { "summit1", "summit2", "summit3" };

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("GantryIngress", new Vector2(500f, 600f)), ("CoolantShaft", new Vector2(5500f, 600f)),
            ("DroneRelay", new Vector2(11500f, 600f)), ("ThermalExhaust", new Vector2(17000f, 600f)),
            ("SpireSentinelArena", new Vector2(21000f, 600f)), ("NexusAirlock", new Vector2(25800f, 600f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(3600f, 440f), new Vector2(14200f, 440f), new Vector2(19800f, 440f)
        };

        protected override void BuildGeometry()
        {
            AddPlatform(-100f, -1600f, 100f, 2600f, PalaceSurface.Wall);
            AddPlatform(0f, 600f, 27500f, 900f, PalaceSurface.Concrete, false, "SpireFoundation");
            AddPlatform(27500f, -1600f, 100f, 2600f, PalaceSurface.Wall);

            // Wall-jump columns and one-way catwalks, as in the original mission; 160 px stays clear beneath the columns.
            foreach (float wx in new[] { 1700f, 1880f, 6300f, 8500f, 12300f, 14900f, 19500f, 23900f })
                AddPlatform(wx, 240f, 24f, 200f, PalaceSurface.Wall, false);
            AddPlatform(800f, 440f, 440f, 22f, PalaceSurface.Steel, true);
            AddPlatform(2000f, 410f, 450f, 22f, PalaceSurface.Steel, true);
            AddPlatform(2700f, 440f, 380f, 22f, PalaceSurface.Steel, true);
            AddPlatform(3500f, 440f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(5900f, 430f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(7100f, 410f, 440f, 22f, PalaceSurface.Steel, true);
            AddPlatform(8300f, 430f, 480f, 22f, PalaceSurface.Steel, true);
            AddPlatform(11400f, 430f, 440f, 22f, PalaceSurface.Steel, true);
            AddPlatform(12700f, 360f, 450f, 22f, PalaceSurface.Steel, true);
            AddPlatform(14100f, 440f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(16900f, 440f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(18000f, 360f, 480f, 22f, PalaceSurface.Steel, true);
            AddPlatform(19100f, 440f, 450f, 22f, PalaceSurface.Steel, true);
            AddPlatform(20800f, 420f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(21500f, 340f, 500f, 22f, PalaceSurface.Steel, true);
            AddPlatform(22400f, 420f, 480f, 22f, PalaceSurface.Steel, true);
            AddPlatform(24700f, 440f, 480f, 22f, PalaceSurface.Steel, true);
            AddPlatform(25500f, 360f, 540f, 22f, PalaceSurface.Steel, true);

            AddObjectiveGate("CryoShaftGate", GateKind.FireVent, new Vector2(4600f, 600f), "coolant_shaft_douse");
            AddObjectiveGate("TitanBraceBulkhead", GateKind.RubbleWall, new Vector2(8600f, 600f), "clamp_brace_shatter");
            AddObjectiveGate("FlakBulwarkGate", GateKind.HeatVent, new Vector2(14600f, 600f), "flak_barrier_deflect");
            AddObjectiveGate("DroneRelaySonicGate", GateKind.SonicLock, new Vector2(18600f, 600f), "relay_resonance_disable");
        }

        protected override void BuildObjectives()
        {
            // Coolant vents at the original mission's positions (the original builds these in BuildObjectives).
            AddCoolantVent("CryoVent1", new Vector2(6500f, 600f), 0.0f);
            AddCoolantVent("CryoVent2", new Vector2(7800f, 600f), 1.6f);
            var laser = AddLaserField(new Vector2(10400f, 360f), 240f, 28f);
            laser.name = "FlakPerimeterLaser";
            TrackPhaseBoundary(laser, "laser_grid_phase");

            var termGo = new GameObject("AirlockTerminal");
            termGo.transform.SetParent(Actors, false);
            CoreTerminal = termGo.AddComponent<PalaceObjective>();
            CoreTerminal.Kind = "Memory";
            CoreTerminal.SetSpawnPosition(new Vector2(25200f, 600f));

            var exitGo = new GameObject("AirlockBreachTrigger");
            exitGo.transform.SetParent(Actors, false);
            ExitTrigger = exitGo.AddComponent<PalaceObjective>();
            ExitTrigger.Kind = "Exit";
            ExitTrigger.SetSpawnPosition(new Vector2(26800f, 600f));
        }

        protected override void SpawnEnemies()
        {
            // Sector 1: Gantry Ingress encounters
            AddEncounter("gantry1", new Rect(1200f, 200f, 1200f, 500f), new[] { (new Vector2(1600f, 554f), true), (new Vector2(1900f, 554f), false) });
            AddEncounter("gantry2", new Rect(2800f, 200f, 1200f, 500f), new[] { (new Vector2(3100f, 554f), true), (new Vector2(3400f, 554f), true) });
            // Sector 2: Cryogenic Heat Exhaust encounters
            AddEncounter("exhaust1", new Rect(5000f, 200f, 1000f, 500f), new[] { (new Vector2(5400f, 554f), false), (new Vector2(5800f, 554f), true) });
            AddEncounter("exhaust2", new Rect(6800f, 200f, 1000f, 500f), new[] { (new Vector2(7200f, 554f), true), (new Vector2(7500f, 554f), false) });
            AddEncounter("exhaust3", new Rect(8800f, 200f, 1000f, 500f), new[] { (new Vector2(9200f, 554f), true), (new Vector2(9500f, 554f), true) });
            // Sector 3: Flak Battery Deck encounters
            AddEncounter("flak1", new Rect(11500f, 200f, 1000f, 500f), new[] { (new Vector2(11900f, 554f), true), (new Vector2(12200f, 554f), false) });
            AddEncounter("flak2", new Rect(13000f, 200f, 1000f, 500f), new[] { (new Vector2(13400f, 554f), true), (new Vector2(13700f, 554f), true) });
            AddEncounter("flak3", new Rect(14800f, 200f, 1000f, 500f), new[] { (new Vector2(15100f, 554f), false), (new Vector2(15400f, 554f), true) });
            // Sector 4: Cargo Elevator Shaft encounters
            AddEncounter("shaft1", new Rect(16900f, 200f, 1000f, 500f), new[] { (new Vector2(17300f, 554f), true), (new Vector2(17600f, 554f), false) });
            AddEncounter("shaft2", new Rect(18200f, 200f, 1000f, 500f), new[] { (new Vector2(18500f, 554f), true), (new Vector2(18800f, 554f), true) });
            AddEncounter("shaft3", new Rect(19500f, 200f, 1000f, 500f), new[] { (new Vector2(19800f, 554f), true), (new Vector2(20100f, 554f), false) });
            // Sector 5: Summit Catwalk Arena boss support waves
            AddEncounter("summit1", new Rect(20800f, 200f, 1000f, 500f), new[] { (new Vector2(21100f, 554f), true), (new Vector2(21400f, 554f), false) });
            AddEncounter("summit2", new Rect(21800f, 200f, 1000f, 500f), new[] { (new Vector2(22100f, 554f), true), (new Vector2(22400f, 554f), true) });
            AddEncounter("summit3", new Rect(22800f, 200f, 1000f, 500f), new[] { (new Vector2(23100f, 554f), true), (new Vector2(23400f, 554f), false) });
        }

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) => !GameplaySuspended && (shrine.name switch
        {
            "GantryIngress" => true,
            "CoolantShaft" => Progress.Has("gantry_ingress"),
            "DroneRelay" => Progress.Has("coolant_vault_secured"),
            "ThermalExhaust" => Progress.Has("drone_relay_cleared"),
            "SpireSentinelArena" => Progress.Has("exhaust_overlook_breach"),
            "NexusAirlock" => Progress.Has("spire_sentinel_phase:3"),
            _ => false
        });

        /// <summary>The objective box's line for the step the mission is on.</summary>
        protected override string ComputeObjective() => Progress.Current switch
        {
            "gantry_ingress" => "Infiltrate exterior gantry catwalks",
            "coolant_shaft_douse" => "Douse cryogenic coolant vent with Oceanus",
            "clamp_brace_shatter" => "Shatter heavy hull clamp brace with Titan Slam",
            "exhaust_conduits_cleared" => "Clear cryogenic exhaust conduit sector",
            "laser_grid_phase" => "Phase through flak laser grid with Mirage",
            "flak_barrier_deflect" => "Deflect flak barrage corridor under Surya Bulwark",
            "battery_deck_cleared" => "Clear flak battery mounting deck",
            "relay_resonance_disable" => "Bypass drone acoustic relay with Aura Resonate",
            "elevator_ascent_breach" => "Breach summit cargo elevator shaft",
            "spire_sentinel_phase:1" => "Engage Spire Sentinel aerial mechanoid",
            "spire_sentinel_phase:2" => "Survive Spire Sentinel overdrive plasma barrages",
            "spire_sentinel_phase:3" => "Destroy Spire Sentinel aerial mechanoid",
            "extract" => "Breach central Cyber-Nexus airlock // ENTER THE CITADEL CORE",
            _ => "Mission complete"
        };
    }
}
