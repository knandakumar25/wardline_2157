using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// What every 3D mission shares: hero and camera, street building, sentries, checkpoints, memory fragments,
/// HUD, touch controls, pause menu, speech, defeat and recovery, and the hand-off to the cutscene and results.
/// A mission supplies its route, objectives and enemies.
/// </summary>
public abstract partial class Mission3D : Node3D, ISpeechHost
{
    protected const float HalfWidth = 6.0f;
    private static readonly Vector3 CameraOffset = new(0, 12.5f, 9.9f);
    protected static readonly Color Cyan = new(0.25f, 0.95f, 1.0f), Pink = new(1.0f, 0.25f, 0.75f), Gold = new(1.0f, 0.75f, 0.25f);

    /// <summary>The player's hero.</summary>
    public StreetHero Hero { get; private set; }

    /// <summary>True once the exit has been reached.</summary>
    public bool MissionComplete { get; private set; }

    /// <summary>Where a defeated hero returns.</summary>
    public Vector3 Checkpoint { get; protected set; } = new(2, 0, 0);

    /// <summary>The on-screen controls, shown on phones or after a touch.</summary>
    public TouchControls Touch { get; private set; }

    /// <summary>The recorded story lines, the same ones the 2D mission plays.</summary>
    public MissionSpeechQueue Speech { get; private set; }

    /// <summary>True while an arrival cinematic holds the mission.</summary>
    public bool Arriving { get; private set; }

    /// <inheritdoc/>
    public bool SpeechSuspended => !IsInsideTree() || Arriving || GetTree().Paused || MissionComplete || Hero.Defeated;

    /// <summary>Campaign number, 1 to 12.</summary>
    protected abstract int MissionNumber { get; }

    /// <summary>West-to-east length of the street in metres.</summary>
    protected abstract float Length { get; }

    /// <summary>The opening line.</summary>
    protected abstract string IntroLine { get; }

    /// <summary>Label of the ability button.</summary>
    protected virtual string AbilityLabel => "Parry";

    /// <summary>The music track.</summary>
    protected virtual string ScorePath => $"res://assets/music/wardline/mission-{MissionNumber:00}.ogg";

    /// <summary>Rebuilds the squad from campaign progress, as the 2D levels do.</summary>
    protected virtual void PrepareSquad() => CampaignProgress.PrepareMission(MissionNumber, Global.Instance?.SelectedCharacter);

    /// <summary>Sentries destroyed, fragments found and shots parried.</summary>
    protected int Defeated, Found, Parries;

    private readonly List<(MeshInstance3D Marker, float X, System.Func<bool> Ready)> _shrines = new();
    private readonly List<(Node3D Marker, int Number)> _fragments = new();
    private Camera3D _camera;
    private ProgressBar _health, _shield;
    private Label _objective, _dialogue, _controls;
    private PauseMenu _pause;
    private CyberVictoryScorecard _scorecard;
    private float _dialogueLeft, _respawn;

    /// <summary>One group of sentries.</summary>
    protected sealed class Encounter
    {
        /// <summary>Name used by the progress ledger.</summary>
        public string Id;

        /// <summary>Centre along the street in metres.</summary>
        public float X;

        /// <summary>Each member's offset from the centre in metres, and whether it is a gunner.</summary>
        public (float Offset, bool Gunner)[] Members;

        /// <summary>Health of each member.</summary>
        public float Health = 70;

        /// <summary>How many have fallen since the group last appeared.</summary>
        public int Fallen;

        /// <summary>Manual groups wait to be called; active groups are on the street.</summary>
        public bool Manual, Active;

        /// <summary>The sentries now on the street.</summary>
        public readonly List<SentryRobot> Sentries = new();
    }

    /// <summary>One recruit waiting on the street.</summary>
    private sealed class Recruit
    {
        /// <summary>Operative, position and lines.</summary>
        public string Operative;
        public float X;
        public string[] Lines;

        /// <summary>When they can join, and what proves the lesson; without a proof the first use counts.</summary>
        public System.Func<bool> Ready, Proof;

        /// <summary>Joined, and has had the lesson.</summary>
        public bool Joined, Taught;

        /// <summary>The marker on the street.</summary>
        public Node3D Marker;
    }

    /// <summary>The mission's sentry groups.</summary>
    protected readonly List<Encounter> Encounters = new();

