using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Mission 1, "Ghost in the Gridlock", rebuilt in 3D. The route runs west to east: Garden Gate, Lantern Court
/// (the parry lesson), Blossom Alley, Market Run, Archive (hazards) and Beacon Court. Parried sentry fire
/// overloads the beacon's shield; destroying the beacon opens the dojo gate; taking the Data-Blade and
/// reaching the exit completes the mission through the campaign's usual cutscene, save and results screen.
/// </summary>
public partial class GridlockMission : Mission3D
{
    private const float Start = 0, Court = 30, Alley = 68, Market = 100, Archive = 138, Beacon = 170, Gate = 196, Blade = 204, Exit = 214, End = 222;

    /// <summary>The demolition beacon.</summary>
    public ShieldBeacon DemolitionBeacon { get; private set; }

    /// <summary>True once the beacon is destroyed and the gate open.</summary>
    public bool BeaconNeutralized { get; private set; }

    /// <summary>True once the Data-Blade has been taken.</summary>
    public bool DataBladeRecovered { get; private set; }

    private StaticBody3D _gate;
    private Node3D _blade;
    private bool _courtWarned, _bladeHint;

    /// <inheritdoc/>
    protected override int MissionNumber => 1;

    /// <inheritdoc/>
    protected override float Length => End;

    /// <inheritdoc/>
    protected override string IntroLine => T("SUBTITLE_M01_INTRO", "KAITO: They do not just take our land; they delete our soul. We will save the story.");

    /// <inheritdoc/>
    protected override string BackBuilding(float x, int i)
    {
        // The route ends in an industrial quarter: tanks and towers replace the shopfronts.
        string[] works = { "detail-tank-large", "water-tower", "chimney-large", "shipping-container-a" };
        return x < Archive ? base.BackBuilding(x, i) : "city_industrial/" + works[i % works.Length];
    }

    /// <inheritdoc/>
    protected override string FragmentLine(int number) => number switch
    {
        1 => T("SUBTITLE_M01_FRAGMENT1", "ARCHIVE LOG: The garden once marked the changing of each imperial season."),
        2 => T("SUBTITLE_M01_FRAGMENT2", "ARCHIVE LOG: The dojo sheltered historians during the first occupation."),
        _ => T("SUBTITLE_M01_FRAGMENT3", "ARCHIVE LOG: The Data-Blade holds the testimony of every erased district."),
    };

    /// <inheritdoc/>
    protected override void BuildMission()
    {
        BuildDressing();
        BuildObjectives();
        BuildSentries();
        BuildHazards();
    }

    /// <summary>Starts at the last shrine before the beacon, for play testing.</summary>
    public override bool StartAtBoss()
    {
        SkipTo(Archive + 20, System.Array.Empty<string>(), System.Array.Empty<string>());
        return true;
    }

    /// <summary>
    /// The beacon's shield only falls to parried sentry fire, so while it stands and no sentry is left near
    /// the hero, another one arrives. Without this, beating every sentry first seals the gate for good.
    /// </summary>
    private void ReinforceBeacon()
    {
        float x = Hero.Position.X;
        if (!DemolitionBeacon.Shielded || Mathf.Abs(x - DemolitionBeacon.Position.X) > ShieldBeacon.ParryRange
            || GetChildren().OfType<SentryRobot>().Any(s => s.Alive && s.Position.DistanceTo(Hero.Position) < ShieldBeacon.ParryRange))
            return;
        // On the far side of the beacon from the hero, short of the gate.
        float at = x < DemolitionBeacon.Position.X ? Mathf.Min(x + 9, Gate - 3) : x - 9;
        AddSentry(new Vector3(at, 0, -3), 90);
    }

    /// <summary>The parry lesson, the Data-Blade and the exit, by position.</summary>
    protected override void UpdateMission()
    {
        ReinforceBeacon();
        if (!_courtWarned && Hero.Position.X >= Court - 4)
        {
            _courtWarned = true;
            Say(T("SUBTITLE_M01_EVENT_3464A63EF614", "AXIOM-7: Sentry fire ahead. Time your Kinetic Parry on the shot and it becomes theirs."), 8);
        }
        if (!DataBladeRecovered && Near(_blade, 1.6f))
        {
            if (!BeaconNeutralized)
            {
                if (!_bladeHint)
                    Say(T("UI_PALACEMISSION_UPDATEMISSION_10D5C9DE", "The Data-Blade is sealed. Destroy the demolition beacon first."), 5);
                _bladeHint = true;
            }
            else
            {
                DataBladeRecovered = true;
                _blade.Visible = false;
                Say(T("SUBTITLE_M01_EVENT_B99BDF78B0FC", "DATA-BLADE SECURED. AXIOM-7: Enforcer signatures converging. Reach the extraction gate!"), 8);
                AddSentry(new Vector3(Exit, 0, -3), 100);
                AddSentry(new Vector3(Exit + 2, 0, 3), 100);
            }
        }
        if (DataBladeRecovered && Mathf.Abs(Hero.Position.X - Exit) < 1.5f && Mathf.Abs(Hero.Position.Z) < 2.5f)
            Finish(new TokyoRemembers { Name = "TokyoRemembers", Layer = 40 },
                T("SUBTITLE_M01_EVENT_3F776F8EEE75", "The dojo falls, but the resistance rises. Tokyo remembers."));
    }

