using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Dict = Godot.Collections.Dictionary;

namespace Wardline;

/// <summary>Regional weather.</summary>
public enum WeatherState { Clear, Rain, Fog, RegionalStorm }

/// <summary>
/// The streamed open-world scene (the name is kept for save and scene stability): walking, the bike,
/// residents, safehouses, quests with conversations and combat, alerts and saving. Scene changes and
/// UI run on the main thread; workers only produce data. Saving returns "" or an error text, which the
/// retry gate shows.
/// </summary>
public partial class NeoKyotoWorld : Node2D
{
    /// <summary>Accessibility and assist settings.</summary>
    public AccessibilityProfile Accessibility { get; } = new();

    /// <summary>The loaded city.</summary>
    public WorldDefinition Definition { get; private set; } = WorldCatalog.Definition;

    /// <summary>Highest mission reached.</summary>
    public int Progress { get; private set; } = 1;

    /// <summary>The world record.</summary>
    public WorldSave State { get; private set; } = WorldSave.AfterMission(1);

    /// <summary>Local alert level.</summary>
    public AlertState CurrentAlert { get; private set; } = AlertState.None;

    /// <summary>On-screen controls.</summary>
    public TouchControls TouchControlsNode { get; private set; }

    private WorldStream _stream = new();
    // Unsaved stand-ins for city records, used only by the preview without a campaign.
    private readonly Dictionary<string, WorldSave> _previewRecords = new();
    private readonly Dictionary<Vector3I, WorldChunkView> _views = new();
    private readonly List<Node2D> _markers = new();
    private ExplorationPlayer _player;
    private Vector3I _origin;
    private CanvasLayer _hud;
    private Control _mapPanel;
    private WorldMap _map, _mini;
    private Label _status, _heading, _hint, _questLabel, _mapStatus, _mapTitle, _combatLabel;
    private RichTextLabel _movementHelp, _combatHelp, _indoorHelp;
    private OptionButton _layers;
    private readonly List<MapPlace> _places = new();

    /// <summary>The station last chosen on the map, for free transit.</summary>
    private Station _chosenStation;
    private Button _travel, _retry, _mapRetry;
    private Func<string> _retryOperation;
    private bool _busy = true, _loaded, _mapOpen;
    private WorldConversationPanel _conversation;
    private WorldEncounterController _encounter;
    // One token per quest, so retrying a failed completion can never pay twice.
    private readonly Dictionary<string, string> _pendingCompletions = new();
    private string _trackedQuest = "", _toast = "";
    private double _toastSeconds, _autosave, _worldTimeMinutes;
    private bool _lastIsDay = true;
    private int _session = -1;
    // Re-applies help-line visibility after the map opens or closes.
    private Action _refreshWorldHelp;

    /// <summary>Weather on a 48-minute cycle: clear to 24, rain to 32, fog to 40, then storm.</summary>
    public static WeatherState WeatherForTime(double worldMinutes) => Mathf.PosMod(worldMinutes, 48.0) switch
    {
        < 24.0 => WeatherState.Clear,
        < 32.0 => WeatherState.Rain,
        < 40.0 => WeatherState.Fog,
        _ => WeatherState.RegionalStorm,
    };

    /// <summary>The current weather.</summary>
    public WeatherState CurrentWeather => WeatherForTime(_worldTimeMinutes);

    /// <summary>The player in world metres (the saved position before the player exists).</summary>
    public WorldPoint PositionMetres => _player == null ? State.Position
        : new WorldPoint(_origin.X * 128 + _player.Position.X / 16.0, _origin.Y * 128 + _player.Position.Y / (16.0 * 0.65), _origin.Z);

    /// <summary>The world position of a point on the 2D canvas around the current origin.</summary>
    public WorldPoint MetresOf(Vector2 canvas) =>
        new(_origin.X * 128 + canvas.X / 16.0, _origin.Y * 128 + canvas.Y / (16.0 * 0.65), _origin.Z);

    /// <summary>The marker nodes now placed, for the 3D view.</summary>
    public IReadOnlyList<Node2D> Markers => _markers;

    /// <summary>The world clock in minutes.</summary>
    public double WorldTimeMinutes => _worldTimeMinutes;

    /// <summary>Where a world position sits on the 2D canvas around the current origin.</summary>
    public Vector2 ProjectMetres(WorldPoint p) => ExplorationPlayer.Project(p.X - _origin.X * 128, p.Y - _origin.Y * 128);

    /// <summary>Chunk views resident.</summary>
    public int ResidentChunks => _views.Count;

    /// <summary>Chunks cached.</summary>
    public int CachedChunks => _stream.Cache.Count;

    /// <summary>The effective screen shake with the current accessibility settings.</summary>
    public double CalculateScreenShake(double baseIntensity) => Accessibility.CalculateScreenShake(baseIntensity);

    /// <summary>The effective parry window with the current accessibility settings.</summary>
    public double CalculateParryWindow(double baseSeconds) => Accessibility.CalculateParryWindow(baseSeconds);

    /// <summary>Evaluates an operation clear for the UI and the scene tests: rank, score, credits, reputation, cosmetic.</summary>
    public Godot.Collections.Dictionary EvaluateOperationMastery(string operationId, double clearTimeSeconds, double targetGoldTimeSeconds,
        Godot.Collections.Array<string> activeModifierIds, bool tookDamage)
    {
        var result = EndgameContentCatalog.EvaluateMastery(operationId, clearTimeSeconds, targetGoldTimeSeconds,
            System.Linq.Enumerable.ToList(activeModifierIds), tookDamage);
        return new()
        {
            { "rank", (int)result.Rank }, { "final_score", result.FinalScore }, { "credits", result.CreditsAwarded },
            { "faction_rep", result.FactionReputationAwarded }, { "unlocked_cosmetic", result.UnlockedCosmetic ?? "" },
        };
    }

    /// <summary>Changes the accessibility scale applied to the parry window.</summary>
    public void SetParryTimingScale(double scale) => Accessibility.ParryTimingWindowScale = scale;

    /// <summary>Read-only diagnostics for tours and measurements.</summary>
    public Dict InspectionState()
    {
        WorldPoint p = PositionMetres;
        return new Dict
        {
            { "city", Definition.Id }, { "x", p.X }, { "y", p.Y }, { "layer", p.Layer },
            { "resident", ResidentChunks }, { "cached", CachedChunks },
            { "busy", _busy }, { "map_open", _mapOpen }, { "progress", Progress },
            { "waypoint_set", State.Waypoint != null },
            { "moving_enabled", _player?.MovementEnabled ?? false },
            { "riding_bike", _player?.IsRidingBike ?? false },
            { "riding_boat", _player?.IsRidingBoat ?? false },
            { "alert_state", CurrentAlert.ToString() }, { "world_time", _worldTimeMinutes },
            { "weather", CurrentWeather.ToString() },
            { "era", DistrictState.DetermineEra(Definition.RegionAt(p).Id, Progress).ToString() },
            { "accessibility_high_contrast", Accessibility.HighContrastTelegraphs },
            { "accessibility_parry_scale", Accessibility.ParryTimingWindowScale },
            { "accessibility_puzzle_assist", Accessibility.PuzzleAssist.ToString() },
            { "reconstruction_tasks_count", EndgameContentCatalog.ReconstructionTasks.Count },
            { "remnant_incidents_count", EndgameContentCatalog.RemnantIncidents.Count },
            { "archive_simulations_count", EndgameContentCatalog.ArchiveSimulations.Count },
            { "operation_modifiers_count", EndgameContentCatalog.Modifiers.Count },
            { "conversation_open", _conversation?.IsOpen ?? false },
            { "live_hostiles", _encounter?.LiveCount ?? 0 },
            { "wave", _encounter?.WaveKey ?? "" },
            { "health", _player?.CurrentHealth ?? 0.0 },
            { "last_toast", _toast },
            { "completed_quests", State.CompletedQuests.Count },
        };
    }