    private readonly List<Recruit> _recruits = new();
    private readonly Dictionary<string, StreetGate> _gates = new();

    /// <summary>A barrier by name.</summary>
    public StreetGate Gate(string name) => _gates[name];

    /// <summary>The sentries of a group now on the street.</summary>
    public IReadOnlyList<SentryRobot> Defenders(string id) => Encounters.Find(e => e.Id == id).Sentries;

    /// <summary>Whether the progress ledger has an event.</summary>
    protected virtual bool HasEvent(string id) => false;

    /// <summary>Records an event in the progress ledger.</summary>
    protected virtual void CompleteEvent(string id)
    {
    }

    /// <summary>True the first time a sentry is beaten, so a group fought again does not score twice.</summary>
    protected virtual bool FirstReward(string member) => true;

    /// <summary>Whether a group may appear yet.</summary>
    protected virtual bool CanSpawn(Encounter encounter) => !encounter.Manual;

    /// <summary>Most sentries on the street at once.</summary>
    protected virtual int SentryBudget => int.MaxValue;

    /// <summary>How close the hero must be to a group's centre for it to appear, in metres.</summary>
    protected virtual float SpawnRange => 14;

    /// <summary>Whether a group may appear whatever the budget says, so progress is never held up.</summary>
    protected virtual bool Essential(Encounter encounter) => false;

    /// <summary>An unfinished group this far behind or ahead leaves the street.</summary>
    protected virtual float RetireRange => float.MaxValue;

    /// <summary>Adds a barrier at a position, its depth along the street in metres.</summary>
    protected StreetGate AddGate(string name, StreetGate.Kinds kind, float x, float depth)
    {
        var gate = new StreetGate { Name = name, Kind = kind, Depth = depth, Hero = Hero, Position = new Vector3(x, 0, 0) };
        AddChild(gate);
        _gates[name] = gate;
        return gate;
    }

