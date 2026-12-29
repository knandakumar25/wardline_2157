using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Mission 5, "Names Without Numbers", in 3D. West to east: the scanned service passage, the processing hall,
/// the utilities, three record archives, the exclusion command and its defence, the district console and the
/// exit. The rules are the 2D mission's <see cref="NamesProgress"/>. Positions are the 2D ones at one metre to
/// 80 pixels; the 2D galleries and catwalks have no counterpart on the flat street.
/// </summary>
public partial class NamesStreet : Mission3D
{
    private const float Pixel = 1 / 80f;
    private const float ServiceMarker = 3950 * Pixel, Exit = 27700 * Pixel;

    /// <summary>What has been achieved.</summary>
    public NamesProgress Progress { get; } = new();

    private readonly List<(string Gate, string Event)> _seals = new();
    private readonly List<StreetHazard> _scanners = new();
    private readonly Dictionary<string, ShieldBeacon> _consoles = new();
    private readonly List<(Node3D Body, AnimationPlayer Animation)> _civilians = new();
    private Label3D _access;
    private int _sector = -1;

    /// <inheritdoc/>
    protected override int MissionNumber => 5;

    /// <inheritdoc/>
    protected override float Length => 28000 * Pixel;

    /// <inheritdoc/>
    protected override string AbilityLabel => "Ability";

    /// <inheritdoc/>
    protected override string IntroLine => T("NAMES_INTRO", "MIRAGE: Service passage below the processing hall. White scanner light burns; wait in the dark recesses.");

    /// <inheritdoc/>
    protected override int SentryBudget => 6;

    /// <inheritdoc/>
    protected override float RetireRange => 24;

    /// <summary>A recovery console by objective, operated by striking it.</summary>
    public ShieldBeacon Console(string objective) => _consoles[objective];

    /// <inheritdoc/>
    protected override string FragmentLine(int number) => T("NAMES_FRAGMENT_" + number, number switch
    {
        1 => "CIVILIAN TESTIMONY: My daughter wrote our names inside her coat. The scanner called us a number that no longer existed.",
        2 => "CIVILIAN TESTIMONY: I repaired these water pipes for thirty years. Yesterday the district said I had never lived here.",
        _ => "CIVILIAN TESTIMONY: Keep the original. That was what my mother said. A name is more than permission to pass.",
    });

    /// <inheritdoc/>
    protected override void BuildMission()
    {
        AddShrine(500 * Pixel);
        AddShrine(4300 * Pixel, () => Progress.Has("phase"));
        AddShrine(8800 * Pixel, () => Progress.Has("signal"));
        AddShrine(12800 * Pixel, () => Progress.Has("maintenance"));
        AddShrine(19800 * Pixel, () => Progress.Has("record:3"));
        AddShrine(24500 * Pixel, () => Progress.Has("defense:3"));
        AddFragment(1, new Vector3(2650 * Pixel, 0.9f, 4.6f));
        AddFragment(2, new Vector3(10700 * Pixel, 0.9f, -4.4f));
        AddFragment(3, new Vector3(17600 * Pixel, 0.9f, 4.4f));

        Device("SignalLock", StreetGate.Kinds.Sonic, 8200, "signal");
        Device("CoolantIntake", StreetGate.Kinds.Fire, 10900, "coolant");
        Device("MaintenanceWall", StreetGate.Kinds.Rubble, 12100, "maintenance");

        AddConsole("record:1", 13900);
        AddConsole("record:2", 16350);
        AddConsole("record:3", 18300);
        AddConsole("isolate", 20300);
        AddConsole("commit", 25000);

        Seal("PhaseSeal", 4150, "phase");
        Seal("SignalSeal", 8600, "signal");
        Seal("MaintenanceSeal", 12500, "maintenance");
        Seal("FamilySeal", 15100, "record:1");
        Seal("ResidencySeal", 17400, "record:2");
        Seal("CivicSeal", 19500, "record:3");
        Seal("DefenceSeal", 24200, "defense:3");
        Seal("CommitSeal", 27400, "commit");

        foreach (float x in new[] { 1100f, 1800, 5400, 6900, 7900 })
        {
            // Six seconds: amber warning, then 1.2 seconds live, then clear.
            var scanner = new StreetHazard { Name = "Scanner" + x, Hero = Hero, Position = new Vector3(x * Pixel, 0, 0), Size = new Vector2(84 * Pixel, HalfWidth * 2), Damage = 18, OnSeconds = 1.2f, OffSeconds = 4.8f, Offset = 4.5f, WarningSeconds = 1.5f };
            AddChild(scanner);
            _scanners.Add(scanner);
        }

        BuildEncounters();
        BuildSigns();
        Hero.AbilityUsed += OnBlink;
    }