    /// <summary>Moves the player for tests; refused for a real campaign.</summary>
    public void PreviewPlace(double x, double y)
    {
        if (_session > 0)
            return;
        _encounter.Clear();
        Place(new WorldPoint(x, y));
    }

    /// <summary>Flies to a city without saving, for tests; refused for a real campaign.</summary>
    public bool PreviewTravel(string cityId)
    {
        WorldDefinition city = CityRegistry.ById(cityId);
        if (_session > 0 || city == null || city == Definition)
            return false;
        TravelTo(city);
        return true;
    }

    /// <summary>Sets the clock for tests.</summary>
    public void PreviewSetWorldMinutes(double minutes)
    {
        if (_session <= 0)
            _worldTimeMinutes = minutes;
    }

    /// <summary>Spawns a drone for tests.</summary>
    public bool PreviewSpawnHostile(double x, double y) => _session <= 0 && _encounter.TrySpawn(x, y);

    /// <summary>Marks a prerequisite done for tests.</summary>
    public void PreviewCompleteQuest(string questId)
    {
        if (_session <= 0)
            State = State.WithQuestCompleted(questId, null);
    }

    /// <summary>A quest's saved objective index.</summary>
    public int ObjectiveIndex(string questId) => State.ActiveQuests.TryGetValue(questId, out Variant index) ? index.AsInt32() : 0;

    /// <summary>Whether a quest is complete.</summary>
    public bool IsQuestComplete(string questId) => State.CompletedQuests.ContainsKey(questId);

    /// <summary>Builds the UI and loads. Direct scene inspection gets an unsaved preview.</summary>
    public override void _Ready()
    {
        AddToGroup("world_exploration");
        // The menu or a mission replaces the exploration score when it takes over.
        Global global = Global.Instance;
        global?.PlayScore("exploration");
        InputActionDefaults.Initialize();
        Input.MouseMode = Input.MouseModeEnum.Visible;
        global?.SetControlPromptVisible(false);
        _player = new ExplorationPlayer { Name = "ExplorationPlayer" };
        AddChild(_player);
        _encounter = new WorldEncounterController { Name = "WorldEncounters", ZIndex = 3 };
        AddChild(_encounter);
        _encounter.WaveCleared += OnWaveCleared;
        AddChild(new WorldPartner { Name = "WorldPartner", World = this, Lead = _player, Encounter = _encounter });
        AddChild(new CoOpJoin { Name = "CoOpJoin" });
        _player.Defeated += OnPlayerDefeated;
        _player.PoundLanded += () => _encounter.ResolvePound(PositionMetres,
            OperativeRegistry.GetProfile(OperativeRoster.Current.Active).MeleePrimaryDamage * JumpArc.PoundPower);
        BuildHud();
        GetNode<CanvasLayer>("WorldHUD").AddChild(new WaypointArrow { World = this });
        _view = new WorldView3D { World = this };
        AddChild(_view);
        InputPromptService.Instance?.SetContext("world", new Godot.Collections.Array<string>
        {
            "world_left", "world_right", "world_up", "world_down", "world_map", "world_interact", "world_swap",
        });
        _session = SessionManager.Instance?.CurrentSessionId ?? -1;
        Progress = Math.Max(1, global?.UnlockedLevels ?? 1);
        RunOperation(LoadWorld);
    }

    /// <summary>Loads the campaign; an outage is never treated as missing data.</summary>
    private string LoadWorld()
    {
        Global global = Global.Instance;
        string preferred = global?.SelectedCharacter ?? OperativeRoster.Starter;
        WorldSave loaded = _session > 0 ? WorldStorage.LoadActive(_session, Progress, null, preferred) : null;
        State = loaded ?? WorldSave.AfterMission(1);
        UseCity(CityRegistry.ForIdentity(State.World) ?? WorldCatalog.Definition);
        _worldTimeMinutes = State.WorldTimeMinutes;
        if (_session > 0 && loaded == null && Progress == 1)
            return "Finish Mission 1 before entering Neo-Los Angeles.";
        OperativeRoster roster = OperativeRoster.BeginLevel(Progress == 5 ? 6 : Progress);
        roster.SetActive(State.Operative);
        _player.RefreshOperative();
        if (global != null)
            global.SelectedCharacter = roster.Active;
        if (_session > 0)
        {
            // Keep memory equal to what was written, or the next autosave restores a stale resume mode.
            WorldSave entered = State.Copy();
            entered.Resume = "world";
            entered.Operative = roster.Active;
            string error = WorldStorage.SaveRecord(_session, entered);
            if (error.Length > 0)
                return error;
            State = entered;
        }
        Place(State.Position);
        if (State.ActiveVehicle == ExplorationPlayer.CarId)
            RestoreCar(State.Position);
        else if (State.ActiveVehicle == WorldContentCatalog.Vehicles[0].Id)
            _player.ToggleBikeAt(State.Position);
        _loaded = true;
        PopulateDestinations();
        return "";
    }

    /// <summary>Rebases to an integer chunk and drops old views before a transit or elevator move.</summary>
    private void Place(WorldPoint p)
    {
        foreach (WorldChunkView view in _views.Values)
        {
            RemoveChild(view);
            view.QueueFree();
        }
        _views.Clear();
        _encounter.Clear();
        // A record from before the city was fenced in may stand outside it.
        if (!Definition.Playable(p))
            p = Definition.Skyport;
        _origin = p.Chunk();
        _player.Position = ExplorationPlayer.Project(p.X - _origin.X * 128, p.Y - _origin.Y * 128);
        RebuildMarkers();
    }

    /// <summary>Shifts everything by a bounded delta, keeping coordinates precise.</summary>
    private void Rebase(Vector3I center)
    {
        Vector2 shift = ExplorationPlayer.Project((_origin.X - center.X) * 128, (_origin.Y - center.Y) * 128);
        _player.Position += shift;
        foreach (WorldChunkView view in _views.Values)
            view.Position += shift;
        foreach (Node2D marker in _markers)
            marker.Position += shift;
        _origin = center;
    }

