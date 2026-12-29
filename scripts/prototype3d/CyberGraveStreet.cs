using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Mission 6, "Cyber-Grave Labs", in 3D. West to east: the freight sump, two gene pods in the incubation hall,
/// the coolant lines, the resonance core with its laser grid, the geothermal siphon and the vault defence. The
/// rules are the 2D mission's <see cref="CyberGraveProgress"/>. As there, a barrier or crossing may be passed
/// before the guards beyond it are beaten; it counts once they are. Positions are the 2D ones at one metre to
/// 80 pixels; the 2D gantries and catwalks have no counterpart on the flat street.
/// </summary>
public partial class CyberGraveStreet : Mission3D
{
    private const float Pixel = 1 / 80f;
    private const float LaserGrid = 15800 * Pixel, HeatVent = 17500 * Pixel, HeatEdge = 1.6f, Vault = 24600 * Pixel, Exit = 25400 * Pixel;

    /// <summary>What has been achieved.</summary>
    public CyberGraveProgress Progress { get; } = new();

    private readonly List<(string Gate, string Event)> _seals = new();
    private readonly Dictionary<string, ShieldBeacon> _pods = new();
    private readonly HashSet<string> _actions = new();
    private StreetHazard _grid, _heat;
    private float _previousX;
    private bool _armed;

    /// <inheritdoc/>
    protected override int MissionNumber => 6;

    /// <inheritdoc/>
    protected override float Length => 26000 * Pixel;

    /// <inheritdoc/>
    protected override string AbilityLabel => "Ability";

    /// <inheritdoc/>
    protected override string IntroLine => T("CYBER_GRAVE_INTRO", "AXIOM-7: Depth -400m. Bio-synthetic incubators and heavy conduits ahead. Breach perimeter and extract captives.");

    /// <inheritdoc/>
    protected override int SentryBudget => 6;

    /// <inheritdoc/>
    protected override float RetireRange => 24;

    /// <summary>A gene pod by objective, shattered by striking it.</summary>
    public ShieldBeacon Pod(string objective) => _pods[objective];

    /// <inheritdoc/>
    public override void _Ready()
    {
        base._Ready();
        _previousX = Hero.Position.X;
    }

    /// <inheritdoc/>
    protected override string FragmentLine(int number) => T("CYBER_GRAVE_FRAGMENT_" + number, number switch
    {
        1 => "DATA SLATE 01 // BIO-SYNTHESIS LOG: Subjects 401 through 480 transferred to incubation. Neural mapping running at 94%.",
        2 => "DATA SLATE 02 // GEOTHERMAL SIPHON: Overdrive reactor feeding primary conduits. Any disruption threatens structural containment.",
        _ => "DATA SLATE 03 // EXTRACTION DIRECTIVE: Evacuate all personnel. No human component may fall into enemy command hands.",
    });

    /// <inheritdoc/>
    protected override void BuildMission()
    {
        AddShrine(500 * Pixel);
        AddShrine(4500 * Pixel, () => Progress.Has("sump_breach"));
        AddShrine(9000 * Pixel, () => Progress.Has("incubation_cleared"));
        AddShrine(13500 * Pixel, () => Progress.Has("coolant_override"));
        AddShrine(18000 * Pixel, () => Progress.Has("grid_phase"));
        AddShrine(22500 * Pixel, () => Progress.Has("siphon_contain"));
        AddFragment(1, new Vector3(2450 * Pixel, 0.9f, 4.6f));
        AddFragment(2, new Vector3(11700 * Pixel, 0.9f, -4.4f));
        AddFragment(3, new Vector3(17000 * Pixel, 0.9f, 4.4f));

        AddGate("StasisBulkhead", StreetGate.Kinds.Rubble, 4000 * Pixel, 120 * Pixel);
        Barrier("CoolantVentGate", StreetGate.Kinds.Fire, 8500, 320, "coolant_override");
        Barrier("ResonanceLock", StreetGate.Kinds.Sonic, 13000, 120, "resonance_bypass");
        Seal("IncubationSeal", 8400, "incubation_cleared");
        Seal("CoolantSeal", 12900, "coolant_override");
        Seal("GridSeal", 17400, "grid_phase");
        Seal("SiphonSeal", 22400, "siphon_contain");

        AddPod("pod:1", 4900);
        AddPod("pod:2", 6500);
        AddVent("Vent1", 9600, 0);
        AddVent("Vent2", 10900, 1);
        _grid = new StreetHazard { Name = "LaserSecurity", Hero = Hero, Position = new Vector3(LaserGrid, 0, 0), Size = new Vector2(0.6f, HalfWidth * 2), Height = 3, Damage = 25, PhaseOnly = true };
        AddChild(_grid);
        // Narrower than the 2D vent, so a walking Surya can cross it within one Bulwark.
        _heat = new StreetHazard { Name = "RadiationSiphon", Hero = Hero, Position = new Vector3(HeatVent, 0, 0), Size = new Vector2(2.5f, HalfWidth * 2), Height = 0.5f, Damage = 45 };
        AddChild(_heat);

        BuildEncounters();
        BuildSigns();
        Hero.AbilityUsed += OnBlink;
    }

