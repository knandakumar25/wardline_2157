#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using AxiomForce.Compat;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Common contract for arrival intros and aftermath epilogues attached by missions.</summary>
    public interface IMissionOverlay
    {
        event Action Finished;
    }

    /// <summary>
    /// Base class for the campaign's code-built side-scrolling missions.
    /// Owns backdrop/parallax, world/actor containers, squad-aware player and camera, combat HUD, mission HUD,
    /// checkpoint shrines, chasm recovery, optional memory fragments, music, pause routing, and mission completion.
    /// </summary>
    public abstract class CodeLevel : MonoBehaviour
    {
        // ─── Level definition (override in subclasses) ───────────────────────────
        protected virtual bool IsCityOperation => false;
        protected virtual string CityOperationTitle => "";
        protected virtual void OnCityOperationFinished(int score) { }
        protected abstract int MissionNumber { get; }
        protected virtual RectInt WorldBounds => new RectInt(0, -1300, 9460, 2120);
        protected abstract Vector2 StartPosition { get; }
        protected virtual string? BackdropPath => null;
        protected virtual SkylinePalette SkylinePalette => SkylinePalette.Night;
        protected virtual Color PlatformTint => Color.white;
        /// <summary>Indexed score asset for this mission or optional city operation.</summary>
        public string MusicPath => WardlineScore.PathFor(ScoreCue);

        /// <summary>Uses the shared operation cue only for missions launched as city activities.</summary>
        private string ScoreCue => IsCityOperation ? WardlineScore.SideOperation : WardlineScore.Mission(MissionNumber);
        protected virtual IEnumerable<(string Name, Vector2 Position)> Shrines => Array.Empty<(string, Vector2)>();
        protected virtual IEnumerable<Vector2> FragmentPositions => Array.Empty<Vector2>();
        protected abstract void BuildGeometry();
        protected virtual void BuildObjectives() { }
        protected virtual void BuildHazards() { }
        protected virtual void SpawnEnemies() { }
        protected virtual void OnLevelReady() { }
        protected virtual void UpdateMission() { }
        protected virtual void OnRecoveryStarting() { }
        protected virtual void OnRecoveryCompleted() { }
        protected virtual bool CanActivateCheckpoint(PalaceObjective shrine) => true;
        protected virtual string ComputeObjective() => "Reach the end of the mission";
        protected virtual string IntroLine() => "";
        protected virtual string TitleCardTitle(string narrativeTitle) => narrativeTitle;
        protected virtual string TitleCardObjective(string narrativeObjective) => narrativeObjective;
        protected virtual string CompletionLine => "MISSION COMPLETE";

        // ─── Public state ────────────────────────────────────────────────────────
        public PalaceOperative Player => _player;
        public bool MissionComplete { get; protected set; }
        public int MemoryFragmentsFound { get; private set; }
        public int FragmentTotal => _fragments.Count;
        public string CurrentObjective { get; protected set; } = "";
        public Vector2 CheckpointPosition => _checkpoint;
        protected LevelGameManager Score => _gameManager;
        protected AxCamera2D Camera => _camera;
        public MissionSpeechQueue Speech { get; private set; } = null!;
        public bool ArrivalActive { get; private set; }

        public bool SpeechSuspended => !gameObject.activeInHierarchy || ArrivalActive || _recovering ||
            MissionComplete || Time.timeScale == 0f || _player == null || _player.CurrentHealth <= 0f;

        protected const float FeetOffset = 46f;
        private const float KillMargin = 130f;

        private PalaceOperative _player = null!;
        private AxCamera2D _camera = null!;
        protected Transform World = null!;
        protected Transform Actors = null!;
        private LevelGameManager _gameManager = null!;
        private SkylineBackdrop? _skyline;
        private PaintedBackdrop? _painted;
        private TMP_Text? _objectiveLabel;
        private string? _laidOutObjective;
        private TMP_Text? _fragmentLabel;
        private TMP_Text? _dialogueLabel;
        private GameObject? _dialoguePanel;
        private TMP_Text? _controlsLabel;
        private TMP_Text? _promptLabel;
        private GameObject? _promptPanel;
        private TouchControls? _touchControls;
        private readonly List<PalaceObjective> _fragments = new List<PalaceObjective>();
        private readonly List<PalaceObjective> _checkpoints = new List<PalaceObjective>();
        private Vector2 _checkpoint;
        private float _dialogueRemaining;
        private bool _finishing;
        private bool _recovering;
        private bool _usingPad => InputPromptService.Instance?.IsGamepad ?? false;
        private bool _usingTouch;
        private OperativeRoster? _hintRoster;
        private CyberVictoryScorecard? _scorecard;
        private int _maxCombo = 1;
        private bool _initialized;

        protected string ContextBinding(string action) => _usingTouch
            ? WildfireText.Get("WF_TOUCH_" + action.ToUpperInvariant(), action == "karate" ? "Ability" : action)
            : WildfireText.Binding(action, _usingPad);

        protected string ContextGlyph(string action) => _usingTouch || !_usingPad
            ? ContextBinding(action)
            : InputPromptService.Instance?.MarkedBinding(action, true) ?? ContextBinding(action);

        // ─── Lifecycle ───────────────────────────────────────────────────────────

        protected virtual void Start() => EnsureInitialized();

        /// <summary>Builds backdrop, geometry, player, HUD, props, enemies, and audio once.</summary>
        public void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            if (!IsCityOperation)
                CampaignProgress.PrepareMission(MissionNumber, OperativeRoster.Current.Active);
            _checkpoint = StartPosition;

            GameplayCamera.EnsureFor(transform);
            BuildBackdrop();

            var worldGo = new GameObject("PalaceGeometry");
            worldGo.transform.SetParent(transform, false);
            World = worldGo.transform;

            var actorsGo = new GameObject("Actors");
            actorsGo.transform.SetParent(transform, false);
            Actors = actorsGo.transform;

            BuildGeometry();
            AddCeiling();
            BuildPlayer();

            var gmGo = new GameObject("GameManager");
            gmGo.transform.SetParent(transform, false);
            _gameManager = gmGo.AddComponent<LevelGameManager>();

            var hudPrefab = Resources.Load<GameObject>("Phase9/cyber_combat_hud");
            if (hudPrefab != null)
            {
                var hudGo = Instantiate(hudPrefab, transform, false);
                hudGo.name = "CyberCombatHud";
                // The prefab is a bare RectTransform tree with no Canvas of its own, so under a mission (not a canvas) nothing
                // of it drew: no operative panel, points or combo. The original parents it to a CanvasLayer; give it the same here.
                if (hudGo.GetComponentInParent<Canvas>() == null)
                {
                    var hudCanvas = hudGo.AddComponent<Canvas>();
                    hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    hudCanvas.sortingOrder = 4;
                    var hudScaler = hudGo.AddComponent<CanvasScaler>();
                    hudScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    hudScaler.referenceResolution = new Vector2(1920f, 1080f);
                    hudScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                    hudScaler.matchWidthOrHeight = 0.5f;
                }
            }

            var scorePrefab = Resources.Load<GameObject>("Phase9/cyber_victory_scorecard");
            if (scorePrefab != null)
            {
                var scoreGo = Instantiate(scorePrefab, transform, false);
                scoreGo.name = "CyberVictoryScorecard";
                _scorecard = scoreGo.GetComponent<CyberVictoryScorecard>();
            }
            _player.ComboChanged += combo => _maxCombo = Mathf.Max(_maxCombo, combo);

            BuildObjectives();
            BuildShrines();
            BuildFragments();
            BuildHazards();
            SpawnEnemies();
            BuildUserInterface();
            WardlineScore.Play(ScoreCue, this);

            var speechGo = new GameObject("MissionSpeechQueue");
            speechGo.transform.SetParent(transform, false);
            Speech = speechGo.AddComponent<MissionSpeechQueue>();
            Speech.Mission = this;

            if (!IsCityOperation) PlayStoryCue($"m{MissionNumber:00}.intro");
            ShowSpeechSubtitle(IntroLine(), 11f);
            OnLevelReady();
        }

        /// <summary>Handles the pause action in live gameplay and updates the mission display.</summary>
        protected virtual void Update()
        {
            if (_initialized && !SpeechSuspended && Time.frameCount != _arrivalReleasedFrame &&
                FrontEndHost.TryOpenGameplayPause()) return;
            StepVisual(Time.deltaTime);
        }

        public void StepVisual(float dt)
        {
            UpdateBackdrop();
            if (MissionComplete || Time.timeScale == 0f) return;
            _dialogueRemaining = Mathf.Max(0f, _dialogueRemaining - dt);
            if (_dialoguePanel != null) _dialoguePanel.SetActive(_dialogueRemaining > 0f);
        }

        protected virtual void FixedUpdate() => StepPhysics(AxPhysicsWorld.StepSeconds);

        public void StepPhysics(float dt)
        {
            if (!_initialized || Time.timeScale == 0f || MissionComplete || _player == null || _recovering || _player.CurrentHealth <= 0f)
                return;
            UpdateShrines();
            CollectFragments();
            UpdateMission();
            string objective = WildfireText.Translate(ComputeObjective());
            CurrentObjective = InputGlyphText.ToPlain(objective);
            ShowObjective(WildfireText.Format("HUD_OBJECTIVE", "OBJECTIVE / {objective}", ("objective", objective)));
            if (_player.GlobalPosition.y > WorldBounds.yMax + KillMargin)
                RecoverFromFall();
        }

        /// <summary>Releases scene-owned score, speech, and subscriptions when the mission unloads.</summary>
        protected virtual void OnDestroy()
        {
            EndEpilogueFreeze();
            if (ArrivalActive && Time.timeScale == 0f) Time.timeScale = _arrivalTimeScale;
            WardlineScore.Release(this);
            Speech?.Cancel();
            if (_hintRoster != null) _hintRoster.OperativeUnlocked -= OnOperativeUnlocked;
        }

        private void OnOperativeUnlocked(string _) => RefreshControlsHint();

        // ─── Arrival presentation ────────────────────────────────────────────────

        /// <summary>
        /// Freezes the mission and shows an arrival overlay (<c>BeginArrivalPresentation</c>): game time stops (the
        /// overlay runs on unscaled time and audio position, as the pause menu's screens do), the mission HUD is hidden, and
        /// the stage music pauses. Everything is restored exactly once when the overlay finishes. A second call while one is
        /// active discards the new overlay.
        /// </summary>
        protected void BeginArrivalPresentation(GameObject overlayGo)
        {
            if (ArrivalActive)
            {
                Destroy(overlayGo);
                return;
            }
            ArrivalActive = true;
            _arrivalTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            SetMissionHudsVisible(false);
            overlayGo.transform.SetParent(transform, false);
            if (overlayGo.TryGetComponent<CutsceneOverlayBase>(out var cinematic))
                WardlineScore.SeekCinematic(cinematic, WardlineScore.Cinematic(MissionNumber), 0);
            if (overlayGo.TryGetComponent<IMissionOverlay>(out var overlay))
                overlay.Finished += RestoreArrivalState;
            else
                RestoreArrivalState();
        }

        private float _arrivalTimeScale = 1f;
        private int _arrivalReleasedFrame = -1;

        /// <summary>
        /// Shows or hides both in-mission displays around a story scene. The combat HUD only stops drawing, so its
        /// script stays alive for the missions that look it up to bind a boss.
        /// </summary>
        private void SetMissionHudsVisible(bool visible)
        {
            transform.Find("MissionHUD")?.gameObject.SetActive(visible);
            if (transform.Find("CyberCombatHud") is { } combatHud && combatHud.TryGetComponent<Canvas>(out var canvas))
                canvas.enabled = visible;
        }

        private void RestoreArrivalState()
        {
            if (!ArrivalActive) return;
            ArrivalActive = false;
            // Escape can skip the intro. Do not reuse that frame's press to open the pause overlay.
            _arrivalReleasedFrame = Time.frameCount;
            // Only undo the freeze this presentation made; a pause that began meanwhile keeps its own value.
            if (Time.timeScale == 0f) Time.timeScale = _arrivalTimeScale;
            SetMissionHudsVisible(true);
            ShowSpeechSubtitle(IntroLine(), 11f);
        }

        // ─── World construction helpers ──────────────────────────────────────────

        protected PalacePlatform AddPlatform(float x, float top, float width, float height, PalaceSurface surface = PalaceSurface.Stone, bool oneWay = false, string? name = null)
        {
            var go = new GameObject(name ?? "PalacePlatform");
            go.transform.SetParent(World, false);
            var platform = go.AddComponent<PalacePlatform>();
            platform.SetSpawnPosition(new Vector2(x, top));
            platform.Configure(new Vector2(width, height), surface, oneWay, PlatformTint);
            return platform;
        }

        private void AddCeiling()
        {
            var bounds = WorldBounds;
            var ceiling = AddPlatform(bounds.x - 200f, bounds.y - 40f, bounds.width + 400f, 40f, PalaceSurface.Wall, false, "WorldCeiling");
            ceiling.gameObject.SetActive(true);
            var canvas = ceiling.GetComponent<AxCanvasItem>();
            if (canvas != null) canvas.Draw = null;
        }

        protected float FullHeightFrom(float feetY) => feetY - WorldBounds.y;

        protected PalaceMovingPlatform AddMover(string name, Vector2 position, Vector2 travel, float period)
        {
            var go = new GameObject(name);
            go.transform.SetParent(World, false);
            var mover = go.AddComponent<PalaceMovingPlatform>();
            mover.Travel = travel;
            mover.Period = period;
            mover.SetSpawnPosition(position);
            return mover;
        }

        protected AbilityGate AddGate(string name, GateKind kind, Vector2 position, Vector2? size = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Actors, false);
            var gate = go.AddComponent<AbilityGate>();
            gate.Kind = kind;
            if (size.HasValue) gate.Size = size.Value;
            gate.SetSpawnPosition(position);
            return gate;
        }

        protected CyberLaserGrid2D AddLaserField(Vector2 topPosition, float length, float damage = 999f)
        {
            var prefab = Resources.Load<GameObject>("Phase10/cyber_laser_grid_2d");
            var go = prefab != null ? Instantiate(prefab, Actors, false) : new GameObject("CyberLaserGrid2D");
            if (prefab == null) go.transform.SetParent(Actors, false);
            var laser = go.GetComponent<CyberLaserGrid2D>() ?? go.AddComponent<CyberLaserGrid2D>();
            laser.BeamLength = length;
            laser.AlwaysActive = true;
            laser.Damage = damage;
            go.transform.localPosition = Phase11Helper.ToUnity(topPosition.x, topPosition.y);
            return laser;
        }

        protected PalaceSentry AddSentry(string name, Vector2 position, float health)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Actors, false);
            var sentry = go.AddComponent<PalaceSentry>();
            sentry.MaxHealth = health;
            sentry.Target = _player;
            sentry.SetSpawnPosition(position);
            sentry.Defeated += () => _gameManager.AddPoint();
            return sentry;
        }

        /// <summary>
        /// Font size of an instruction label placed in the world. A world <c>TextMeshPro</c> counts 10 game pixels per font
        /// size unit, so this is 18-pixel text; writing 18 here draws letters 180 pixels tall.
        /// </summary>
        public const float WorldLabelFontSize = 1.8f;

        /// <summary>Sizes a world label and draws it over the gate or device it names, as a child draws over its parent.</summary>
        public static void SetUpWorldLabel(TextMeshPro label)
        {
            label.fontSize = WorldLabelFontSize;
            label.sortingOrder = 1;
        }

        // ─── Backdrop ────────────────────────────────────────────────────────────

        protected virtual void BuildBackdrop()
        {
            var layer = new GameObject("BackdropLayer");
            layer.transform.SetParent(transform, false);
            // The original puts the backdrop on CanvasLayer -10: screen space, behind the world, unaffected by the camera.
            layer.AddComponent<AxCanvasLayer>().Layer = -10;
            // A declared and present painted backdrop replaces the procedural skyline, as in the original.
            if (BackdropPath != null && AssetPaths.Exists(BackdropPath))
            {
                _painted = layer.AddComponent<PaintedBackdrop>();
                _painted.TexturePath = BackdropPath;
                return;
            }
            _skyline = layer.AddComponent<SkylineBackdrop>();
            _skyline.Palette = SkylinePalette;
        }

        protected virtual void UpdateBackdrop()
        {
            if (_camera == null) return;
            if (_painted != null) { _painted.CameraCenter = _camera.GetScreenCenterPosition(); return; }
            if (_skyline == null) return;
            _skyline.CameraCenter = _camera.GetScreenCenterPosition();
            _skyline.ViewSize = new Vector2(Screen.width > 0 ? Screen.width : 1920f, Screen.height > 0 ? Screen.height : 1080f);
        }

        // ─── Player, shrines, fragments ──────────────────────────────────────────

        private void BuildPlayer()
        {
            var prefab = Resources.Load<GameObject>("Phase9/palace_operative");
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, Actors, false);
            }
            else
            {
                go = new GameObject("CyberShogun");
                go.transform.SetParent(Actors, false);
                go.AddComponent<PalaceOperative>();
            }
            go.name = "CyberShogun";
            _player = go.GetComponent<PalaceOperative>();
            _player.ResetAtCheckpoint(StartPosition);
            _player.PlayerDefeated += OnPlayerDefeated;

            var camGo = new GameObject("Camera2D");
            camGo.transform.SetParent(go.transform, false);
            _camera = camGo.AddComponent<AxCamera2D>();
            var bounds = WorldBounds;
            _camera.LimitLeft = bounds.x;
            _camera.LimitRight = bounds.xMax;
            _camera.LimitTop = bounds.y;
            _camera.LimitBottom = bounds.yMax;
            _camera.PositionSmoothingEnabled = true;
            _camera.PositionSmoothingSpeed = 7f;
            _camera.Offset = new Vector2(0f, -80f);
            _camera.Zoom = Vector2.one * 0.95f;
            _camera.GlobalPositionSource = () => _player != null ? _player.GlobalPosition : Vector2.zero;
            _camera.MakeCurrent();
        }

        private void BuildShrines()
        {
            foreach (var (name, position) in Shrines)
            {
                var go = new GameObject(name);
                go.transform.SetParent(Actors, false);
                var shrine = go.AddComponent<PalaceObjective>();
                shrine.Kind = "Checkpoint";
                shrine.SetSpawnPosition(position);
                _checkpoints.Add(shrine);
            }
        }

        private void BuildFragments()
        {
            foreach (var point in FragmentPositions)
            {
                var go = new GameObject("MemoryFragment");
                go.transform.SetParent(Actors, false);
                var fragment = go.AddComponent<PalaceObjective>();
                fragment.Kind = "Fragment";
                fragment.SetSpawnPosition(point);
                _fragments.Add(fragment);
            }
        }

        private void UpdateShrines()
        {
            foreach (var shrine in _checkpoints)
            {
                if (shrine.Activated || !CanActivateCheckpoint(shrine)) continue;
                Vector2 offset = _player.GlobalPosition - shrine.Position;
                if (Mathf.Abs(offset.x) > 90f || offset.y > 20f || offset.y < -220f) continue;
                shrine.Activate();
                _checkpoint = shrine.Position + new Vector2(0f, -FeetOffset - 4f);
                ShowDialogue("AXIOM-7: Recovery point synchronized. You will return here if you fall.", 5f);
            }
        }

        public void CollectFragments()
        {
            foreach (var fragment in _fragments)
            {
                if (fragment.Collected || Vector2.Distance(_player.GlobalPosition, fragment.Position + new Vector2(0f, -40f)) > 80f) continue;
                fragment.SetCollected();
                MemoryFragmentsFound++;
                _gameManager.Points += 25;
                PlayStoryCue($"m{MissionNumber:00}.fragment{MemoryFragmentsFound}");
                ShowDialogue(FragmentLog(MemoryFragmentsFound), 8f);
                UpdateFragmentLabel();
            }
        }

        protected virtual string FragmentLog(int found) => found switch
        {
            1 => "ARCHIVE LOG: Every district kept a memory of its own.",
            2 => "ARCHIVE LOG: The resistance began as neighbours sharing stories.",
            _ => "ARCHIVE LOG: Nothing erased is ever truly gone."
        };

        // ─── Defeat and recovery ─────────────────────────────────────────────────

        private void RecoverFromFall()
        {
            if (_recovering) return;
            _recovering = true;
            Speech?.Cancel();
            OnRecoveryStarting();
            _player.ResetAtCheckpoint(_checkpoint);
            _player.TakeDamage(15f);
            ShowDialogue("You fell into the chasm. AXIOM-7 rerouted you to the last recovery point.", 4f);
            _recovering = false;
            OnRecoveryCompleted();
        }

        private void OnPlayerDefeated()
        {
            if (_recovering || MissionComplete) return;
            _recovering = true;
            Speech?.Cancel();
            OnRecoveryStarting();
            StartCoroutine(RespawnAfterDelay());
        }

        private IEnumerator RespawnAfterDelay()
        {
            yield return new WaitForSeconds(0.9f);
            if (this == null || _player == null || MissionComplete) yield break;
            _player.ResetAtCheckpoint(_checkpoint);
            _recovering = false;
            OnRecoveryCompleted();
            ShowDialogue("Systems restored at the last recovery point.", 4f);
        }

        /// <summary>Ends gameplay scoring and routes completion through the operation results or campaign epilogue.</summary>
        protected void CompleteMission()
        {
            if (_finishing) return;
            _finishing = MissionComplete = true;
            WardlineScore.Release(this);
            Speech?.Cancel();
            _player.StopMovement();
            CurrentObjective = "Mission complete";
            ShowObjective(CompletionLine);
            if (_dialoguePanel != null) _dialoguePanel.SetActive(true);

            int finalScore = _gameManager.Points;
            int peakCombo = _maxCombo;
            if (IsCityOperation) { OnCityOperationFinished(finalScore); return; }

            string operative = $"{_player.ActiveProfile.CivilianName} // {_player.ActiveProfile.DisplayName}";
            _scorecard?.ConfigureCompletion(MissionNumber, finalScore, Guid.NewGuid().ToString(),
                SessionManager.Instance?.CurrentSessionId ?? -1);

            // The save above has already started, so leaving during the epilogue loses nothing.
            ShowResultsAfterEpilogue(() =>
            {
                if (MissionNumber == 4)
                    _scorecard?.ShowActScorecard(finalScore, peakCombo, operative);
                else if (MissionNumber == 7)
                    _scorecard?.ShowActIIScorecard(finalScore, peakCombo, operative);
                else if (MissionNumber == 12)
                    _scorecard?.ShowCampaignCompleteScorecard(finalScore, peakCombo, operative);
                else if (MissionNumber < 12)
                    _scorecard?.ShowMissionScorecard(finalScore, peakCombo, operative, MissionNumber + 1);
                else
                    _scorecard?.ShowScorecard(finalScore, peakCombo, operative);
            });
        }

        /// <summary>The scene a mission plays between extraction and its results. Mission 4 ends an act and has none.</summary>
        private Type? EpilogueType => MissionNumber switch
        {
            1 => typeof(TokyoRemembers),
            2 => typeof(WildfireAftermath),
            3 => typeof(NeonRustAftermath),
            5 => typeof(NamesWithoutNumbersAftermath),
            6 => typeof(CyberGraveAftermath),
            7 => typeof(FoundryForgeAftermath),
            8 => typeof(StratosDocksAftermath),
            9 => typeof(SpireOuterHullAftermath),
            10 => typeof(CyberNexusAftermath),
            11 => typeof(ApexBastionAftermath),
            12 => typeof(JudgmentDayAftermath),
            _ => null
        };

        /// <summary>
        /// Plays the mission's epilogue over the frozen mission, then runs <paramref name="showResults"/>. Game time stops,
        /// both HUDs hide while the scene plays, the mission panels and music stay off behind the results, and the scene
        /// is skippable.
        /// </summary>
        private void ShowResultsAfterEpilogue(Action showResults)
        {
            var type = EpilogueType;
            if (type == null)
            {
                showResults();
                return;
            }
            var go = new GameObject(type.Name);
            go.transform.SetParent(transform, false);
            var epilogue = (CutsceneOverlayBase)go.AddComponent(type);
            _epilogueTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            SetMissionHudsVisible(false);
            epilogue.Finished += () =>
            {
                if (this == null) return;
                EndEpilogueFreeze();
                // The results are drawn over the combat HUD as before; the mission's own panels stay off.
                if (transform.Find("CyberCombatHud") is { } hud && hud.TryGetComponent<Canvas>(out var canvas))
                    canvas.enabled = true;
                showResults();
            };
        }

        /// <summary>Game time before the epilogue stopped it, or null when no epilogue is holding it.</summary>
        private float? _epilogueTimeScale;

        /// <summary>Gives game time back once; also run when the mission is destroyed during its epilogue.</summary>
        private void EndEpilogueFreeze()
        {
            if (_epilogueTimeScale is not float scale) return;
            _epilogueTimeScale = null;
            if (Time.timeScale == 0f) Time.timeScale = scale;
        }

        // ─── User interface ──────────────────────────────────────────────────────

        /// <summary>
        /// Writes the objective box and moves the memory fragment line below it. An objective of two or more lines makes
        /// the box taller instead of printing over that line.
        /// </summary>
        private void ShowObjective(string text)
        {
            if (_objectiveLabel == null) return;
            Phase11Helper.SetText(_objectiveLabel, text);
            if (_fragmentLabel == null || _objectiveLabel.text == _laidOutObjective) return;
            _laidOutObjective = _objectiveLabel.text;
            var panel = (RectTransform)_objectiveLabel.transform.parent;
            // The labels are inset 14 pixels from each side and 10 from the top and bottom (CreateText).
            float width = panel.offsetMax.x - panel.offsetMin.x - 28f;
            float below = Mathf.Max(38f, 14f + _objectiveLabel.GetPreferredValues(_laidOutObjective, width, 0f).y);
            _fragmentLabel.rectTransform.offsetMin = new Vector2(14f, 0f);
            _fragmentLabel.rectTransform.offsetMax = new Vector2(-14f, -below);
            panel.offsetMin = new Vector2(panel.offsetMin.x, panel.offsetMax.y - Mathf.Max(84f, below + 28f));
        }

        private void BuildUserInterface()
        {
            var hudGo = new GameObject("MissionHUD");
            hudGo.transform.SetParent(transform, false);
            var canvas = hudGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            var scaler = hudGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            var objPanel = CreatePanel(hudGo.transform, "ObjectivePanel", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-430f, -168f), new Vector2(-20f, -84f));
            _objectiveLabel = CreateText(objPanel.transform, "ObjectiveLabel", 15, new Color(0.467f, 0.937f, 1f));
            _fragmentLabel = CreateText(objPanel.transform, "FragmentLabel", 13, new Color(1f, 0.812f, 0.541f));
            _fragmentLabel.rectTransform.anchoredPosition = new Vector2(0f, -28f);
            _laidOutObjective = null;
            UpdateFragmentLabel();

            var ctrlGo = new GameObject("ControlsLabel");
            ctrlGo.transform.SetParent(hudGo.transform, false);
            var ctrlRect = ctrlGo.AddComponent<RectTransform>();
            ctrlRect.anchorMin = new Vector2(0f, 0f);
            ctrlRect.anchorMax = new Vector2(1f, 0f);
            ctrlRect.offsetMin = new Vector2(20f, 128f);
            ctrlRect.offsetMax = new Vector2(-20f, 200f);
            _controlsLabel = ctrlGo.AddComponent<TextMeshProUGUI>();
            _controlsLabel.fontSize = 14f;
            _controlsLabel.color = Color.white;
            _controlsLabel.alignment = TextAlignmentOptions.Center;
            RefreshControlsHint();

            var squadGo = new GameObject("SquadStrip");
            squadGo.transform.SetParent(hudGo.transform, false);
            // The original anchors the strip bottom right: 600 x 26 pixels, 20 from the right edge and 8 from the bottom (800 wide in mission 5).
            var squadRect = squadGo.AddComponent<RectTransform>();
            squadRect.anchorMin = squadRect.anchorMax = new Vector2(1f, 0f);
            squadRect.pivot = new Vector2(1f, 0f);
            squadRect.offsetMin = new Vector2(MissionNumber == 5 ? -800f : -620f, 8f);
            squadRect.offsetMax = new Vector2(-20f, 34f);
            var squad = squadGo.AddComponent<SquadStrip>();
            squad.Bind(_player);

            if (InputPromptService.Instance != null)
            {
                _touchControls = TouchControls.Create(TouchLayout.Platformer, hudGo.transform);
                _touchControls.SetButtonVisible("squad_next", OperativeRoster.Current.Unlocked.Count > 1);
                _touchControls.ShownChanged += OnTouchControlsShown;
                OnTouchControlsShown(_touchControls.Shown);
            }
            _hintRoster = OperativeRoster.Current;
            _hintRoster.OperativeUnlocked += OnOperativeUnlocked;

            _dialoguePanel = CreatePanel(hudGo.transform, "DialoguePanel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-430f, 36f), new Vector2(430f, 116f));
            _dialogueLabel = CreateText(_dialoguePanel.transform, "DialogueLabel", 14, new Color(1f, 0.914f, 0.788f));
            _dialoguePanel.SetActive(false);

            BuildTitleCard(hudGo.transform);

            _promptPanel = CreatePanel(hudGo.transform, "PromptPanel", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-300f, -154f), new Vector2(300f, -90f));
            _promptLabel = CreateText(_promptPanel.transform, "PromptLabel", 16, Color.white);
            _promptLabel.alignment = TextAlignmentOptions.Center;
            _promptPanel.SetActive(false);
        }

        /// <summary>
        /// Shows "MISSION N: TITLE" and the story's objective for a few seconds, then fades it out (the original
        /// <c>CodeLevel.BuildTitleCard</c>). Title and objective come from <see cref="NarrativeManager"/> when it is loaded,
        /// else from <see cref="LevelCatalog"/>; each mission's <see cref="TitleCardTitle"/> and
        /// <see cref="TitleCardObjective"/> overrides and the localized <c>MISSION_nn_TITLE</c> and <c>MISSION_nn_BRIEFING</c>
        /// keys apply on top. Missions 1 and 5 add an act heading above. City operations show a single title line instead.
        /// The card does not take pointer input and removes itself.
        /// </summary>
        private void BuildTitleCard(Transform hud)
        {
            var cardGo = new GameObject("TitleCard", typeof(RectTransform), typeof(CanvasGroup));
            cardGo.transform.SetParent(hud, false);
            var rect = (RectTransform)cardGo.transform;
            // The original offsets (-560, -120) to (560, 40) from the screen centre, y down; Unity's y is up.
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(-560f, -40f);
            rect.offsetMax = new Vector2(560f, 120f);
            cardGo.GetComponent<CanvasGroup>().blocksRaycasts = false;
            var layout = cardGo.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            TMP_Text Line(string name, string text, float size, Color color)
            {
                var label = CreateText(cardGo.transform, name, size, color);
                label.alignment = TextAlignmentOptions.Center;
                label.text = text;
                var element = label.gameObject.AddComponent<LayoutElement>();
                element.minHeight = size * 1.6f;
                label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
                return label;
            }

            if (IsCityOperation)
            {
                Line("Heading", WildfireText.EnglishUppercase(CityOperationTitle), 34f, new Color(0.467f, 0.937f, 1f));
                StartCoroutine(FadeAndRemove(cardGo));
                return;
            }

            LevelEntry entry = LevelCatalog.Get(MissionNumber);
            var narrative = NarrativeManager.Instance;
            string title = narrative != null ? narrative.GetLevelTitle(entry.NarrativeKey) : "";
            string objective = narrative != null ? narrative.GetLevelObjective(entry.NarrativeKey) : "";
            objective = TitleCardObjective(objective);
            if (string.IsNullOrEmpty(title)) title = entry.Title;
            title = WildfireText.EnglishUppercase(WildfireText.Get($"MISSION_{MissionNumber:D2}_TITLE", TitleCardTitle(title)));
            objective = WildfireText.Get($"MISSION_{MissionNumber:D2}_BRIEFING", objective);
            if (MissionNumber == 1 || MissionNumber == 5)
            {
                string fallback = MissionNumber == 1 ? "ACT I" : "ACT II // THE UNREGISTERED";
                Line("ActHeading", fallback, 24f, MissionNumber == 5 ? new Color(0.894f, 0.718f, 0.467f) : new Color(0.467f, 0.937f, 1f));
            }
            Line("MissionHeading", WildfireText.Format("MISSION_HEADING", "MISSION {number}: {title}", ("number", MissionNumber), ("title", title)), 34f, new Color(0.467f, 0.937f, 1f));
            if (!string.IsNullOrEmpty(objective)) Line("MissionBriefing", objective, 16f, new Color(1f, 0.914f, 0.788f));
            StartCoroutine(FadeAndRemove(cardGo));
        }

        /// <summary>Holds the title card for 3.2 seconds, fades it over 1.2 seconds, then destroys it (the original's tween).</summary>
        private IEnumerator FadeAndRemove(GameObject card)
        {
            yield return new WaitForSeconds(3.2f);
            var group = card != null ? card.GetComponent<CanvasGroup>() : null;
            for (float t = 0f; t < 1.2f && group != null; t += Time.deltaTime)
            {
                group.alpha = 1f - t / 1.2f;
                yield return null;
            }
            if (card != null) Destroy(card);
        }

        private void UpdateFragmentLabel()
        {
            if (_fragmentLabel == null) return;
            _fragmentLabel.text = _fragments.Count == 0
                ? ""
                : WildfireText.Format("HUD_FRAGMENTS", "MEMORY FRAGMENTS {found} / {total}", ("found", MemoryFragmentsFound), ("total", FragmentTotal));
        }

        private void RefreshControlsHint()
        {
            if (_controlsLabel == null) return;
            bool canSwap = OperativeRoster.Current.Unlocked.Count > 1;
            _touchControls?.SetButtonVisible("squad_next", canSwap);
            if (_usingTouch)
            {
                Phase11Helper.SetText(_controlsLabel, WildfireText.Get("WF_TOUCH_CONTROLS", "Use the touch controls to move, jump, attack and use abilities."));
                return;
            }
            var ips = InputPromptService.Instance;
            string Mark(string action, string fallback) => ips != null ? ips.MarkedBinding(action) + " " + fallback : fallback;
            string text = string.Join("  |  ",
                Mark("left", "Left"), Mark("right", "Right"),
                Mark("jump", "Jump"), Mark("attack", "Attack"),
                Mark("karate", "Ability"), Mark("dash", "Dash"),
                Mark("escape", "Pause"));
            if (canSwap) text += "  |  " + Mark("squad_next", "Next operative") +
                "  |  " + Mark("squad_previous", "Previous operative");
            Phase11Helper.SetText(_controlsLabel, text);
        }

        public void ShowDialogue(string text, float seconds)
        {
            if (Speech?.Busy == true) return;
            ShowSpeechSubtitle(text, seconds);
        }

        public void PlayStoryCue(string id) => Speech?.Enqueue(id);

        public void ShowSpeechSubtitle(string text, float seconds)
        {
            if (string.IsNullOrEmpty(text) || _dialogueLabel == null || _dialoguePanel == null) return;
            _dialogueLabel.text = text;
            _dialogueRemaining = seconds;
            _dialoguePanel.SetActive(true);
        }

        public void ShowPrompt(string text)
        {
            if (_promptLabel == null || _promptPanel == null) return;
            Phase11Helper.SetText(_promptLabel, text);
            _promptPanel.SetActive(true);
        }

        public void HidePrompt()
        {
            if (_promptPanel != null) _promptPanel.SetActive(false);
        }

        public string PromptText => _promptPanel != null && _promptPanel.activeSelf && _promptLabel != null
            ? InputGlyphText.ToPlain(_promptLabel.text)
            : "";

        public string ControlsHintText => _controlsLabel != null ? InputGlyphText.ToPlain(_controlsLabel.text) : "";

        private void OnTouchControlsShown(bool shown)
        {
            if (_controlsLabel == null) return;
            if (shown) _usingTouch = true;
            RefreshControlsHint();
        }

        public TouchControls? TouchControlsNode => _touchControls;

        private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            var img = go.AddComponent<Image>();
            img.color = new Color(0.015f, 0.025f, 0.06f, 0.88f);
            img.raycastTarget = false;
            return go;
        }

        private static TMP_Text CreateText(Transform parent, string name, float fontSize, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(14f, 10f);
            rect.offsetMax = new Vector2(-14f, -10f);
            var label = go.AddComponent<TextMeshProUGUI>();
            label.fontSize = fontSize;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }
    }
}