    /// <summary>Pumps worker data, adds at most one chunk a frame, and runs alerts and the day cycle.</summary>
    public override void _Process(double delta)
    {
        if (!_loaded)
            return;
        if (_venue != null)
        {
            UpdateIndoors(delta);
            return;
        }
        WorldPoint p = PositionMetres;
        Vector3I center = p.Chunk();
        if (center != _origin)
        {
            Rebase(center);
            RebuildMarkers();
        }

        // The clock stops in menus and conversations.
        if (!_mapOpen && !_conversation.IsOpen)
        {
            _worldTimeMinutes += delta / 60.0;
            if (_worldTimeMinutes >= 48.0)
                _worldTimeMinutes %= 48.0;
        }
        bool isDay = WorldQuestRules.IsDay(_worldTimeMinutes);
        if (isDay != _lastIsDay)
        {
            _lastIsDay = isDay;
            RebuildMarkers();
        }

        _stream.Pump(center);
        if (!_stream.Busy && WorldStream.Window(center, 2).Any(address => !_stream.Cache.ContainsKey(address)))
            _stream.Request(center);
        List<Vector3I> active = WorldStream.Window(center, 1);
        foreach (Vector3I key in _views.Keys.Where(key => !active.Contains(key)).ToList())
        {
            WorldChunkView old = _views[key];
            RemoveChild(old);
            old.QueueFree();
            _views.Remove(key);
        }
        foreach (Vector3I key in active)
        {
            if (_views.ContainsKey(key) || !_stream.Cache.TryGetValue(key, out WorldChunkData data))
                continue;
            var view = new WorldChunkView
            {
                Position = ExplorationPlayer.Project((key.X - _origin.X) * 128, (key.Y - _origin.Y) * 128),
            };
            AddChild(view);
            view.Initialize(data, Definition);
            _views[key] = view;
            break;
        }

        _player.MovementEnabled = !_busy && !_mapOpen && !_conversation.IsOpen && active.All(_views.ContainsKey);
        foreach (WorldChunkView view in _views.Values)
            view.UpdateRoofs(_player.GlobalPosition);

        UpdateEncounters(delta, p);

        string timeOfDay = Mathf.PosMod(_worldTimeMinutes, 48.0) < 24.0 ? "Day" : "Night";
        _heading.Text = $"{WorldText.GetText(Definition.RegionAt(p).Name)}  /  {WorldText.GetText(OperativeRoster.Current.Active)}  [{timeOfDay}]";
        // A release can arrive while input is gated, so the guard follows the held state here.
        if (_player.IsDefending && !Input.IsActionPressed("world_defend"))
            _player.ExecuteDefend(false);

        if (_toastSeconds > 0.0)
            _toastSeconds -= delta;
        _hint.Text = _toastSeconds > 0.0 ? _toast : NearbyHint(p);
        UpdateQuestHud();
        string alertText = CurrentAlert == AlertState.None ? "" : " · " + WorldText.GetText(CurrentAlert.ToString());
        _combatLabel.Text = $"{WorldText.GetText("Health")} {Round(_player.CurrentHealth)}/{Round(_player.MaxHealth)} · "
            + $"{WorldText.GetText("Shield")} {Round(_player.CurrentShield)}/{Round(_player.MaxShield)}{alertText}";

        // No saving in a conversation or pursuit, where a write stall would interrupt play.
        if (!_busy && !_mapOpen && !_conversation.IsOpen && CurrentAlert != AlertState.Pursuit)
        {
            _autosave += delta;
            if (_autosave > 20.0)
            {
                _autosave = 0.0;
                if (_session > 0)
                    RunOperation(() => Commit(BuildSnapshot()));
            }
        }
    }

    /// <summary>A vital as a whole number.</summary>
    private static long Round(double value) => (long)Math.Round(value, MidpointRounding.AwayFromZero);

    /// <summary>Starts objective waves, advances drones and derives the alert.</summary>
    private void UpdateEncounters(double delta, WorldPoint p)
    {
        // Held while saving (a cleared wave must not respawn) and while the player cannot move.
        if (_player.MovementEnabled)
        {
            QuestAction combat = _encounter.WaveKey.Length == 0
                ? WorldQuestRules.FindCombat(State, p, Progress, OperativeRoster.Current.Active, IsRecruited) : null;
            // A running wave keeps going until cleared or left, so kills are not reset.
            if (combat != null)
                _encounter.StartWave(combat.Objective.Id, combat.Objective.TargetLocation, combat.Objective.RequiredCount);
            _encounter.Tick(delta, p, _origin, _player.TakeDamage);
        }
        CurrentAlert = _encounter.Alert;
        // No free transit during pursuit.
        if (_travel != null)
            _travel.Disabled = CurrentAlert == AlertState.Pursuit || _chosenStation == null;
    }

    /// <summary>The tracked quest line.</summary>
    private void UpdateQuestHud()
    {
        if (_questLabel == null)
            return;
        QuestAction tracked = WorldQuestRules.Tracked(State, _trackedQuest, Progress, IsRecruited);
        _questLabel.Visible = tracked != null;
        if (tracked == null)
        {
            _questLabel.Text = "";
            return;
        }
        string required = tracked.Quest.RequiredOperative;
        string note = !string.IsNullOrEmpty(required) && required != OperativeRoster.Current.Active ? $" ({WorldText.GetText(required)})" : "";
        _questLabel.Text = $"⚡ {WorldText.GetText(tracked.Quest.Title)}: {WorldText.GetText(tracked.Objective.Description)}{note}";
    }

    /// <summary>Whether an operative has joined the squad.</summary>
    private static bool IsRecruited(string operative) => OperativeRoster.Current.IsUnlocked(operative);

    /// <summary>The live position, operative, clock and vehicle in a copy: the source of every save.</summary>
    private WorldSave BuildSnapshot()
    {
        WorldSave snapshot = State.Copy();
        snapshot.Position = PositionMetres;
        snapshot.Operative = OperativeRoster.Current.Active;
        snapshot.WorldTimeMinutes = _worldTimeMinutes;
        snapshot.ActiveVehicle = _player.IsDriving ? ExplorationPlayer.CarId
            : _player.IsRidingBike ? WorldContentCatalog.Vehicles[0].Id : "";
        return snapshot;
    }

    /// <summary>What interact would act on, shared with the hint so they cannot disagree.</summary>
    private (QuestAction Quest, NamedResident Resident, InteriorDefinition Interior) ResolveInteractable(WorldPoint p)
    {
        bool isDay = WorldQuestRules.IsDay(_worldTimeMinutes);
        QuestAction quest = WorldQuestRules.FindInteractable(State, p, Progress, isDay, OperativeRoster.Current.Active, IsRecruited);
        InteriorDefinition interior = Definition.Content.Interiors
            .Where(i => i.EntranceLocation.Distance(p) < 14.0).MinBy(i => i.EntranceLocation.Distance(p));
        double Reach(NamedResident r) => (isDay ? r.DayLocation : r.EveningLocation).Distance(p);
        NamedResident resident = Definition.Content.Residents.Where(r => Reach(r) < 14.0).MinBy(Reach);
        return (quest, resident, interior);
    }

