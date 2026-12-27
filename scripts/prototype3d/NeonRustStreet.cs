using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Mission 3, "Neon Rust and Data Dust", in 3D. West to east: three shipments to free (slam, douse, pulse), two
/// uplinks, the relay's couplers and reinforcements, then the blackout, Mirage Blade and an escape through laser
/// curtains only Phase Blink can cross. Aura Phoenicia joins on the way. The rules are the 2D mission's
/// <see cref="NeonRustProgress"/>. Positions are the 2D ones at one metre to 80 pixels; the 2D tower climb,
/// drops and service decks have no counterpart on the flat street.
/// </summary>
public partial class NeonRustStreet : Mission3D
{
    /// <inheritdoc/>
    protected override bool Rainy => true;

    private const float Pixel = 1 / 80f;
    private const float PracticeBeam = 40500 * Pixel, Exit = 47700 * Pixel;

    /// <summary>What has been achieved.</summary>
    public NeonRustProgress Progress { get; } = new();

    /// <inheritdoc/>
    protected override int MissionNumber => 3;

    /// <inheritdoc/>
    protected override float Length => 48000 * Pixel;

    /// <inheritdoc/>
    protected override string AbilityLabel => "Ability";

    /// <inheritdoc/>
    protected override string IntroLine => "AXIOM-7: Comm towers are broadcasting denial of service. Reach the relay and black out their patrol network.";

    /// <inheritdoc/>
    protected override int SentryBudget => 6;

    /// <inheritdoc/>
    protected override float RetireRange => 19;

    /// <summary>The groups stand close together, so each appears later than in the earlier missions.</summary>
    protected override float SpawnRange => 8;

    /// <inheritdoc/>
    protected override bool Essential(Encounter encounter) => NeonRustProgress.RequiredEncounters.Contains("encounter:" + encounter.Id);

    /// <summary>Builds the mission, then plays the arrival cinematic over it.</summary>
    public override void _Ready()
    {
        base._Ready();
        Arrive(new NeonRustIntro { Name = "NeonRustIntro", Layer = 40 });
    }

    /// <inheritdoc/>
    protected override string BackBuilding(float x, int i)
    {
        string[] works = { "detail-tank-large", "water-tower", "chimney-large", "shipping-container-a" };
        return x < 17600 * Pixel || x >= 28000 * Pixel ? "city_industrial/" + works[i % works.Length] : base.BackBuilding(x, i);
    }

    /// <inheritdoc/>
    protected override string FragmentLine(int number) => number switch
    {
        1 => T("NR_FRAGMENT_1", "ARCHIVE: Every crate carries a stolen name. The manifests remember."),
        2 => T("NR_FRAGMENT_2", "ARCHIVE: West uplink sold the city's voices as patrol coordinates."),
        _ => T("NR_FRAGMENT_3", "ARCHIVE: In the blackout, the first unscheduled train went home."),
    };

    /// <inheritdoc/>
    protected override void BuildMission()
    {
        BuildObjectives();
        BuildHazards();
        BuildEncounters();
        AddRecruit("Aura Phoenicia", 18700 * Pixel, () => Progress.Has("shipment:runoff"), () => Progress.Has("lesson:aura"),
            "AURA PHOENICIA: Their denial-of-service hums in C-flat. Offended, honestly. Let me answer it.",
            "AXIOM-7: Aura Phoenicia has joined. Her Harmonic Pulse can open sonic locks, like the door at the tower.");
        AddRecruit("Mirage Blade", 40150 * Pixel, () => Progress.CommsBlackedOut, () => Progress.Has("lesson:mirage"),
            "MIRAGE BLADE: Patrols are blind. The route to the Border Fortress is open. Moving before you finish applauding.",
            "AXIOM-7: Mirage Blade has joined. His Phase Blink slips through laser fields that would kill anyone else.");
        Hero.AbilityUsed += OnBlink;
    }

