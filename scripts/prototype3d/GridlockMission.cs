using System.Collections.Generic;
using Godot;

namespace Wardline;

/// <summary>
/// Mission 1, "Ghost in the Gridlock", rebuilt in 3D. The route runs west to east: Garden Gate, Lantern Court
/// (the parry lesson), Blossom Alley, Market Run, Archive (hazards) and Beacon Court. Parried sentry fire
/// overloads the beacon's shield; destroying the beacon opens the dojo gate; taking the Data-Blade and
/// reaching the exit completes the mission through the campaign's usual cutscene, save and results screen.
/// </summary>
public partial class GridlockMission : Node3D
{
    private const float Start = 0, Court = 30, Alley = 68, Market = 100, Archive = 138, Beacon = 170, Gate = 196, Blade = 204, Exit = 214, End = 222;
    private const float HalfWidth = 6.0f;
    private static readonly Vector3 CameraOffset = new(0, 19, 15);
    private static readonly Color Cyan = new(0.25f, 0.95f, 1.0f), Pink = new(1.0f, 0.25f, 0.75f), Gold = new(1.0f, 0.75f, 0.25f);

    /// <summary>The player's hero.</summary>
    public StreetHero Hero { get; private set; }

    /// <summary>The demolition beacon.</summary>
    public ShieldBeacon DemolitionBeacon { get; private set; }

    /// <summary>True once the beacon is destroyed and the gate open.</summary>
    public bool BeaconNeutralized { get; private set; }

    /// <summary>True once the Data-Blade has been taken.</summary>
    public bool DataBladeRecovered { get; private set; }

    /// <summary>True once the exit has been reached.</summary>
    public bool MissionComplete { get; private set; }

    /// <summary>Where a defeated hero returns.</summary>
    public Vector3 Checkpoint { get; private set; } = new(Start + 2, 0, 0);

    private readonly List<(Node3D Marker, float X)> _shrines = new();
    private readonly List<Node3D> _fragments = new();
    private Camera3D _camera;
    private StaticBody3D _gate;
    private Node3D _blade;
    private ProgressBar _health, _shield;
    private Label _objective, _dialogue;
    private Control _pause;
    private CyberVictoryScorecard _scorecard;
    private float _dialogueLeft, _respawn;
    private int _found, _defeated, _parries;
    private bool _courtWarned, _bladeHint;

    /// <summary>Builds the whole mission.</summary>
    public override void _Ready()
    {
        InputActionDefaults.Initialize();
        Global.Instance?.SetControlPromptVisible(false);
        NeonCity.Night(this);
        BuildStreet();
        Hero = new StreetHero { Name = "Hero", Position = Checkpoint };
        Hero.Fell += () =>
        {
            _respawn = 1.6f;
            Say("AXIOM-7: Vitals critical. Returning you to the last shrine.", 3);
        };
        AddChild(Hero);
        BuildObjectives();
        BuildSentries();
        BuildHazards();
        BuildHud();

        _camera = new Camera3D { Fov = 40 };
        AddChild(_camera);
        _camera.Position = Hero.Position + CameraOffset;
        _camera.LookAt(Hero.Position + Vector3.Up, Vector3.Up);
        _camera.Current = true;

        var music = new AudioStreamPlayer { Stream = GD.Load<AudioStream>("res://assets/music/wardline/mission-01.ogg"), Autoplay = true };
        if (AudioServer.GetBusIndex("Music") >= 0)
            music.Bus = "Music";
        AddChild(music);
        Say("KAITO: They do not just take our land; they delete our soul. We will save the story.", 6);
    }

    /// <summary>Restores the menu hint bar and the pause state.</summary>
    public override void _ExitTree()
    {
        Global.Instance?.SetControlPromptVisible(true);
        GetTree().Paused = false;
    }

