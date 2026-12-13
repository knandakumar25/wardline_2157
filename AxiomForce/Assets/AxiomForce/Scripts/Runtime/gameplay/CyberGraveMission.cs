#nullable enable
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 6: Cyber-Grave Labs subterranean infiltration with gene pods and coolant vents.</summary>
    public sealed class CyberGraveMission : LaterCodeLevel, IFiniteCombatHost
    {
        public CyberGraveProgress Progress { get; } = new CyberGraveProgress();
        protected override ILaterMissionProgress Ledger => Progress;
        public bool CanExtract => Progress.CanExtract;
        public CyberShogun CombatPlayer => Player;
        public bool GameplaySuspended => _recovering || MissionComplete || Time.timeScale == 0f;
        public float EncounterRetirementDistance => 1600f;

        private readonly List<WildfireEncounter> _encounters = new List<WildfireEncounter>();
        private readonly List<GenePod> _pods = new List<GenePod>();
        private readonly List<CoolantVent> _vents = new List<CoolantVent>();
        private readonly List<WildfireRound> _rounds = new List<WildfireRound>();
        private PalaceObjective _vaultTerminal = null!;
        private PalaceObjective _exitTrigger = null!;
        private readonly HashSet<string> _milestoneRewards = new HashSet<string>();
        private bool _recovering;

        protected override int MissionNumber => 6;
        protected override RectInt WorldBounds => new RectInt(0, -1100, 26000, 2100);
        protected override Vector2 StartPosition => new Vector2(200f, 554f);
        protected override Color PlatformTint => new Color(0.22f, 0.42f, 0.38f);
        protected override string TitleCardTitle(string narrativeTitle) => WildfireText.Get("CYBER_GRAVE_TITLE", "CYBER-GRAVE LABS");
        protected override string TitleCardObjective(string narrativeObjective) => WildfireText.Get("CYBER_GRAVE_BRIEFING", "Liberate captive operatives. Overload bio-synthetic conduits. Breach central security vault.");
        protected override string IntroLine() => WildfireText.Get("CYBER_GRAVE_INTRO", "AXIOM-7: Depth -400m. Bio-synthetic incubators and heavy conduits ahead. Breach perimeter and extract captives.");
        protected override string CompletionLine => "CYBER-GRAVE LABS SECURED // CAPTIVES EVACUATED";

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("FreightLift", new Vector2(500f, 600f)), ("Incubation", new Vector2(4500f, 600f)),
            ("Coolant", new Vector2(9000f, 600f)), ("ResonanceCore", new Vector2(13500f, 600f)),
            ("Geothermal", new Vector2(18000f, 600f)), ("CentralVault", new Vector2(22500f, 600f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(2450f, 440f), new Vector2(11700f, 420f), new Vector2(17000f, 420f)
        };

        protected override void BuildGeometry()
        {
            AddPlatform(-100f, -1100f, 100f, 2100f, PalaceSurface.Wall);
            AddPlatform(0f, 600f, 26000f, 900f, PalaceSurface.Concrete, false, "FacilityFloor");
            AddPlatform(26000f, -1100f, 100f, 2100f, PalaceSurface.Wall);

            foreach (float wx in new[] { 1400f, 1580f, 5200f, 7600f, 9800f, 11800f, 19200f, 21400f })
                AddPlatform(wx, 260f, 24f, 180f, PalaceSurface.Wall, false);

            AddPlatform(700f, 440f, 380f, 22f, PalaceSurface.Steel, true);
            AddPlatform(1700f, 410f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(2300f, 440f, 320f, 22f, PalaceSurface.Steel, true);
            AddPlatform(2900f, 430f, 400f, 22f, PalaceSurface.Steel, true);
            AddPlatform(4700f, 430f, 450f, 22f, PalaceSurface.Steel, true);
            AddPlatform(5900f, 410f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(7200f, 430f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(9200f, 430f, 380f, 22f, PalaceSurface.Steel, true);
            AddPlatform(10200f, 350f, 380f, 22f, PalaceSurface.Steel, true);
            AddPlatform(11500f, 420f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(13900f, 380f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(15200f, 320f, 440f, 22f, PalaceSurface.Steel, true);
            AddPlatform(16800f, 420f, 400f, 22f, PalaceSurface.Steel, true);
            AddPlatform(18600f, 440f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(19800f, 360f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(21100f, 430f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(23100f, 430f, 440f, 22f, PalaceSurface.Steel, true);
            AddPlatform(24200f, 360f, 480f, 22f, PalaceSurface.Steel, true);

            AddGate("StasisBulkhead", GateKind.RubbleWall, new Vector2(4000f, 600f), new Vector2(120f, 1700f));
            AddObjectiveGate("CoolantVentGate", GateKind.FireVent, new Vector2(8500f, 600f), "coolant_override");
            AddObjectiveGate("ResonanceLock", GateKind.SonicLock, new Vector2(13000f, 600f), "resonance_bypass");
            AddObjectiveGate("RadiationSiphonGate", GateKind.HeatVent, new Vector2(17500f, 600f), "siphon_contain");
        }

        protected override void BuildObjectives()
        {
            var pod1Go = new GameObject("Pod1");
            pod1Go.transform.SetParent(Actors, false);
            var pod1 = pod1Go.AddComponent<GenePod>();
            pod1.Objective = "pod:1";
            pod1.Mission = this;
            pod1.Caption = "Liberate operative 01";
            pod1.Position = new Vector2(4900f, 600f);
            _pods.Add(pod1);

            var pod2Go = new GameObject("Pod2");
            pod2Go.transform.SetParent(Actors, false);
            var pod2 = pod2Go.AddComponent<GenePod>();
            pod2.Objective = "pod:2";
            pod2.Mission = this;
            pod2.Caption = "Liberate operative 02";
            pod2.Position = new Vector2(6500f, 600f);
            _pods.Add(pod2);

            var v1Go = new GameObject("Vent1");
            v1Go.transform.SetParent(Actors, false);
            var v1 = v1Go.AddComponent<CoolantVent>();
            v1.StartOffset = 0f;
            v1.SetSpawnPosition(new Vector2(9600f, 600f));
            _vents.Add(v1);

            var v2Go = new GameObject("Vent2");
            v2Go.transform.SetParent(Actors, false);
            var v2 = v2Go.AddComponent<CoolantVent>();
            v2.StartOffset = 1f;
            v2.SetSpawnPosition(new Vector2(10900f, 600f));
            _vents.Add(v2);

            var laser = AddLaserField(new Vector2(15800f, 360f), 240f, 25f);
            laser.gameObject.name = "LaserSecurity";
            TrackPhaseBoundary(laser, "grid_phase");

            var termGo = new GameObject("VaultTerminal");
            termGo.transform.SetParent(Actors, false);
            _vaultTerminal = termGo.AddComponent<PalaceObjective>();
            _vaultTerminal.Kind = "Memory";
            _vaultTerminal.SetSpawnPosition(new Vector2(24600f, 600f));

            var exitGo = new GameObject("ExtractionLift");
            exitGo.transform.SetParent(Actors, false);
            _exitTrigger = exitGo.AddComponent<PalaceObjective>();
            _exitTrigger.Kind = "Exit";
            _exitTrigger.SetSpawnPosition(new Vector2(25400f, 600f));
        }

        protected override void SpawnEnemies()
        {
            AddEncounter("sump1", new Rect(1000f, 200f, 1200f, 500f), new[] { (new Vector2(1600f, 554f), true), (new Vector2(1900f, 554f), false) });
            AddEncounter("sump2", new Rect(2400f, 200f, 1200f, 500f), new[] { (new Vector2(3000f, 554f), true), (new Vector2(3300f, 554f), true) });
            AddEncounter("incubate1", new Rect(4400f, 200f, 1000f, 500f), new[] { (new Vector2(4800f, 554f), false), (new Vector2(5100f, 554f), true) });
            AddEncounter("incubate2", new Rect(5800f, 200f, 1000f, 500f), new[] { (new Vector2(6200f, 554f), true), (new Vector2(6500f, 554f), false) });
            AddEncounter("incubate3", new Rect(7000f, 200f, 1200f, 500f), new[] { (new Vector2(7400f, 554f), true), (new Vector2(7700f, 554f), true) });
            AddEncounter("coolant1", new Rect(9200f, 200f, 1000f, 500f), new[] { (new Vector2(9800f, 554f), true), (new Vector2(10100f, 554f), false) });
            AddEncounter("coolant2", new Rect(10600f, 200f, 1200f, 500f), new[] { (new Vector2(11200f, 554f), true), (new Vector2(11500f, 554f), true) });
            AddEncounter("resonance1", new Rect(13600f, 200f, 1000f, 500f), new[] { (new Vector2(14200f, 554f), false), (new Vector2(14500f, 554f), true) });
            AddEncounter("resonance2", new Rect(14800f, 200f, 1000f, 500f), new[] { (new Vector2(15300f, 554f), true), (new Vector2(15600f, 554f), false) });
            AddEncounter("laser1", new Rect(16200f, 200f, 1000f, 500f), new[] { (new Vector2(16700f, 554f), true), (new Vector2(17000f, 554f), true) });
            AddEncounter("siphon1", new Rect(18200f, 200f, 1000f, 500f), new[] { (new Vector2(18800f, 554f), true), (new Vector2(19100f, 554f), false) });
            AddEncounter("siphon2", new Rect(19600f, 200f, 1200f, 500f), new[] { (new Vector2(20200f, 554f), true), (new Vector2(20500f, 554f), true) });
            AddEncounter("core1", new Rect(22600f, 200f, 1000f, 500f), new[] { (new Vector2(23200f, 554f), true), (new Vector2(23500f, 554f), false) });
            AddEncounter("core2", new Rect(23600f, 200f, 1000f, 500f), new[] { (new Vector2(24000f, 554f), true), (new Vector2(24300f, 554f), true) });
            AddEncounter("core3", new Rect(24500f, 200f, 1000f, 500f), new[] { (new Vector2(24800f, 554f), true), (new Vector2(25100f, 554f), false) });
        }

        private void AddEncounter(string id, Rect activation, (Vector2 Position, bool Gunner)[] members)
        {
            var go = new GameObject("Encounter_" + id);
            go.transform.SetParent(Actors, false);
            var encounter = go.AddComponent<WildfireEncounter>();
            encounter.Id = id;
            encounter.Activation = activation;
            encounter.Members = members;
            encounter.Mission = this;
            encounter.ManualActivation = id == "core1" || id == "core2" || id == "core3";
            encounter.Acceptance = () => Progress.CanStartFormation(id);
            _encounters.Add(encounter);
        }

        public bool CommitObjective(string id)
        {
            if (GameplaySuspended || !Progress.CanComplete(id)) return false;
            bool completed = Progress.Complete(id);
            if (completed)
            {
                if (_milestoneRewards.Add(id)) Score.AddPoint();
                CurrentObjective = ComputeObjective();
            }
            return completed;
        }

        protected override void UpdateMission()
        {
            base.UpdateMission();
            if (GameplaySuspended || Player == null) return;
            if (Player.GlobalPosition.x >= 22400f && Player.GlobalPosition.x <= 25700f)
                foreach (var e in _encounters.Where(e => e.ManualActivation)) e.Activate();

            if (!Progress.Has("sump_breach") && Progress.CanComplete("sump_breach")) CommitObjective("sump_breach");
            if (!Progress.Has("incubation_cleared") && Progress.CanComplete("incubation_cleared")) CommitObjective("incubation_cleared");
            if (!Progress.Has("coolant_override") && Progress.CanComplete("coolant_override") && HasActionEvidence("coolant_override")) CommitObjective("coolant_override");
            if (!Progress.Has("resonance_bypass") && Progress.CanComplete("resonance_bypass") && HasActionEvidence("resonance_bypass")) CommitObjective("resonance_bypass");
            if (!Progress.Has("grid_phase") && Progress.CanComplete("grid_phase") && HasActionEvidence("grid_phase")) CommitObjective("grid_phase");
            if (!Progress.Has("siphon_contain") && Progress.CanComplete("siphon_contain") && HasActionEvidence("siphon_contain")) CommitObjective("siphon_contain");
            for (int i = 1; i <= 3; i++)
                if (!Progress.Has("core_defense:" + i) && Progress.CanComplete("core_defense:" + i)) CommitObjective("core_defense:" + i);

            if (_vaultTerminal != null && !_vaultTerminal.Collected &&
                Vector2.Distance(Player.GlobalPosition, _vaultTerminal.Position) < 120f)
                AcceptTerminal(_vaultTerminal, "vault_override", CommitObjective);

            if (_exitTrigger != null && Progress.CanExtract &&
                Vector2.Distance(Player.GlobalPosition, _exitTrigger.Position) < 140f)
                CompleteMission();
        }

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) => !GameplaySuspended && (shrine.name switch
        {
            "FreightLift" => true,
            "Incubation" => Progress.Has("sump_breach"),
            "Coolant" => Progress.Has("incubation_cleared"),
            "ResonanceCore" => Progress.Has("coolant_override"),
            "Geothermal" => Progress.Has("grid_phase"),
            "CentralVault" => Progress.Has("siphon_contain"),
            _ => false
        });

        protected override string ComputeObjective() => Progress.Current switch
        {
            "sump_breach" => "Clear freight sump security units",
            "pod:1" => "Shatter gene-pod 01 to liberate captive",
            "pod:2" => "Shatter gene-pod 02 to liberate captive",
            "incubation_cleared" => "Clear incubation chamber defenses",
            "coolant_override" => "Override cryogenic coolant distribution network",
            "resonance_bypass" => "Bypass ultrasonic resonance barrier",
            "grid_phase" => "Phase through security laser grid",
            "siphon_contain" => "Contain geothermal siphon reactor radiation",
            "core_defense:1" => "Defeat vault perimeter defense wave 01",
            "core_defense:2" => "Defeat vault perimeter defense wave 02",
            "core_defense:3" => "Defeat elite security unit",
            "vault_override" => "Access central security terminal",
            "extract" => "Board freight extraction lift",
            _ => "Mission complete"
        };

        public bool HasCombatEvent(string id) => Progress.Has(id);
        public void CompleteCombatEvent(string id) => Progress.Complete(id);
        public bool TryCompleteCombatEvent(string id) => !GameplaySuspended && Progress.Complete(id);
        public bool CanActivateEncounter(int members) => !GameplaySuspended && _encounters.Sum(e => e.LivingMembers) + members <= 6;
        public void RewardMember(string id) { if (Progress.Reward(id)) Score.AddPoint(); }

        public void LaunchRound(Vector2 origin, Vector2 heading, WildfireGunner source)
        {
            if (GameplaySuspended || heading.sqrMagnitude <= 0f) return;
            var go = new GameObject("WildfireRound");
            go.transform.SetParent(Actors, false);
            var round = go.AddComponent<WildfireRound>();
            round.Heading = heading;
            round.Source = source;
            round.Position = origin;
            _rounds.Add(round);
        }

        protected override void OnRecoveryStarting()
        {
            _recovering = true;
            ClearTransientCombat();
            foreach (var r in _rounds) if (r != null) Destroy(r.gameObject);
            _rounds.Clear();
            foreach (var e in _encounters) e.ResetIncomplete();
        }

        protected override void OnRecoveryCompleted() => _recovering = false;
    }
}