    /// <summary>Shrines, fragments, the shipments, uplinks, couplers, relay and exit.</summary>
    private void BuildObjectives()
    {
        foreach ((float x, string needs) in new[]
        {
            (5850f, "barrier:insertion"), (11850f, "shipment:freight"), (17850f, "shipment:runoff"), (21900f, "lesson:aura"),
            (27900f, "uplink:west"), (34900f, "uplink:east"), (40900f, "lesson:mirage"),
        })
            AddShrine(x * Pixel, () => Progress.Has(needs));
        AddFragment(1, new Vector3(8350 * Pixel, 0.9f, 4.6f));
        AddFragment(2, new Vector3(25050 * Pixel, 0.9f, -4.4f));
        AddFragment(3, new Vector3(45350 * Pixel, 0.9f, 4.4f));

        Target("CollapsedWall", StreetGate.Kinds.Rubble, 1500, "barrier:insertion");
        Target("FreightShipment", StreetGate.Kinds.Rubble, 11400, "shipment:freight");
        Target("RunoffShipment", StreetGate.Kinds.Fire, 17300, "shipment:runoff");
        // Fire cannot block the street, so an interlock holds it until the douse counts.
        Seal("RunoffInterlock", 17600);
        Target("AuraPracticeLock", StreetGate.Kinds.Sonic, 19500, "lesson:aura");
        Target("HarmonicShipment", StreetGate.Kinds.Sonic, 27200, "shipment:harmonic");
        Target("WestUplink", StreetGate.Kinds.Sonic, 27600, "uplink:west");
        Target("EastUplink", StreetGate.Kinds.Sonic, 34550, "uplink:east");
        Target("WestCoupler", StreetGate.Kinds.Sonic, 36900, "coupler:west");
        Target("EastCoupler", StreetGate.Kinds.Sonic, 37900, "coupler:east");
        Target("CommRelay", StreetGate.Kinds.Sonic, 39700, "relay:central").Opened +=
            () => Say("AURA PHOENICIA: Listen. That is what a free city sounds like. Comm grid down.", 8);
        Seal("PracticeInterlock", 40800);

        foreach ((float x, string text) in new[] { (1500f, "SCRAPYARD"), (17300f, "RUNOFF"), (27600f, "WEST UPLINK"), (34550f, "EAST UPLINK"), (39700f, "COMM RELAY") })
            NeonCity.Sign(this, new Vector3(x * Pixel, 5.2f, -4.4f), WildfireText.Get("NR3D_SIGN_" + text.Replace(' ', '_'), text), Cyan);
        NeonCity.Sign(this, new Vector3(Exit, 3.6f, -5), T("GRIDLOCK3D_SIGN_EXIT", "EXTRACTION"), Gold);
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.8f, BottomRadius = 1.8f, Height = 0.1f }, MaterialOverride = NeonCity.Glow(Gold), Position = new Vector3(Exit, 0.05f, 0) });
    }

    /// <summary>A barrier that is also an objective, opened by the right ability once it may count.</summary>
    private StreetGate Target(string name, StreetGate.Kinds kind, float x, string id)
    {
        StreetGate gate = AddGate(name, kind, x * Pixel, 90 * Pixel);
        gate.Accepts = () => Progress.CanComplete(id);
        gate.Opened += () =>
        {
            if (!Progress.Complete(id))
                return;
            if (kind == StreetGate.Kinds.Fire)
                gate.Secured = true;
            Say(T("NR_DONE_" + id.Replace(':', '_').ToUpperInvariant(), "AXIOM-7: Target secured. Proceed to the next objective."), 5);
        };
        return gate;
    }

    /// <summary>A membrane the mission opens.</summary>
    private void Seal(string name, float x) => AddGate(name, StreetGate.Kinds.Membrane, x * Pixel, 0.4f);

    /// <summary>Cooling fires, the cycling tower lasers, the practice beam and the three escape curtains.</summary>
    private void BuildHazards()
    {
        foreach (float x in new[] { 13700f, 15900 })
            AddGate($"CoolingFire{x}", StreetGate.Kinds.Fire, x * Pixel, 2);
        foreach (float x in new[] { 29900f, 31400, 32900 })
            AddChild(new StreetHazard { Hero = Hero, Position = new Vector3(x * Pixel, 0, 0), Size = new Vector2(0.25f, HalfWidth * 2), Damage = 25, OnSeconds = 2, OffSeconds = 2.2f });
        AddChild(new StreetHazard { Name = "PracticeBeam", Hero = Hero, Position = new Vector3(PracticeBeam, 0, 0), Size = new Vector2(0.4f, HalfWidth * 2), Damage = 0 });
        foreach (float x in new[] { 43800f, 45000, 46600 })
            AddChild(new StreetHazard { Name = $"Curtain{x}", Hero = Hero, Position = new Vector3(x * Pixel, 0, 0), Size = new Vector2(0.6f, HalfWidth * 2), Height = 3, Damage = 25, PhaseOnly = true });
    }

    /// <summary>The thirty sentry groups; objective groups hold a seal shut until beaten.</summary>
    private void BuildEncounters()
    {
        float[][] centres =
        {
            new[] { 800f, 2800, 4400 }, new[] { 6600f, 8000, 9400, 10600 }, new[] { 12400f, 14300, 16200 }, new[] { 20100f, 20900 },
            new[] { 22500f, 23900, 25300, 26500 }, new[] { 28400f, 29800, 31300, 32800, 33800 },
            new[] { 35400f, 36400, 37400, 38200, 39000 }, new[] { 43200f, 44400, 45800, 47200 },
        };
        for (int sector = 0; sector < centres.Length; sector++)
            for (int group = 0; group < centres[sector].Length; group++)
            {
                string id = $"s{sector + 1}-{group + 1}";
                float x = centres[sector][group];
                (float, bool)[] members = group % 2 == 1
                    ? new[] { (120f, true), (300f, false), (-80f, false), (390f, true) }
                    : new[] { (100f, true), (270f, false), (-70f, false) };
                Encounters.Add(new Encounter { Id = id, X = x * Pixel, Members = members.Select(m => (m.Item1 * Pixel, m.Item2)).ToArray() });
                if (NeonRustProgress.RequiredEncounters.Contains("encounter:" + id))
                    Seal("CombatSeal_" + id, x + 470);
            }
    }

    /// <inheritdoc/>
    protected override bool HasEvent(string id) => Progress.Has(id);

    /// <inheritdoc/>
    protected override void CompleteEvent(string id) => Progress.Complete(id);

    /// <inheritdoc/>
    protected override bool FirstReward(string member) => Progress.Reward(member);

    /// <summary>Relay reinforcements wait for their couplers.</summary>
    protected override bool CanSpawn(Encounter encounter) => Progress.CanComplete("encounter:" + encounter.Id);

    /// <summary>Phase Blink across the practice beam is Mirage's lesson.</summary>
    private void OnBlink(string tag)
    {
        if (tag == LevelCatalog.Phase && Recruited("Mirage Blade") && Hero.BlinkedFrom.X < PracticeBeam && Hero.Position.X > PracticeBeam + 0.35f)
            Progress.Complete("lesson:mirage");
    }

    /// <summary>Records recruits, opens seals and checks the exit.</summary>
    protected override void UpdateMission()
    {
        if (Recruited("Aura Phoenicia"))
            Progress.Complete("recruit:aura");
        if (Recruited("Mirage Blade"))
            Progress.Complete("recruit:mirage");
        foreach (string id in NeonRustProgress.RequiredEncounters)
            if (Progress.Has(id))
                Gate("CombatSeal_" + id["encounter:".Length..]).Open();
        if (Progress.Has("shipment:runoff"))
            Gate("RunoffInterlock").Open();
        if (Progress.Has("lesson:mirage"))
            Gate("PracticeInterlock").Open();
        if (Progress.CanExtract && Mathf.Abs(Hero.Position.X - Exit) < 1.6f && Mathf.Abs(Hero.Position.Z) < 2.5f)
            Finish(new NeonRustAftermath { Name = "NeonRustAftermath", Layer = 40 },
                T("NR_COMPLETE", "MISSION COMPLETE / SHIPMENTS HIJACKED. COMM GRID BLACKED OUT."));
    }

    /// <inheritdoc/>
    protected override string Objective()
    {
        (string key, string english) = Progress.Objective;
        string target = key switch
        {
            "BREACH" => "barrier:insertion", "FREIGHT" => "shipment:freight", "RUNOFF" => "shipment:runoff",
            "PRACTICE" => "lesson:aura", "CARGO" => "shipment:harmonic", "WEST" => "uplink:west",
            "EAST" => "uplink:east", "COUPLER_W" => "coupler:west", "COUPLER_E" => "coupler:east",
            "REINFORCE" or "RELAY" => "relay:central", _ => "",
        };
        string instruction = target.Length > 0 ? Guidance(target) : T("NR_" + key + "_LOCAL", english);
        if (key is "PHASE" or "ESCAPE")
            instruction += " / " + Binding("world_defend", "Ability");
        return WildfireText.Interpolate("UI_NEONRUSTMISSION_COMPUTEOBJECTIVE_DD0F3113", $"{Progress.Shipments}/3 CARGO  {Progress.Uplinks}/2 UPLINKS\n{instruction}")
            + LessonPrompt();
    }

    /// <summary>What to do at a target: its name, defenders still standing and whose ability opens it.</summary>
    private string Guidance(string id)
    {
        bool slam = id is "barrier:insertion" or "shipment:freight", douse = id == "shipment:runoff";
        string blockers = string.Join(", ", NeonRustProgress.Defenders(id).Where(d => !Progress.Has(d))
            .Select(d => d["encounter:".Length..] + ": " + Remaining(d["encounter:".Length..])));
        return T("NR_TARGET_" + id.Replace(':', '_').ToUpperInvariant(), id.Replace(':', ' ').ToUpperInvariant()) + "\n"
            + (blockers.Length > 0 ? T("NR_LOCAL_DEFENDERS", "LOCAL DEFENDERS / {groups}").Replace("{groups}", blockers) + "\n" : "")
            + T("NR_USE_" + (douse ? "DOUSE" : slam ? "SLAM" : "RESONATE"),
                slam ? "Apex Titan / Slam" : douse ? "Oceanus / Tidal Torrent" : "Aura Phoenicia / Harmonic Pulse")
            + " / " + Binding("world_defend", "Ability");
    }
}