    /// <summary>A barrier whose opening is remembered until its objective can be completed.</summary>
    private void Barrier(string name, StreetGate.Kinds kind, float x, float depth, string id)
    {
        StreetGate gate = AddGate(name, kind, x * Pixel, depth * Pixel);
        gate.Accepts = () => Ready(id);
        gate.Opened += () =>
        {
            _actions.Add(id);
            if (kind == StreetGate.Kinds.Fire)
                gate.Secured = true;
        };
    }

    /// <summary>True when every earlier objective is done.</summary>
    private bool Ready(string id) => CyberGraveProgress.Objectives.TakeWhile(o => o != id).All(Progress.Has);

    /// <summary>A membrane that opens with an objective.</summary>
    private void Seal(string name, float x, string id)
    {
        AddGate(name, StreetGate.Kinds.Membrane, x * Pixel, 0.4f);
        _seals.Add((name, id));
    }

    /// <summary>A captive's pod; the captive steps out when it shatters.</summary>
    private void AddPod(string id, float x)
    {
        var pod = new ShieldBeacon { Name = "Pod" + id[4..], Charges = 0, Integrity = 1, Accepts = () => Progress.CanComplete(id), Position = new Vector3(x * Pixel, 0, -3), Scale = Vector3.One * 0.6f };
        pod.Neutralized += () =>
        {
            Progress.Complete(id);
            var captive = new Node3D { Position = new Vector3(x * Pixel + 1.2f, 0, -3), Scale = Vector3.One * 0.85f };
            AddChild(captive);
            CharacterModel.Add(captive, id == "pod:1" ? "character-female-c" : "character-male-c").Play("idle");
        };
        AddChild(pod);
        _pods[id] = pod;
    }

    /// <summary>A coolant jet, two seconds on and two off.</summary>
    private void AddVent(string name, float x, float offset) =>
        AddChild(new StreetHazard { Name = name, Hero = Hero, Position = new Vector3(x * Pixel, 0, 0), Size = new Vector2(48 * Pixel, HalfWidth * 2), Damage = 20, OnSeconds = 2, OffSeconds = 2, Offset = offset, WarningSeconds = 0.8f });

    /// <summary>The fifteen sentry pairs, placed where the 2D ones stand.</summary>
    private void BuildEncounters()
    {
        (float First, float Second, bool FirstGunner, bool SecondGunner)[] pairs =
        {
            (1600, 1900, true, false), (3000, 3300, true, true), (4800, 5100, false, true), (6200, 6500, true, false),
            (7400, 7700, true, true), (9800, 10100, true, false), (11200, 11500, true, true), (14200, 14500, false, true),
            (15300, 15600, true, false), (16700, 17000, true, true), (18800, 19100, true, false), (20200, 20500, true, true),
            (23200, 23500, true, false), (24000, 24300, true, true), (24800, 25100, true, false),
        };
        for (int i = 0; i < pairs.Length; i++)
        {
            (float first, float second, bool firstGunner, bool secondGunner) = pairs[i];
            float middle = (first + second) / 2;
            Encounters.Add(new Encounter
            {
                Id = CyberGraveProgress.Formations[i], X = middle * Pixel,
                Members = new[] { ((first - middle) * Pixel, firstGunner), ((second - middle) * Pixel, secondGunner) },
            });
        }
    }