    /// <summary>Camera, checkpoints, pickups, objectives and the HUD.</summary>
    public override void _Process(double delta)
    {
        float step = (float)delta;
        _camera.Position = _camera.Position.Lerp(Hero.Position + CameraOffset, 1.0f - Mathf.Exp(-8.0f * step));
        if (MissionComplete)
            return;
        if (_respawn > 0)
        {
            _respawn -= step;
            if (_respawn <= 0)
            {
                foreach (Node child in GetChildren())
                    if (child is EnergyBolt bolt)
                        bolt.QueueFree();
                Hero.Restore(Checkpoint);
            }
        }
        _dialogueLeft -= step;
        _dialogue.Visible = _dialogueLeft > 0;
        _health.Value = Hero.Health;
        _shield.Value = Hero.Shield;
        _objective.Text = Objective();
        Collect();
    }

    /// <summary>Escape or Start pauses.</summary>
    public override void _UnhandledInput(InputEvent @event)
    {
        if (!MissionComplete && (@event.IsActionPressed("escape") || @event.IsActionPressed("iso_pause")))
        {
            SetPaused(true);
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>Checkpoints, memory fragments, the Data-Blade and the exit, by position.</summary>
    public void Collect()
    {
        if (MissionComplete || Hero.Defeated)
            return;
        foreach ((Node3D marker, float x) in _shrines)
            if (Hero.Position.X >= x && Checkpoint.X < x)
            {
                Checkpoint = new Vector3(x, 0, 0);
                ((MeshInstance3D)marker).MaterialOverride = NeonCity.Glow(Cyan);
                Say("Shrine checkpoint recorded.", 3);
            }
        foreach (Node3D fragment in _fragments.ToArray())
            if (Near(fragment, 1.3f))
            {
                _fragments.Remove(fragment);
                fragment.QueueFree();
                Say(++_found switch
                {
                    1 => "ARCHIVE LOG: The garden once marked the changing of each imperial season.",
                    2 => "ARCHIVE LOG: The dojo sheltered historians during the first occupation.",
                    _ => "ARCHIVE LOG: The Data-Blade holds the testimony of every erased district.",
                }, 6);
            }
        if (!_courtWarned && Hero.Position.X >= Court - 4)
        {
            _courtWarned = true;
            Say($"AXIOM-7: Sentry fire ahead. Parry with {Binding("world_defend")} as the shot lands and it becomes theirs.", 8);
        }
        if (!DataBladeRecovered && Near(_blade, 1.6f))
        {
            if (!BeaconNeutralized)
            {
                if (!_bladeHint)
                    Say("The Data-Blade is sealed. Destroy the demolition beacon first.", 5);
                _bladeHint = true;
            }
            else
            {
                DataBladeRecovered = true;
                _blade.Visible = false;
                Say("DATA-BLADE SECURED. AXIOM-7: Enforcer signatures converging. Reach the extraction gate!", 8);
                AddSentry(new Vector3(Exit, 0, -3), 100);
                AddSentry(new Vector3(Exit + 2, 0, 3), 100);
            }
        }
        if (DataBladeRecovered && Mathf.Abs(Hero.Position.X - Exit) < 1.5f && Mathf.Abs(Hero.Position.Z) < 2.5f)
            Complete();
    }

    /// <summary>One parried shot near the beacon knocks down a shield charge.</summary>
    public void OnParried()
    {
        _parries++;
        if (BeaconNeutralized || !DemolitionBeacon.Shielded || Hero.Position.DistanceTo(DemolitionBeacon.Position) > ShieldBeacon.ParryRange)
            return;
        bool dropped = DemolitionBeacon.HitShield();
        Say(dropped ? "BEACON SHIELD OVERLOADED. Strike it now!" : "Shield charge overloaded. Parry again.", 4);
    }

    /// <summary>True when the hero stands within a radius of a marker, ignoring height.</summary>
    private bool Near(Node3D marker, float radius) =>
        new Vector2(Hero.Position.X - marker.Position.X, Hero.Position.Z - marker.Position.Z).Length() < radius;

    /// <summary>The line under the health bars.</summary>
    private string Objective()
    {
        float x = Hero.Position.X;
        if (DataBladeRecovered) return "Reach the extraction gate";
        if (BeaconNeutralized) return "Take the Data-Blade from the dojo core";
        if (x > Archive + 14)
            return DemolitionBeacon.Shielded
                ? $"BEACON SHIELD / {DemolitionBeacon.Charges} CHARGES\nPARRY: {Binding("world_defend")} as nearby sentry fire lands"
                : "Shield down—strike the beacon";
        if (x > Archive) return "Descend into the archive";
        if (x > Market) return "Run the palace market";
        if (x > Alley) return "Cross Blossom Alley";
        if (x > Court) return "Cross the Lantern Court";
        return "Infiltrate the Eternal Zen Dojo";
    }

    /// <summary>The current key or button for an action.</summary>
    private static string Binding(string action) => InputPromptService.Instance?.Binding(action) ?? action;

    /// <summary>Shows a line of story or guidance for a while.</summary>
    private void Say(string text, float seconds)
    {
        _dialogue.Text = text;
        _dialogueLeft = seconds;
        _dialogue.Visible = true;
    }

    /// <summary>Ground, road, buildings, lamps, neon and the invisible side walls.</summary>
    private void BuildStreet()
    {
        Wall(new Vector3((Start + End) / 2, -0.5f, 0), new Vector3(End + 60, 1, 60));
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(End + 60, 0.9f, 60) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.08f, 0.09f, 0.15f) },
            Position = new Vector3((Start + End) / 2, -0.5f, 0),
        });
        foreach (float z in new[] { -HalfWidth - 0.5f, HalfWidth + 0.5f })
            Wall(new Vector3((Start + End) / 2, 1.5f, z), new Vector3(End + 8, 3, 1));
        Wall(new Vector3(Start - 3, 1.5f, 0), new Vector3(1, 3, 16));
        Wall(new Vector3(End + 1, 1.5f, 0), new Vector3(1, 3, 16));

        string[] far = { "building-a", "building-skyscraper-a", "building-c", "building-e", "building-skyscraper-c", "building-g", "building-skyscraper-e" };
        string[] near = { "low-detail-building-a", "low-detail-building-b", "low-detail-building-c" };
        Color[] neon = { Cyan, Pink, Gold };
        int i = 0;
        for (float x = Start - NeonCity.Tile; x <= End + NeonCity.Tile; x += NeonCity.Tile, i++)
        {
            NeonCity.Place(this, i % 6 == 3 ? "city_roads/road-crossing" : "city_roads/road-straight", new Vector3(x, 0, 0));
            NeonCity.Place(this, "city_commercial/" + far[i % far.Length], new Vector3(x, 0, -11));
            Node3D low = NeonCity.Place(this, "city_commercial/" + near[i % near.Length], new Vector3(x, 0, 12), 180);
            low.Scale = new Vector3(NeonCity.Tile, NeonCity.Tile * 0.25f, NeonCity.Tile);
            NeonCity.Strip(this, new Vector3(x, 3.4f + i % 3 * 0.7f, -6.9f), new Vector3(5.5f, 0.12f, 0.12f), neon[i % 3]);
            NeonCity.Strip(this, new Vector3(x + 3.2f, 2.6f, -6.9f), new Vector3(0.12f, 4.6f, 0.12f), neon[(i + 1) % 3]);
            foreach (float z in new[] { -HalfWidth, HalfWidth })
                NeonCity.Strip(this, new Vector3(x, 0.06f, z), new Vector3(6, 0.08f, 0.12f), z < 0 ? Cyan : Pink);
            if (i % 2 == 0)
            {
                NeonCity.Place(this, "city_roads/light-square", new Vector3(x + 3, 0, -5.6f), 180);
                AddChild(new OmniLight3D { Position = new Vector3(x + 3, 4.2f, -4.2f), LightColor = neon[i / 2 % 3], LightEnergy = 1.6f, OmniRange = 10 });
            }
        }

        NeonCity.Sign(this, new Vector3(8, 4.6f, -5.4f), "ETERNAL ZEN DOJO", Gold);
        NeonCity.Sign(this, new Vector3(Court + 12, 4.6f, -5.4f), "LANTERN COURT", Pink);
        NeonCity.Sign(this, new Vector3(Alley + 14, 4.6f, -5.4f), "BLOSSOM ALLEY", Pink);
        NeonCity.Sign(this, new Vector3(Market + 14, 4.6f, -5.4f), "MARKET 2157", Cyan);
        NeonCity.Sign(this, new Vector3(Archive + 8, 4.6f, -5.4f), "ARCHIVE →", Cyan);
        NeonCity.Sign(this, new Vector3(Gate, 5.2f, -5.4f), "DOJO CORE", Gold);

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

    /// <summary>An invisible solid box.</summary>
    private StaticBody3D Wall(Vector3 position, Vector3 size)
    {
        var body = new StaticBody3D { Position = position };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        AddChild(body);
        return body;
    }

    /// <summary>Shrines, fragments, the beacon, the gate, the Data-Blade and the exit pad.</summary>
    private void BuildObjectives()
    {
        foreach (float x in new[] { Alley, Market + 2, Archive + 20 })
        {
            var shrine = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.25f, BottomRadius = 0.5f, Height = 1.2f }, MaterialOverride = NeonCity.Glow(new Color(0.35f, 0.3f, 0.45f)), Position = new Vector3(x, 0.6f, -5.2f) };
            AddChild(shrine);
            _shrines.Add((shrine, x));
        }
        foreach (Vector3 at in new[] { new Vector3(Court + 8, 0.9f, 4.8f), new Vector3(Market + 18, 0.9f, -4.8f), new Vector3(Archive + 12, 0.9f, 4.6f) })
        {
            var fragment = new MeshInstance3D { Mesh = new PrismMesh { Size = new Vector3(0.6f, 0.8f, 0.6f) }, MaterialOverride = NeonCity.Glow(Cyan), Position = at };
            AddChild(fragment);
            _fragments.Add(fragment);
        }

        DemolitionBeacon = new ShieldBeacon { Name = "DemolitionBeacon", Position = new Vector3(Beacon + 12, 0, 0) };
        DemolitionBeacon.Neutralized += () =>
        {
            BeaconNeutralized = true;
            _gate.QueueFree();
            Say("AXIOM-7: Beacon neutralized. The dojo gate is unsealed. Take the Data-Blade!", 8);
        };
        AddChild(DemolitionBeacon);

        _gate = Wall(new Vector3(Gate, 2, 0), new Vector3(0.8f, 4, HalfWidth * 2 + 2));
        var bars = NeonCity.Glow(Pink);
        for (float z = -HalfWidth; z <= HalfWidth; z += 1.0f)
            _gate.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.2f, 4, 0.2f) }, MaterialOverride = bars, Position = new Vector3(0, 0, z) });

        _blade = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.15f, 1.6f, 0.4f) }, MaterialOverride = NeonCity.Glow(Cyan), Position = new Vector3(Blade, 1.2f, 0) };
        AddChild(_blade);
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.8f, BottomRadius = 1.8f, Height = 0.1f }, MaterialOverride = NeonCity.Glow(Gold), Position = new Vector3(Exit, 0.05f, 0) });
        NeonCity.Sign(this, new Vector3(Exit, 3.6f, -5), "EXTRACTION", Gold);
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

    /// <summary>Adds one sentry and follows its shots and its destruction.</summary>
    private SentryRobot AddSentry(Vector3 position, float health)
    {
        var sentry = new SentryRobot { Position = position, Health = health, Hero = Hero };
        sentry.Destroyed += () => _defeated++;
        sentry.Fired += bolt => bolt.Parried += OnParried;
        AddChild(sentry);
        return sentry;
    }

    /// <summary>The cycling laser barrier, the surge plate and the tripwire to roll through.</summary>
    private void BuildHazards()
    {
        AddChild(new StreetHazard { Hero = Hero, Position = new Vector3(Court + 30, 0, 0), Size = new Vector2(0.5f, HalfWidth * 2), OnSeconds = 2.0f, OffSeconds = 2.2f });
        AddChild(new StreetHazard { Hero = Hero, Position = new Vector3(Archive + 6, 0, 0), Size = new Vector2(3, HalfWidth * 2), Height = 0.15f, OnSeconds = 2.4f, OffSeconds = 2.0f });
        AddChild(new StreetHazard { Hero = Hero, Position = new Vector3(Archive + 16, 0, 0), Size = new Vector2(0.25f, HalfWidth * 2), Height = 0.6f });
    }

    /// <summary>Health, shield, objective, dialogue, controls and the pause panel.</summary>
    private void BuildHud()
    {
        var hud = new CanvasLayer { Name = "Hud" };
        AddChild(hud);
        _health = Bar(hud, 24, new Color(0.95f, 0.3f, 0.4f), StreetHero.MaxHealth);
        _shield = Bar(hud, 48, Cyan, StreetHero.MaxShield);
        _objective = new Label { Position = new Vector2(24, 76) };
        _objective.AddThemeFontSizeOverride("font_size", 24);
        hud.AddChild(_objective);
        _dialogue = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _dialogue.AddThemeFontSizeOverride("font_size", 26);
        _dialogue.AddThemeColorOverride("font_outline_color", Colors.Black);
        _dialogue.AddThemeConstantOverride("outline_size", 6);
        _dialogue.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        _dialogue.OffsetTop = -170;
        _dialogue.OffsetLeft = 300;
        _dialogue.OffsetRight = -300;
        hud.AddChild(_dialogue);
        var controls = new Label
        {
            Text = $"Move: WASD / left stick    Run: {Binding("world_run")}    Attack: {Binding("world_attack")} or left click    "
                + $"Parry: {Binding("world_defend")}    Dodge: {Binding("world_dodge")}    Pause: Esc",
        };
        controls.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        controls.Position += new Vector2(24, -16);
        hud.AddChild(controls);

        var panel = new VBoxContainer { ProcessMode = ProcessModeEnum.Always, Visible = false };
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        panel.GrowHorizontal = panel.GrowVertical = Control.GrowDirection.Both;
        var resume = new Button { Text = "Resume", CustomMinimumSize = new Vector2(280, 48) };
        resume.Pressed += () => SetPaused(false);
        var quit = new Button { Text = "Main menu", CustomMinimumSize = new Vector2(280, 48) };
        quit.Pressed += () => GetTree().ChangeSceneToFile("res://scenes/main_menu/main_menu.tscn");
        panel.AddChild(resume);
        panel.AddChild(quit);
        hud.AddChild(panel);
        _pause = panel;

        _scorecard = GD.Load<PackedScene>("res://scenes/ui/cyber_victory_scorecard.tscn").Instantiate<CyberVictoryScorecard>();
        _scorecard.ProcessMode = ProcessModeEnum.Always;
        AddChild(_scorecard);
    }

    /// <summary>A thin coloured bar.</summary>
    private static ProgressBar Bar(Node parent, float top, Color colour, float max)
    {
        var bar = new ProgressBar { Position = new Vector2(24, top), Size = new Vector2(320, 18), MaxValue = max, Value = max, ShowPercentage = false };
        bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = colour });
        parent.AddChild(bar);
        return bar;
    }

    /// <summary>Freezes or resumes play.</summary>
    private void SetPaused(bool paused)
    {
        GetTree().Paused = paused;
        _pause.Visible = paused;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        if (paused)
            _pause.GetChild<Button>(0).GrabFocus();
    }

    /// <summary>Saves through the results screen, plays the Tokyo cutscene, then shows the results.</summary>
    private void Complete()
    {
        MissionComplete = true;
        Say("The dojo falls, but the resistance rises. Tokyo remembers.", 6);
        int score = _defeated * 10 + _found * 10, combo = _parries;
        _scorecard.ConfigureCompletion(1, score, System.Guid.NewGuid().ToString(), SessionManager.Instance?.CurrentSessionId ?? -1);
        Hero.ProcessMode = ProcessModeEnum.Disabled;
        foreach (Node child in GetChildren())
            if (child is SentryRobot or EnergyBolt or StreetHazard)
                child.ProcessMode = ProcessModeEnum.Disabled;
        var tokyo = new TokyoRemembers { Name = "TokyoRemembers", Layer = 40, ProcessMode = ProcessModeEnum.Always };
        tokyo.Finished += () => _scorecard.ShowMissionScorecard(score, combo, "KAITO KUROGANE // CYBER SHOGUN", 2);
        Callable.From(() => { if (IsInsideTree()) AddChild(tokyo); else tokyo.Free(); }).CallDeferred();
    }
}
