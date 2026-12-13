#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 10: The Cyber-Nexus with NEXUS-OVERSEER.</summary>
    public sealed class CyberNexusMission : StandardLaterMission<NexusProgress, NexusOverseerBoss2D>
    {
        protected override int MissionNumber => 10;
        protected override RectInt WorldBounds => new RectInt(0, -1600, 28000, 2400);
        protected override SkylinePalette SkylinePalette => SkylinePalette.Citadel;
        protected override Color PlatformTint => new Color(0.12f, 0.28f, 0.45f);
        protected override string TitleCardTitle(string narrativeTitle) => "THE CYBER-NEXUS";
        protected override string IntroLine() => "SECTOR 10 // THE CYBER-NEXUS // CITADEL SPIRE CORE";
        protected override string CompletionLine => "CYBER-NEXUS MAIN CORE NEUTRALIZED // APEX BASTION ASCENT UNLOCKED";

        protected override string BossName => "NexusOverseer";
        protected override Vector2 BossSpawnPosition => new Vector2(22800f, 450f);
        protected override float ArenaEntryX => 21000f;
        protected override string BossPhasePrefix => "nexus_overseer_phase";
        protected override string[] BossFormations => new[] { "core1", "core2", "core3" };

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("NexusAirlock", new Vector2(500f, 600f)), ("CoolingVaults", new Vector2(5500f, 600f)),
            ("OpticalConduits", new Vector2(11500f, 600f)), ("CipherSubstation", new Vector2(17000f, 600f)),
            ("NexusOverseerArena", new Vector2(21000f, 600f)), ("BastionLift", new Vector2(25800f, 600f))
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

            AddObjectiveGate("HeliumLeakGate", GateKind.FireVent, new Vector2(4600f, 600f), "helium_manifold_doused");
            AddObjectiveGate("ServerBracketBulkhead", GateKind.RubbleWall, new Vector2(8600f, 600f), "server_bracket_shattered");
            AddObjectiveGate("BiometricFirewallGate", GateKind.HeatVent, new Vector2(14600f, 600f), "biometric_firewall_absorbed");
            AddObjectiveGate("NeuralCipherSonicGate", GateKind.SonicLock, new Vector2(18600f, 600f), "cipher_resonance_bypassed");
        }

        protected override void BuildObjectives()
        {
            // Coolant vents at the original mission's positions (the original builds these in BuildObjectives).
            AddCoolantVent("CryoVent1", new Vector2(6500f, 600f), 0.0f);
            AddCoolantVent("CryoVent2", new Vector2(7800f, 600f), 1.6f);
            var laser = AddLaserField(new Vector2(10400f, 360f), 240f, 28f);
            laser.name = "OpticalFirewallLaser";
            TrackPhaseBoundary(laser, "laser_firewall_phased");

            // Sector 6: three quantum processing nodes, all of which must be overridden (the original NodeAlpha, NodeBeta, NodeGamma).
            _nodes = new[]
            {
                MakeNode("NodeAlpha", new Vector2(24800f, 440f)),
                MakeNode("NodeBeta", new Vector2(25400f, 360f)),
                MakeNode("NodeGamma", new Vector2(26000f, 600f)),
            };

            var exitGo = new GameObject("ApexAscentTrigger");
            exitGo.transform.SetParent(Actors, false);
            ExitTrigger = exitGo.AddComponent<PalaceObjective>();
            ExitTrigger.Kind = "Exit";
            ExitTrigger.SetSpawnPosition(new Vector2(26800f, 600f));
        }

        private PalaceObjective[] _nodes = System.Array.Empty<PalaceObjective>();

        /// <summary>Creates one memory node under the mission's actors at <paramref name="position"/>.</summary>
        private PalaceObjective MakeNode(string name, Vector2 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Actors, false);
            var node = go.AddComponent<PalaceObjective>();
            node.Kind = "Memory";
            node.SetSpawnPosition(position);
            return node;
        }

        /// <summary>
        /// Runs the shared mission rules, then overrides each quantum node the player reaches (within 90 pixels) once the
        /// objective is open; the objective commits when all three are done, as in the original.
        /// </summary>
        protected override void UpdateMission()
        {
            base.UpdateMission();
            if (GameplaySuspended || Player == null || _nodes.Length == 0) return;
            string objective = Progress.ObjectiveIds[12];
            if (Progress.Has(objective) || !Progress.CanComplete(objective)) return;
            bool all = true;
            foreach (var node in _nodes)
            {
                if (!node.Collected && Vector2.Distance(Player.GlobalPosition, node.Position) <= 90f) node.SetCollected();
                all &= node.Collected;
            }
            if (all) CommitObjective(objective);
        }

        protected override void SpawnEnemies()
        {
            // Sector 1: Main Ingress Gantry encounters
            AddEncounter("ingress1", new Rect(1200f, 200f, 1200f, 500f), new[] { (new Vector2(1600f, 554f), true), (new Vector2(1900f, 554f), false) });
            AddEncounter("ingress2", new Rect(2800f, 200f, 1200f, 500f), new[] { (new Vector2(3100f, 554f), true), (new Vector2(3400f, 554f), true) });
            // Sector 2: Liquid Helium Cooling Vaults encounters
            AddEncounter("coolant1", new Rect(5000f, 200f, 1000f, 500f), new[] { (new Vector2(5400f, 554f), false), (new Vector2(5800f, 554f), true) });
            AddEncounter("coolant2", new Rect(6800f, 200f, 1000f, 500f), new[] { (new Vector2(7200f, 554f), true), (new Vector2(7500f, 554f), false) });
            AddEncounter("coolant3", new Rect(8800f, 200f, 1000f, 500f), new[] { (new Vector2(9200f, 554f), true), (new Vector2(9500f, 554f), true) });
            // Sector 3: Optical Data Stream Conduits encounters
            AddEncounter("data1", new Rect(11500f, 200f, 1000f, 500f), new[] { (new Vector2(11900f, 554f), true), (new Vector2(12200f, 554f), false) });
            AddEncounter("data2", new Rect(13000f, 200f, 1000f, 500f), new[] { (new Vector2(13400f, 554f), true), (new Vector2(13700f, 554f), true) });
            AddEncounter("data3", new Rect(14800f, 200f, 1000f, 500f), new[] { (new Vector2(15100f, 554f), false), (new Vector2(15400f, 554f), true) });
            // Sector 4: Neural Matrix Sub-station encounters
            AddEncounter("neural1", new Rect(16900f, 200f, 1000f, 500f), new[] { (new Vector2(17300f, 554f), true), (new Vector2(17600f, 554f), false) });
            AddEncounter("neural2", new Rect(18200f, 200f, 1000f, 500f), new[] { (new Vector2(18500f, 554f), true), (new Vector2(18800f, 554f), true) });
            AddEncounter("neural3", new Rect(19500f, 200f, 1000f, 500f), new[] { (new Vector2(19800f, 554f), true), (new Vector2(20100f, 554f), false) });
            // Sector 5: Quantum Core Arena boss support waves
            AddEncounter("core1", new Rect(20800f, 200f, 1000f, 500f), new[] { (new Vector2(21100f, 554f), true), (new Vector2(21400f, 554f), false) });
            AddEncounter("core2", new Rect(21800f, 200f, 1000f, 500f), new[] { (new Vector2(22100f, 554f), true), (new Vector2(22400f, 554f), true) });
            AddEncounter("core3", new Rect(22800f, 200f, 1000f, 500f), new[] { (new Vector2(23100f, 554f), true), (new Vector2(23400f, 554f), false) });
        }

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) => !GameplaySuspended && (shrine.name switch
        {
            "NexusAirlock" => true,
            "CoolingVaults" => Progress.Has("airlock_breached"),
            "OpticalConduits" => Progress.Has("cooling_vaults_secured"),
            "CipherSubstation" => Progress.Has("optical_conduits_secured"),
            "NexusOverseerArena" => Progress.Has("neural_substation_breached"),
            "BastionLift" => Progress.Has("nexus_overseer_phase:3"),
            _ => false
        });

        /// <summary>The objective box's line for the step the mission is on.</summary>
        protected override string ComputeObjective() => Progress.Current switch
        {
            "ingress_confirmed" => "Infiltrate Main Ingress Gantry",
            "helium_manifold_doused" => "Douse liquid helium vent with Oceanus",
            "server_bracket_shattered" => "Shatter reinforced server bracket with Titan Slam",
            "cooling_vaults_secured" => "Secure Liquid Helium Cooling Vaults",
            "laser_firewall_phased" => "Phase through optical firewall with Mirage",
            "biometric_firewall_absorbed" => "Absorb biometric scanner firewall with Surya Bulwark",
            "optical_conduits_secured" => "Clear Optical Data Stream Conduits",
            "cipher_resonance_bypassed" => "Bypass neural cipher with Aura Resonate",
            "neural_substation_breached" => "Breach Neural Matrix Sub-station",
            "nexus_overseer_phase:1" => "Engage Nexus Overseer in Quantum Core",
            "nexus_overseer_phase:2" => "Survive Nexus Overseer overdrive pulse barrages",
            "nexus_overseer_phase:3" => "Destroy Nexus Overseer mechanoid",
            "quantum_nodes_overridden" => "Override all 3 Quantum Processing Nodes (Alpha, Beta, Gamma)",
            "extract" => "Board central express ascent lift // ASCEND TO THE APEX BASTION",
            _ => "Mission complete"
        };
    }
}
