using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Missions 7 to 12 in 3D. They share one shape: four ability barriers or crossings and a laser grid along the
/// street with sentry pairs between them, then a three-phase boss with its backup waves, terminals and the
/// exit. <see cref="LaterSpec"/> holds what differs; the rules are each 2D mission's progress record. As in 2D,
/// a barrier or crossing may be passed before the guards beyond it are beaten; it counts once they are. One
/// metre is 80 of the 2D pixels; the 2D raised platforms have no counterpart on the flat street.
/// </summary>
public partial class LaterStreet : Mission3D
{
    private const float Pixel = 1 / 80f, HeatEdge = 1.6f, Arena = 20400 * Pixel;

    /// <summary>Which mission, 7 to 12; set by the scene.</summary>
    [Export] public int Number { get; set; } = 7;

    /// <summary>The mission's layout and rules.</summary>
    public LaterSpec Spec => _spec ??= LaterMissions.Get(Number);

    /// <summary>The boss while the fight is on.</summary>
    public GuardianBoss Boss { get; private set; }

    private LaterSpec _spec;
    private readonly HashSet<string> _actions = new();
    private readonly HashSet<float> _visited = new();
    private readonly List<(string Gate, string Event)> _seals = new();
    private readonly List<(float X, MeshInstance3D Marker)> _terminals = new();
    private StreetHazard _grid, _heat;
    private float _previousX;
    private bool _armed;

    /// <inheritdoc/>
    protected override int MissionNumber => Number;

    /// <inheritdoc/>
    protected override float Length => Spec.Width * Pixel;

    /// <inheritdoc/>
    protected override string AbilityLabel => "Ability";

    /// <inheritdoc/>
    protected override string IntroLine => Spec.Intro.Key == "" ? Spec.Intro.English : T(Spec.Intro.Key, Spec.Intro.English);

    /// <inheritdoc/>
    protected override int SentryBudget => 6;

    /// <inheritdoc/>
    protected override float RetireRange => 24;

    /// <inheritdoc/>
    public override void _Ready()
    {
        base._Ready();
        _previousX = Hero.Position.X;
    }

    /// <inheritdoc/>
    protected override string FragmentLine(int number) => T(Spec.FragmentKey + number, Spec.Fragments[number - 1].Text);