    /// <summary>Sector names, the barrier labels, the vault terminal and the lift.</summary>
    private void BuildSigns()
    {
        string[] sectors =
        {
            "SEC.01 // SUBTERRANEAN FREIGHT SUMP", "SEC.02 // GENE-WARPING INCUBATION CHAMBER", "SEC.03 // CRYOGENIC COOLANT DISTRIBUTION",
            "SEC.04 // RESONANCE CONTAINMENT CORE", "SEC.05 // GEOTHERMAL SIPHON & OVERDRIVE", "SEC.06 // CENTRAL EXTRACTION VAULT",
        };
        float[] at = { 400, 4400, 8900, 13400, 17900, 22400 };
        for (int i = 0; i < sectors.Length; i++)
            NeonCity.Sign(this, new Vector3(at[i] * Pixel, 3.2f, -5), sectors[i], Cyan);
        foreach ((float x, string label) in new[]
                 { (4000f, "TITAN // SLAM"), (8500f, "OCEANUS // DOUSE"), (13000f, "AURA // RESONATE"), (15800f, "MIRAGE // PHASE ACROSS LASER"), (17500f, "SURYA // CROSS WITH BULWARK") })
            NeonCity.Sign(this, new Vector3(x * Pixel, 2.2f, -4), label, Colors.White);
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.9f, BottomRadius = 0.9f, Height = 0.4f }, MaterialOverride = NeonCity.Glow(Cyan), Position = new Vector3(Vault, 0.2f, -3) });
        NeonCity.Sign(this, new Vector3(Exit, 3.6f, -5), T("GRIDLOCK3D_SIGN_EXIT", "EXTRACTION"), Gold);
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.8f, BottomRadius = 1.8f, Height = 0.1f }, MaterialOverride = NeonCity.Glow(Gold), Position = new Vector3(Exit, 0.05f, 0) });
    }

    /// <inheritdoc/>
    protected override bool HasEvent(string id) => Progress.Has(id);

    /// <inheritdoc/>
    protected override void CompleteEvent(string id) => Progress.Complete(id);

    /// <inheritdoc/>
    protected override bool FirstReward(string member) => Progress.Reward(member);

    /// <summary>Groups appear in mission order; the defence groups only inside the vault.</summary>
    protected override bool CanSpawn(Encounter encounter) => Progress.CanStartFormation(encounter.Id)
        && (!encounter.Id.StartsWith("core") || Hero.Position.X >= 22400 * Pixel);

    /// <summary>Phase Blink across the laser grid.</summary>
    private void OnBlink(string tag)
    {
        if (tag == LevelCatalog.Phase && Ready("grid_phase") && Hero.BlinkedFrom.X < LaserGrid && Hero.Position.X > LaserGrid + 0.35f)
            _actions.Add("grid_phase");
    }

    /// <summary>Completes whatever is due, opens seals and watches the vault and the lift.</summary>
    protected override void UpdateMission()
    {
        foreach (string id in new[] { "sump_breach", "incubation_cleared", "coolant_override", "resonance_bypass", "grid_phase", "siphon_contain", "core_defense:1", "core_defense:2", "core_defense:3" })
        {
            bool needsAction = id is "coolant_override" or "resonance_bypass" or "grid_phase" or "siphon_contain";
            if (Progress.CanComplete(id) && (!needsAction || _actions.Contains(id)))
                Progress.Complete(id);
        }
        foreach ((string gate, string id) in _seals)
            if (Progress.Has(id))
                Gate(gate).Open();
        _grid.Offline = Progress.Has("grid_phase");
        _heat.Offline = Progress.Has("siphon_contain");
        float x = Hero.Position.X;
        if (Mathf.Abs(x - Vault) < 1.5f)
            Progress.Complete("vault_override");
        if (Progress.CanExtract && Mathf.Abs(x - Exit) < 1.75f && Mathf.Abs(Hero.Position.Z) < 2.5f)
            Finish(new CyberGraveAftermath { Name = "CyberGraveAftermath", Layer = 40 }, "CYBER-GRAVE LABS SECURED // CAPTIVES EVACUATED");
    }

    /// <inheritdoc/>
    public override void _PhysicsProcess(double delta)
    {
        if (Standing)
            return;
        if (!MissionComplete && !Hero.Defeated)
            CheckCrossing();
    }

    /// <summary>The heat vent counts when Surya stays behind the Bulwark from one side of it to the other.</summary>
    public void CheckCrossing()
    {
        float current = Hero.Position.X;
        bool shielded = Hero.Bulwarked;
        if (_previousX < HeatVent - HeatEdge && current >= HeatVent - HeatEdge)
            _armed = shielded;
        if (current >= HeatVent - HeatEdge && current <= HeatVent + HeatEdge && !shielded)
            _armed = false;
        if (_previousX <= HeatVent + HeatEdge && current > HeatVent + HeatEdge)
        {
            if (_armed && shielded && Ready("siphon_contain"))
                _actions.Add("siphon_contain");
            _armed = false;
        }
        _previousX = current;
    }

    /// <inheritdoc/>
    protected override void OnDefeated()
    {
        base.OnDefeated();
        _armed = false;
    }

    /// <inheritdoc/>
    protected override string Objective() => Progress.Current switch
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
        _ => "Board freight extraction lift",
    };
}