    /// <summary>One parried shot near the beacon knocks down a shield charge.</summary>
    public void ParryAtBeacon() => OnParried();

    /// <inheritdoc/>
    protected override void OnParried()
    {
        if (BeaconNeutralized || !DemolitionBeacon.Shielded || Hero.Position.DistanceTo(DemolitionBeacon.Position) > ShieldBeacon.ParryRange)
            return;
        bool dropped = DemolitionBeacon.HitShield();
        Say(dropped ? T("UI_PALACEMISSION_ONPARRYDEFLECTED_BF2628A5", "BEACON SHIELD OVERLOADED. Strike it now!")
            : T("UI_PALACEMISSION_ONPARRYDEFLECTED_0B094906", "Shield charge overloaded. Parry again."), 4);
    }

    /// <summary>The line under the health bars.</summary>
    protected override string Objective()
    {
        float x = Hero.Position.X;
        if (DataBladeRecovered) return T("UI_PALACEMISSION_COMPUTEOBJECTIVE_7B84DC61", "Reach the extraction gate");
        if (BeaconNeutralized) return T("UI_PALACEMISSION_COMPUTEOBJECTIVE_0EEBE009", "Take the Data-Blade from the dojo core");
        if (x > Archive + 14)
            return DemolitionBeacon.Shielded
                ? WildfireText.Format("PALACE_BEACON_SHIELD", "BEACON SHIELD / {charges} CHARGES\nKINETIC PARRY: {ability} as nearby sentry fire lands",
                    ("charges", DemolitionBeacon.Charges), ("ability", Binding("world_defend", "Parry")))
                : T("PALACE_BEACON_EXPOSED", "Shield down—strike the beacon");
        if (x > Archive) return T("UI_PALACEMISSION_COMPUTEOBJECTIVE_06A103A8", "Descend into the archive");
        if (x > Market) return T("GRIDLOCK3D_MARKET", "Run the palace market");
        if (x > Alley) return T("GRIDLOCK3D_ALLEY", "Cross Blossom Alley");
        if (x > Court) return T("UI_PALACEMISSION_COMPUTEOBJECTIVE_6243DDA6", "Cross the Lantern Court");
        return T("UI_PALACEMISSION_COMPUTEOBJECTIVE_892492AF", "Infiltrate the Eternal Zen Dojo");
    }

