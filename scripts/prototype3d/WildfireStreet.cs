using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Mission 2, "The Concrete Wildfire", in 3D. Six sectors west to east: evacuation road, burning blocks (Oceanus
/// joins and douses fires), overpass, biometric compound (three spires whose shields fall with their defenders),
/// Titan's breach (Apex Titan joins and slams rubble) and the siege battery. Three civilian groups must reach
/// shelter. The rules are the 2D mission's <see cref="WildfireProgress"/>. Positions are the 2D ones at one
/// metre to 80 pixels; the 2D moving platforms and climbs have no counterpart on the flat street.
/// </summary>
public partial class WildfireStreet : Mission3D
{
    private const float Pixel = 1 / 80f;
    private const float BatteryRange = 17, StrikeWarning = 2.4f, StrikeRadius = 1.8f, StrikeDamage = 32;
    private const float Exit = 35100 * Pixel;

    /// <summary>One civilian group.</summary>
    private sealed class Rescue
    {
        /// <summary>Name used by the progress ledger and what must be done first.</summary>
        public string Id;
        public string[] Conditions;

        /// <summary>The fire across its route, if any.</summary>
        public StreetGate Fire;

        /// <summary>The family and shelter.</summary>
        public StreetShelter Shelter;
    }

    /// <summary>What has been achieved.</summary>
    public WildfireProgress Progress { get; } = new();

    private readonly List<Rescue> _rescues = new();
    private readonly List<(ShieldBeacon Beacon, string Encounter)> _spires = new();
    private readonly List<ShieldBeacon> _relays = new();
    private readonly float[][] _lanes =
    {
        new float[] { 2600, 3250 }, new float[] { 7450, 8100 }, new float[] { 18000, 18650 },
        new float[] { 22200, 22850 }, new float[] { 26100, 26750 }, new float[] { 28900, 31700 },
    };
    private ShieldBeacon _core;
    private MeshInstance3D _strike;
    private float _strikeLeft, _strikeWait = 3;

    /// <inheritdoc/>
    protected override int MissionNumber => 2;

    /// <inheritdoc/>
    protected override float Length => 35800 * Pixel;

    /// <inheritdoc/>
    protected override string AbilityLabel => "Ability";

    /// <inheritdoc/>
    protected override string IntroLine => T("WF_INTRO", "AXIOM-7: Secure three civilian routes, disable the biometric spires, and silence the siege battery.");

    /// <summary>The siege battery's core.</summary>
    public ShieldBeacon Core => _core;

    /// <summary>The two power relays.</summary>
    public IReadOnlyList<ShieldBeacon> Relays => _relays;

    /// <summary>The three scanner spires.</summary>
    public IReadOnlyList<ShieldBeacon> Spires => _spires.Select(s => s.Beacon).ToList();

    /// <summary>True while a shell is on its way.</summary>
    public bool Shelling => _strikeLeft > 0;

    /// <summary>Builds the mission, then plays the arrival cinematic over it.</summary>
    public override void _Ready()
    {
        base._Ready();
        Arrive(new ConcreteWildfireIntro { Name = "ConcreteWildfireIntro", Layer = 40 });
    }

    /// <inheritdoc/>
    protected override string BackBuilding(float x, int i)
    {
        string[] works = { "detail-tank-large", "water-tower", "chimney-large", "shipping-container-a" };
        bool industrial = x >= 11000 * Pixel && x < 16200 * Pixel || x >= 28300 * Pixel;
        return industrial ? "city_industrial/" + works[i % works.Length] : base.BackBuilding(x, i);
    }

    /// <inheritdoc/>
    protected override string FragmentLine(int number) => number switch
    {
        1 => T("WF_FRAGMENT_1", "LOG: They fenced our neighbourhoods one street at a time, calling each fence temporary."),
        2 => T("WF_FRAGMENT_2", "LOG: The scanner spires read faces, not names. We started wearing each other's."),
        _ => T("WF_FRAGMENT_3", "LOG: Zone 4 held four thousand families. The census says forty."),
    };

    /// <inheritdoc/>
    protected override void BuildMission()
    {
        foreach ((float x, string key, string english) in new[]
        {
            (400f, "WF_SECTOR_ROAD", "01 / EVACUATION ROAD"), (5400f, "WF_SECTOR_BLOCKS", "02 / BURNING RESIDENTIAL BLOCKS"),
            (11000f, "WF_SECTOR_OVERPASS", "03 / BROKEN OVERPASS"), (16200f, "WF_SECTOR_COMPOUND", "04 / BIOMETRIC COMPOUND"),
            (24800f, "WF_SECTOR_BREACH", "05 / TITAN'S BREACH"), (28300f, "WF_SECTOR_BATTERY", "06 / SIEGE BATTERY AND EXTRACTION"),
        })
            NeonCity.Sign(this, new Vector3(x * Pixel + 8, 5.2f, -4.4f), T(key, english), Cyan);

        AddShrine(5400 * Pixel);
        AddShrine(16000 * Pixel, () => Progress.Has("route:overpass"));
        AddShrine(24800 * Pixel);
        AddShrine(28300 * Pixel);
        AddFragment(1, new Vector3(8500 * Pixel, 0.9f, 4.6f));
        AddFragment(2, new Vector3(13350 * Pixel, 0.9f, -4.4f));
        AddFragment(3, new Vector3(21300 * Pixel, 0.9f, 4.4f));

        Barrier("OceanusPracticeFire", StreetGate.Kinds.Fire, 6100, 180);
        Barrier("FireCorridor1", StreetGate.Kinds.Fire, 6700, 320);
        Barrier("ResidentialRouteFire", StreetGate.Kinds.Fire, 9850, 180);
        Barrier("FireCorridor2", StreetGate.Kinds.Fire, 10700, 300);
        Barrier("OverpassRouteFire", StreetGate.Kinds.Fire, 15600, 150);
        Barrier("SpireFire", StreetGate.Kinds.Fire, 22900, 280);
        Barrier("Membrane", StreetGate.Kinds.Membrane, 24400, 60);
        Barrier("TitanPracticeRubble", StreetGate.Kinds.Rubble, 25500, 140).Opened += () => Progress.Complete("barrier:lesson");
        Barrier("DefendedRubble", StreetGate.Kinds.Rubble, 27200, 140).Opened += () => Progress.Complete("barrier:approach");
        Barrier("MembraneRubble", StreetGate.Kinds.Rubble, 33100, 150).Opened += () => Progress.Complete("barrier:final");

        foreach ((string id, float x, int count) in new[]
        {
            ("road-parry", 1200f, 2), ("road-dash", 3500f, 3), ("residential-entry", 7350f, 3), ("residential-roofs", 8750f, 3),
            ("residential-route", 9550f, 3), ("overpass-west", 12100f, 2), ("overpass-center", 13300f, 2), ("overpass-east", 14500f, 2),
            ("overpass-exit", 15500f, 3), ("compound-barricade", 16800f, 3), ("spire-street", 17550f, 4), ("compound-approach", 18800f, 3),
            ("spire-tower", 20500f, 4), ("compound-descent", 22000f, 3), ("spire-courtyard", 23400f, 4), ("breach-approach", 26500f, 3),
            ("breach-defense", 27600f, 4), ("battery-approach", 29500f, 3), ("battery-reinforcements", 31000f, 4), ("extraction-guard", 33800f, 3),
        })
        {
            var members = Enumerable.Range(0, count).Select(i => ((i - (count - 1) * 0.5f) * 1.5f, i % 2 == 0)).ToArray();
            Encounters.Add(new Encounter { Id = id, X = x * Pixel, Members = members, Manual = id == "battery-reinforcements" });
        }

        AddSpire("BiometricSpire1", "street", 17600);
        AddSpire("BiometricSpire2", "tower", 20500);
        AddSpire("BiometricSpire3", "courtyard", 23400);

        _core = new ShieldBeacon { Name = "Core", Integrity = 210, Charges = 2, Position = new Vector3(30800 * Pixel, 0, 0) };
        _core.Neutralized += () =>
        {
            if (!Progress.Complete("battery:core"))
                return;
            StopShelling();
            Say(T("WF_BATTERY_DOWN", "Battery destroyed. Break the final barrier and secure the last evacuation route."), 7);
        };
        AddChild(_core);
        AddRelay("west", new Vector3((30800 - 460) * Pixel, 0, -3.5f));
        AddRelay("east", new Vector3((30800 + 460) * Pixel, 0, 3.5f));

        AddRescue("residential", 9650, "ResidentialRouteFire", "encounter:residential-route");
        AddRescue("overpass", 15380, "OverpassRouteFire", "encounter:overpass-exit");
        AddRescue("extraction", 33300, null, "encounter:extraction-guard", "barrier:final", "battery:core");

        AddRecruit("Oceanus", 5700 * Pixel, null, null,
            "OCEANUS: As long as I draw breath, they will not relocate us like cargo in our own city. The tide rises HERE.",
            T("WF_OCEANUS_LESSON", "AXIOM-7: Oceanus has joined. Practice Tidal Torrent on the isolated vent, then secure the residential route."));
        AddRecruit("Apex Titan", 25000 * Pixel, null, null,
            "APEX TITAN: Nobody crosses me today, little ones. When the shells come, stand close. I am the wall they hit.",
            T("WF_TITAN_LESSON", "AXIOM-7: Apex Titan has joined. Practice Tectonic Slam on the safe rubble before the defended breach."));

        _strike = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = StrikeRadius, BottomRadius = StrikeRadius, Height = 0.06f }, MaterialOverride = NeonCity.Glow(new Color(1.0f, 0.6f, 0.3f)), Visible = false };
        AddChild(_strike);
        NeonCity.Sign(this, new Vector3(Exit, 3.6f, -5), T("GRIDLOCK3D_SIGN_EXIT", "EXTRACTION"), Gold);
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.8f, BottomRadius = 1.8f, Height = 0.1f }, MaterialOverride = NeonCity.Glow(Gold), Position = new Vector3(Exit, 0.05f, 0) });
    }

    /// <summary>Adds a barrier at a 2D position and width.</summary>
    private StreetGate Barrier(string name, StreetGate.Kinds kind, float x, float width) => AddGate(name, kind, x * Pixel, width * Pixel);

    /// <summary>Adds a scanner spire; destroying all three opens the membrane.</summary>
    private void AddSpire(string name, string id, float x)
    {
        var spire = new ShieldBeacon { Name = name, Charges = 1, Position = new Vector3(x * Pixel, 0, -2.5f) };
        spire.Neutralized += () =>
        {
            if (!Progress.Complete("spire:" + id) || Progress.Spires < 3)
                return;
            Gate("Membrane").Open();
            Say(T("WF_MEMBRANE", "OCEANUS: The membrane is falling. Move, all of you, now!"), 7);
        };
        AddChild(spire);
        _spires.Add((spire, "spire-" + id));
    }

    /// <summary>Adds a power relay; each lowers the core's shield and the first calls reinforcements.</summary>
    private void AddRelay(string id, Vector3 position)
    {
        var relay = new ShieldBeacon { Name = "Relay_" + id, Charges = 0, Position = position, Scale = Vector3.One * 0.7f };
        relay.Neutralized += () =>
        {
            if (!Progress.Complete("relay:" + id))
                return;
            _core.HitShield();
            Encounter help = Encounters.First(e => e.Manual);
            if (!help.Active && !Progress.Has("encounter:" + help.Id))
                Spawn(help);
        };
        AddChild(relay);
        _relays.Add(relay);
    }

    /// <summary>Adds a civilian group.</summary>
    private void AddRescue(string id, float x, string fire, params string[] conditions)
    {
        var shelter = new StreetShelter { Name = "Rescue_" + id, Position = new Vector3(x * Pixel, 0, -3.6f) };
        AddChild(shelter);
        _rescues.Add(new Rescue { Id = id, Conditions = conditions, Fire = fire == null ? null : Gate(fire), Shelter = shelter });
    }

    /// <summary>Spire shields, rescue routes and the exit.</summary>
    protected override void UpdateMission()
    {
        float x = Hero.Position.X;
        foreach ((ShieldBeacon beacon, string id) in _spires)
            if (beacon.Shielded && Progress.Has("encounter:" + id))
                beacon.HitShield();
        foreach (Rescue rescue in _rescues)
        {
            if (Progress.Has("route:" + rescue.Id) || !rescue.Conditions.All(Progress.Has) || rescue.Fire is { Cleared: false })
                continue;
            if (rescue.Fire != null)
                rescue.Fire.Secured = true;
            Progress.Complete("route:" + rescue.Id);
        }
        if (Progress.CanExtract && Mathf.Abs(x - Exit) < 1.6f && Mathf.Abs(Hero.Position.Z) < 2.5f)
        {
            StopShelling();
            Finish(new WildfireAftermath { Name = "WildfireAftermath", Layer = 40 },
                T("WF_COMPLETE", "MISSION COMPLETE / ALL EVACUEES SAFE. BATTERY SILENCED."));
        }
    }

    /// <inheritdoc/>
    protected override bool HasEvent(string id) => Progress.Has(id);

    /// <inheritdoc/>
    protected override void CompleteEvent(string id) => Progress.Complete(id);

    /// <inheritdoc/>
    protected override bool FirstReward(string member) => Progress.Reward(member);

    /// <inheritdoc/>
    protected override void OnDefeated()
    {
        base.OnDefeated();
        _strikeLeft = 0;
        _strikeWait = 3;
        _strike.Visible = false;
    }

    /// <summary>Civilians walk and shells fall.</summary>
    public override void _PhysicsProcess(double delta)
    {
        if (Standing || MissionComplete || Arriving || Hero.Defeated)
            return;
        float step = (float)delta;
        foreach (Rescue rescue in _rescues)
            if (Progress.Has("route:" + rescue.Id) && rescue.Shelter.Walk(step) && Progress.Complete("rescue:" + rescue.Id))
                Say(T("WF_GROUP_SAFE", "Civilian group evacuated. Shelter route secured."), 5);
        Shell(step);
    }

    /// <summary>The battery marks the ground near the hero in its lanes, then strikes it.</summary>
    public void Shell(float delta)
    {
        if (Progress.Has("battery:core"))
            return;
        if (_strikeLeft > 0)
        {
            _strikeLeft -= delta;
            if (_strikeLeft > 0)
                return;
            _strike.Visible = false;
            _strikeWait = 3.5f;
            NeonCity.PlayOnce(this, StandInAssets.Explosion, -8);
            foreach (StreetHero hero in Hero.Party)
                if (new Vector2(hero.Position.X - _strike.Position.X, hero.Position.Z - _strike.Position.Z).Length() < StrikeRadius)
                    hero.TakeDamage(StrikeDamage);
            return;
        }
        _strikeWait -= delta;
        if (_strikeWait > 0)
            return;
        foreach (float[] lane in _lanes)
        {
            if (Hero.Position.X < lane[0] * Pixel || Hero.Position.X > lane[1] * Pixel)
                continue;
            _strike.Position = new Vector3(Hero.Position.X, 0.08f, Hero.Position.Z);
            _strike.Visible = true;
            _strikeLeft = StrikeWarning;
        }
    }

    /// <summary>Ends the shelling for good.</summary>
    private void StopShelling()
    {
        _strikeLeft = 0;
        _strike.Visible = false;
    }

    /// <summary>What a civilian group is waiting for.</summary>
    private string Status(Rescue rescue)
    {
        if (Progress.Has("rescue:" + rescue.Id))
            return T("WF_SHELTER_SAFE", "EVACUATED / SHELTER REACHED");
        if (Progress.Has("route:" + rescue.Id))
            return T("WF_SHELTER_MOVING", "CIVILIANS MOVING / ENTERING SHELTER");
        string defence = rescue.Conditions.FirstOrDefault(id => id.StartsWith("encounter:") && !Progress.Has(id));
        if (defence != null)
            return T("WF_RESCUE_DEFENDERS", "{count} LOCAL DEFENDERS / {group}")
                .Replace("{count}", Remaining(defence[10..]).ToString()).Replace("{group}", defence[10..]);
        if (rescue.Conditions.Any(id => id.StartsWith("barrier:") && !Progress.Has(id)))
            return T("WF_RESCUE_BARRIER", "ROUTE BLOCKED / APEX TITAN: SLAM / {ability}").Replace("{ability}", Binding("world_defend", "Ability"));
        if (rescue.Conditions.Any(id => !Progress.Has(id)))
            return T("WF_RESCUE_BATTERY", "ROUTE UNDER FIRE / DESTROY THE SIEGE BATTERY CORE");
        if (rescue.Fire is { Cleared: false })
            return T("WF_RESCUE_FIRE", "ROUTE FIRE / OCEANUS: TIDAL TORRENT / {ability}").Replace("{ability}", Binding("world_defend", "Ability"));
        return T("WF_RESCUE_READY", "ROUTE SAFE / PREPARING EVACUATION");
    }

    /// <inheritdoc/>
    protected override string Objective()
    {
        float x = Hero.Position.X / Pixel;
        (string key, string english) =
            x < 5200 ? ("ROAD", "Follow the evacuation road; parry cyan rounds and dash between cover")
            : !Progress.Has("rescue:residential") ? ("RESIDENTIAL", "Residential shelter: defeat guards and douse the route fire")
            : !Progress.Has("rescue:overpass") ? ("OVERPASS", "Cross the overpass; clear guards and fire at the east shelter")
            : Progress.Spires < 3 ? ("SPIRES", "Defeat each spire's defenders, then destroy its exposed scanner")
            : x < 25500 && !Progress.Has("barrier:lesson") ? ("TITAN", "Recruit Apex Titan beyond the membrane; practice Slam on the safe wall")
            : !Progress.Has("battery:core") ? ("BATTERY", "Destroy both battery relays, then the exposed core")
            : !Progress.Has("barrier:final") ? ("FINAL_WALL", "Break the final barrier with Titan's Tectonic Slam")
            : !Progress.Has("rescue:extraction") ? ("FINAL_RESCUE", "Defeat extraction guards and secure the last civilian group")
            : ("EXTRACT", "All civilians safe. Reach extraction");
        string text = T("WF_OBJECTIVE_" + key, english);
        Rescue waiting = _rescues.FirstOrDefault(r => !Progress.Has("rescue:" + r.Id));
        if (waiting != null && key is "RESIDENTIAL" or "OVERPASS" or "FINAL_RESCUE")
            text = waiting.Id.ToUpperInvariant() + " / " + Status(waiting);
        if (key == "SPIRES")
        {
            var (beacon, id) = _spires.FirstOrDefault(s => s.Beacon.Alive);
            if (beacon != null)
                text = id + " / " + (beacon.Shielded
                    ? T("WF_SPIRE_DEFENSE", "SPIRE SHIELD / {group}\n{count} LOCAL DEFENDERS REMAIN").Replace("{group}", id).Replace("{count}", Remaining(id).ToString())
                    : T("WF_SPIRE_EXPOSED", "SPIRE EXPOSED / STRIKE THE SCANNER"));
        }
        if (!Progress.Has("battery:core") && Mathf.Abs(Hero.Position.X - _core.Position.X) < BatteryRange)
            text += $"\n{T("WF_BATTERY", "SIEGE BATTERY")} {_core.Remaining:0}/210 | {T("WF_RELAYS", "RELAYS")} {_relays.Count(r => !r.Alive)}/2\n"
                + (Shelling ? T("WF_BATTERY_SHELLING", "SHELLING — leave the orange markers")
                    : T("WF_BATTERY_RECOVERY", "RECOVERY — attack the relays / exposed core"));
        text += LessonPrompt();
        return $"{T("WF_EVAC", "EVAC")} {Progress.Rescued}/3 | {T("WF_SPIRES", "SPIRES")} {Progress.Spires}/3\n{text}";
    }
}