    /// <summary>A barrier that is also an objective, opened by the right ability once it may count.</summary>
    private void Device(string name, StreetGate.Kinds kind, float x, string id)
    {
        StreetGate gate = AddGate(name, kind, x * Pixel, 80 * Pixel);
        gate.Accepts = () => Progress.CanComplete(id);
        gate.Opened += () =>
        {
            if (Commit(id) && kind == StreetGate.Kinds.Fire)
                gate.Secured = true;
        };
    }

    /// <summary>A records console that a strike operates once its objective is due.</summary>
    private void AddConsole(string id, float x)
    {
        var console = new ShieldBeacon { Name = "Console" + id.Replace(':', '_'), Charges = 0, Integrity = 1, Silent = true, Accepts = () => Progress.CanComplete(id), Position = new Vector3(x * Pixel, 0, -3), Scale = Vector3.One * 0.6f };
        console.Neutralized += () => Commit(id);
        AddChild(console);
        _consoles[id] = console;
    }

    /// <summary>A membrane that opens with an objective.</summary>
    private void Seal(string name, float x, string id)
    {
        AddGate(name, StreetGate.Kinds.Membrane, x * Pixel, 0.4f);
        _seals.Add((name, id));
    }

    /// <summary>The seventeen sentry groups of three.</summary>
    private void BuildEncounters()
    {
        // the third hall group, third utility group and last archive group stand short of the barrier that needs them beaten.
        float[] xs = { 2500, 3800, 5000, 6500, 7700, 9400, 10700, 11700, 13300, 14600, 15700, 17000, 17900, 19150, 21400, 22500, 23400 };
        for (int i = 0; i < xs.Length; i++)
        {
            string id = NamesProgress.Formations[i];
            (float Offset, bool Gunner)[] members =
                id.StartsWith("service") ? new[] { (80 * Pixel, true), (240 * Pixel, true), (-120 * Pixel, false) }
                : id == "core3" ? new[] { (60 * Pixel, true), (240 * Pixel, true), (-140 * Pixel, false) }
                : new[] { (100 * Pixel, true), (270 * Pixel, false), (-120 * Pixel, false) };
            Encounters.Add(new Encounter { Id = id, X = xs[i] * Pixel, Members = members });
        }
    }