    /// <inheritdoc/>
    protected override void BuildMission()
    {
        LaterRules rules = Spec.Rules;
        foreach ((float x, string need) in Spec.Shrines)
            AddShrine(x * Pixel, need == null ? null : () => rules.Has(need));
        for (int i = 0; i < Spec.Fragments.Length; i++)
            AddFragment(i + 1, new Vector3(Spec.Fragments[i].X * Pixel, 0.9f, i % 2 == 0 ? 4.5f : -4.4f));

        foreach ((string name, StreetGate.Kinds kind, float x, string id) in Spec.Gates)
        {
            StreetGate gate = AddGate(name, kind, x * Pixel, (kind == StreetGate.Kinds.Fire ? 320 : 120) * Pixel);
            gate.Accepts = () => Ready(id);
            gate.Opened += () =>
            {
                _actions.Add(id);
                if (kind == StreetGate.Kinds.Fire)
                    gate.Secured = true;
            };
            string who = kind == StreetGate.Kinds.Fire ? "OCEANUS // DOUSE" : kind == StreetGate.Kinds.Rubble ? "TITAN // SLAM" : "AURA // RESONATE";
            NeonCity.Sign(this, new Vector3(x * Pixel, 2.2f, -4), who, Colors.White);
        }

        // The same five barriers as the 2D missions, each opening with its objective.
        foreach ((float x, int index) in new[] { (4000f, 0), (9800f, 3), (15800f, 6), (20300f, 8), (24600f, 11) })
        {
            string name = "Seal" + index;
            AddGate(name, StreetGate.Kinds.Membrane, x * Pixel, 0.4f);
            _seals.Add((name, rules.Objectives[index]));
        }

        foreach ((float x, float offset) in Spec.Vents)
            AddChild(new StreetHazard { Name = "Vent" + x, Hero = Hero, Position = new Vector3(x * Pixel, 0, 0), Size = new Vector2(48 * Pixel, HalfWidth * 2), Damage = 20, OnSeconds = 2, OffSeconds = 2, Offset = offset, WarningSeconds = 0.8f });
        _grid = new StreetHazard { Name = "LaserGrid", Hero = Hero, Position = new Vector3(Spec.Laser.X * Pixel, 0, 0), Size = new Vector2(0.6f, HalfWidth * 2), Height = 3, Damage = Spec.Laser.Damage, PhaseOnly = true };
        AddChild(_grid);
        NeonCity.Sign(this, new Vector3(Spec.Laser.X * Pixel, 2.2f, -4), "MIRAGE // PHASE ACROSS LASER", Colors.White);
        // Narrower than the 2D vent, so a walking Surya can cross it within one Bulwark.
        _heat = new StreetHazard { Name = "HeatVent", Hero = Hero, Position = new Vector3(Spec.Heat.X * Pixel, 0, 0), Size = new Vector2(2.5f, HalfWidth * 2), Height = 0.5f, Damage = 45 };
        AddChild(_heat);
        NeonCity.Sign(this, new Vector3(Spec.Heat.X * Pixel, 2.2f, -4), "SURYA // CROSS WITH BULWARK", Colors.White);

        foreach ((string id, float first, float second, bool firstGunner, bool secondGunner) in Spec.Groups)
        {
            float middle = (first + second) / 2;
            Encounters.Add(new Encounter
            {
                Id = id, X = middle * Pixel,
                Members = new[] { ((first - middle) * Pixel, firstGunner), ((second - middle) * Pixel, secondGunner) },
            });
        }

        foreach ((float x, string text) in Spec.Sectors)
            NeonCity.Sign(this, new Vector3(x * Pixel, 3.2f, -5), text, Spec.SectorColour);
        foreach (float x in Spec.Terminals)
        {
            var marker = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.9f, BottomRadius = 0.9f, Height = 0.4f }, MaterialOverride = NeonCity.Glow(Gold), Position = new Vector3(x * Pixel, 0.2f, -3) };
            AddChild(marker);
            _terminals.Add((x, marker));
        }
        float exit = Spec.Exit * Pixel;
        NeonCity.Sign(this, new Vector3(exit, 3.6f, -5), T("GRIDLOCK3D_SIGN_EXIT", "EXTRACTION"), Gold);
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.8f, BottomRadius = 1.8f, Height = 0.1f }, MaterialOverride = NeonCity.Glow(Gold), Position = new Vector3(exit, 0.05f, 0) });

        Hero.AbilityUsed += OnBlink;
    }

    /// <inheritdoc/>
    public override bool StartAtBoss()
    {
        SkipTo(Arena + 0.5f, Spec.Groups.Where(g => !Spec.Waves.Contains(g.Id)).Select(g => "encounter:" + g.Id),
            Spec.Rules.Objectives.TakeWhile(o => !o.StartsWith(Spec.BossPrefix)));
        return true;
    }

    /// <summary>True when every earlier objective is done.</summary>
    private bool Ready(string id) => Spec.Rules.Objectives.TakeWhile(o => o != id).All(Spec.Rules.Has);

    /// <summary>True once the boss is beaten.</summary>
    private bool BossBeaten => Spec.Rules.Has(Spec.BossPrefix + ":3");

    /// <inheritdoc/>
    protected override bool HasEvent(string id) => Spec.Rules.Has(id);

    /// <inheritdoc/>
    protected override void CompleteEvent(string id) => Spec.Rules.Complete(id);

    /// <inheritdoc/>
    protected override bool FirstReward(string member) => Spec.Rules.Reward(member);

    /// <summary>Groups appear in mission order; the boss's waves only inside the arena.</summary>
    protected override bool CanSpawn(Encounter encounter) => Spec.Rules.CanStartFormation(encounter.Id)
        && (!Spec.Waves.Contains(encounter.Id) || Hero.Position.X >= Arena);

    /// <summary>The boss's backup arrives however many sentries are already out.</summary>
    protected override bool Essential(Encounter encounter) => Spec.Waves.Contains(encounter.Id);

    /// <summary>Phase Blink across the laser grid.</summary>
    private void OnBlink(string tag)
    {
        float grid = Spec.Laser.X * Pixel;
        if (tag == LevelCatalog.Phase && Ready(Spec.Laser.Event) && Hero.BlinkedFrom.X < grid && Hero.Position.X > grid + 0.35f)
            _actions.Add(Spec.Laser.Event);
    }

    /// <summary>Completes whatever is due, then handles seals, the boss, terminals and the exit.</summary>
    protected override void UpdateMission()
    {
        LaterRules rules = Spec.Rules;
        foreach (string id in rules.Objectives)
        {
            // The boss, the terminals and the exit complete their own objectives.
            if (id.StartsWith(Spec.BossPrefix) || id == Spec.TerminalObjective || id == "extract" || !rules.CanComplete(id))
                continue;
            bool needsAction = id == Spec.Laser.Event || id == Spec.Heat.Event || Spec.Gates.Any(g => g.Event == id);
            if (!needsAction || _actions.Contains(id))
                rules.Complete(id);
        }
        foreach ((string gate, string id) in _seals)
            if (rules.Has(id))
                Gate(gate).Open();
        _grid.Offline = rules.Has(Spec.Laser.Event);
        _heat.Offline = rules.Has(Spec.Heat.Event);

        // The boss's backup hits softer than street sentries: with its volleys the fight was too hard.
        foreach (SentryRobot sentry in Spec.Waves.SelectMany(Defenders))
            sentry.Power = 0.6f;

        // The boss's backup follows the fight: it arrives just ahead of the hero and is never retired.
        if (Boss != null)
            foreach (Encounter wave in Encounters.Where(e => Spec.Waves.Contains(e.Id)))
                wave.X = wave.Active ? Hero.Position.X : Mathf.Min(Hero.Position.X + 9, 24300 * Pixel);

        float x = Hero.Position.X;
        if (Boss == null && !BossBeaten && x >= Arena && Ready(Spec.BossPrefix + ":1"))
            SpawnBoss();
        foreach ((float at, MeshInstance3D marker) in _terminals)
        {
            bool open = Spec.TerminalObjective == null ? BossBeaten : rules.CanComplete(Spec.TerminalObjective);
            if (open && Mathf.Abs(x - at * Pixel) < 1.5f && _visited.Add(at))
                marker.MaterialOverride = NeonCity.Glow(Cyan);
        }
        bool visited = _visited.Count == _terminals.Count;
        if (visited && Spec.TerminalObjective != null)
            rules.Complete(Spec.TerminalObjective);
        if (visited && rules.CanExtract() && Mathf.Abs(x - Spec.Exit * Pixel) < 1.75f && Mathf.Abs(Hero.Position.Z) < 2.5f)
            Finish(Aftermath(), Spec.Completion);
    }

    /// <summary>The mission's ending cutscene, the same one the 2D mission plays.</summary>
    private CanvasLayer Aftermath()
    {
        CanvasLayer scene = Number switch
        {
            7 => new FoundryForgeAftermath(),
            8 => new StratosDocksAftermath(),
            9 => new SpireOuterHullAftermath(),
            10 => new CyberNexusAftermath(),
            11 => new ApexBastionAftermath(),
            _ => new JudgmentDayAftermath(),
        };
        scene.Name = scene.GetType().Name;
        scene.Layer = 40;
        return scene;
    }

    /// <summary>Act II and the campaign end on their own result screens.</summary>
    protected override void ShowResults(CyberVictoryScorecard scorecard, int score, int combo, string operative)
    {
        if (Number == 7)
            scorecard.ShowActIIScorecard(score, combo, operative);
        else if (Number == 12)
            scorecard.ShowCampaignCompleteScorecard(score, combo, operative);
        else
            base.ShowResults(scorecard, score, combo, operative);
    }

    /// <summary>The name the achievement rules use for the boss whose phases start with this prefix.</summary>
    public static string AchievementName(string bossPrefix) => bossPrefix switch
    {
        "boss_phase" => "IgnisColossusBoss2D",
        "aero_guardian_phase" => "AeroCenturionBoss2D",
        "spire_sentinel_phase" => "SpireSentinelBoss2D",
        "nexus_overseer_phase" => "NexusOverseerBoss2D",
        "bastion_praetor_phase" => "BastionPraetorBoss2D",
        "void_commander_phase" => "VoidCommanderBoss2D",
        _ => "",
    };

    /// <inheritdoc/>
    protected override GuardianStats BossStats => Spec.Boss;

    /// <summary>Brings the boss on.</summary>
    private void SpawnBoss()
    {
        Boss = new GuardianBoss { Name = Spec.Boss.Name, Stats = Spec.Boss, Hero = Hero, Position = new Vector3(21800 * Pixel, 0, -1) };
        Boss.Advance = phase =>
        {
            // No health left is a kill: the last sentries fail with him instead of holding him up.
            if (phase == 3)
            {
                string last = Spec.Waves[^1];
                foreach (SentryRobot sentry in Defenders(last).ToArray())
                    sentry.TakeHit(10000);
                Spec.Rules.Complete("encounter:" + last);
            }
            if (!Spec.Rules.Complete($"{Spec.BossPrefix}:{phase}"))
                return false;
            if (phase == 3)
            {
                Defeated += 5;
                GameAchievements.Instance?.BossDefeated(AchievementName(Spec.BossPrefix));
            }
            return true;
        };
        AddChild(Boss);
        Boss.Resume(1 + new[] { 1, 2 }.Count(phase => Spec.Rules.Has($"{Spec.BossPrefix}:{phase}")));
    }

    /// <inheritdoc/>
    public override void _PhysicsProcess(double delta)
    {
        if (!Standing && !MissionComplete && !Hero.Defeated)
            CheckCrossing();
    }

    /// <summary>The heat vent counts when Surya stays behind the Bulwark from one side of it to the other.</summary>
    public void CheckCrossing()
    {
        float vent = Spec.Heat.X * Pixel, current = Hero.Position.X;
        bool shielded = Hero.Bulwarked;
        if (_previousX < vent - HeatEdge && current >= vent - HeatEdge)
            _armed = shielded;
        if (current >= vent - HeatEdge && current <= vent + HeatEdge && !shielded)
            _armed = false;
        if (_previousX <= vent + HeatEdge && current > vent + HeatEdge)
        {
            if (_armed && shielded && Ready(Spec.Heat.Event))
                _actions.Add(Spec.Heat.Event);
            _armed = false;
        }
        _previousX = current;
    }

    /// <summary>A defeat during the boss fight removes the boss; the phases already beaten stay beaten.</summary>
    protected override void OnDefeated()
    {
        base.OnDefeated();
        _armed = false;
        if (Boss == null || BossBeaten)
            return;
        Boss.Withdraw();
        Boss = null;
    }

    /// <inheritdoc/>
    protected override string Objective()
    {
        string current = Spec.Rules.Objectives.FirstOrDefault(id => !Spec.Rules.Has(id)) ?? "extract";
        string text = Spec.Texts.GetValueOrDefault(current, "");
        if (Boss is { Alive: true })
            text += $"\n{Boss.Title} {Boss.Health:0}/{Spec.Boss.Health:0}"
                + (Boss.Waiting ? "\nSHIELDED: DEFEAT THE SENTRIES" : "");
        return text;
    }
}
