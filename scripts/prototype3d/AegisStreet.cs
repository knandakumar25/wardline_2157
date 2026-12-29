using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Mission 4, "Shattered Aegis", in 3D and the end of Act I. West to east: the approach interlock, Surya Prime
/// and two Bulwark crossings, the heat works, the gun deck, Mirage's and Aura's curtain, the Voss fight and the
/// border crossing. The rules are the 2D mission's <see cref="AegisProgress"/>. Positions are the 2D ones at
/// one metre to 80 pixels; the 2D climbs to the gun deck have no counterpart on the flat street.
/// </summary>
public partial class AegisStreet : Mission3D
{
    private const float Pixel = 1 / 80f;
    private const float PracticeBeam = 17400 * Pixel, Exit = 27700 * Pixel;

    /// <summary>What has been achieved.</summary>
    public AegisProgress Progress { get; } = new();

    /// <summary>The boss while the fight is on.</summary>
    public VossBoss Boss { get; private set; }

    private readonly List<(string Gate, string Event)> _seals = new();
    private readonly List<(StreetHazard Vent, bool Thermal)> _vents = new();
    private readonly List<StreetHazard> _curtains = new();
    private readonly Dictionary<string, ShieldBeacon> _controls = new();
    private readonly List<Node3D> _civilians = new();
    private float _previousX;
    private bool _practiceArmed, _liveArmed;

    /// <inheritdoc/>
    protected override int MissionNumber => 4;

    /// <inheritdoc/>
    protected override float Length => 28000 * Pixel;

    /// <inheritdoc/>
    protected override string AbilityLabel => "Ability";

    /// <inheritdoc/>
    protected override string IntroLine => "AXIOM-7: Reach Surya. Secure the heat works, disable the gun deck, and breach the inner curtain.";

    /// <inheritdoc/>
    protected override int SentryBudget => 4;

    /// <inheritdoc/>
    protected override float SpawnRange => 8;

    /// <inheritdoc/>
    protected override float RetireRange => 19;

    /// <summary>A fortress control by name, operated by striking it.</summary>
    public ShieldBeacon Control(string name) => _controls[name];

    /// <summary>Builds the mission, then plays the arrival cinematic over it.</summary>
    public override void _Ready()
    {
        base._Ready();
        _previousX = Hero.Position.X;
        Arrive(new ShatteredAegisIntro { Name = "ShatteredAegisIntro", Layer = 40 });
    }

    /// <inheritdoc/>
    protected override string BackBuilding(float x, int i)
    {
        string[] works = { "detail-tank-large", "water-tower", "chimney-large", "shipping-container-a" };
        return x >= 8000 * Pixel && x < 17000 * Pixel ? "city_industrial/" + works[i % works.Length] : base.BackBuilding(x, i);
    }

    /// <inheritdoc/>
    protected override string FragmentLine(int number) => number switch
    {
        1 => "ARCHIVE: Every gun watches a road inside the border.",
        2 => "ARCHIVE: The coolant map serves homes as well as weapons. Spare the district.",
        _ => "ARCHIVE: Crossing permits expired before their holders reached the wall.",
    };

    /// <inheritdoc/>
    protected override void BuildMission()
    {
        BuildObjectives();
        BuildHazards();
        BuildEncounters();
        AddRecruit("Surya Prime", 6400 * Pixel, () => Progress.CanComplete("recruit:surya"), () => Progress.Has("lesson:bulwark"));
        Hero.AbilityUsed += OnBlink;
    }