    /// <summary>Sector names, the service marker, the access notice and the waiting civilians.</summary>
    private void BuildSigns()
    {
        string[] sectors =
        {
            "SEC.01 // SUBTERRANEAN SERVICE DUCT", "SEC.02 // BIOMETRIC PROCESSING HALL", "SEC.03 // UTILITIES & ARCHIVE COOLING",
            "SEC.04 // CITIZEN IDENTITY ARCHIVES", "SEC.05 // REGISTRY CENTRAL CORE VAULT", "SEC.06 // RESTORED DISTRICT PERIMETER",
        };
        float[] at = { 400, 4400, 8900, 12900, 19900, 24600 };
        for (int i = 0; i < sectors.Length; i++)
            NeonCity.Sign(this, new Vector3(at[i] * Pixel, 3.2f, -5), sectors[i], Cyan);
        NeonCity.Sign(this, new Vector3(ServiceMarker, 2.8f, -5), T("NAMES_SERVICE_ACCESS", "MIRAGE / SERVICE ACCESS"), Colors.White);
        NeonCity.Strip(this, new Vector3(ServiceMarker, 0.08f, 0), new Vector3(0.2f, 0.08f, HalfWidth * 2), Colors.White);
        _access = NeonCity.Sign(this, new Vector3(24900 * Pixel, 3.2f, -5), T("NAMES_ACCESS_DENIED", "AMBER / IDENTITY DENIED"), Gold);
        NeonCity.Sign(this, new Vector3(Exit, 3.6f, -5), T("GRIDLOCK3D_SIGN_EXIT", "EXTRACTION"), Gold);
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.8f, BottomRadius = 1.8f, Height = 0.1f }, MaterialOverride = NeonCity.Glow(Gold), Position = new Vector3(Exit, 0.05f, 0) });
        string[] people = { "character-female-a", "character-male-b", "character-female-c" };
        float[] waiting = { 25400, 26300, 26900 };
        for (int i = 0; i < waiting.Length; i++)
        {
            var person = new Node3D { Position = new Vector3(waiting[i] * Pixel, 0, -3.5f), Rotation = new Vector3(0, Mathf.Pi / 2, 0), Scale = Vector3.One * 0.85f };
            AddChild(person);
            AnimationPlayer animation = CharacterModel.Add(person, people[i]);
            animation.Play("idle");
            _civilians.Add((person, animation));
        }
    }

    /// <inheritdoc/>
    protected override bool HasEvent(string id) => Progress.Has(id);

    /// <inheritdoc/>
    protected override void CompleteEvent(string id) => Progress.Complete(id);

    /// <inheritdoc/>
    protected override bool FirstReward(string member) => Progress.Reward(member);

    /// <summary>Groups appear in mission order; the defence groups only inside the core vault.</summary>
    protected override bool CanSpawn(Encounter encounter) => Progress.CanStartFormation(encounter.Id)
        && (!encounter.Id.StartsWith("core") || Hero.Position.X >= 19800 * Pixel && Hero.Position.X < 24200 * Pixel);

    /// <summary>Phase Blink across the white service marker is the first objective after the passage.</summary>
    private void OnBlink(string tag)
    {
        if (tag == LevelCatalog.Phase && Hero.BlinkedFrom.X < ServiceMarker && Hero.Position.X > ServiceMarker)
            Commit("phase");
    }

    /// <summary>Records an objective and speaks its line; false when it is not due.</summary>
    private bool Commit(string id)
    {
        if (!Progress.Complete(id))
            return false;
        Speech.Enqueue("names." + id.Replace(':', '_'));
        if (id != "commit")
            return true;
        NeonCity.PlayOnce(this, "res://assets/audio/names/accepted.ogg", -14);
        _access.Text = T("NAMES_ACCESS_ACCEPTED", "ACCEPTED / CIVILIAN ACCESS RESTORED");
        _access.Modulate = new Color("85dacb");
        foreach ((_, AnimationPlayer animation) in _civilians)
            animation.Play("walk");
        return true;
    }

    /// <summary>Sector lines, scanners, seals, the defence count and the exit.</summary>
    protected override void UpdateMission()
    {
        float x = Hero.Position.X;
        int sector = new[] { 4300, 8800, 12800, 19800, 24500 }.Count(edge => x >= edge * Pixel);
        if (sector != _sector)
        {
            _sector = sector;
            Speech.Enqueue("names.sector" + sector);
        }
        foreach ((string gate, string id) in _seals)
            if (Progress.Has(id))
                Gate(gate).Open();
        foreach (StreetHazard scanner in _scanners)
            scanner.Offline = Progress.Has("signal");
        for (int stage = 1; stage <= 3; stage++)
            if (Progress.CanComplete("defense:" + stage))
                Commit("defense:" + stage);
        ShieldBeacon near = _consoles.Values.FirstOrDefault(c => c.Alive && Near(c, 2.2f));
        if (near != null && !Progress.CanComplete(_consoles.First(c => c.Value == near).Key))
            Speech.Enqueue("names.hint");
        if (Progress.CanComplete("extract") && Mathf.Abs(x - Exit) < 1.6f && Mathf.Abs(Hero.Position.Z) < 2.5f)
        {
            Progress.Complete("extract");
            Finish(new NamesWithoutNumbersAftermath { Name = "NamesWithoutNumbersAftermath", Layer = 40 }, T("NAMES_OBJECTIVE_COMPLETE", "Civilian access accepted. Extract at the eastern gate."));
        }
    }

    /// <summary>The restored civilians walk home.</summary>
    public override void _PhysicsProcess(double delta)
    {
        if (Standing)
            return;
        if (!Progress.Has("commit") || Arriving)
            return;
        foreach ((Node3D person, _) in _civilians)
            person.Position = person.Position with { X = Mathf.Min(person.Position.X + 40 * Pixel * (float)delta, 27300 * Pixel) };
    }

    /// <summary>The line under a nearby console: what it does, or that it is locked.</summary>
    private string ConsolePrompt()
    {
        foreach ((string id, ShieldBeacon console) in _consoles)
        {
            if (!console.Alive || !Near(console, 2.2f))
                continue;
            if (!Progress.CanComplete(id))
                return "\n" + T("NAMES_TERMINAL_LOCKED", "TERMINAL LOCKED");
            string caption = id switch
            {
                "record:1" => "Authenticate family register",
                "record:2" => "Authenticate residency register",
                "record:3" => "Authenticate civic register",
                "isolate" => "Isolate the exclusion command",
                _ => "Commit recovered identities",
            };
            return $"\n{Binding("world_attack", "Attack")} / {T("NAMES_TERMINAL_" + id.Replace(':', '_').ToUpperInvariant(), caption)}";
        }
        return "";
    }

    /// <inheritdoc/>
    protected override string Objective()
    {
        string text = Progress.Current switch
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
            _ => "Civilian access accepted. Extract at the eastern gate.",
        };
        return T("NAMES_OBJECTIVE_" + Progress.Current.Replace(':', '_').ToUpperInvariant(), text) + ConsolePrompt();
    }
}