    /// <summary>True when Interact would do something here; follows <see cref="Interact"/>.</summary>
    private bool CanInteract(WorldPoint p)
    {
        var (quest, resident, interior) = ResolveInteractable(p);
        Entrance entrance = Definition.NearbyEntrance(p);
        WorldPoint ground = p.WithLayer(0);
        return quest != null || resident != null || interior != null || (entrance != null && entrance.Mission <= Progress)
            || VenueAt(p) != null || OperationAt(p) != null || AtSkyport(p)
            || Definition.Elevators.Any(e => e.Distance(ground) < 8.0) || Definition.NearestStation(p).Position.Distance(ground) < 12.0;
    }

    /// <summary>Names the nearest interactable.</summary>
    private string NearbyHint(WorldPoint p)
    {
        var (quest, resident, interior) = ResolveInteractable(p);
        string interact = WorldText.GetText("Interact");
        if (quest != null)
            return $"{WorldText.GetText(quest.Objective.Description)} / {interact}";
        Entrance entrance = Definition.NearbyEntrance(p);
        if (entrance != null && entrance.Mission <= Progress)
            return $"{WorldText.GetText("Enter mission")} {entrance.Mission} / {interact}";
        if (resident != null)
            return $"{WorldText.GetText(resident.Name)} ({WorldText.GetText(resident.Title)}) / {interact}";
        if (interior != null)
            return $"{WorldText.GetText(interior.Name)} / {interact}";
        Venue venue = VenueAt(p);
        if (venue != null)
            return $"{WorldText.GetText(venue.Name)} / {interact}";
        // Only a locked entrance can remain here.
        if (entrance != null)
            return $"{WorldText.GetText("Mission locked")} {entrance.Mission}";
        SideOperationDefinition operation = OperationAt(p);
        if (operation != null)
            return $"{WorldText.GetText(operation.Name)} / {interact}";
        if (AtSkyport(p))
            return $"{WorldText.GetText("Skyport")} / {interact}";
        WorldPoint ground = p.WithLayer(0);
        if (Definition.Elevators.Any(e => e.Distance(ground) < 8.0))
            return $"{WorldText.GetText("Elevator")} / {interact}";
        if (Definition.NearestStation(p).Position.Distance(ground) < 12.0)
            return $"{WorldText.GetText("Free transit")} / {WorldText.GetText("Open map")}";
        Landmark landmark = Definition.Landmarks.FirstOrDefault(l => l.Position.Distance(p) < 30.0);
        if (landmark != null)
            return WorldText.GetText(landmark.Name);
        string vehicle = VehicleHint(p);
        return $"{WorldText.GetText("Walk · Run · Explore")} · {vehicle}";
    }

