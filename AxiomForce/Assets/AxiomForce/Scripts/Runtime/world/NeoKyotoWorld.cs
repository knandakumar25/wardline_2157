#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// Streamed Neo-Los Angeles exploration scene (keeps class name <c>NeoKyotoWorld</c> for save compatibility).
    /// Handles 48-minute weather cycles, chunk streaming, playable Little Tokyo &amp; Concrete Wards quests,
    /// map/conversation overlays, and account save persistence.
    /// </summary>
    public sealed class NeoKyotoWorld : MonoBehaviour
    {
        public enum AlertState { None, Suspicion, Search, Pursuit }
        public enum WeatherState { Clear, Rain, Fog, RegionalStorm }

        public static WeatherState GetWeatherForTime(double worldMinutes)
        {
            double cycle = (worldMinutes % 48.0 + 48.0) % 48.0;
            return cycle switch
            {
                < 24.0 => WeatherState.Clear,
                < 32.0 => WeatherState.Rain,
                < 40.0 => WeatherState.Fog,
                _ => WeatherState.RegionalStorm
            };
        }

        public WeatherState CurrentWeather => GetWeatherForTime(_worldTimeMinutes);
        public WorldDefinition Definition => _world;
        public WorldSave State => _state;
        public int Progress => _progress;
        /// <summary>The player's world position in metres, derived from the player's pixel position and the origin chunk (as the original does).</summary>
        public WorldPoint PositionMetres => _player == null
            ? _positionMetres
            : new WorldPoint(_origin.X * 128 + _player.Position.x / 16.0, _origin.Y * 128 + _player.Position.y / (16.0 * 0.65), _origin.Layer);
        public bool MapOpen => _mapPanel != null && _mapPanel.activeSelf;
        /// <summary>The player controller, for tests and tools.</summary>
        public ExplorationPlayer Player => _player;
        /// <summary>The current local alert, taken from the live hostiles.</summary>
        public AlertState CurrentAlert { get; private set; } = AlertState.None;
        /// <summary>Accessibility and assist settings; the parry scale and shake scale are read from here.</summary>
        public AccessibilityProfile Accessibility { get; set; } = AccessibilityProfile.Default;
        /// <summary>Number of chunk views currently resident (nine around the player).</summary>
        public int ResidentChunks => _views.Count;

        private WorldDefinition _world = WorldCatalog.Definition;
        private readonly WorldStream _stream = new();
        private readonly Dictionary<ChunkAddress, WorldChunkView> _views = new();
        private WorldSave _state = WorldSave.AfterMission(1);
        private WorldPoint _positionMetres = new(64000, 64000);
        private ChunkAddress _origin;
        private int _progress = 1;
        private double _worldTimeMinutes;

        private ExplorationPlayer _player = null!;
        private WorldEncounterController _encounters = null!;
        private WorldConversationPanel _conversation = null!;
        private WorldMap _miniMap = null!;
        private WorldMap _fullMap = null!;
        private GameObject? _mapPanel;
        private TMP_Text? _statusLabel, _headingLabel, _questLabel;
        private bool _initialized;
        private int _session = -1;
        private bool _busy;
        private string _toast = "";
        private double _toastSeconds;
        private string? _trackedQuest;
        // One token per quest, so retrying a failed completion can never earn its rewards twice.
        private readonly Dictionary<string, string> _pendingCompletions = new();
        // Unsaved stand-ins for each city's database row, used only by the preview with no campaign.
        private readonly Dictionary<string, WorldSave> _previewRecords = new();

        /// <summary>Initializes city exploration and takes ownership of the exploration cue.</summary>
        private void Awake()
        {
            EnsureInitialized();
            WardlineScore.Play(WardlineScore.Exploration, this);
        }

        /// <summary>Releases the exploration cue when leaving the world.</summary>
        private void OnDestroy() => WardlineScore.Release(this);

        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _session = SessionManager.Instance?.CurrentSessionId ?? -1;
            _progress = Math.Max(1, Global.Instance?.UnlockedLevels ?? 1);
            _state = WorldSave.AfterMission(_progress);
            _positionMetres = _state.Position;
            _origin = new ChunkAddress((int)Math.Floor(_positionMetres.X / 128.0), (int)Math.Floor(_positionMetres.Y / 128.0), _positionMetres.Layer);

            var playerGo = new GameObject("ExplorationPlayer");
            playerGo.transform.SetParent(transform, false);
            _player = playerGo.AddComponent<ExplorationPlayer>();
            _player.City = _world;
            _player.MovementEnabled = true;

            // The original's player node carries a Camera2D at (0, -40) with zoom 0.8 and no smoothing. Without a Unity camera
            // linked to the viewport the world drew nothing but an unscaled blank field.
            GameplayCamera.EnsureFor(transform, glow: false);   // no WorldEnvironment in the original world scene
            var camGo = new GameObject("Camera2D");
            camGo.transform.SetParent(playerGo.transform, false);
            camGo.transform.localPosition = AxiomForce.Parity.PixelSpace.ToUnity(new Vector2(0f, -40f));
            var cam = camGo.AddComponent<AxCamera2D>();
            cam.Zoom = new Vector2(0.8f, 0.8f);
            cam.PositionSmoothingEnabled = false;
            cam.Enabled = true;

            var encGo = new GameObject("WorldEncounters");
            encGo.transform.SetParent(transform, false);
            _encounters = encGo.AddComponent<WorldEncounterController>();
            _encounters.WaveCleared += OnWaveCleared;
            _player.Defeated += OnPlayerDefeated;
            OperativeRoster.BeginLevel(_progress);

            // The original's Place(): the player stands at the saved position measured from the origin chunk's corner.
            _player.Position = ExplorationPlayer.Project(_positionMetres.X - _origin.X * 128, _positionMetres.Y - _origin.Y * 128);

            BuildHud();
            SyncChunks();
        }

        private void BuildHud()
        {
            var hudGo = new GameObject("WorldHud");
            hudGo.transform.SetParent(transform, false);
            var canvas = hudGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 4000;
            var scaler = hudGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            hudGo.AddComponent<GraphicRaycaster>();

            var headerGo = new GameObject("Heading");
            headerGo.transform.SetParent(hudGo.transform, false);
            var hRect = headerGo.AddComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(0f, 1f);
            hRect.offsetMin = new Vector2(24f, -72f);
            hRect.offsetMax = new Vector2(620f, -24f);
            _headingLabel = headerGo.AddComponent<TextMeshProUGUI>();
            _headingLabel.fontSize = 22f;
            _headingLabel.color = Color.white;

            var statusGo = new GameObject("Status");
            statusGo.transform.SetParent(hudGo.transform, false);
            var sRect = statusGo.AddComponent<RectTransform>();
            sRect.anchorMin = new Vector2(0f, 1f);
            sRect.anchorMax = new Vector2(0f, 1f);
            sRect.offsetMin = new Vector2(24f, -110f);
            sRect.offsetMax = new Vector2(620f, -72f);
            _statusLabel = statusGo.AddComponent<TextMeshProUGUI>();
            _statusLabel.fontSize = 16f;
            _statusLabel.color = new Color(0.75f, 0.92f, 1f, 1f);

            var questGo = new GameObject("Quest");
            questGo.transform.SetParent(hudGo.transform, false);
            var qRect = questGo.AddComponent<RectTransform>();
            qRect.anchorMin = new Vector2(0f, 1f);
            qRect.anchorMax = new Vector2(0f, 1f);
            qRect.offsetMin = new Vector2(24f, -150f);
            qRect.offsetMax = new Vector2(620f, -110f);
            _questLabel = questGo.AddComponent<TextMeshProUGUI>();
            _questLabel.fontSize = 16f;
            _questLabel.color = new Color(1f, 0.92f, 0.55f, 1f);

            // The original anchors the minimap to the top right of the HUD layer: 260 x 180 pixels, 24 from the top and right edges.
            // A screen-space canvas layer keeps it fixed on screen while the camera follows the player.
            var miniLayerGo = new GameObject("MiniMapLayer");
            miniLayerGo.transform.SetParent(transform, false);
            miniLayerGo.AddComponent<AxCanvasLayer>().Layer = 1;
            var miniGo = new GameObject("MiniMap");
            miniGo.transform.SetParent(miniLayerGo.transform, false);
            _miniMap = miniGo.AddComponent<WorldMap>();
            _miniMap.World = this;
            _miniMap.Mini = true;
            _miniMap.Size = new Vector2(260f, 180f);
            miniGo.transform.localPosition = AxiomForce.Parity.PixelSpace.ToUnity(new Vector2(1920f - 284f, 24f));

            _mapPanel = new GameObject("MapPanel");
            _mapPanel.transform.SetParent(hudGo.transform, false);
            var mapGo = new GameObject("FullMap");
            mapGo.transform.SetParent(_mapPanel.transform, false);
            _fullMap = mapGo.AddComponent<WorldMap>();
            _fullMap.World = this;
            _fullMap.Mini = false;
            _fullMap.Size = new Vector2(900f, 900f);
            _mapPanel.SetActive(false);

            var convGo = new GameObject("WorldConversationPanel");
            convGo.transform.SetParent(hudGo.transform, false);
            _conversation = convGo.AddComponent<WorldConversationPanel>();
            _conversation.EnsureBuilt();
            convGo.SetActive(false);

            RefreshLabels();
        }

        public void SetWaypoint(WorldPoint point)
        {
            _state = _state with { Waypoint = point };
            _miniMap?.QueueRedraw();
            _fullMap?.QueueRedraw();
        }

        public void AdvanceTime(double minutes)
        {
            _worldTimeMinutes += minutes;
        }

        public void SyncChunks()
        {
            var needed = WorldStream.Window(_origin, 1);
            foreach (var addr in needed)
            {
                if (_views.ContainsKey(addr)) continue;
                var data = WorldGeneration.Generate(_world, addr);
                var go = new GameObject($"Chunk_{addr.X}_{addr.Y}_{addr.Layer}");
                go.transform.SetParent(transform, false);
                Vector2 chunkPx = ExplorationPlayer.Project((addr.X - _origin.X) * 128, (addr.Y - _origin.Y) * 128);
                go.transform.localPosition = AxiomForce.Parity.PixelSpace.ToUnity(chunkPx);
                var view = go.AddComponent<WorldChunkView>();
                view.Initialize(data, _world);
                _views[addr] = view;
            }
        }

        public async Task SaveWorldAsync()
        {
            int session = SessionManager.Instance?.CurrentSessionId ?? -1;
            if (session <= 0) return;
            _state = _state with { Position = _positionMetres };
            await WorldStorage.SaveAsync(session, _state);
        }

        /// <summary>Refreshes the heading, status/toast and tracked-quest labels.</summary>
        private void RefreshLabels()
        {
            var p = PositionMetres;
            var region = _world.Region(p);
            string tod = (_worldTimeMinutes % 48.0) < 24.0 ? "Day" : "Night";
            if (_headingLabel != null) _headingLabel.text = $"{WorldText.Get(region.Name)}  /  {WorldText.Get(OperativeRoster.Current.Active)}  [{tod}]";
            if (_statusLabel != null)
                _statusLabel.text = _toastSeconds > 0 ? _toast
                    : $"{WorldText.Get("Weather")}: {CurrentWeather}  ·  {WorldText.Get("Health")} {_player.CurrentHealth:0}/{_player.MaxHealth:0} · {WorldText.Get("Shield")} {_player.CurrentShield:0}/{_player.MaxShield:0}";
            var tracked = WorldQuestRules.Tracked(_state, _trackedQuest, _progress, IsRecruited);
            if (_questLabel != null)
                _questLabel.text = tracked != null ? $"{WorldText.Get(tracked.Quest.Title)}: {WorldText.Get(tracked.Objective.Description)}" : "";
        }

        /// <summary>Reads this frame's world actions, moves the player, runs encounters and refreshes the HUD.</summary>
        private void Update()
        {
            if (!_initialized || Time.timeScale <= 0) return;
            if (!_busy && !MapOpen && !_conversation.IsOpen && FrontEndHost.TryOpenGameplayPause()) return;
            var actions = InputPromptService.Instance?.Actions;
            if (actions != null)
            {
                foreach (string action in PressedActions)
                    if (actions.WasPressed(action)) Press(action);
                if (_player.IsDefending && !actions.IsHeld("world_defend")) _player.ExecuteDefend(false);
            }
            bool frozen = _busy || MapOpen || _conversation.IsOpen;
            _player.MovementEnabled = !frozen;
            Vector2 direction = actions == null || frozen ? Vector2.zero : new Vector2(
                actions.Strength("world_right") - actions.Strength("world_left"),
                actions.Strength("world_down") - actions.Strength("world_up"));
            if (direction.sqrMagnitude > 1f) direction.Normalize();
            _player.Step(Time.deltaTime, direction, false, false, false, false, false, actions?.IsHeld("world_run") == true);

            // Crossing into another chunk rebases rendering so coordinates stay small.
            var here = PositionMetres;
            if (here.Chunk != _origin) Place(here);

            // The clock stops in menus and conversations, as the world's time rules require.
            if (!MapOpen && !_conversation.IsOpen) _worldTimeMinutes += Time.deltaTime / 60.0;
            if (_toastSeconds > 0) _toastSeconds -= Time.deltaTime;
            UpdateEncounters(Time.deltaTime, here);
            RefreshLabels();
        }

        /// <summary>The world actions polled each frame and routed through <see cref="Press"/>.</summary>
        private static readonly string[] PressedActions =
            { "world_map", "world_attack", "world_dodge", "world_defend", "world_bike", "world_swap", "world_interact" };

        /// <summary>Starts objective waves, advances live drones and derives the alert from what they are doing.</summary>
        private void UpdateEncounters(double delta, WorldPoint p)
        {
            // MovementEnabled also covers saving and menus, so drones never advance on a player who can't move.
            if (_player.MovementEnabled)
            {
                var combat = _encounters.WaveKey == null
                    ? WorldQuestRules.FindCombat(_state, p, _progress, OperativeRoster.Current.Active, IsRecruited) : null;
                if (combat != null) _encounters.StartWave(combat.Objective.Id, combat.Objective.TargetLocation, combat.Objective.RequiredCount);
                _encounters.Tick(delta, p, _origin, damage => _player.TakeDamage(damage));
            }
            CurrentAlert = _encounters.Alert;
        }

        /// <summary>Whether a required operative has joined the squad in this campaign.</summary>
        private static bool IsRecruited(string operative) => OperativeRoster.Current.IsUnlocked(operative);

        /// <summary>Copies the live position, operative, clock and vehicle into the state, the one source for every save.</summary>
        private WorldSave BuildSnapshot() => _state with
        {
            Position = PositionMetres,
            Operative = OperativeRoster.Current.Active,
            WorldTimeMinutes = _worldTimeMinutes,
            ActiveVehicle = _player.IsRidingBike ? WorldContentCatalog.StarterBike.Id : null
        };

        /// <summary>Rebases rendering to the chunk around <paramref name="p"/>: old views are dropped and the player re-projected.</summary>
        private void Place(WorldPoint p)
        {
            foreach (var view in _views.Values) if (view != null) Destroy(view.gameObject);
            _views.Clear();
            _encounters.Clear();
            _origin = p.Chunk;
            _player.Position = ExplorationPlayer.Project(p.X - _origin.X * 128, p.Y - _origin.Y * 128);
            SyncChunks();
        }

        /// <summary>Shows a short message that survives the per-frame label refresh.</summary>
        private void ShowToast(string text, double seconds = 4)
        {
            _toast = text;
            _toastSeconds = seconds;
        }

        /// <summary>Commits an immutable snapshot to the account's save slot. Preview mode has no persistent campaign.</summary>
        private async Task Commit(WorldSave candidate)
        {
            if (_session > 0) await WorldStorage.SaveAsync(_session, candidate);
            if (this != null) _state = candidate;
        }

        /// <summary>Runs a save-backed operation with input held until it finishes; a failure releases the hold and reports.</summary>
        private async void RunOperation(Func<Task> operation)
        {
            if (_busy) return;
            _busy = true;
            try { await operation(); }
            catch (Exception) { if (this != null) ShowToast(WorldText.Get("Save failed. Retry to continue.")); }
            finally { if (this != null) _busy = false; }
        }

        // ----- Input ---------------------------------------------------------------------------------------------

        /// <summary>
        /// Handles one pressed world action: map, combat, bike, squad swap and interaction (the original's <c>_UnhandledInput</c>).
        /// Public so tests and touch controls can send the same press real input produces.
        /// </summary>
        public void Press(string action)
        {
            if (_conversation.IsOpen)
            {
                if (action == "ui_cancel") _conversation.Cancel();
                return;
            }
            if (action == "world_map") { ToggleMap(); return; }
            if (_busy) return;
            if (action == "ui_cancel") { if (MapOpen) ToggleMap(); return; }
            if (!MapOpen && HandleCombatInput(action)) return;
            if (MapOpen) return;
            if (action == "world_bike") { _player.ToggleBike(PositionMetres); return; }
            if (action == "world_swap")
            {
                OperativeRoster.Current.Cycle(1);
                _player.LoadVisuals();
                if (Global.Instance != null) Global.Instance.SelectedCharacter = OperativeRoster.Current.Active;
                return;
            }
            if (action == "world_interact") Interact();
        }

        /// <summary>Opens or closes the full map; the map blocks movement.</summary>
        private void ToggleMap()
        {
            if (_mapPanel != null) _mapPanel.SetActive(!_mapPanel.activeSelf);
        }

        /// <summary>Reads the combat actions. Returns true when the press was used.</summary>
        private bool HandleCombatInput(string action)
        {
            switch (action)
            {
                case "world_attack":
                    if (_player.ExecuteAttack())
                        _encounters.StrikeFromPlayer(PositionMetres, _player.Facing, OperativeRegistry.GetProfile(OperativeRoster.Current.Active).MeleePrimaryDamage);
                    return true;
                case "world_dodge": _player.ExecuteDodge(); return true;
                case "world_defend": _player.ExecuteDefend(true); return true;
            }
            return false;
        }

        // ----- Interaction and quests ------------------------------------------------------------------------------

        /// <summary>The single decision about what interact does here, shared by the action and its hint.</summary>
        private (QuestAction? Quest, NamedResident? Resident, InteriorDefinition? Interior) ResolveInteractable(WorldPoint p)
        {
            bool isDay = WorldQuestRules.IsDay(_worldTimeMinutes);
            var quest = WorldQuestRules.FindInteractable(_state, p, _progress, isDay, OperativeRoster.Current.Active, IsRecruited);
            var interior = _world.Content.Interiors.Where(i => i.EntranceLocation.Distance(p) < 14).OrderBy(i => i.EntranceLocation.Distance(p)).FirstOrDefault();
            var resident = _world.Content.Residents.Where(r => (isDay ? r.DayLocation : r.EveningLocation).Distance(p) < 14)
                .OrderBy(r => (isDay ? r.DayLocation : r.EveningLocation).Distance(p)).FirstOrDefault();
            return (quest, resident, interior);
        }

        /// <summary>Launches missions, safehouses, resident dialogues and quest steps.</summary>
        private void Interact()
        {
            var p = PositionMetres;
            // A current quest step always wins, then an open mission, then a resident, then a building.
            var (quest, resident, interior) = ResolveInteractable(p);
            if (quest != null) { OpenObjective(quest); return; }
            var missionHere = _world.NearbyEntrance(p);
            if (missionHere != null && missionHere.Mission <= _progress) { RunOperation(() => EnterMission(missionHere.Mission)); return; }
            if (resident != null)
            {
                // A resident standing at a door must not hide it, so the conversation offers the building too.
                var door = interior;
                _conversation.Open(resident.Name, new[] { resident.GreetingDialogue }, null, _ => { }, null, door?.Name,
                    door == null ? null : () => EnterSafehouse(door));
                return;
            }
            if (interior != null) { EnterSafehouse(interior); return; }
            var operation = _world.Content.Operations.FirstOrDefault(o => o.TerminalLocation.Distance(p) < 10);
            if (operation != null) { RunOperation(() => EnterOperation(operation)); return; }
            if (_world.Skyport.Distance(p) < 10) { OpenSkyport(); return; }
            for (int i = 0; i < _world.Elevators.Count; i++)
            {
                if (_world.Elevators[i].Distance(p with { Layer = 0 }) < 8 && (p.Layer == 0 || p.Layer == i + 1))
                {
                    var target = _world.Elevators[i] with { Layer = p.Layer == 0 ? i + 1 : 0 };
                    RunOperation(() => MoveCommitted(target));
                    return;
                }
            }
        }

        /// <summary>Stows the vehicle; places offering care restore vitals and become the defeat return point.</summary>
        private void EnterSafehouse(InteriorDefinition interior)
        {
            if (_player.IsRidingBike) _player.ToggleBike(PositionMetres);
            bool heals = interior.ProvidedServices.Any(s => s is "rest_heal" or "medical_clinic" or "first_aid");
            if (!heals) { ShowToast(WorldText.Get(interior.Name)); return; }
            _player.RestoreFullVitals();
            ShowToast($"{WorldText.Get(interior.Name)} · {WorldText.Get("Vitals restored")}");
            var entrance = interior.EntranceLocation;
            RunOperation(() => Commit(BuildSnapshot() with { LastExtraction = entrance }));
        }

        /// <summary>Shows an objective's conversation. Finishing advances it; leaving changes nothing.</summary>
        private void OpenObjective(QuestAction action)
        {
            var talk = WorldDialogueCatalog.For(action.Objective);
            var choices = action.Objective.Type == ObjectiveType.MakeConsequentialChoice ? action.Quest.BranchChoices : null;
            _conversation.Open(talk.Speaker, talk.Lines, choices, choice => AdvanceObjective(action, choice));
        }

        /// <summary>Stores the next step, applying state only after the write succeeds; the final step completes the quest.</summary>
        private void AdvanceObjective(QuestAction action, string? choice)
        {
            var quest = action.Quest;
            _trackedQuest = quest.Id;
            int next = action.ObjectiveIndex + 1;
            if (next >= quest.Objectives.Count) { CompleteQuest(quest); return; }
            var active = _state.ActiveQuests != null ? new Dictionary<string, int>(_state.ActiveQuests) : new();
            active[quest.Id] = next;
            var snapshot = BuildSnapshot() with { ActiveQuests = active };
            if (choice != null)
            {
                var choices = _state.DistrictChoices != null ? new Dictionary<int, string>(_state.DistrictChoices) : new();
                choices[quest.RegionId] = choice;
                snapshot = snapshot with { DistrictChoices = choices };
            }
            RunOperation(() => Commit(snapshot));
        }

        /// <summary>Commits rewards and completion together; any receipt other than success is reported and retried.</summary>
        private void CompleteQuest(QuestDefinition quest)
        {
            string? branch = null;
            if (quest.BranchChoices is { Count: > 0 }) _state.DistrictChoices?.TryGetValue(quest.RegionId, out branch);
            if (!_pendingCompletions.TryGetValue(quest.Id, out string? token)) _pendingCompletions[quest.Id] = token = Guid.NewGuid().ToString();
            string? finalBranch = branch;
            RunOperation(async () =>
            {
                if (_session > 0)
                {
                    var receipt = await WorldTransactionService.CompleteQuestAsync(_session, quest.Id, finalBranch, token);
                    if (receipt.Status is not (TransactionStatus.Success or TransactionStatus.AlreadyCommitted))
                        throw new InvalidOperationException($"Quest completion refused: {receipt.Status}");
                    if (this == null) return;
                }
                _pendingCompletions.Remove(quest.Id);
                _state = BuildSnapshot().WithQuestCompleted(quest.Id, finalBranch);
                ShowToast($"{WorldText.Get(quest.Title)} · +{quest.Reward.HeroSparks} {WorldText.Get("Sparks")} · +{quest.Reward.CityCredits} {WorldText.Get("Credits")}");
            });
        }

        /// <summary>Advances the combat objective whose wave was just cleared.</summary>
        private void OnWaveCleared(string objectiveId)
        {
            foreach (var quest in WorldQuestRules.QuestsFor(_state))
            {
                if (!WorldQuestRules.IsAvailable(quest, _state, _progress, IsRecruited)) continue;
                var action = WorldQuestRules.Current(quest, _state);
                if (action?.Objective.Id != objectiveId) continue;
                // A personal quest only counts for its own operative; after a mid-fight swap the wave can be retried.
                if (quest.RequiredOperative != null && quest.RequiredOperative != OperativeRoster.Current.Active)
                {
                    ShowToast(WorldText.Get(quest.RequiredOperative));
                    return;
                }
                AdvanceObjective(action, null);
                return;
            }
        }

        /// <summary>Ends the fight and returns to the last safe point. Quests are kept; only the unfinished wave resets.</summary>
        private void OnPlayerDefeated()
        {
            _encounters.Clear();
            _player.RestoreFullVitals();
            ShowToast(WorldText.Get("Defeated. Returned to safe arrival."));
            var safe = _state.LastExtraction;
            RunOperation(() => MoveCommitted(safe));
        }

        /// <summary>Free transit and elevator travel commit first; a failed write leaves position and state unchanged.</summary>
        private async Task MoveCommitted(WorldPoint destination)
        {
            await Commit(BuildSnapshot() with { Position = destination, Resume = "world" });
            if (this == null) return;
            Place(destination);
            if (MapOpen) ToggleMap();
        }

        /// <summary>Stores mission-resume mode and operative, then loads the mission scene.</summary>
        private async Task EnterMission(int mission)
        {
            await Commit(BuildSnapshot() with { Resume = "mission", Mission = mission });
            if (this == null) return;
            CampaignProgress.PrepareMission(mission, _state.Operative);
            FrontEndHost.Instance?.Load(WorldMissionRouting.LaunchPath(mission));
        }

        /// <summary>Saves, then starts a city operation; finishing it reloads this scene in the same city.</summary>
        private async Task EnterOperation(SideOperationDefinition operation)
        {
            await Commit(BuildSnapshot());
            if (this != null) FrontEndHost.Instance?.Load(operation.ScenePath);
        }

        /// <summary>Offers every open city as a choice. Flights are free, and blocked during pursuit like transit.</summary>
        private void OpenSkyport()
        {
            if (CurrentAlert == AlertState.Pursuit) { ShowToast(WorldText.Get("Skyport closed during pursuit")); return; }
            var choices = CityRegistry.All.Where(c => c != _world && CityRegistry.IsOpen(c, IsRecruited, _state.Mission))
                .Select(c => new QuestBranchChoice(c.Id, c.DisplayName, "Free flight", "", "")).ToArray();
            if (choices.Length == 0) { ShowToast(WorldText.Get("Skyport")); return; }
            _conversation.Open("Skyport", new[] { "Choose a destination." }, choices, id =>
            {
                var city = CityRegistry.ById(id);
                if (city != null) RunOperation(() => TravelTo(city));
            });
        }

        /// <summary>Stores the departure and arrival together, then swaps the loaded city in place.</summary>
        private async Task TravelTo(WorldDefinition destination)
        {
            var departing = BuildSnapshot();
            WorldSave arrival;
            if (_session > 0) arrival = await WorldStorage.TravelAsync(_session, departing, destination);
            else
            {
                _previewRecords[departing.World] = departing;
                var home = _previewRecords.GetValueOrDefault(WorldCatalog.Identity) ?? WorldSave.AfterMission(1);
                arrival = WorldStorage.TravelArrival(home, departing, destination, _previewRecords.GetValueOrDefault(destination.Identity));
            }
            if (this == null) return;
            if (_player.IsRidingBike) _player.ToggleBike(PositionMetres);
            _state = arrival;
            _trackedQuest = null;
            _world = destination;
            _player.City = destination;
            Place(arrival.Position);
        }

        // ----- Preview and inspection hooks (the original parity; used by tests and tools) ------------------------------

        /// <summary>Moves the player for automated tests. Refused for a real campaign, so it can never alter a save.</summary>
        public void PreviewPlace(double x, double y)
        {
            if (_session > 0) return;
            Place(new WorldPoint(x, y));
        }

        /// <summary>Flies to a city for tests, without saving. Refused for a real campaign. Returns false if the city is unknown.</summary>
        public bool PreviewTravel(string cityId)
        {
            var city = CityRegistry.ById(cityId);
            if (_session > 0 || city == null || city == _world) return false;
            RunOperation(() => TravelTo(city));
            return true;
        }

        /// <summary>Sets the world clock for tests. Refused for a real campaign.</summary>
        public void PreviewSetWorldMinutes(double minutes) { if (_session <= 0) _worldTimeMinutes = minutes; }

        /// <summary>Spawns one drone for tests. Returns false when the budget refuses it.</summary>
        public bool PreviewSpawnHostile(double x, double y) => _session <= 0 && _encounters.TrySpawn(x, y);

        /// <summary>Marks a prerequisite quest finished for tests. Refused for a real campaign.</summary>
        public void PreviewCompleteQuest(string questId) { if (_session <= 0) _state = _state.WithQuestCompleted(questId, null); }

        /// <summary>The saved objective index of a quest.</summary>
        public int ObjectiveIndex(string questId) => _state.ActiveQuests != null && _state.ActiveQuests.TryGetValue(questId, out int index) ? index : 0;

        /// <summary>Whether a quest has been completed.</summary>
        public bool IsQuestComplete(string questId) => _state.CompletedQuests?.ContainsKey(questId) == true;

        /// <summary>Whether a conversation is currently open.</summary>
        public bool ConversationOpen => _conversation != null && _conversation.IsOpen;

        /// <summary>The conversation panel, so tests can press its buttons by name.</summary>
        public WorldConversationPanel Conversation => _conversation;

        /// <summary>Read-only diagnostic snapshot, the Unity counterpart of the original's <c>InspectionState</c> dictionary.</summary>
        public Dictionary<string, object> InspectionState()
        {
            var p = PositionMetres;
            return new Dictionary<string, object>
            {
                ["city"] = _world.Id, ["x"] = p.X, ["y"] = p.Y, ["layer"] = p.Layer,
                ["resident"] = ResidentChunks, ["busy"] = _busy, ["map_open"] = MapOpen, ["progress"] = _progress,
                ["moving_enabled"] = _player.MovementEnabled, ["riding_bike"] = _player.IsRidingBike,
                ["riding_boat"] = _player.IsRidingBoat, ["alert_state"] = CurrentAlert.ToString(),
                ["world_time"] = _worldTimeMinutes, ["weather"] = CurrentWeather.ToString(),
                ["conversation_open"] = ConversationOpen, ["live_hostiles"] = _encounters.LiveCount,
                ["wave"] = _encounters.WaveKey ?? "", ["health"] = _player.CurrentHealth, ["last_toast"] = _toast,
                ["completed_quests"] = _state.CompletedQuests?.Count ?? 0,
            };
        }
    }
}