    /// <summary>District signs, court lanterns and the alley's obstacles.</summary>
    private void BuildDressing()
    {
        BuildScenery();
        NeonCity.Sign(this, new Vector3(8, 4.6f, -5.4f), T("GRIDLOCK3D_SIGN_DOJO", "ETERNAL ZEN DOJO"), Gold);
        NeonCity.Sign(this, new Vector3(Court + 12, 4.6f, -5.4f), T("GRIDLOCK3D_SIGN_COURT", "LANTERN COURT"), Pink);
        NeonCity.Sign(this, new Vector3(Alley + 14, 4.6f, -5.4f), T("GRIDLOCK3D_SIGN_ALLEY", "BLOSSOM ALLEY"), Pink);
        NeonCity.Sign(this, new Vector3(Market + 14, 4.6f, -5.4f), T("GRIDLOCK3D_SIGN_MARKET", "MARKET 2157"), Cyan);
        NeonCity.Sign(this, new Vector3(Archive + 8, 4.6f, -5.4f), T("GRIDLOCK3D_SIGN_ARCHIVE", "ARCHIVE →"), Cyan);
        NeonCity.Sign(this, new Vector3(Gate, 5.2f, -5.4f), T("GRIDLOCK3D_SIGN_CORE", "DOJO CORE"), Gold);

        // Lanterns over the court.
        for (float x = Court; x < Alley; x += 6)
            foreach (float z in new[] { -4.5f, 4.5f })
                AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.35f, Height = 0.8f }, MaterialOverride = NeonCity.Glow(Gold), Position = new Vector3(x, 3.2f, z) });

        // Crates and dumpsters narrow the alley and break sight lines in the market.
        foreach ((float x, float z, string model) in new[]
        {
            (Alley + 4, -3.5f, "dumpster"), (Alley + 12, 3.5f, "dumpster"), (Alley + 22, -2.5f, "construction-barrier"),
            (Market + 8, 2.5f, "dumpster"), (Market + 18, -2.5f, "dumpster"), (Market + 28, 3.0f, "construction-barrier"),
        })
        {
            NeonCity.Place(this, "city_roads/" + model, new Vector3(x, 0, z));
            Wall(new Vector3(x, 0.8f, z), new Vector3(1.6f, 1.6f, 1.8f));
        }
    }

    /// <summary>Containers along the near side of the industrial quarter, and machinery along the back wall.</summary>
    private void BuildScenery()
    {
        foreach ((float x, float z, string model) in new[]
        {
            (Archive - 4, 9.0f, "shipping-container-a"), (Beacon - 2, 9.0f, "shipping-container-b"), (Exit - 6, 9.0f, "shipping-container-a"),
        })
            NeonCity.Place(this, "city_industrial/" + model, new Vector3(x, 0, z), 90).Scale = Vector3.One * 5;
        int i = 0;
        for (float x = Start + 12; x < End; x += 19, i++)
        {
            string model = (i % 3) switch { 0 => "barrels", 1 => "machine_generator", _ => "satelliteDish_large" };
            NeonCity.Place(this, "space_kit/" + model, new Vector3(x, 0, -5.6f), i * 35).Scale = Vector3.One * 2.2f;
            Wall(new Vector3(x, 0.8f, -5.6f), new Vector3(1.4f, 1.6f, 1.0f));
        }
    }

    /// <summary>Shrines, fragments, the beacon, the gate, the Data-Blade and the exit pad.</summary>
    private void BuildObjectives()
    {
        foreach (float x in new[] { Alley, Market + 2, Archive + 20 })
            AddShrine(x);
        AddFragment(1, new Vector3(Court + 8, 0.9f, 4.8f));
        AddFragment(2, new Vector3(Market + 18, 0.9f, -4.8f));
        AddFragment(3, new Vector3(Archive + 12, 0.9f, 4.6f));

        DemolitionBeacon = new ShieldBeacon { Name = "DemolitionBeacon", Position = new Vector3(Beacon + 12, 0, 0) };
        DemolitionBeacon.Neutralized += () =>
        {
            BeaconNeutralized = true;
            _gate.QueueFree();
            Say(T("SUBTITLE_M01_EVENT_2BE03F9AF630", "AXIOM-7: Beacon neutralized. The dojo gate is unsealed. Take the Data-Blade!"), 8);
        };
        AddChild(DemolitionBeacon);

        _gate = Wall(new Vector3(Gate, 2, 0), new Vector3(0.8f, 4, HalfWidth * 2 + 2));
        var bars = NeonCity.Glow(Pink);
        for (float z = -HalfWidth; z <= HalfWidth; z += 1.0f)
            _gate.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.2f, 4, 0.2f) }, MaterialOverride = bars, Position = new Vector3(0, 0, z) });

        _blade = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.15f, 1.6f, 0.4f) }, MaterialOverride = NeonCity.Glow(Cyan), Position = new Vector3(Blade, 1.2f, 0) };
        AddChild(_blade);
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.8f, BottomRadius = 1.8f, Height = 0.1f }, MaterialOverride = NeonCity.Glow(Gold), Position = new Vector3(Exit, 0.05f, 0) });
        NeonCity.Sign(this, new Vector3(Exit, 3.6f, -5), T("GRIDLOCK3D_SIGN_EXIT", "EXTRACTION"), Gold);
    }

    /// <summary>Sentries, grouped so each part of the route adds pressure.</summary>
    private void BuildSentries()
    {
        foreach (Vector3 at in new[]
        {
            new Vector3(22, 0, 0),
            new Vector3(Court + 14, 0, -3), new Vector3(Court + 24, 0, 3),
            new Vector3(Alley + 16, 0, 0), new Vector3(Alley + 28, 0, -2),
            new Vector3(Market + 14, 0, 0), new Vector3(Market + 30, 0, -3),
            new Vector3(Archive + 24, 0, 2),
        })
            AddSentry(at, 70);
        AddSentry(new Vector3(Beacon + 6, 0, -4), 90);
        AddSentry(new Vector3(Beacon + 16, 0, 4), 90);
        AddSentry(new Vector3(Beacon + 20, 0, -3), 90);
    }

    /// <summary>The cycling laser barrier, the surge plate and the tripwire to roll through.</summary>
    private void BuildHazards()
    {
        AddChild(new StreetHazard { Hero = Hero, Position = new Vector3(Court + 30, 0, 0), Size = new Vector2(0.5f, HalfWidth * 2), OnSeconds = 2.0f, OffSeconds = 2.2f });
        AddChild(new StreetHazard { Hero = Hero, Position = new Vector3(Archive + 6, 0, 0), Size = new Vector2(3, HalfWidth * 2), Height = 0.15f, OnSeconds = 2.4f, OffSeconds = 2.0f });
        AddChild(new StreetHazard { Hero = Hero, Position = new Vector3(Archive + 16, 0, 0), Size = new Vector2(0.25f, HalfWidth * 2), Height = 0.6f });
    }

}