    /// <summary>Adds a waiting operative, marked by a column of their colour.</summary>
    protected void AddRecruit(string operative, float x, System.Func<bool> ready, System.Func<bool> proof, params string[] lines)
    {
        Color colour = OperativeRegistry.GetProfile(operative).ThemeColor;
        var marker = new Node3D { Position = new Vector3(x, 0, -3) };
        var light = NeonCity.Glow(new Color(colour, 0.25f));
        light.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        marker.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.8f, BottomRadius = 0.8f, Height = 6 }, MaterialOverride = light, Position = new Vector3(0, 3, 0) });
        AddChild(marker);
        _recruits.Add(new Recruit { Operative = operative, X = x, Ready = ready, Proof = proof, Lines = lines, Marker = marker });
    }

    /// <summary>True once an operative has joined at their marker.</summary>
    public bool Recruited(string operative) => _recruits.Exists(r => r.Operative == operative && r.Joined);

    /// <summary>Joins recruits, checks their lessons, and brings groups on or takes them off.</summary>
    private void UpdateSquad()
    {
        float x = Hero.Position.X;
        foreach (Recruit recruit in _recruits)
        {
            if (!recruit.Joined && Mathf.Abs(x - recruit.X) < 1.8f && recruit.Ready?.Invoke() != false)
            {
                recruit.Joined = true;
                recruit.Marker.Visible = false;
                OperativeRoster.Current.Unlock(recruit.Operative);
                foreach (string line in recruit.Lines)
                    Say(line, 6);
            }
            if (recruit.Joined && !recruit.Taught && recruit.Proof?.Invoke() == true)
                Teach(recruit);
        }
        foreach (Encounter encounter in Encounters)
        {
            if (encounter.Active && !HasEvent("encounter:" + encounter.Id) && Mathf.Abs(x - encounter.X) > RetireRange)
                Withdraw(encounter);
            if (!encounter.Active && !HasEvent("encounter:" + encounter.Id) && Mathf.Abs(x - encounter.X) < SpawnRange && CanSpawn(encounter)
                && (Essential(encounter) || Living() + encounter.Members.Length <= SentryBudget))
                Spawn(encounter);
        }
    }

    /// <summary>The first use of a new operative's ability ends a lesson that needs no other proof.</summary>
    private void OnAbility(string tag)
    {
        foreach (Recruit recruit in _recruits)
            if (recruit.Joined && !recruit.Taught && recruit.Proof == null && System.Linq.Enumerable.Any(Hero.Party, h => h.Profile.DisplayName == recruit.Operative)
                && tag == OperativeRoster.AbilityTagOf(recruit.Operative))
                Teach(recruit);
    }

    /// <summary>Marks a lesson learned.</summary>
    private void Teach(Recruit recruit)
    {
        recruit.Taught = true;
        OperativeRoster.Current.MarkLessonSeen(recruit.Operative);
        Say(T("RECRUIT_LESSON_COMPLETE", "Ability ready. Swap operatives using your squad controls."), 5);
    }

    /// <summary>A line on how to use a newly joined operative's ability, or nothing.</summary>
    protected string LessonPrompt()
    {
        Recruit recruit = _recruits.Find(r => r.Joined && !r.Taught);
        if (recruit == null)
            return "";
        string tag = OperativeRoster.AbilityTagOf(recruit.Operative);
        (string name, string hint) = tag switch
        {
            LevelCatalog.Douse => ("TIDAL TORRENT", "face the flames and press Q to put them out"),
            LevelCatalog.Slam => ("TECTONIC SLAM", "stand beside heavy rubble and press Q to shatter it"),
            LevelCatalog.Resonate => ("HARMONIC PULSE", "press Q near a sonic lock to open it"),
            LevelCatalog.Bulwark => ("SOLAR BULWARK", "press Q to absorb heat and incoming fire"),
            _ => ("PHASE BLINK", "press Q to slip through lasers and hazards"),
        };
        string key = Binding("world_defend", "Ability");
        name = T("ABILITY_NAME_" + tag.ToUpperInvariant(), name);
        hint = T("ABILITY_HINT_" + tag.ToUpperInvariant(), hint).Replace("Q", key).Replace("{ability}", key);
        if (Hero.Profile.DisplayName == recruit.Operative)
            return $"\n{name}: {hint}";
        return "\n" + T("RECRUIT_SWAP_PROMPT", "{operative} JOINED - {swap}: swap, then {name}: {hint}")
            .Replace("{operative}", recruit.Operative.ToUpperInvariant()).Replace("{swap}", Binding("world_swap", "Squad"))
            .Replace("{name}", name).Replace("{hint}", hint);
    }

    /// <summary>Puts a group's sentries on the street.</summary>
    protected void Spawn(Encounter encounter)
    {
        encounter.Active = true;
        encounter.Fallen = 0;
        for (int i = 0; i < encounter.Members.Length; i++)
        {
            var at = new Vector3(encounter.X + encounter.Members[i].Offset, 0, i % 2 == 0 ? -2.5f : 2.5f);
            SentryRobot sentry = AddSentry(at, encounter.Health, encounter.Members[i].Gunner);
            string member = $"{encounter.Id}:{i}";
            sentry.Destroyed += () =>
            {
                if (!FirstReward(member))
                    Defeated--;
                if (++encounter.Fallen >= encounter.Members.Length)
                    CompleteEvent("encounter:" + encounter.Id);
            };
            encounter.Sentries.Add(sentry);
        }
    }

    /// <summary>Takes an unfinished group off the street so it starts again.</summary>
    protected static void Withdraw(Encounter encounter)
    {
        foreach (SentryRobot sentry in encounter.Sentries)
            if (IsInstanceValid(sentry))
                sentry.QueueFree();
        encounter.Sentries.Clear();
        encounter.Active = false;
    }

    /// <summary>Sentries of the groups on the street that still stand.</summary>
    private int Living()
    {
        int living = 0;
        foreach (Encounter encounter in Encounters)
            if (encounter.Active)
                living += encounter.Members.Length - encounter.Fallen;
        return living;
    }

    /// <summary>Sentries of a group still to beat.</summary>
    protected int Remaining(string id)
    {
        Encounter encounter = Encounters.Find(e => e.Id == id);
        return HasEvent("encounter:" + id) ? 0 : encounter.Members.Length - (encounter.Active ? encounter.Fallen : 0);
    }

    /// <summary>Builds the whole mission.</summary>
    public override void _Ready()
    {
        InputActionDefaults.Initialize();
        Global.Instance?.SetControlPromptVisible(false);
        PrepareSquad();
        NeonCity.Night(this);
        BuildStreet();
        PlantStreet();
        if (Rainy)
            AddChild(_rain = Nature.Rain());
        // Damage tracking for the flawless-mission achievement starts with the mission.
        GameAchievements.Instance?.RunStarted();
        Hero = new StreetHero { Name = "Hero", Position = Checkpoint };
        Hero.Fell += () =>
        {
            if (Partner is { Defeated: false })
                _heroDown = ReviveAfter;
            else
                FailMission();
        };
        AddChild(Hero);
        Hero.AbilityUsed += OnAbility;
        Hero.SpecialUsed += name => Say(name, 1.5f);
        BuildMission();
        // Online, both ends list the built objects now, before anything is added while the mission runs.
        if (Net != null)
            _ = BuiltCount;
        BuildHud();
        // Play-testing shortcut, debug builds only: "-- --boss" on the command line starts at the boss.
        if (OS.IsDebugBuild() && System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--boss") >= 0 && StartAtBoss())
            GD.Print("Test start: at the boss.");

        _camera = new Camera3D { Fov = 40 };
        AddChild(_camera);
        _camera.Position = Hero.Position + CameraOffset;
        _camera.LookAt(Hero.Position + Vector3.Up, Vector3.Up);
        _camera.Current = true;

        string score = ScorePath;
        var music = new AudioStreamPlayer
        {
            Name = "AudioStreamPlayer", Stream = GD.Load<AudioStream>(score), Bus = MusicGain.Bus,
            VolumeDb = MusicGain.GainDb(score), Autoplay = true,
        };
        AddChild(music);
        Net ??= NetPlay.FromCommandLine();
        if (Net != null)
        {
            // A game shows the server's sentries in place of its own. No local second player online.
            if (Following)
                foreach (Node child in GetChildren())
                    if (child is SentryRobot sentry)
                        sentry.QueueFree();
            AddChild(Net);
        }
        else
        // Holding Start also pauses, so joining or leaving carries straight on.
        AddChild(new CoOpJoin { Name = "CoOpJoin", Changed = () => { if (CoOp.Active && GetTree().Paused) _pause.Resume(); } });
        // The shared duck table lowers the score behind the pause menu and spoken lines.
        Global.Instance?.RegisterScorePlayer(music, MusicGain.GainDb(score));
        Speech = new MissionSpeechQueue { Name = "MissionSpeechQueue", Mission = this };
        AddChild(Speech);
        Say(IntroLine, 8);
    }

    /// <summary>Everyone is down: back to the last checkpoint.</summary>
    private void FailMission()
    {
        Speech?.Cancel();
        _respawn = 1.6f;
        OnDefeated();
        Say(T("GRIDLOCK3D_VITALS", "AXIOM-7: Vitals critical. Returning you to the last shrine."), 3);
    }

    /// <summary>Restores the menu hint bar and the pause state.</summary>
    public override void _ExitTree()
    {
        Global.Instance?.SetControlPromptVisible(true);
        if (InputPromptService.Instance is { } prompts)
            prompts.PromptsChanged -= RefreshHint;
        GetTree().Paused = false;
    }

    /// <summary>Camera, recovery, checkpoints, fragments, mission logic and the HUD.</summary>
    public override void _Process(double delta)
    {
        float step = (float)delta;
        (Vector3 focus, float back) = UpdatePartner(step);
        _camera.Position = _camera.Position.Lerp(focus + CameraOffset * back, 1.0f - Mathf.Exp(-8.0f * step));
        if (_rain != null)
        {
            _rain.Position = Hero.Position + Vector3.Up * 14;
            _rain.Emitting = true;
        }
        if (Following)
        {
            UpdateFollowingHud(step);
            return;
        }
        if (Standing)
            return;
        if (MissionComplete || Arriving)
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
                Partner?.Restore(Checkpoint + new Vector3(0, 0, 1.6f));
            }
        }
        Touch.SetButtonVisible("world_swap", OperativeRoster.Current.Available().Count > 1);
        _dialogueLeft -= step;
        _dialogue.Visible = _dialogueLeft > 0;
        _health.MaxValue = Hero.MaxHealth;
        _shield.MaxValue = Hero.MaxShield;
        _health.Value = Hero.Health;
        _shield.Value = Hero.Shield;
        _objective.Text = Objective() + Hero.SkillLines(action => Binding(action));
        Touch.SetButtonVisible("street_skill3", Hero.IsKaito);
        Touch.SetButtonVisible("street_ultimate", Hero.IsKaito);
        // The ultimate's button is dim until it is charged.
        if (Touch.ButtonFor("street_ultimate") is { } ultimate)
            ultimate.Modulate = new Color(1, 1, 1, Hero.UltimateReady ? 1 : 0.4f);
        Collect();
    }

    /// <summary>Checkpoints and fragments by position, then the mission's own checks.</summary>
    public void Collect()
    {
        if (MissionComplete || Hero.Defeated)
            return;
        foreach ((MeshInstance3D marker, float x, System.Func<bool> ready) in _shrines)
            if (Hero.Position.X >= x && Checkpoint.X < x && ready?.Invoke() != false)
            {
                Checkpoint = new Vector3(x, 0, 0);
                marker.MaterialOverride = NeonCity.Glow(Cyan);
                Say(T("GRIDLOCK3D_SHRINE", "Shrine checkpoint recorded."), 3);
            }
        foreach ((Node3D marker, int number) in _fragments.ToArray())
            if (Near(marker, 1.3f))
            {
                _fragments.RemoveAll(f => f.Marker == marker);
                marker.QueueFree();
                Found++;
                Say(FragmentLine(number), 6);
            }
        UpdateSquad();
        UpdateMission();
    }

    /// <summary>Jumps to the boss with everything before it done, for play testing. False if unsupported.</summary>
    public virtual bool StartAtBoss() => false;

    /// <summary>
    /// Marks groups and objectives done in order, joins the recruits on the way and puts the hero and the
    /// checkpoint at a position. Passes repeat because an objective can wait on a group and the reverse.
    /// </summary>
    protected void SkipTo(float x, IEnumerable<string> groups, IEnumerable<string> objectives)
    {
        string[] first = groups.ToArray(), then = objectives.ToArray();
        for (int pass = 0; pass <= then.Length; pass++)
        {
            foreach (string id in first)
                CompleteEvent(id);
            foreach (string id in then)
                CompleteEvent(id);
        }
        foreach (Recruit recruit in _recruits.Where(r => r.X < x))
        {
            recruit.Joined = recruit.Taught = true;
            recruit.Marker.Visible = false;
            OperativeRoster.Current.Unlock(recruit.Operative);
        }
        Checkpoint = new Vector3(x, 0, 0);
        Hero.Position = Checkpoint;
    }

    /// <summary>Route objectives, enemies and hazards.</summary>
    protected abstract void BuildMission();

    /// <summary>Per-frame mission checks.</summary>
    protected abstract void UpdateMission();

    /// <summary>The line under the health bars.</summary>
    protected abstract string Objective();

    /// <summary>The text of a numbered memory fragment.</summary>
    protected abstract string FragmentLine(int number);

    /// <summary>The results screen shown at the end.</summary>
    protected virtual void ShowResults(CyberVictoryScorecard scorecard, int score, int combo, string operative) =>
        scorecard.ShowMissionScorecard(score, combo, operative, MissionNumber + 1);

    /// <summary>A shot was parried.</summary>
    protected virtual void OnParried()
    {
    }

    /// <summary>The hero fell; drop anything that should restart.</summary>
    protected virtual void OnDefeated()
    {
        foreach (Encounter encounter in Encounters)
            if (encounter.Active && !HasEvent("encounter:" + encounter.Id))
                Withdraw(encounter);
    }

    /// <summary>The building behind the street at a position.</summary>
    protected virtual string BackBuilding(float x, int i)
    {
        string[] far = { "building-a", "building-skyscraper-a", "building-c", "building-e", "building-skyscraper-c", "building-g", "building-skyscraper-e" };
        return "city_commercial/" + far[i % far.Length];
    }

    /// <summary>Adds a checkpoint shrine, optionally earned by a condition.</summary>
    protected void AddShrine(float x, System.Func<bool> ready = null)
    {
        var shrine = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.25f, BottomRadius = 0.5f, Height = 1.2f }, MaterialOverride = NeonCity.Glow(new Color(0.35f, 0.3f, 0.45f)), Position = new Vector3(x, 0.6f, -5.2f) };
        AddChild(shrine);
        _shrines.Add((shrine, x, ready));
    }

    /// <summary>Adds a memory fragment.</summary>
    protected void AddFragment(int number, Vector3 position)
    {
        var fragment = new MeshInstance3D { Mesh = new PrismMesh { Size = new Vector3(0.6f, 0.8f, 0.6f) }, MaterialOverride = NeonCity.Glow(Cyan), Position = position };
        AddChild(fragment);
        _fragments.Add((fragment, number));
    }

    /// <summary>Holds the mission while an arrival cinematic plays.</summary>
    protected void Arrive(CanvasLayer intro)
    {
        // Online play skips the arrival cinematic: it would pause the server for good.
        if (Net != null)
        {
            intro.Free();
            return;
        }
        Arriving = true;
        intro.ProcessMode = ProcessModeEnum.Always;
        intro.Connect("Finished", Callable.From(() =>
        {
            Arriving = false;
            _pause.ProcessMode = ProcessModeEnum.Always;
            GetTree().Paused = false;
            Touch.SetSuppressed(false);
            Global.Instance?.SetControlPromptVisible(false);
            intro.QueueFree();
        }));
        _pause.ProcessMode = ProcessModeEnum.Disabled;
        Touch.SetSuppressed(true);
        AddChild(intro);
        Cutscene3D.Dress(intro);
        GetTree().Paused = true;
    }

    /// <summary>Marks the mission complete, freezes the fight and shows the closing line.</summary>
    protected void Halt(string closingLine)
    {
        MissionComplete = true;
        Speech.Cancel();
        _pause.ProcessMode = ProcessModeEnum.Disabled;
        ShowSpeechSubtitle(closingLine, 6);
        Touch.SetSuppressed(true);
        Hero.ProcessMode = ProcessModeEnum.Disabled;
        foreach (Node child in GetChildren())
            if (child is SentryRobot or EnergyBolt or StreetHazard or StreetGate or VossBoss or GuardianBoss)
                child.ProcessMode = ProcessModeEnum.Disabled;
    }

    /// <summary>Saves through the results screen, plays the aftermath cutscene if there is one, then shows the results.</summary>
    protected void Finish(CanvasLayer aftermath, string closingLine)
    {
        Halt(closingLine);
        if (Net != null)
        {
            aftermath?.Free();
            return;
        }
        int score = Defeated * 10 + Found * 10, combo = Parries;
        _scorecard.ConfigureCompletion(MissionNumber, score, System.Guid.NewGuid().ToString(), SessionManager.Instance?.CurrentSessionId ?? -1);
        string operative = $"{Hero.Profile.CivilianName} // {Hero.Profile.DisplayName}".ToUpperInvariant();
        if (aftermath == null)
        {
            ShowResults(_scorecard, score, combo, operative);
            return;
        }
        aftermath.ProcessMode = ProcessModeEnum.Always;
        aftermath.Connect("Finished", Callable.From(() => ShowResults(_scorecard, score, combo, operative)));
        Callable.From(() =>
        {
            if (!IsInsideTree())
            {
                aftermath.Free();
                return;
            }
            AddChild(aftermath);
            Cutscene3D.Dress(aftermath);
        }).CallDeferred();
    }

    /// <summary>Whether it rains on this mission.</summary>
    protected virtual bool Rainy => false;

    /// <summary>Whether trees and grass grow along the street; false off the Earth.</summary>
    protected virtual bool Planted => true;

    private CpuParticles3D _rain;

    /// <summary>Street trees behind the walkway, and low grass and bushes that cannot hide the fight in front.</summary>
    private void PlantStreet()
    {
        if (!Planted)
            return;
        var plants = new System.Collections.Generic.List<(string, Transform3D)>();
        string[] trees = { "tree_default", "tree_oak", "tree_detailed" }, low = { "grass_large", "plant_bush", "grass_leafs", "flower_yellowA", "plant_bushLarge", "flower_redA" };
        int i = 0;
        for (float x = 2; x <= Length; x += 3.5f, i++)
        {
            if (i % 3 == 0)
                plants.Add((trees[i / 3 % 3], Nature.At(new Vector3(x, 0, -6.2f), 3.2f, i)));
            plants.Add((low[i % 6], Nature.At(new Vector3(x + 1.2f, 0, -5.8f), 2, i * 2)));
            plants.Add((low[(i + 2) % 6], Nature.At(new Vector3(x, 0, 6.4f), 1.6f, i * 3)));
        }
        Nature.Scatter(this, plants);
    }

    /// <summary>Ground, road, buildings, lamps, neon and the invisible side walls.</summary>
    private void BuildStreet()
    {
        float end = Length;
        Wall(new Vector3(end / 2, -0.5f, 0), new Vector3(end + 60, 1, 60));
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(end + 60, 0.9f, 60) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.08f, 0.09f, 0.15f) },
            Position = new Vector3(end / 2, -0.5f, 0),
        });
        foreach (float z in new[] { -HalfWidth - 0.5f, HalfWidth + 0.5f })
            Wall(new Vector3(end / 2, 1.5f, z), new Vector3(end + 8, 3, 1));
        Wall(new Vector3(-3, 1.5f, 0), new Vector3(1, 3, 16));
        Wall(new Vector3(end + 1, 1.5f, 0), new Vector3(1, 3, 16));

        string[] near = { "low-detail-building-a", "low-detail-building-b", "low-detail-building-c" };
        Color[] neon = { Cyan, Pink, Gold };
        int i = 0;
        for (float x = -NeonCity.Tile; x <= end + NeonCity.Tile; x += NeonCity.Tile, i++)
        {
            NeonCity.Place(this, i % 6 == 3 ? "city_roads/road-crossing" : "city_roads/road-straight", new Vector3(x, 0, 0));
            NeonCity.Place(this, BackBuilding(x, i), new Vector3(x, 0, -10));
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
    }

    /// <summary>True when the hero stands within a radius of a marker, ignoring height.</summary>
    protected bool Near(Node3D marker, float radius) =>
        new Vector2(Hero.Position.X - marker.Position.X, Hero.Position.Z - marker.Position.Z).Length() < radius;

    /// <summary>The translation of a key, or the English text.</summary>
    protected static string T(string key, string english) => WildfireText.Get(key, english);

    /// <summary>The name of an action's control: its on-screen button while touch is used, else the key or pad button.</summary>
    protected string Binding(string action, string touchLabel = null) =>
        // A server does not know what its players hold, so it leaves a place for each game to fill.
        Net is { Server: true } ? "{key:" + action + "}" :
        touchLabel != null && Touch is { IsShown: true } ? T(touchLabel, touchLabel) : InputPromptService.Instance?.Binding(action) ?? action;

    /// <summary>Speaks a recorded line, or shows a line of guidance for a while.</summary>
    protected void Say(string text, float seconds)
    {
        var cue = EnglishSpeechCatalog.Find(text);
        if (Net is { Server: true } && cue == null)
            Net.SendLine(text, seconds);
        if (cue != null && Speech != null)
            Speech.Enqueue(cue.Id);
        else if (Speech?.Busy != true)
            ShowSpeechSubtitle(text, seconds);
    }

    /// <inheritdoc/>
    public void ShowSpeechSubtitle(string text, float seconds)
    {
        _dialogue.Text = text;
        _dialogueLeft = seconds;
        _dialogue.Visible = true;
    }

    /// <summary>An invisible solid box.</summary>
    protected StaticBody3D Wall(Vector3 position, Vector3 size)
    {
        var body = new StaticBody3D { Position = position };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        AddChild(body);
        return body;
    }

    /// <summary>Adds one sentry and follows its shots and its destruction.</summary>
    protected SentryRobot AddSentry(Vector3 position, float health, bool gunner = false)
    {
        var sentry = new SentryRobot { Position = position, Health = health, Hero = Hero, Gunner = gunner };
        sentry.Destroyed += () => Defeated++;
        sentry.Fired += bolt => bolt.Parried += () =>
        {
            Parries++;
            OnParried();
        };
        AddChild(sentry);
        return sentry;
    }

    /// <summary>Pad button names, shown while a controller is the device in use.</summary>
    private string PadHint() => $"{T("Move", "Move")}: L-Stick    {T("Run", "Run")}: {Binding("world_run")}    {T("Attack", "Attack")}: {Binding("street_attack")} / {Binding("world_attack")}    "
        + (AbilityLabel != "Ability" ? T("Parry", "Parry") : T("Ability", "Ability")) + $": {Binding("world_defend")}    "
        + $"{T("Jump", "Jump")}: {Binding("world_jump")}    {T("Dodge", "Dodge")}: {Binding("street_dodge")}    "
        + (AbilityLabel == "Ability" ? $"{T("Squad", "Squad")}: {Binding("world_swap")}    " : "")
        + $"{T("Pause", "Pause")}: {Binding("escape")}";

    /// <summary>Rewrites the hint line when the player changes between keyboard and controller.</summary>
    private void RefreshHint() => _controls.Text = KeyHint();

    /// <summary>The line of controls. Squad missions name the button "Ability", as it differs by operative.</summary>
    private string KeyHint() => InputPromptService.Instance?.UsingController == true ? PadHint() : AbilityLabel != "Ability"
        ? WildfireText.Format("GRIDLOCK3D_HINT",
            "Move: WASD / left stick    Run: {run}    Attack: {attack} or left click    Parry: {parry}    Dodge: {dodge}    Pause: Esc",
            ("run", Binding("world_run")), ("attack", Binding("world_attack")), ("parry", Binding("world_defend")), ("dodge", Binding("street_dodge")))
            + $"    {T("Jump", "Jump")}: {Binding("world_jump")}"
        : $"{T("Move", "Move")}: WASD    {T("Run", "Run")}: {Binding("world_run")}    {T("Attack", "Attack")}: {Binding("world_attack")}    {T("Ability", "Ability")}: {Binding("world_defend")}    "
            + $"{T("Jump", "Jump")}: {Binding("world_jump")}    {T("Dodge", "Dodge")}: {Binding("street_dodge")}    {T("Squad", "Squad")}: {Binding("world_swap")}    {T("Pause", "Pause")}: Esc";

    /// <summary>Makes room for the on-screen controls, or takes it back.</summary>
    private void OnTouchShown(bool shown)
    {
        _controls.Visible = !shown;
        float side = shown ? GetViewport().GetVisibleRect().Size.X * 0.34f : 300;
        _dialogue.OffsetLeft = side;
        _dialogue.OffsetRight = -side;
    }

    /// <summary>Places a control from its parent's leading edge; right-to-left languages mirror offsets.</summary>
    private static void Offsets(Control control, float left, float top, float width, float height)
    {
        control.OffsetLeft = left;
        control.OffsetTop = top;
        control.OffsetRight = left + width;
        control.OffsetBottom = top + height;
    }

    /// <summary>A thin coloured bar.</summary>
    private static ProgressBar Bar(Node parent, float top, Color colour, float max)
    {
        var bar = new ProgressBar { MaxValue = max, Value = max, ShowPercentage = false };
        Offsets(bar, 24, top, 320, 18);
        bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = colour });
        parent.AddChild(bar);
        return bar;
    }

    /// <summary>Health, shield, objective, dialogue, controls and the pause panel.</summary>
    private void BuildHud()
    {
        var hud = new CanvasLayer { Name = "Hud" };
        AddChild(hud);
        _health = Bar(hud, 24, new Color(0.95f, 0.3f, 0.4f), Hero.MaxHealth);
        _shield = Bar(hud, 48, Cyan, Hero.MaxShield);
        _objective = new Label();
        Offsets(_objective, 24, 76, 900, 76);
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
        _controls = new Label { Text = KeyHint() };
        _controls.AnchorTop = _controls.AnchorBottom = 1;
        Offsets(_controls, 24, -46, 1600, 30);
        hud.AddChild(_controls);
        if (InputPromptService.Instance is { } prompts)
            prompts.PromptsChanged += RefreshHint;

        Touch = TouchControls.Create(TouchLayout.Street3D(AbilityLabel));
        AddChild(Touch);
        // Key hints mean nothing on a touch screen; dialogue moves between the joystick and the buttons.
        Touch.ShownChanged += OnTouchShown;
        OnTouchShown(Touch.IsShown);

        var pauseLayer = new CanvasLayer { Name = "PauseLayer", Layer = 30 };
        AddChild(pauseLayer);
        _pause = GD.Load<PackedScene>("res://scenes/gameplay/pause_menu.tscn").Instantiate<PauseMenu>();
        pauseLayer.AddChild(_pause);

        _scorecard = GD.Load<PackedScene>("res://scenes/ui/cyber_victory_scorecard.tscn").Instantiate<CyberVictoryScorecard>();
        _scorecard.ProcessMode = ProcessModeEnum.Always;
        AddChild(_scorecard);
    }
}