    /// <summary>Map, combat, vehicle, squad and interaction, behind one operation gate.</summary>
    public override void _UnhandledInput(InputEvent input)
    {
        if (_conversation.IsOpen)
        {
            if (input.IsActionPressed("ui_cancel"))
            {
                _conversation.Cancel();
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        // Indoors only interacting does anything; the way out is the door.
        if (_venue != null)
        {
            if (input.IsActionPressed("world_interact") && _venue.Nearest() != null)
            {
                UseSpot();
                GetViewport().SetInputAsHandled();
            }
            else if (input.IsActionPressed("world_jump"))
                _venue.Jump();
            else if (input.IsActionPressed("world_dodge"))
                _venue.GroundPound();
            return;
        }
        if (input.IsActionPressed("world_map"))
        {
            ToggleMap();
            GetViewport().SetInputAsHandled();
            return;
        }
        // The pad's attack button doubles as ui_cancel, so combat is read first when no menu is open.
        if (!_mapOpen && !_busy && _loaded && HandleCombatInput(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_mapOpen && MapFocusInput(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (input.IsActionPressed("ui_cancel"))
        {
            if (_mapOpen)
                ToggleMap();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_busy || !_loaded)
            return;
        if (_mapOpen)
        {
            if (input.IsActionPressed("world_zoom_in"))
                _map.ChangeZoom(1.5f);
            if (input.IsActionPressed("world_zoom_out"))
                _map.ChangeZoom(1f / 1.5f);
            if (input.IsActionPressed("world_interact"))
                _map.Choose();
            return;
        }
        if (input.IsActionPressed("world_bike"))
        {
            // Boats stay out of play until waterways work for vehicles.
            UseVehicle();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (input.IsActionPressed("world_swap"))
        {
            OperativeRoster.Current.Cycle(1);
            _player.RefreshOperative();
            if (Global.Instance != null)
                Global.Instance.SelectedCharacter = OperativeRoster.Current.Active;
        }
        if (input.IsActionPressed("world_interact"))
            Interact();
    }

    /// <summary>A quest step, then an open mission, a resident, a building, a terminal or transit.</summary>
    private void Interact()
    {
        WorldPoint p = PositionMetres;
        var (quest, resident, interior) = ResolveInteractable(p);
        if (quest != null)
        {
            OpenObjective(quest);
            return;
        }
        // Residents stand near some terminals and must not take over a mission.
        Entrance here = Definition.NearbyEntrance(p);
        if (here != null && here.Mission <= Progress)
        {
            RunOperation(() => EnterMission(here.Mission));
            return;
        }
        if (resident != null)
        {
            // A resident at a door offers the building too.
            _conversation.Open(resident.Name, new[] { resident.GreetingDialogue }, null, _ => { }, null,
                interior?.Name ?? "", interior != null ? () => EnterSafehouse(interior) : null);
            return;
        }
        if (interior != null)
        {
            EnterSafehouse(interior);
            return;
        }
        Venue venue = VenueAt(p);
        if (venue != null)
        {
            EnterVenue(venue);
            return;
        }
        SideOperationDefinition operation = OperationAt(p);
        if (operation != null)
        {
            RunOperation(() => EnterOperation(operation));
            return;
        }
        if (AtSkyport(p))
        {
            OpenSkyport();
            return;
        }
        WorldPoint ground = p.WithLayer(0);
        for (int i = 0; i < Definition.Elevators.Count; i++)
        {
            if (Definition.Elevators[i].Distance(ground) < 8.0 && (p.Layer == 0 || p.Layer == i + 1))
            {
                WorldPoint target = Definition.Elevators[i].WithLayer(p.Layer == 0 ? i + 1 : 0);
                RunOperation(() => MoveCommitted(target));
                return;
            }
        }
        if (Definition.NearestStation(p).Position.Distance(ground) < 12.0)
            ToggleMap();
    }

    /// <summary>
    /// Stows the vehicle. Places offering care restore vitals and become the defeat return point; other
    /// buildings heal nothing, so one in a hostile pocket is not a free recovery.
    /// </summary>
    private void EnterSafehouse(InteriorDefinition interior)
    {
        if (_player.IsRidingBike)
            _player.ToggleBikeAt(PositionMetres);
        if (!interior.ProvidedServices.Any(s => s is "rest_heal" or "medical_clinic" or "first_aid"))
        {
            ShowToast(WorldText.GetText(interior.Name));
            return;
        }
        _player.RestoreFullVitals();
        ShowToast($"{WorldText.GetText(interior.Name)} · {WorldText.GetText("Vitals restored")}");
        WorldSave snapshot = BuildSnapshot();
        snapshot.LastExtraction = interior.EntranceLocation;
        RunOperation(() => Commit(snapshot));
    }

    /// <summary>A short message that survives the hint refresh.</summary>
    private void ShowToast(string text, double seconds = 4.0) => (_toast, _toastSeconds) = (text, seconds);

    /// <summary>Combat actions; true when used.</summary>
    private bool HandleCombatInput(InputEvent input)
    {
        if (input.IsActionPressed("world_attack"))
        {
            if (_player.ExecuteAttack())
            {
                _encounter.ResolveAttack(PositionMetres, _player.Facing,
                    OperativeRegistry.GetProfile(OperativeRoster.Current.Active).MeleePrimaryDamage);
            }
            return true;
        }
        // Pad A is also Interact, which wins where there is something to use.
        if (input.IsActionPressed("world_jump") && !(input.IsActionPressed("world_interact") && CanInteract(PositionMetres)))
        {
            _player.ExecuteJump();
            return true;
        }
        if (input.IsActionPressed("world_dodge"))
        {
            if (_player.Air.Airborne)
                _player.ExecuteGroundPound();
            else
                _player.ExecuteDodge();
            return true;
        }
        if (input.IsActionPressed("world_defend"))
        {
            _player.ExecuteDefend(true);
            return true;
        }
        if (input.IsActionReleased("world_defend"))
        {
            _player.ExecuteDefend(false);
            return true;
        }
        return false;
    }

    /// <summary>An objective's conversation: finishing advances it, leaving changes nothing.</summary>
    private void OpenObjective(QuestAction action)
    {
        Conversation talk = WorldDialogueCatalog.ForObjective(action.Objective);
        var choices = action.Objective.Type == ObjectiveType.MakeConsequentialChoice ? action.Quest.BranchChoices : null;
        _conversation.Open(talk.Speaker, talk.Lines, choices, choice => AdvanceObjective(action, choice));
    }

    /// <summary>Stores the next step, applying it only after the write; the last step completes the quest.</summary>
    private void AdvanceObjective(QuestAction action, string choice)
    {
        QuestDefinition quest = action.Quest;
        _trackedQuest = quest.Id;
        int next = action.ObjectiveIndex + 1;
        if (next >= quest.Objectives.Count)
        {
            CompleteQuest(quest);
            return;
        }
        WorldSave snapshot = BuildSnapshot();
        snapshot.ActiveQuests = State.ActiveQuests.Duplicate();
        snapshot.ActiveQuests[quest.Id] = next;
        if (choice != null)
        {
            snapshot.DistrictChoices = State.DistrictChoices.Duplicate();
            snapshot.DistrictChoices[quest.RegionId] = choice;
        }
        RunOperation(() => Commit(snapshot));
    }

    /// <summary>Commits rewards and completion together; anything but success offers Retry.</summary>
    private void CompleteQuest(QuestDefinition quest)
    {
        string branch = quest.BranchChoices.Count > 0 && State.DistrictChoices.TryGetValue(quest.RegionId, out Variant chosen)
            ? chosen.AsString() : null;
        if (!_pendingCompletions.ContainsKey(quest.Id))
            _pendingCompletions[quest.Id] = Guid.NewGuid().ToString("D");
        string token = _pendingCompletions[quest.Id];
        RunOperation(() =>
        {
            if (_session > 0)
            {
                TransactionStatus status = WorldTransactionService.CompleteQuest(_session, quest.Id, branch, token).Status;
                if (status != TransactionStatus.Success && status != TransactionStatus.AlreadyCommitted)
                    return $"Quest completion refused: {status}";
            }
            _pendingCompletions.Remove(quest.Id);
            State = BuildSnapshot().WithQuestCompleted(quest.Id, branch);
            ShowToast($"{WorldText.GetText(quest.Title)} · +{quest.Reward.HeroSparks} {WorldText.GetText("Sparks")} · +{quest.Reward.CityCredits} {WorldText.GetText("Credits")}");
            return "";
        });
    }

    /// <summary>Advances the combat objective whose wave was cleared.</summary>
    private void OnWaveCleared(string objectiveId)
    {
        foreach (QuestDefinition quest in WorldQuestRules.QuestsFor(State))
        {
            if (!WorldQuestRules.IsAvailable(quest, State, Progress, IsRecruited))
                continue;
            QuestAction action = WorldQuestRules.Current(quest, State);
            if (action == null || action.Objective.Id != objectiveId)
                continue;
            // A personal quest counts only for its operative; after a swap the wave can be retried.
            if (!string.IsNullOrEmpty(quest.RequiredOperative) && quest.RequiredOperative != OperativeRoster.Current.Active)
            {
                ShowToast(WorldText.GetText(quest.RequiredOperative));
                return;
            }
            AdvanceObjective(action, null);
            return;
        }
    }

    /// <summary>Returns to the last safe point; only the unfinished wave resets.</summary>
    private void OnPlayerDefeated()
    {
        _encounter.Clear();
        _player.RestoreFullVitals();
        ShowToast(WorldText.GetText("Defeated. Returned to safe arrival."));
        WorldPoint safe = State.LastExtraction;
        RunOperation(() => MoveCommitted(safe));
    }

    /// <summary>Stores mission resume and operative before any scene change.</summary>
    private string EnterMission(int mission)
    {
        WorldSave snapshot = BuildSnapshot();
        snapshot.Resume = "mission";
        snapshot.Mission = mission;
        string error = Commit(snapshot);
        if (error.Length > 0)
            return error;
        CampaignProgress.PrepareMission(mission, State.Operative);
        WorldNavigation.LoadScene(GetTree(), WorldMissionRouting.LaunchPath(mission));
        return "";
    }

    /// <summary>The operation terminal in reach, or null.</summary>
    private SideOperationDefinition OperationAt(WorldPoint p) =>
        Definition.Content.Operations.FirstOrDefault(o => o.TerminalLocation.Distance(p) < 10.0);

    /// <summary>At the Skyport terminal.</summary>
    private bool AtSkyport(WorldPoint p) => Definition.Skyport.Distance(p) < 10.0;

    /// <summary>Saves, then starts a city operation.</summary>
    private string EnterOperation(SideOperationDefinition operation)
    {
        string error = Commit(BuildSnapshot());
        if (error.Length > 0)
            return error;
        WorldNavigation.LoadScene(GetTree(), operation.ScenePath);
        return "";
    }

    /// <summary>Offers every open city; flights are free and closed during pursuit.</summary>
    private void OpenSkyport()
    {
        if (CurrentAlert == AlertState.Pursuit)
        {
            ShowToast(WorldText.GetText("Skyport closed during pursuit"));
            return;
        }
        var choices = CityRegistry.All
            .Where(c => c != Definition && CityRegistry.IsOpen(c, IsRecruited, State.Mission))
            .Select(c => new QuestBranchChoice(c.Id, c.DisplayName, "Free flight", "", "")).ToList();
        if (choices.Count == 0)
        {
            ShowToast(WorldText.GetText("Skyport"));
            return;
        }
        _conversation.Open("Skyport", new[] { "Choose a destination." }, choices, id =>
        {
            WorldDefinition city = CityRegistry.ById(id);
            if (city != null)
                RunOperation(() => TravelTo(city));
        });
    }

    /// <summary>Stores departure and arrival together, then swaps the city in place.</summary>
    private string TravelTo(WorldDefinition destination)
    {
        WorldSave departing = BuildSnapshot();
        WorldSave arrival;
        if (_session > 0)
        {
            TravelResult result = WorldStorage.Travel(_session, departing, destination);
            if (result.Error.Length > 0)
                return result.Error;
            arrival = result.Arrival;
        }
        else
        {
            _previewRecords[departing.World] = departing;
            WorldSave home = _previewRecords.GetValueOrDefault(WorldCatalog.Identity) ?? WorldSave.AfterMission(1);
            arrival = WorldStorage.TravelArrival(home, departing, destination, _previewRecords.GetValueOrDefault(destination.Identity));
        }
        if (_player.IsRidingBike)
            _player.ToggleBikeAt(PositionMetres);
        State = arrival;
        _trackedQuest = "";
        UseCity(destination);
        Place(arrival.Position);
        PopulateDestinations();
        return "";
    }

    /// <summary>Points every system at a city; a new stream drops any old batch.</summary>
    private void UseCity(WorldDefinition city)
    {
        _player.City = city;
        if (city != Definition)
        {
            Definition = city;
            _stream = new WorldStream(city);
            _map.ResetView();
        }
        RefreshCityHud();
    }

    /// <summary>Map title and layer list; a city with no underground hides the list.</summary>
    private void RefreshCityHud()
    {
        _mapTitle.Text = WorldText.GetText(Definition.MapTitle);
        _layers.Clear();
        foreach (string text in Definition.LayerNames)
            _layers.AddItem(WorldText.GetText(text));
        _layers.Visible = Definition.LayerNames.Count > 1;
    }

    /// <summary>Transit and elevators commit first; a failed write leaves the position unchanged.</summary>
    private string MoveCommitted(WorldPoint destination)
    {
        WorldSave snapshot = BuildSnapshot();
        snapshot.Position = destination;
        snapshot.Resume = "world";
        string error = Commit(snapshot);
        if (error.Length > 0)
            return error;
        Place(destination);
        if (_mapOpen)
            ToggleMap();
        return "";
    }

    /// <summary>Saves a snapshot; the preview has no campaign to write.</summary>
    private string Commit(WorldSave candidate)
    {
        if (_session > 0)
        {
            string error = WorldStorage.SaveRecord(_session, candidate);
            if (error.Length > 0)
                return error;
        }
        State = candidate;
        return "";
    }

    /// <summary>
    /// Runs an operation behind the single gate. A failure shows Retry and holds navigation until storage
    /// confirms success.
    /// </summary>
    private void RunOperation(Func<string> operation)
    {
        if (_busy && _retryOperation != null)
            return;
        _busy = true;
        _retryOperation = operation;
        _retry.Visible = false;
        _mapRetry.Visible = false;
        _status.Text = WorldText.GetText("Saving campaign…");
        _mapStatus.Text = _status.Text;
        string error = operation();
        if (!IsInsideTree())
            return;
        if (error.Length == 0)
        {
            _retryOperation = null;
            _busy = false;
            _status.Text = WorldText.GetText(_session > 0 ? "Campaign saved" : "Preview · no active campaign");
            _mapStatus.Text = _status.Text;
        }
        else
        {
            _status.Text = WorldText.GetText("Save failed. Retry to continue.");
            _mapStatus.Text = _status.Text;
            _retry.Visible = true;
            _mapRetry.Visible = true;
            (_mapOpen ? _mapRetry : _retry).GrabFocus();
        }
    }

    /// <summary>Repeats the retained operation.</summary>
    private void RetryPendingOperation()
    {
        Func<string> retry = _retryOperation;
        _retryOperation = null;
        if (retry != null)
            RunOperation(retry);
    }

    /// <summary>Stores a validated waypoint; never teleports.</summary>
    public void SetWaypoint(WorldPoint p)
    {
        if (_busy || !Definition.Playable(p))
            return;
        WorldSave snapshot = BuildSnapshot();
        snapshot.Waypoint = p;
        RunOperation(() => Commit(snapshot));
    }

    /// <summary>Nearby landmarks, terminals, residents and safehouses.</summary>
    private void RebuildMarkers()
    {
        foreach (Node2D marker in _markers)
        {
            RemoveChild(marker);
            marker.QueueFree();
        }
        _markers.Clear();
        foreach (Station station in Definition.Stations.Where(s => Definition.Playable(s.Position)))
            AddMarker(station.Position, $"{WorldText.GetText("Free transit")} {station.Id + 1}", new Color("4edee5"));
        foreach (Landmark landmark in Definition.Landmarks)
            AddMarker(landmark.Position, WorldText.GetText(landmark.Name), new Color("e8bd76"), true);
        foreach (Entrance entrance in Definition.Entrances)
            AddMarker(entrance.Position, MissionLabel(entrance), new Color("ffb26a"));
        AddMarker(Definition.Skyport, WorldText.GetText("Skyport"), new Color("9ad0ff"));
        foreach (SideOperationDefinition operation in Definition.Content.Operations)
            AddMarker(operation.TerminalLocation, WorldText.GetText(operation.Name), new Color("ffb26a"));
        for (int i = 0; i < Definition.Elevators.Count; i++)
        {
            AddMarker(Definition.Elevators[i], WorldText.GetText("Elevator"), new Color("89d29c"));
            AddMarker(Definition.Elevators[i].WithLayer(i + 1), WorldText.GetText("Elevator"), new Color("89d29c"));
        }
        foreach (InteriorDefinition interior in Definition.Content.Interiors)
            AddMarker(interior.EntranceLocation, WorldText.GetText(interior.Name), new Color("ff80e5"));
        foreach (Venue venue in VenueCatalog.In(Definition.Id))
        {
            AddMarker(venue.Door, WorldText.GetText(venue.Name), venue.Accent);
            AddFacade(venue);
        }
        bool isDay = WorldQuestRules.IsDay(_worldTimeMinutes);
        foreach (NamedResident resident in Definition.Content.Residents)
        {
            AddMarker(isDay ? resident.DayLocation : resident.EveningLocation,
                $"{WorldText.GetText(resident.Name)} [{resident.Title}]", new Color("a0e080"));
        }
    }

    /// <summary>A building's solid body, behind its door marker.</summary>
    private void AddFacade(Venue venue)
    {
        if (_markers.Count == 0)
            return;
        Node2D marker = _markers[^1];
        // No marker was added when the door is outside the drawn chunks.
        if (marker.Position != ExplorationPlayer.Project(venue.Door.X - _origin.X * 128, venue.Door.Y - _origin.Y * 128))
            return;
        Vector2 size = VenueFacade.Footprint(venue.Kind);
        var body = new StaticBody2D { CollisionLayer = 1, CollisionMask = 2, Position = ExplorationPlayer.Project(0, -1 - size.Y / 2) };
        body.AddChild(WorldChunkView.Box(ExplorationPlayer.Project(size.X, size.Y)));
        marker.AddChild(body);
    }

    /// <summary>"Enter mission N" or "Mission locked N".</summary>
    private string MissionLabel(Entrance entrance) =>
        $"{WorldText.GetText(entrance.Mission <= Progress ? "Enter mission" : "Mission locked")} {entrance.Mission}";

    /// <summary>A plaza beacon; monuments use art picked by destination id.</summary>
    private void AddMarker(WorldPoint p, string text, Color color, bool monument = false)
    {
        Vector3I chunk = p.Chunk();
        if (p.Layer != _origin.Z || Math.Abs(chunk.X - _origin.X) > 1 || Math.Abs(chunk.Y - _origin.Y) > 1)
            return;
        var marker = new Node2D
        {
            Position = ExplorationPlayer.Project(p.X - _origin.X * 128, p.Y - _origin.Y * 128), ZIndex = 2,
        };
        AddChild(marker);
        _markers.Add(marker);
        marker.AddChild(new Polygon2D
        {
            Polygon = new[] { new Vector2(-12, 0), new Vector2(0, -7), new Vector2(12, 0), new Vector2(0, 7) }, Color = color,
        });
        bool plaza = false;
        Landmark landmark = monument ? Definition.Landmarks.FirstOrDefault(l => l.Position == p) : null;
        if (landmark != null)
        {
            plaza = landmark.Kind == "plaza";
            string path = $"{Definition.ArtFolder}landmark_{landmark.Id}.png";
            if (!plaza && ResourceLoader.Exists(path))
                marker.AddChild(new Sprite2D { Texture = GD.Load<Texture2D>(path), Offset = new Vector2(0, -12) });
            if (!plaza)
            {
                var footprint = new StaticBody2D { CollisionLayer = 1, CollisionMask = 2 };
                footprint.AddChild(WorldChunkView.Box(ExplorationPlayer.Project(12, 8)));
                marker.AddChild(footprint);
            }
        }
        var label = new Label
        {
            Text = text, Position = new Vector2(-160, plaza ? -100 : -65), Size = new Vector2(320, 40),
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        label.AddThemeFontSizeOverride("font_size", 16);
        label.AddThemeColorOverride("font_color", color);
        marker.AddChild(label);
    }

    /// <summary>A help line marked with the current bindings.</summary>
    private static string HelpLine(string separator, params (string Action, string Label)[] actions) =>
        string.Join(separator, actions.Select(a => InputPromptBinding.Marked(a.Action, a.Label)));

    /// <summary>Header, minimap, conversation and the map panel, with focus navigation.</summary>
    private void BuildHud()
    {
        _hud = new CanvasLayer { Name = "WorldHUD", Layer = 30 };
        AddChild(_hud);
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        _hud.AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var header = new VBoxContainer { Position = new Vector2(24, 20), MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(header);
        _heading = new Label();
        _heading.AddThemeFontSizeOverride("font_size", 24);
        header.AddChild(_heading);
        _questLabel = new Label { Modulate = new Color("ffea75") };
        _questLabel.AddThemeFontSizeOverride("font_size", 16);
        header.AddChild(_questLabel);
        _hint = new Label();
        header.AddChild(_hint);
        // Rich labels, so controller prompts can show button images.
        RichTextLabel movementHelp = _movementHelp = HelpLabel();
        movementHelp.Name = "MovementHelp";
        movementHelp.CustomMinimumSize = new Vector2(600, 0);
        header.AddChild(movementHelp);

        // The key help hides while touch controls show, because the buttons label themselves.
        TouchControlsNode = TouchControls.Create(TouchLayout.World());
        AddChild(TouchControlsNode);
        InputPromptBinding.Track(movementHelp, () => InputGlyphText.SetLabel(movementHelp, HelpLine("  |  ",
            ("world_left", "Left"), ("world_right", "Right"), ("world_up", "Up"), ("world_down", "Down"),
            ("world_run", "Run"), ("world_bike", "Vehicle"), ("world_map", "Map"), ("world_interact", "Interact"),
            ("world_swap", "Squad"))));

        RichTextLabel combatHelp = _combatHelp = HelpLabel();
        combatHelp.Name = "CombatHelp";
        combatHelp.CustomMinimumSize = new Vector2(600, 0);
        header.AddChild(combatHelp);
        InputPromptBinding.Track(combatHelp, () => InputGlyphText.SetLabel(combatHelp, HelpLine("  |  ",
            ("world_attack", "Attack"), ("world_jump", "Jump"), ("world_dodge", "Dodge"), ("world_defend", "Guard"))));
        void ShowHelp(bool touchShown)
        {
            movementHelp.Visible = !touchShown && !_mapOpen;
            combatHelp.Visible = !touchShown && !_mapOpen;
        }
        TouchControlsNode.ShownChanged += ShowHelp;
        ShowHelp(TouchControlsNode.IsShown);
        _refreshWorldHelp = () => ShowHelp(TouchControlsNode.IsShown);
        // Squad cycles only the unlocked roster.
        TouchControlsNode.SetButtonVisible("world_swap", OperativeRoster.Current.Unlocked().Count > 1);
        _indoorHelp = HelpLabel();
        _indoorHelp.Visible = false;
        header.AddChild(_indoorHelp);
        InputPromptBinding.Track(_indoorHelp, () => InputGlyphText.SetLabel(_indoorHelp, HelpLine("  |  ",
            ("world_left", "Left"), ("world_right", "Right"), ("world_up", "Up"), ("world_down", "Down"),
            ("world_interact", "Interact"))));
        _combatLabel = new Label();
        header.AddChild(_combatLabel);

        _status = new Label();
        header.AddChild(_status);
        _retry = new Button { Text = WorldText.GetText("Retry Save"), Visible = false };
        header.AddChild(_retry);
        _retry.Pressed += RetryPendingOperation;

        _mini = new WorldMap { World = this, Mini = true, MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(_mini);
        _mini.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _mini.OffsetLeft = -284;
        _mini.OffsetRight = -24;
        _mini.OffsetTop = 24;
        _mini.OffsetBottom = 204;

        _conversation = new WorldConversationPanel();
        root.AddChild(_conversation);

        _mapPanel = new PanelContainer { Name = "WorldMapPanel", Visible = false };
        _mapPanel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color("0c1826") });
        root.AddChild(_mapPanel);
        _mapPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var margin = new MarginContainer();
        foreach (string side in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" })
            margin.AddThemeConstantOverride(side, 24);
        _mapPanel.AddChild(margin);
        var row = new HBoxContainer();
        margin.AddChild(row);
        _map = new WorldMap
        {
            Name = "WorldMapViewport", World = this, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            FocusMode = Control.FocusModeEnum.All,
        };
        // The stick moves the pointer, so it must not also walk focus off the map.
        var itself = new NodePath(".");
        _map.FocusNeighborLeft = _map.FocusNeighborRight = _map.FocusNeighborTop = _map.FocusNeighborBottom = itself;
        row.AddChild(_map);

        var panel = new VBoxContainer { CustomMinimumSize = new Vector2(320, 0) };
        row.AddChild(panel);
        _mapTitle = new Label { Text = WorldText.GetText(Definition.MapTitle) };
        panel.AddChild(_mapTitle);
        _mapStatus = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        panel.AddChild(_mapStatus);
        _mapRetry = AddButton(panel, "Retry Save", RetryPendingOperation);
        _mapRetry.Visible = false;

        _layers = new OptionButton();
        foreach (string text in Definition.LayerNames)
            _layers.AddItem(WorldText.GetText(text));
        _layers.ItemSelected += index => _map.SelectLayer((int)index);
        panel.AddChild(_layers);

        var zoom = new HBoxContainer();
        panel.AddChild(zoom);
        AddButton(zoom, "+", () => _map.ChangeZoom(1.3f));
        AddButton(zoom, "−", () => _map.ChangeZoom(1f / 1.3f));

        panel.AddChild(new Label
        {
            Text = WorldText.GetText("Point at a place and select it to set a waypoint."),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        });

        _travel = AddButton(panel, "Free transit", () =>
        {
            if (_chosenStation != null && !_busy && CurrentAlert != AlertState.Pursuit)
            {
                WorldPoint target = _chosenStation.Position;
                RunOperation(() => MoveCommitted(target));
            }
        });

        AddButton(panel, "Clear waypoint", () =>
        {
            if (_busy)
                return;
            WorldSave snapshot = BuildSnapshot();
            snapshot.Waypoint = null;
            RunOperation(() => Commit(snapshot));
        });

        AddButton(panel, "Return to main menu", () =>
        {
            const string menu = "res://scenes/main_menu/main_menu.tscn";
            // Retry may never succeed, so the player may leave and lose only the unsaved step.
            if (_busy && _retry.Visible)
            {
                if (IsInsideTree())
                    WorldNavigation.LoadScene(GetTree(), menu);
                return;
            }
            if (!_busy)
            {
                RunOperation(() =>
                {
                    string error = Commit(BuildSnapshot());
                    if (error.Length == 0 && IsInsideTree())
                        WorldNavigation.LoadScene(GetTree(), menu);
                    return error;
                });
            }
        });

        AddButton(panel, "Close map", ToggleMap);
        RichTextLabel mapHelp = HelpLabel();
        mapHelp.Name = "MapHelp";
        panel.AddChild(mapHelp);
        InputPromptBinding.Track(mapHelp, () =>
        {
            string lines = HelpLine("\n", ("world_interact", "Select"), ("world_zoom_in", "Zoom in"),
                ("world_zoom_out", "Zoom out"), ("world_map", "Close map"));
            bool pad = InputPromptService.Instance?.IsGamepad ?? false;
            lines += "\n" + (pad ? "Menu" : "Tab") + ": " + WorldText.GetText("Map buttons");
            if (!pad)
                lines += "\n" + WorldText.GetText("Right-drag to pan · click for waypoint");
            InputGlyphText.SetLabel(mapHelp, lines);
        });
    }

    /// <summary>A wrapping help label at the theme's normal size.</summary>
    private static RichTextLabel HelpLabel() => InputGlyphText.CreateLabel(16, Colors.White);

    /// <summary>A translated button.</summary>
    private static Button AddButton(Container parent, string text, Action action)
    {
        var button = new Button { Text = WorldText.GetText(text) };
        button.Pressed += action;
        parent.AddChild(button);
        return button;
    }

    /// <summary>Gathers everything the map's pointer can choose.</summary>
    private void PopulateDestinations()
    {
        _places.Clear();
        _chosenStation = null;
        foreach (Venue venue in VenueCatalog.In(Definition.Id))
            Destination(WorldText.GetText(venue.Name), venue.Door);
        foreach (Entrance entrance in Definition.Entrances)
            Destination(MissionLabel(entrance), entrance.Position);
        foreach (Landmark landmark in Definition.Landmarks)
            Destination(WorldText.GetText(landmark.Name), landmark.Position);
        Destination(WorldText.GetText("Skyport"), Definition.Skyport);
        foreach (SideOperationDefinition operation in Definition.Content.Operations)
            Destination(WorldText.GetText(operation.Name), operation.TerminalLocation, color: new Color("c9a0ff"));
        // Only safehouses in playable areas.
        foreach (InteriorDefinition safehouse in Definition.Content.Interiors)
        {
            if (Definition.Content.ListedSafehouseIds.Contains(safehouse.Id))
                Destination(WorldText.GetText(safehouse.Name), safehouse.EntranceLocation, color: new Color("ff80e5"));
        }
        foreach (Station station in Definition.Stations.Where(s => Definition.Playable(s.Position)))
            Destination($"{WorldText.GetText(Definition.RegionAt(station.Position).Name)} / {station.Id + 1}", station.Position, station);
        _map.Places = _places;
        _travel.Disabled = true;
    }

    /// <summary>Adds one place; a station is also a transit endpoint.</summary>
    private void Destination(string label, WorldPoint p, Station station = null, Color? color = null) =>
        _places.Add(new MapPlace(label, p, station, color));

    /// <summary>A choice on the map: the waypoint goes there, and a station can be travelled to.</summary>
    public void ChoosePlace(MapPlace place, WorldPoint ground)
    {
        _chosenStation = place?.Station;
        _travel.Disabled = CurrentAlert == AlertState.Pursuit || _chosenStation == null;
        SetWaypoint(place?.Position ?? ground);
    }

    /// <summary>The pad's Menu button or Tab moves between the map and its buttons; cancel goes back.</summary>
    private bool MapFocusInput(InputEvent input)
    {
        bool toggle = input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Start }
            || input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Tab };
        if (toggle && _map.HasFocus())
            _layers.GrabFocus();
        else if (toggle || (input.IsActionPressed("ui_cancel") && !_map.HasFocus()))
            _map.GrabFocus();
        else
            return false;
        return true;
    }

    /// <summary>The map blocks movement and focuses the destination list.</summary>
    private void ToggleMap()
    {
        _mapOpen = !_mapOpen;
        _mapPanel.Visible = _mapOpen;
        _mini.Visible = !_mapOpen;
        TouchControlsNode?.SetSuppressed(_mapOpen);
        _refreshWorldHelp?.Invoke();
        if (_mapOpen)
        {
            _map.OpenAround(PositionMetres);
            _map.GrabFocus();
        }
    }

    /// <summary>Restores the menu cursor and prompt policy.</summary>
    public override void _ExitTree()
    {
        Input.MouseMode = Input.MouseModeEnum.Hidden;
        Global.Instance?.SetControlPromptVisible(true);
    }
}
