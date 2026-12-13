#nullable enable
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Mission 5: six-sector infiltration and identity recovery.</summary>
    public sealed class NamesWithoutNumbersMission : CodeLevel, IFiniteCombatHost
    {
        public NamesProgress Progress { get; } = new NamesProgress();
        public CyberShogun CombatPlayer => Player;
        public bool GameplaySuspended => _recovering || MissionComplete || Time.timeScale == 0f;

        private readonly List<WildfireEncounter> _encounters = new List<WildfireEncounter>();
        private readonly List<RecoveryTerminal> _terminals = new List<RecoveryTerminal>();
        private readonly List<(PalacePlatform Wall, string Event)> _seals = new List<(PalacePlatform, string)>();
        private readonly List<WildfireRound> _rounds = new List<WildfireRound>();
        private NamesDialogue _dialogue = null!;
        private bool _recovering;
        private int _sector = -1;
        private Vector2 _previous;

        protected override int MissionNumber => 5;
        protected override RectInt WorldBounds => new RectInt(0, -900, 28000, 1900);
        protected override Vector2 StartPosition => new Vector2(200f, 554f);
        protected override Color PlatformTint => new Color(0.65f, 0.74f, 0.83f);
        protected override string TitleCardTitle(string narrativeTitle) => WildfireText.Get("NAMES_TITLE", LevelCatalog.Get(5).Title);
        protected override string TitleCardObjective(string narrativeObjective) => WildfireText.Get("NAMES_BRIEFING", "Recover original identity records. Stop exclusion. Restore access.");
        protected override string IntroLine() => WildfireText.Get("NAMES_INTRO", "MIRAGE: Service passage below the processing hall. White scanner light burns; wait in the dark recesses.");

        protected override IEnumerable<(string Name, Vector2 Position)> Shrines => new[]
        {
            ("Service", new Vector2(500f, 600f)), ("Hall", new Vector2(4300f, 600f)), ("Utilities", new Vector2(8800f, 600f)),
            ("Records", new Vector2(12800f, 600f)), ("Core", new Vector2(19800f, 600f)), ("District", new Vector2(24500f, 600f))
        };

        protected override IEnumerable<Vector2> FragmentPositions => new[]
        {
            new Vector2(2650f, 400f), new Vector2(10700f, 400f), new Vector2(17600f, 300f)
        };

        protected override void BuildGeometry()
        {
            AddPlatform(-100f, -900f, 100f, 2000f, PalaceSurface.Wall);
            AddPlatform(0f, 600f, 28000f, 900f, PalaceSurface.Concrete, false, "DistrictFloor");
            AddPlatform(28000f, -900f, 100f, 2000f, PalaceSurface.Wall);

            foreach (float wx in new[] { 1200f, 1380f, 4800f, 7400f, 9600f, 11400f, 21000f, 23000f })
                AddPlatform(wx, 260f, 24f, 340f, PalaceSurface.Wall, false);

            AddPlatform(800f, 430f, 360f, 22f, PalaceSurface.Steel, true);
            AddPlatform(1600f, 410f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(3200f, 420f, 380f, 22f, PalaceSurface.Steel, true);
            AddPlatform(4600f, 430f, 440f, 22f, PalaceSurface.Steel, true);
            AddPlatform(5800f, 410f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(7100f, 430f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(9100f, 430f, 380f, 22f, PalaceSurface.Steel, true);
            AddPlatform(9800f, 340f, 360f, 22f, PalaceSurface.Steel, true);
            AddPlatform(11200f, 420f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(14100f, 330f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(16600f, 250f, 400f, 22f, PalaceSurface.Steel, true);
            AddPlatform(18500f, 380f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(20700f, 440f, 400f, 22f, PalaceSurface.Steel, true);
            AddPlatform(21800f, 370f, 460f, 22f, PalaceSurface.Steel, true);
            AddPlatform(22900f, 440f, 420f, 22f, PalaceSurface.Steel, true);
            AddPlatform(25200f, 430f, 400f, 22f, PalaceSurface.Steel, true);
            AddPlatform(26300f, 430f, 400f, 22f, PalaceSurface.Steel, true);

            foreach (float x in new[] { 2400f, 10450f, 17350f })
            {
                AddPlatform(x, 500f, 180f, 100f, PalaceSurface.Steel);
                AddPlatform(x + 180f, 400f, 400f, 22f, PalaceSurface.Steel, true);
            }

            foreach (var (startX, steps) in new[] { (13200f, 2), (15300f, 4), (17600f, 1) })
            {
                for (int i = 0; i < steps; i++)
                    AddPlatform(startX + i * 180f, 500f - i * 100f, 180f, 100f + i * 100f, PalaceSurface.Steel, false);
                AddPlatform(startX + steps * 180f, 600f - steps * 100f, 650f, steps * 100f, PalaceSurface.Steel, false);
                for (int i = 0; i < steps; i++)
                    AddPlatform(startX + steps * 180f + 650f + i * 180f, 600f - (steps - i - 1) * 100f, 180f, Mathf.Max(22f, (steps - i - 1) * 100f), PalaceSurface.Steel, false);
            }

            foreach (float x in new[] { 2200f, 3100f, 5100f, 6500f, 7600f, 9400f, 10100f, 11500f, 13400f, 14500f, 16300f, 18200f, 20700f, 22500f, 23500f })
                AddPlatform(x, 520f, 110f, 80f, PalaceSurface.Concrete);

            Seal(4150f, "phase");
            Seal(8600f, "signal");
            Seal(12500f, "maintenance");
            Seal(15100f, "record:1");
            Seal(17400f, "record:2");
            Seal(19500f, "record:3");
            Seal(24200f, "defense:3");
            Seal(27400f, "commit");
        }

        private void Seal(float x, string id) =>
            _seals.Add((AddPlatform(x, -900f, 24f, 1500f, PalaceSurface.Gate, false, "Seal" + id.Replace(':', '_')), id));

        private void Terminal(string id, string caption, Vector2 position)
        {
            var go = new GameObject("Terminal" + id.Replace(':', '_'));
            go.transform.SetParent(Actors, false);
            var terminal = go.AddComponent<RecoveryTerminal>();
            terminal.Objective = id;
            terminal.Caption = caption;
            terminal.Mission = this;
            terminal.Position = position;
            _terminals.Add(terminal);
        }

        private void Device(string id, GateKind kind, Vector2 position)
        {
            var device = AddGate("Device" + id, kind, position, new Vector2(80f, 140f));
            device.Acceptance = () => !GameplaySuspended && Progress.CanComplete(id);
            device.GateCleared += () => { if (CommitObjective(id) && kind == GateKind.FireVent) device.SecureForEvacuation(); };
        }

        protected override void BuildObjectives()
        {
            Device("signal", GateKind.SonicLock, new Vector2(8200f, 600f));
            Device("coolant", GateKind.FireVent, new Vector2(10900f, 600f));
            Device("maintenance", GateKind.RubbleWall, new Vector2(12100f, 600f));
            Terminal("record:1", "Authenticate family register", new Vector2(13900f, 400f));
            Terminal("record:2", "Authenticate residency register", new Vector2(16350f, 200f));
            Terminal("record:3", "Authenticate civic register", new Vector2(18300f, 500f));
            Terminal("isolate", "Isolate the exclusion command", new Vector2(20300f, 600f));
            Terminal("commit", "Commit recovered identities", new Vector2(25000f, 600f));
            Terminal("extract", "Extract through accepted access", new Vector2(27700f, 600f));
        }

        protected override void BuildHazards()
        {
            foreach (float x in new[] { 1100f, 1800f, 5400f, 6900f, 7900f })
            {
                var go = new GameObject("Scanner" + x);
                go.transform.SetParent(Actors, false);
                var scanner = go.AddComponent<RegistryScanner>();
                scanner.Mission = this;
                scanner.Position = new Vector2(x, 600f);
            }
        }

        private static float EnemyFloor(float x)
        {
            float floor = 600f;
            foreach (var (start, count) in new[] { (13200f, 2), (15300f, 4), (17600f, 1) })
            {
                float deck = start + count * 180f, end = deck + 650f;
                if (x >= start && x < deck) floor = 500f - (int)((x - start) / 180f) * 100f;
                else if (x >= deck && x < end) floor = 600f - count * 100f;
                else if (x >= end && x < end + count * 180f) floor = 600f - (count - (int)((x - end) / 180f) - 1) * 100f;
            }
            foreach (float cover in new[] { 2200f, 3100f, 5100f, 6500f, 7600f, 9400f, 10100f, 11500f, 13400f, 14500f, 16300f, 18200f, 20700f, 22500f, 23500f })
                if (x >= cover && x < cover + 110f) floor = Mathf.Min(floor, 520f);
            foreach (float step in new[] { 2400f, 10450f, 17350f })
                if (x >= step && x < step + 180f) floor = Mathf.Min(floor, 500f);
            return floor;
        }

        protected override void SpawnEnemies()
        {
            float[] xs = { 2500f, 3800f, 5000f, 6500f, 8000f, 9400f, 10700f, 12000f, 13300f, 14600f, 15700f, 17000f, 17900f, 19200f, 21400f, 22500f, 23400f };
            for (int i = 0; i < xs.Length; i++)
            {
                string id = NamesProgress.Formations[i];
                float x = xs[i];
                bool isCore = id.StartsWith("core");
                var go = new GameObject("Formation" + id);
                go.transform.SetParent(Actors, false);
                var e = go.AddComponent<WildfireEncounter>();
                e.Id = id;
                e.Mission = this;
                e.ManualActivation = isCore;
                e.Activation = new Rect(x - 500f, -200f, 1250f, 1000f);
                e.Acceptance = () => Progress.CanStartFormation(id);
                e.Members = new[]
                {
                    (new Vector2(x + 100f, EnemyFloor(x + 100f)), true),
                    (new Vector2(x + 270f, EnemyFloor(x + 270f) - 170f), false),
                    (new Vector2(x - 120f, EnemyFloor(x - 120f) - 170f), false)
                };
                _encounters.Add(e);
            }
        }

        protected override void OnLevelReady()
        {
            var dlgGo = new GameObject("NamesDialogue");
            dlgGo.transform.SetParent(transform, false);
            _dialogue = dlgGo.AddComponent<NamesDialogue>();
            _dialogue.Mission = this;
            Player.AbilityUsed += OnAbility;
            _previous = Player.GlobalPosition;
        }

        private void OnAbility(string tag)
        {
            if (!GameplaySuspended && tag == LevelCatalog.Phase && Player.IsPhased && _previous.x >= 3700f && _previous.x < 3950f &&
                Player.GlobalPosition.x > 3950f && Player.GlobalPosition.x - _previous.x >= 96f && Mathf.Abs(Player.GlobalPosition.y - 554f) < 90f)
            {
                CommitObjective("phase");
            }
        }

        public bool CommitObjective(string id)
        {
            if (GameplaySuspended || !Progress.Complete(id)) return false;
            if (id == "extract") { _dialogue.Cancel(); ClearRounds(); CompleteMission(); return true; }
            _dialogue.Enqueue(id.Replace(':', '_'));
            return true;
        }

        protected override void UpdateMission()
        {
            if (GameplaySuspended) return;
            int sector = Player.GlobalPosition.x < 4300f ? 0 : Player.GlobalPosition.x < 8800f ? 1 : Player.GlobalPosition.x < 12800f ? 2 :
                Player.GlobalPosition.x < 19800f ? 3 : Player.GlobalPosition.x < 24500f ? 4 : 5;
            if (sector != _sector) { _sector = sector; _dialogue.Enqueue("sector" + sector); }
            foreach (var seal in _seals)
                if (Progress.Has(seal.Event) && !seal.Wall.IsOpen) seal.Wall.Open();
            foreach (var encounter in _encounters.Where(e => e.ManualActivation))
                if (Player.GlobalPosition.x >= 19800f && Player.GlobalPosition.x < 24200f && Progress.CanStartFormation(encounter.Id)) encounter.Activate();
            for (int stage = 1; stage <= 3; stage++)
                if (Progress.CanComplete("defense:" + stage)) CommitObjective("defense:" + stage);
            var terminal = _terminals.FirstOrDefault(t => t.InRange && !Progress.Has(t.Objective));
            if (terminal != null)
            {
                ShowPrompt(Progress.CanComplete(terminal.Objective)
                    ? ContextGlyph("attack") + " / " + terminal.Caption
                    : "TERMINAL LOCKED / " + ComputeObjective());
            }
            else if (Player.GlobalPosition.x > 3650f && !Progress.Has("phase"))
            {
                ShowPrompt("MIRAGE / PHASE THROUGH THE WHITE SERVICE MARKER / " + ContextGlyph("karate"));
            }
            else
            {
                HidePrompt();
            }
            _previous = Player.GlobalPosition;
        }

        protected override string ComputeObjective() => Progress.Current switch
        {
            "phase" => "Clear service defenders. Mirage: phase through the white service marker.",
            "signal" => "Clear processing security. Aura: resonate at the eastern scanner control.",
            "coolant" => "Clear utility defenders. Oceanus: stabilize the archive coolant intake.",
            "maintenance" => "Titan: open the damaged maintenance wall. Protect the originals.",
            "record:1" => "Clear family archive defenders. Recover original set 1 on the low gallery.",
            "record:2" => "Clear residency defenders. Recover set 2 on the upper archive gallery.",
            "record:3" => "Clear civic defenders. Recover set 3 above the maintenance return.",
            "isolate" => "Use the registry entrance console to isolate the exclusion command.",
            "defense:1" => "Recovery 1/3: defeat the first finite security formation.",
            "defense:2" => "Recovery 2/3: defeat the second finite security formation.",
            "defense:3" => "Recovery 3/3: defeat the final security formation.",
            "commit" => "Commit all recovered identities at the district access console.",
            _ => "Civilian access accepted. Extract at the eastern gate."
        };

        public bool HasObjective(string id) => Progress.Has(id);
        public bool HasCombatEvent(string id) => Progress.Has(id);
        public void CompleteCombatEvent(string id) => Progress.Complete(id);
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

        private void ClearRounds()
        {
            foreach (var r in _rounds)
                if (r != null) Destroy(r.gameObject);
            _rounds.Clear();
        }

        protected override void OnRecoveryStarting()
        {
            _recovering = true;
            _dialogue.Cancel();
            ClearRounds();
            foreach (var e in _encounters) e.ResetIncomplete();
        }

        protected override void OnRecoveryCompleted()
        {
            _previous = Player.GlobalPosition;
            _recovering = false;
        }

        protected override bool CanActivateCheckpoint(PalaceObjective shrine) => !GameplaySuspended && (shrine.name switch
        {
            "Service" => true,
            "Hall" => Progress.Has("phase"),
            "Utilities" => Progress.Has("signal"),
            "Records" => Progress.Has("maintenance"),
            "Core" => Progress.Has("record:3"),
            "District" => Progress.Has("defense:3"),
            _ => false
        });
    }
}