    /// <summary>Shrines, fragments, controls, ability targets, seals and the exit.</summary>
    private void BuildObjectives()
    {
        AddShrine(3950 * Pixel, () => Progress.Has("interlock:approach"));
        AddShrine(7850 * Pixel, () => Progress.Has("crossing:bulwark"));
        AddShrine(11900 * Pixel, () => Progress.Has("coolant:intake"));
        AddShrine(16850 * Pixel, () => Progress.Has("guns:western"));
        AddShrine(20750 * Pixel, () => Progress.Has("curtain:inner") && Boss == null);
        AddShrine(21100 * Pixel, () => Progress.Has("curtain:inner") && Boss == null);
        AddShrine(25100 * Pixel, () => Progress.Has("boss:voss"));
        AddFragment(1, new Vector3(2900 * Pixel, 0.9f, 4.6f));
        AddFragment(2, new Vector3(14650 * Pixel, 0.9f, -4.4f));
        AddFragment(3, new Vector3(19600 * Pixel, 0.9f, 4.4f));

        AddControl("ApproachControl", 3750, "interlock:approach");
        Target("CoolantIntake", StreetGate.Kinds.Fire, 11400, "coolant:intake");
        Target("GunCoolant", StreetGate.Kinds.Fire, 15900, "guns:western");
        Target("MaintenanceBreach", StreetGate.Kinds.Rubble, 16100, "guns:western");
        Target("InnerController", StreetGate.Kinds.Sonic, 20300, "curtain:inner");
        AddControl("CrossingControl", 24550, "crossing:open").Neutralized += OpenCrossing;

        Seal("ApproachInterlock", 3900, "interlock:approach");
        Seal("SuryaLessonInterlock", 7800, "crossing:bulwark");
        Seal("ThermalInterlock", 11800, "coolant:intake");
        Seal("GunInterlock", 16750, "guns:western");
        Seal("BlinkPracticeInterlock", 17600, "lesson:blink");
        Seal("CurtainInterlock", 20500, "curtain:inner");
        Seal("BorderWall", 24800, "crossing:open");
        // Stands open until the Voss fight shuts it behind the hero.
        AddGate("ArenaDoor", StreetGate.Kinds.Membrane, 21400 * Pixel, 0.4f).Open();

        NeonCity.Sign(this, new Vector3(Exit, 3.6f, -5), T("GRIDLOCK3D_SIGN_EXIT", "EXTRACTION"), Gold);
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.8f, BottomRadius = 1.8f, Height = 0.1f }, MaterialOverride = NeonCity.Glow(Gold), Position = new Vector3(Exit, 0.05f, 0) });
    }

    /// <summary>A control that a strike operates once its objective is due.</summary>
    private ShieldBeacon AddControl(string name, float x, string id)
    {
        var control = new ShieldBeacon { Name = name, Charges = 0, Integrity = 1, Silent = true, Accepts = () => Progress.CanComplete(id), Position = new Vector3(x * Pixel, 0, -3), Scale = Vector3.One * 0.6f };
        control.Neutralized += () => Progress.Complete(id);
        AddChild(control);
        _controls[name] = control;
        return control;
    }

    /// <summary>A barrier that is also an objective, opened by the right ability once it may count.</summary>
    private void Target(string name, StreetGate.Kinds kind, float x, string id)
    {
        StreetGate gate = AddGate(name, kind, x * Pixel, 80 * Pixel);
        gate.Accepts = () => Progress.CanComplete(id);
        gate.Opened += () =>
        {
            if (Progress.Complete(id) && kind == StreetGate.Kinds.Fire)
                gate.Secured = true;
        };
    }

    /// <summary>A membrane that opens with an event.</summary>
    private void Seal(string name, float x, string id)
    {
        AddGate(name, StreetGate.Kinds.Membrane, x * Pixel, 0.4f);
        _seals.Add((name, id));
    }

    /// <summary>The Bulwark vents, heat vents, practice beam and the three curtains.</summary>
    private void BuildHazards()
    {
        AddVent("BulwarkPractice", 6900, 0, false, 0);
        AddVent("BulwarkLive", 7450, 30, false, 0);
        AddVent("MaintenanceHeat", 8650, 30, true, 0);
        AddVent("ThermalPulseA", 9450, 30, true, 0);
        AddVent("ThermalPulseB", 10250, 30, true, 2);
        AddVent("GunCoolantHeat", 15700, 30, true, 0);
        foreach (float x in new[] { 17400f, 18300, 19300, 19950 })
        {
            bool practice = x == 17400;
            var curtain = new StreetHazard { Name = "Curtain" + x, Hero = Hero, Position = new Vector3(x * Pixel, 0, 0), Size = new Vector2(0.6f, HalfWidth * 2), Height = 3, Damage = practice ? 0 : 25, PhaseOnly = !practice };
            AddChild(curtain);
            _curtains.Add(curtain);
        }
    }

    /// <summary>One cycling heat vent.</summary>
    private void AddVent(string name, float x, float damage, bool thermal, float offset)
    {
        var vent = new StreetHazard { Name = name, Hero = Hero, Position = new Vector3(x * Pixel, 0, 0), Size = new Vector2(140 * Pixel, HalfWidth * 2), Damage = damage, OnSeconds = 2, OffSeconds = 2, Offset = offset };
        AddChild(vent);
        _vents.Add((vent, thermal));
    }

    /// <summary>The fourteen sentry groups.</summary>
    private void BuildEncounters()
    {
        float[][] centres = { new[] { 900f, 2100, 3250 }, new[] { 4700f, 5800 }, new[] { 8400f, 9700, 10850 }, new[] { 12600f, 14000, 15200 }, new[] { 17700f, 18700, 20100 } };
        for (int sector = 0; sector < centres.Length; sector++)
            for (int group = 0; group < centres[sector].Length; group++)
                Encounters.Add(new Encounter
                {
                    Id = $"s{sector + 1}-{group + 1}", X = centres[sector][group] * Pixel,
                    Members = new[] { (160 * Pixel, true), (330 * Pixel, false), (-100 * Pixel, false) },
                });
    }

    /// <inheritdoc/>
    public override bool StartAtBoss()
    {
        // CompleteEvent takes encounter ids with their prefix here, as the progress record lists them.
        SkipTo(21550 * Pixel, AegisProgress.Encounters, AegisProgress.Objectives.TakeWhile(o => o != "boss:voss"));
        return true;
    }

    /// <inheritdoc/>
    protected override bool HasEvent(string id) => Progress.Has(id);

    /// <inheritdoc/>
    protected override void CompleteEvent(string id) => Progress.Complete(id);

    /// <inheritdoc/>
    protected override bool FirstReward(string member) => Progress.Reward(member);

    /// <summary>Patrols stand down during the boss fight and after the crossing opens.</summary>
    protected override bool CanSpawn(Encounter encounter) => Boss == null && !Progress.Has("boss:voss");

    /// <summary>Objective groups appear whatever the budget says.</summary>
    protected override bool Essential(Encounter encounter) => encounter.Id is "s1-3" or "s2-1" or "s2-2" or "s3-3" or "s4-3" or "s5-3";

    /// <summary>Phase Blink across the practice beam is Mirage's lesson.</summary>
    private void OnBlink(string tag)
    {
        if (tag == LevelCatalog.Phase && Hero.BlinkedFrom.X < PracticeBeam && Hero.Position.X > PracticeBeam + 0.35f)
            Progress.Complete("lesson:blink");
    }

    /// <summary>Speaks one of the mission's recorded beats.</summary>
    private void Beat(string id) => Speech.Enqueue("aegis." + id);

    /// <summary>Seals, vents, story beats, the boss and the exit.</summary>
    protected override void UpdateMission()
    {
        float x = Hero.Position.X;
        Beat("handoff");
        if (Recruited("Surya Prime") && Progress.Complete("recruit:surya"))
        {
            Beat("surya");
            Beat("recruit");
            Beat("practice");
        }
        if (Progress.Has("guns:western"))
            foreach (string name in new[] { "GunCoolant", "MaintenanceBreach" })
            {
                StreetGate gate = Gate(name);
                gate.Accepts = null;
                gate.Secured = true;
                gate.Open();
            }
        foreach ((string gate, string id) in _seals)
            if (Progress.Has(id))
                Gate(gate).Open();
        foreach ((StreetHazard vent, bool thermal) in _vents)
            vent.Offline = Progress.Has("crossing:open") || thermal && Progress.Has("coolant:intake");
        foreach (StreetHazard curtain in _curtains)
            curtain.Offline = Progress.Has("curtain:inner");
        if (x > 14900 * Pixel && !Progress.Has("guns:western"))
        {
            Beat("ocean_route");
            Beat("titan_route");
        }
        if (x > 19000 * Pixel && !Progress.Has("curtain:inner"))
            Beat("aura");
        if (Boss == null && x > 21500 * Pixel && Progress.CanComplete("boss:voss"))
            SpawnBoss();
        if (!Progress.CanExtract)
            return;
        if (x > 26200 * Pixel)
            Beat("home");
        if (Mathf.Abs(x - Exit) < 1.6f && Mathf.Abs(Hero.Position.Z) < 2.5f)
            Finish(null, "ACT I COMPLETE / CROSSING OPEN. BRING THEM HOME.");
    }

    /// <summary>The phase Voss had reached when the hero last fell.</summary>
    private int _vossPhase = 1;

    /// <summary>Shuts the arena and brings Voss on.</summary>
    private void SpawnBoss()
    {
        Gate("ArenaDoor").Close();
        Boss = new VossBoss { Name = "Voss", Hero = Hero, Position = new Vector3(23200 * Pixel, 3.6f, -1) };
        Boss.PhaseChanged += phase => Beat("phase" + phase);
        Boss.Defeated += () =>
        {
            if (!Progress.Complete("boss:voss"))
                return;
            // Voss's war machine is the boss the achievements call Vanguard-X.
            GameAchievements.Instance?.BossDefeated("CyberBossMech2D");
            Gate("ArenaDoor").Open();
            if (Progress.Reward("boss:voss"))
                Defeated += 5;
            Beat("defeat");
            Beat("kaito");
            Boss = null;
        };
        AddChild(Boss);
        Boss.Resume(_vossPhase);
        Beat("arena");
    }

    /// <summary>The wall comes down and the families walk home.</summary>
    private void OpenCrossing()
    {
        Beat("crossing");
        string[] people = { "character-female-a", "character-male-b", "character-female-c", "character-male-c" };
        for (int i = 0; i < 8; i++)
        {
            var person = new Node3D { Position = new Vector3((25100 + i * 140) * Pixel, 0, i % 2 == 0 ? -3.5f : 3.5f), Rotation = new Vector3(0, Mathf.Pi / 2, 0), Scale = Vector3.One * 0.85f };
            AddChild(person);
            CharacterModel.Add(person, people[i % people.Length]).Play("walk");
            _civilians.Add(person);
        }
    }

    /// <inheritdoc/>
    protected override void OnDefeated()
    {
        base.OnDefeated();
        _practiceArmed = _liveArmed = false;
        if (Boss == null)
            return;
        foreach (string beat in new[] { "arena", "phase2", "phase3" })
            Speech.Forget("aegis." + beat);
        // A beaten phase stays beaten.
        _vossPhase = Boss.Phase;
        Boss.Withdraw();
        Boss = null;
        Gate("ArenaDoor").Open();
    }

    /// <summary>Civilians walk and Bulwark crossings are judged.</summary>
    public override void _PhysicsProcess(double delta)
    {
        if (Standing || MissionComplete || Arriving || Hero.Defeated)
            return;
        foreach (Node3D person in _civilians)
            person.Position = person.Position with { X = Mathf.Min(person.Position.X + 78 * Pixel * (float)delta, 27300 * Pixel) };
        CheckCrossings();
    }

    /// <summary>A crossing counts when Surya stays behind the Bulwark from one side of a vent to the other.</summary>
    public void CheckCrossings()
    {
        CheckCrossing(6900 * Pixel, "lesson:bulwark", ref _practiceArmed);
        CheckCrossing(7450 * Pixel, "crossing:bulwark", ref _liveArmed);
        _previousX = Hero.Position.X;
    }

    /// <summary>Arms at the near edge, disarms if the Bulwark drops inside and counts at the far edge.</summary>
    private void CheckCrossing(float x, string id, ref bool armed)
    {
        const float Edge = 100 * Pixel;
        bool shielded = Hero.Bulwarked;
        float current = Hero.Position.X;
        if (_previousX < x - Edge && current >= x - Edge)
            armed = shielded;
        if (current >= x - Edge && current <= x + Edge && !shielded)
            armed = false;
        if (_previousX <= x + Edge && current > x + Edge)
        {
            if (armed && shielded)
                Progress.Complete(id);
            armed = false;
        }
    }

    /// <inheritdoc/>
    protected override string Objective()
    {
        string id = Progress.CurrentObjective;
        string english = id switch
        {
            "interlock:approach" => "Secure approach defenders, then attack the interlock.",
            "recruit:surya" => "Defeat both road formations. Reach Surya at the shelter.",
            "lesson:bulwark" => "SURYA: Bulwark across the practice vent; stay protected until the far platform.",
            "crossing:bulwark" => "SURYA: Recover, then Bulwark across the live vent.",
            "coolant:intake" => "SURYA: Cross maintenance heat. OCEANUS: Clear intake defenders and douse the coolant intake.",
            "guns:western" => "Clear gun defenders. OCEANUS: Upper coolant line; TITAN: Lower maintenance breach.",
            "lesson:blink" => "MIRAGE: Stand beside the blue practice curtain, face right and Blink through.",
            "curtain:inner" => "MIRAGE: Blink each separated curtain. AURA: Clear defenders and pulse the far controller.",
            "boss:voss" => Boss?.Shielded == true ? "Destroy both power pylons; avoid marked defense lanes."
                : "Defeat Voss: parry, absorb or dodge missiles; attack the lowered core during cyan recovery.",
            "crossing:open" => "KAITO: Open the crossing first. Attack its amber control.",
            _ => "Crossing secured. Walk with the civilians to extraction.",
        };
        string text = T("AEGIS_OBJECTIVE_" + id.Replace(':', '_').ToUpperInvariant(), english);
        if (Boss != null)
            text += $"\nVOSS {Boss.Health:0}/{VossBoss.MaxHealth:0}";
        return text + LessonPrompt();
    }

    /// <summary>Act I ends on its own results screen.</summary>
    protected override void ShowResults(CyberVictoryScorecard scorecard, int score, int combo, string operative) =>
        scorecard.ShowActScorecard(score, combo, operative);
}
