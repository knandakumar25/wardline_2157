#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 7: The Foundry Forge - Act II Finale with IGNIS-COLOSSUS.</summary>
    public sealed class FoundryForgeMission : StandardLaterMission<FoundryProgress, IgnisColossusBoss2D>
    {
        protected override int MissionNumber => 7;
        protected override RectInt WorldBounds => new RectInt(0, -1200, 26500, 2200);
        protected override Color PlatformTint => new Color(0.32f, 0.2f, 0.16f);
        protected override string TitleCardTitle(string narrativeTitle) => WildfireText.Get("CYBER_FORGE_TITLE", "THE FOUNDRY FORGE");
        protected override string TitleCardObjective(string narrativeObjective) => WildfireText.Get("CYBER_FORGE_BRIEFING", "Overload cryo-coolant turbines. Breach induction conduits. Destroy IGNIS-COLOSSUS.");
        protected override string IntroLine() => WildfireText.Get("CYBER_FORGE_INTRO", "AXIOM-7: Volcanic rift zone. Geothermal turbines and IGNIS-COLOSSUS guard the sky-shield core.");
        protected override string CompletionLine => "THE FOUNDRY FORGE OVERLOADED // PLANETARY SKY-SHIELDS SHATTERED";

        protected override string BossName => "IgnisColossus";
        protected override Vector2 BossSpawnPosition => new Vector2(21800f, 510f);
        protected override float ArenaEntryX => 20500f;
        protected override string BossPhasePrefix => "boss_phase";
        protected override string[] BossFormations => new[] { "boss1", "boss2", "boss3" };

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("RiftIngress", new Vector2(500f, 600f)), ("CoolantTurbines", new Vector2(5500f, 600f)),
            ("MagneticGantry", new Vector2(11000f, 600f)), ("CoreVaultOverlook", new Vector2(16500f, 600f)),
            ("IgnisColossusArena", new Vector2(20500f, 600f)), ("EvacuationGantry", new Vector2(24500f, 600f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(3600f, 440f), new Vector2(14200f, 440f), new Vector2(19200f, 440f)
        };

        protected override void BuildGeometry()
        {
            AddPlatform(-100f, -1200f, 100f, 2200f, PalaceSurface.Wall);
            AddPlatform(0f, 600f, 26500f, 900f, PalaceSurface.Concrete, false, "ForgeFoundation");
            AddPlatform(26500f, -1200f, 100f, 2200f, PalaceSurface.Wall);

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

            AddObjectiveGate("CoolantVentGate", GateKind.FireVent, new Vector2(4500f, 600f), "coolant_douse");
            AddObjectiveGate("PressureValveBulkhead", GateKind.RubbleWall, new Vector2(8500f, 600f), "valve_shatter");
            AddObjectiveGate("SonicLockGate", GateKind.SonicLock, new Vector2(14500f, 600f), "resonance_disable");
            AddObjectiveGate("RadiationVentGate", GateKind.HeatVent, new Vector2(17800f, 600f), "radiation_bulwark");
        }

        protected override void BuildObjectives()
        {
            foreach (float x in new[] { 6400f, 7800f })
            {
                var go = new GameObject("Vent_" + x);
                go.transform.SetParent(Actors, false);
                var v = go.AddComponent<CoolantVent>();
                v.SetSpawnPosition(new Vector2(x, 600f));
            }
            var laser = AddLaserField(new Vector2(13200f, 360f), 240f, 28f);
            laser.name = "InductionLaserGrid";
            TrackPhaseBoundary(laser, "arc_phase");

            var termGo = new GameObject("CoreTerminal");
            termGo.transform.SetParent(Actors, false);
            CoreTerminal = termGo.AddComponent<PalaceObjective>();
            CoreTerminal.Kind = "Memory";
            CoreTerminal.SetSpawnPosition(new Vector2(24800f, 600f));

            var exitGo = new GameObject("ExtractionGantry");
            exitGo.transform.SetParent(Actors, false);
            ExitTrigger = exitGo.AddComponent<PalaceObjective>();
            ExitTrigger.Kind = "Exit";
            ExitTrigger.SetSpawnPosition(new Vector2(25900f, 600f));
        }

        protected override void SpawnEnemies()
        {
            // Sector 1: Basalt Ingress patrols
            AddEncounter("ingress1", new Rect(1200f, 200f, 1200f, 500f), new[] { (new Vector2(1700f, 554f), true), (new Vector2(2000f, 554f), false) });
            AddEncounter("ingress2", new Rect(2800f, 200f, 1200f, 500f), new[] { (new Vector2(3200f, 554f), true), (new Vector2(3500f, 554f), true) });
            // Sector 2: Turbine room defense
            AddEncounter("coolant1", new Rect(5200f, 200f, 1000f, 500f), new[] { (new Vector2(5700f, 554f), false), (new Vector2(6000f, 554f), true) });
            AddEncounter("coolant2", new Rect(6800f, 200f, 1000f, 500f), new[] { (new Vector2(7200f, 554f), true), (new Vector2(7500f, 554f), false) });
            AddEncounter("coolant3", new Rect(8800f, 200f, 1000f, 500f), new[] { (new Vector2(9300f, 554f), true), (new Vector2(9600f, 554f), true) });
            // Sector 3: Magnetic conduit guards
            AddEncounter("induction1", new Rect(11500f, 200f, 1000f, 500f), new[] { (new Vector2(12000f, 554f), true), (new Vector2(12300f, 554f), false) });
            AddEncounter("induction2", new Rect(13000f, 200f, 1000f, 500f), new[] { (new Vector2(13500f, 554f), true), (new Vector2(13800f, 554f), true) });
            AddEncounter("induction3", new Rect(14800f, 200f, 1000f, 500f), new[] { (new Vector2(15200f, 554f), false), (new Vector2(15500f, 554f), true) });
            // Sector 4: Containment overlook garrison
            AddEncounter("containment1", new Rect(16900f, 200f, 1000f, 500f), new[] { (new Vector2(17300f, 554f), true), (new Vector2(17600f, 554f), false) });
            AddEncounter("containment2", new Rect(18200f, 200f, 1000f, 500f), new[] { (new Vector2(18600f, 554f), true), (new Vector2(18900f, 554f), true) });
            AddEncounter("containment3", new Rect(19500f, 200f, 1000f, 500f), new[] { (new Vector2(19900f, 554f), true), (new Vector2(20200f, 554f), false) });
            // Sector 5: Boss support waves
            AddEncounter("boss1", new Rect(20800f, 200f, 1000f, 500f), new[] { (new Vector2(21200f, 554f), true), (new Vector2(21500f, 554f), false) });
            AddEncounter("boss2", new Rect(21800f, 200f, 1000f, 500f), new[] { (new Vector2(22100f, 554f), true), (new Vector2(22400f, 554f), true) });
            AddEncounter("boss3", new Rect(22800f, 200f, 1000f, 500f), new[] { (new Vector2(23100f, 554f), true), (new Vector2(23400f, 554f), false) });
        }

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) => !GameplaySuspended && (shrine.name switch
        {
            "RiftIngress" => true,
            "CoolantTurbines" => Progress.Has("ingress_breach"),
            "MagneticGantry" => Progress.Has("turbines_overloaded"),
            "CoreVaultOverlook" => Progress.Has("conduits_severed"),
            "IgnisColossusArena" => Progress.Has("core_overlook_breach"),
            "EvacuationGantry" => Progress.Has("boss_phase:3"),
            _ => false
        });

        /// <summary>The objective box's line for the step the mission is on.</summary>
        protected override string ComputeObjective() => Progress.Current switch
        {
            "ingress_breach" => "Breach volcanic rift perimeter",
            "coolant_douse" => "Douse superheated steam jet with Oceanus",
            "valve_shatter" => "Shatter heavy pressure valve with Titan",
            "turbines_overloaded" => "Overload cryo-coolant turbine loops",
            "arc_phase" => "Phase through magnetic arc with Mirage",
            "resonance_disable" => "Bypass ultrasonic frequency lock with Aura",
            "conduits_severed" => "Sever high-voltage induction conduits",
            "radiation_bulwark" => "Cross radiation bridge under Surya Bulwark",
            "core_overlook_breach" => "Breach primary reactor containment overlook",
            "boss_phase:1" => "Defeat IGNIS-COLOSSUS mortar artillery",
            "boss_phase:2" => "Shatter IGNIS-COLOSSUS magnetic armor",
            "boss_phase:3" => "Destroy IGNIS-COLOSSUS core to collapse sky-shields",
            "extract" => "Sprint to evacuation gantry // ACT II FINALE",
            _ => "Mission complete"
        };
    }
}
