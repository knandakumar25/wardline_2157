#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 8: Stratos Docks - Act III Opener with AERO-CENTURION.</summary>
    public sealed class StratosDocksMission : StandardLaterMission<StratosProgress, AeroCenturionBoss2D>
    {
        protected override int MissionNumber => 8;
        protected override RectInt WorldBounds => new RectInt(0, -1400, 26500, 2200);
        protected override SkylinePalette SkylinePalette => SkylinePalette.Dawn;
        protected override Color PlatformTint => new Color(0.25f, 0.35f, 0.48f);
        protected override string TitleCardTitle(string narrativeTitle) => WildfireText.Get("STRATOS_DOCKS_TITLE", "STRATOS DOCKS");
        protected override string CompletionLine => "STRATOS DOCKS SECURED // VTOL GUNSHIP COMMANDEERED // ASCENDING TO THE CITADEL SPIRE";

        protected override string BossName => "AeroCenturion";
        protected override Vector2 BossSpawnPosition => new Vector2(21800f, 420f);
        protected override float ArenaEntryX => 20500f;
        protected override string BossPhasePrefix => "aero_guardian_phase";
        protected override string[] BossFormations => new[] { "hangar1", "hangar2", "hangar3" };

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("DockPerimeter", new Vector2(500f, 600f)), ("FuelConduits", new Vector2(5500f, 600f)),
            ("ScannerArray", new Vector2(11000f, 600f)), ("FlakDeck", new Vector2(16500f, 600f)),
            ("AeroCenturionArena", new Vector2(20500f, 600f)), ("VtolLaunchPad", new Vector2(24500f, 600f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(3600f, 440f), new Vector2(14200f, 440f), new Vector2(19200f, 440f)
        };

        protected override void BuildGeometry()
        {
            AddPlatform(-100f, -1400f, 100f, 2400f, PalaceSurface.Wall);
            AddPlatform(0f, 600f, 26500f, 900f, PalaceSurface.Concrete, false, "StratosFoundation");
            AddPlatform(26500f, -1400f, 100f, 2400f, PalaceSurface.Wall);

            // Wall-jump columns and one-way catwalks, as in the original mission; 160 px stays clear beneath the columns.
            foreach (float wx in new[] { 1600f, 1780f, 6200f, 8400f, 12200f, 14800f, 19400f, 23800f })
                AddPlatform(wx, 260f, 24f, 180f, PalaceSurface.Wall, false);
            AddPlatform(800f, 440f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(1900f, 410f, 440f, 22f, PalaceSurface.Steel, true);
            AddPlatform(2600f, 440f, 360f, 22f, PalaceSurface.Steel, true);
            AddPlatform(3400f, 440f, 450f, 22f, PalaceSurface.Steel, true);
            AddPlatform(5800f, 430f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(7000f, 410f, 440f, 22f, PalaceSurface.Steel, true);
            AddPlatform(8200f, 430f, 480f, 22f, PalaceSurface.Steel, true);
            AddPlatform(11300f, 430f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(12600f, 360f, 440f, 22f, PalaceSurface.Steel, true);
            AddPlatform(14000f, 440f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(16800f, 440f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(17900f, 360f, 480f, 22f, PalaceSurface.Steel, true);
            AddPlatform(19000f, 440f, 440f, 22f, PalaceSurface.Steel, true);
            AddPlatform(20700f, 420f, 440f, 22f, PalaceSurface.Steel, true);
            AddPlatform(21400f, 340f, 480f, 22f, PalaceSurface.Steel, true);
            AddPlatform(22300f, 420f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(24600f, 440f, 480f, 22f, PalaceSurface.Steel, true);
            AddPlatform(25400f, 360f, 520f, 22f, PalaceSurface.Steel, true);

            AddObjectiveGate("CryoFuelGate", GateKind.FireVent, new Vector2(4500f, 600f), "cryo_fuel_douse");
            AddObjectiveGate("TitanClampBulkhead", GateKind.RubbleWall, new Vector2(8500f, 600f), "titan_clamp_shatter");
            AddObjectiveGate("RadarSonicLockGate", GateKind.SonicLock, new Vector2(14500f, 600f), "radar_resonance_disable");
            AddObjectiveGate("FlakBulwarkGate", GateKind.HeatVent, new Vector2(17800f, 600f), "flak_bulwark_breach");
        }

        protected override void BuildObjectives()
        {
            // Coolant vents at the original mission's positions (the original builds these in BuildObjectives).
            AddCoolantVent("CryoVent1", new Vector2(6400f, 600f), 0.0f);
            AddCoolantVent("CryoVent2", new Vector2(7800f, 600f), 1.2f);
            var laser = AddLaserField(new Vector2(13200f, 360f), 240f, 28f);
            laser.name = "FlightDeckLaserGrid";
            TrackPhaseBoundary(laser, "scanner_grid_phase");

            var termGo = new GameObject("VtolTerminal");
            termGo.transform.SetParent(Actors, false);
            CoreTerminal = termGo.AddComponent<PalaceObjective>();
            CoreTerminal.Kind = "Memory";
            CoreTerminal.SetSpawnPosition(new Vector2(24800f, 600f));

            var exitGo = new GameObject("VtolBoardingRampTrigger");
            exitGo.transform.SetParent(Actors, false);
            ExitTrigger = exitGo.AddComponent<PalaceObjective>();
            ExitTrigger.Kind = "Exit";
            ExitTrigger.SetSpawnPosition(new Vector2(25900f, 600f));
        }

        protected override void SpawnEnemies()
        {
            // Sector 1: Perimeter catwalk patrols
            AddEncounter("catwalk1", new Rect(1200f, 200f, 1200f, 500f), new[] { (new Vector2(1700f, 554f), true), (new Vector2(2000f, 554f), false) });
            AddEncounter("catwalk2", new Rect(2800f, 200f, 1200f, 500f), new[] { (new Vector2(3200f, 554f), true), (new Vector2(3500f, 554f), true) });
            // Sector 2: Cryo-fuel depot security
            AddEncounter("fuel1", new Rect(5200f, 200f, 1000f, 500f), new[] { (new Vector2(5700f, 554f), false), (new Vector2(6000f, 554f), true) });
            AddEncounter("fuel2", new Rect(6800f, 200f, 1000f, 500f), new[] { (new Vector2(7200f, 554f), true), (new Vector2(7500f, 554f), false) });
            AddEncounter("fuel3", new Rect(8800f, 200f, 1000f, 500f), new[] { (new Vector2(9300f, 554f), true), (new Vector2(9600f, 554f), true) });
            // Sector 3: Scanner array defense
            AddEncounter("scanner1", new Rect(11500f, 200f, 1000f, 500f), new[] { (new Vector2(12000f, 554f), true), (new Vector2(12300f, 554f), false) });
            AddEncounter("scanner2", new Rect(13000f, 200f, 1000f, 500f), new[] { (new Vector2(13500f, 554f), true), (new Vector2(13800f, 554f), true) });
            AddEncounter("scanner3", new Rect(14800f, 200f, 1000f, 500f), new[] { (new Vector2(15200f, 554f), false), (new Vector2(15500f, 554f), true) });
            // Sector 4: Air traffic control garrison
            AddEncounter("gantry1", new Rect(16900f, 200f, 1000f, 500f), new[] { (new Vector2(17300f, 554f), true), (new Vector2(17600f, 554f), false) });
            AddEncounter("gantry2", new Rect(18200f, 200f, 1000f, 500f), new[] { (new Vector2(18600f, 554f), true), (new Vector2(18900f, 554f), true) });
            AddEncounter("gantry3", new Rect(19500f, 200f, 1000f, 500f), new[] { (new Vector2(19900f, 554f), true), (new Vector2(20200f, 554f), false) });
            // Sector 5: Bay 4 Boss support waves
            AddEncounter("hangar1", new Rect(20800f, 200f, 1000f, 500f), new[] { (new Vector2(21200f, 554f), true), (new Vector2(21500f, 554f), false) });
            AddEncounter("hangar2", new Rect(21800f, 200f, 1000f, 500f), new[] { (new Vector2(22100f, 554f), true), (new Vector2(22400f, 554f), true) });
            AddEncounter("hangar3", new Rect(22800f, 200f, 1000f, 500f), new[] { (new Vector2(23100f, 554f), true), (new Vector2(23400f, 554f), false) });
        }

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) => !GameplaySuspended && (shrine.name switch
        {
            "DockPerimeter" => true,
            "FuelConduits" => Progress.Has("perimeter_ingress"),
            "ScannerArray" => Progress.Has("fuel_conduits_secured"),
            "FlakDeck" => Progress.Has("scanner_array_cleared"),
            "AeroCenturionArena" => Progress.Has("hangar_overlook_breach"),
            "VtolLaunchPad" => Progress.Has("aero_guardian_phase:3"),
            _ => false
        });

        /// <summary>The objective box's line for the step the mission is on.</summary>
        protected override string ComputeObjective() => Progress.Current switch
        {
            "perimeter_ingress" => "Infiltrate perimeter gantry catwalks",
            "cryo_fuel_douse" => "Douse cryogenic hydrogen fuel leak with Oceanus",
            "titan_clamp_shatter" => "Shatter magnetic titan-clamp with Titan Slam",
            "fuel_conduits_secured" => "Secure fuel gantry defense corridor",
            "scanner_grid_phase" => "Phase through radar scanner grid with Mirage",
            "radar_resonance_disable" => "Bypass acoustic radar lock with Aura Resonate",
            "scanner_array_cleared" => "Clear flight deck scanner defense array",
            "flak_bulwark_breach" => "Cross flak artillery corridor under Surya Bulwark",
            "hangar_overlook_breach" => "Breach Flight Deck Bay 4 outer defense perimeter",
            "aero_guardian_phase:1" => "Neutralize Aero-Centurion plasma repeaters",
            "aero_guardian_phase:2" => "Survive Aero-Centurion overdrive missile salvos",
            "aero_guardian_phase:3" => "Neutralize Aero-Centurion flight-deck mechanoid",
            "extract" => "Board Bay 4 heavy VTOL gunship // COMMENCE CITADEL ASSAULT",
            _ => "Mission complete"
        };
    }
}
