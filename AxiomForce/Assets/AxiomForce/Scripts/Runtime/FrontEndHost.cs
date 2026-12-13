#nullable enable
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Describes a saved campaign destination and whether it starts with the Mission 1 briefing.</summary>
    public readonly record struct DeploymentRequest(string ScenePath, bool ShowBriefing = true);

    /// <summary>Owns the persistent menu canvas and the single route into gameplay scenes.</summary>
    public sealed class FrontEndHost : MonoBehaviour
    {
        private FrontEndScreen? _screen;
        private Canvas _canvas = null!;
        private Camera? _menuCamera;
        private RawImage? _menuOutput;
        private RenderTexture? _menuTexture;
        private DeploymentRequest _deployment;
        private Action? _resume;
        private GameObject? _pauseFocus;
        private int _changedFrame = -1;

        /// <summary>The host created by Boot or by a gameplay pause call.</summary>
        public static FrontEndHost? Instance { get; private set; }

        /// <summary>The currently displayed prefab route, or empty during gameplay.</summary>
        public string CurrentScreenId { get; private set; } = "";

        /// <summary>Returns the active menu canvas scale for an original canvas_items expand viewport.</summary>
        internal static float ViewScale(int width, int height) => Mathf.Min(width / 1920f, height / 1080f);

        /// <summary>Displays a front-end screen or sends an authored scene route through the loader.</summary>
        public static void Open(string screenId)
        {
            var host = GetOrCreate();
            if (screenId.StartsWith("app://scenes/", StringComparison.Ordinal)) host.Load(screenId);
            else host.Show(screenId);
        }

        /// <summary>Shows the pause overlay while remembering the previous simulation and UI ownership.</summary>
        public static void OpenPause() => GetOrCreate().Show("pause_menu");

        /// <summary>Routes the remappable pause action when a gameplay scene owns input.</summary>
        internal static bool TryOpenGameplayPause()
        {
            if (Time.timeScale <= 0 || !string.IsNullOrEmpty(Instance?.CurrentScreenId) ||
                Instance?._changedFrame == Time.frameCount ||
                InputPromptService.Instance?.Actions.WasPressed("escape") != true) return false;
            OpenPause();
            return true;
        }

        /// <summary>Finds or creates the persistent host without overwriting another scene's EventSystem.</summary>
        private static FrontEndHost GetOrCreate()
        {
            if (Instance != null) return Instance;
            var root = new GameObject("FrontEnd", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            if (ManagerRoot.Instance != null) root.transform.SetParent(ManagerRoot.Instance.transform, false);
            else DontDestroyOnLoad(root);
            Instance = root.AddComponent<FrontEndHost>();
            return Instance;
        }

        /// <summary>Configures the menu canvas and its pointer routing.</summary>
        private void Awake()
        {
            _canvas = GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // The existing prompt banner owns layer 90 and stays above the menu background.
            _canvas.sortingOrder = 80;
            if (EventSystem.current != null) return;
            var eventObject = new GameObject("FrontEndEventSystem", typeof(EventSystem));
            eventObject.transform.SetParent(transform, false);
            var module = eventObject.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
            // GameActions owns remaps and overlap arbitration. The module still supplies pointer and touch events.
            module.move = null!;
            module.submit = null!;
            module.cancel = null!;
        }

        /// <summary>
        /// True for the routes whose buttons the host gives automatic focus and click cues. The original calls
        /// <c>UISoundManager.AutoWireButtons</c> only in MainMenu, CharacterSelection and OperativeUpgradeScreen; the
        /// main menu and roster controllers wire themselves, so only the upgrade screen is left to the host. Every
        /// other screen (title, missions, leaderboard, briefing, deployment, pause, loading) stays silent on focus,
        /// as in the original, apart from the cues its own controller plays.
        /// </summary>
        internal static bool WiresButtonSounds(string screenId) => screenId == "operative_upgrade_screen";

        /// <summary>Replaces the visible screen and attaches its behavior to the authored prefab.</summary>
        public void Show(string screenId)
        {
            if (screenId == "pause_menu" && CurrentScreenId == screenId) return;
            if (screenId == "pause_menu") _pauseFocus = EventSystem.current?.currentSelectedGameObject;
            if (!Mount(screenId)) return;
            if (screenId == "pause_menu") WardlineScore.SetPaused(true);
            else if (screenId is not ("deployment_cutscene" or "story_intro" or "campaign_credits"))
                WardlineScore.Play(WardlineScore.Menu, this);
            if (WiresButtonSounds(screenId)) UISoundManager.AutoWireButtons(_screen!.transform);
            switch (screenId)
            {
                case FrontEndCredits.Route: FrontEndCredits.Bind(_screen!); break;
                case "game_home": FrontEndHome.Bind(_screen!); break;
                case "main_menu": FrontEndMainMenu.Bind(_screen!); break;
                case "level_selection":
                case "character_selection":
                case "operative_upgrade_screen":
                case "leaderboard": FrontEndSelectors.Bind(_screen!, screenId); break;
                case "deployment_cutscene":
                    FrontEndDeployment.Bind(_screen!, FinishDeployment, scoreMission: DeploymentMission());
                    break;
                case "story_intro":
                    FrontEndBriefing.Bind(_screen!, () => Load(_deployment.ScenePath ?? LevelCatalog.ScenePath(1)),
                        scoreMission: DeploymentMission());
                    break;
                case "pause_menu":
                    _resume = FrontEndPause.Bind(_screen!);
                    break;
                case "falling_character":
                    FrontEndFallingCharacter.Bind(_screen!.transform);
                    _screen.Back = () => Show("main_menu");
                    break;
            }
            if (screenId is "game_home" or "main_menu" or "level_selection" or "character_selection" or "leaderboard")
            {
                GameManager.Instance?.SetGameState(GameManager.State.MainMenu);
                AuthManager.Instance?.SetPresence("main_menu");
            }
        }

        /// <summary>Begins the deployment sequence for a successfully established campaign slot.</summary>
        public void Deploy(DeploymentRequest request)
        {
            _deployment = request;
            Show("deployment_cutscene");
        }

        /// <summary>Finds the deployment mission or uses current campaign progress for a world resume.</summary>
        private int DeploymentMission()
        {
            foreach (var mission in LevelCatalog.All)
                if (mission.ScenePath == _deployment.ScenePath) return mission.Number;
            return _deployment.ScenePath == WorldCatalog.Scene ? Global.Instance?.UnlockedLevels ?? 1 : 1;
        }

        /// <summary>Runs the briefing once after deployment, or goes straight to the configured destination.</summary>
        private void FinishDeployment()
        {
            if (_deployment.ShowBriefing || string.IsNullOrEmpty(_deployment.ScenePath)) Show("story_intro");
            else Load(_deployment.ScenePath);
        }

        /// <summary>Validates the destination at the loading boundary and presents progress or a menu recovery action.</summary>
        public void Load(string scenePath)
        {
            if (!Mount("loading_screen", preservePause: true)) return;
            WardlineScore.Play(WardlineScore.Menu, _screen!, WardlineScore.LoadingDb);
            FrontEndLoading.Bind(_screen!, scenePath);
        }

        /// <summary>Releases the pause screen and restores gameplay input and time.</summary>
        internal void Resume()
        {
            var focus = _pauseFocus;
            Clear();
            if (focus != null && focus.activeInHierarchy) EventSystem.current?.SetSelectedGameObject(focus);
        }

        /// <summary>Clears front-end focus after successful scene activation.</summary>
        internal void Arrived()
        {
            if (_screen != null) WardlineScore.Release(_screen);
            Clear();
            GameManager.Instance?.SetGameState(GameManager.State.Gameplay);
        }

        /// <summary>Mounts the requested layout and records the transition frame to prevent input carry-over.</summary>
        private bool Mount(string screenId, bool preservePause = false)
        {
            if (_screen != null && _screen.TryGetComponent<FrontEndLoading>(out var loader) && loader.HasPendingScene)
                return false;
            bool credits = screenId == FrontEndCredits.Route;
            var prefab = credits ? null : Resources.Load<GameObject>("FrontEnd/" + screenId);
            if (!credits && prefab == null)
            {
                Debug.LogWarning("Front-end prefab is missing: " + screenId);
                return false;
            }
            Clear(preservePause);
            if (FrontEndGlow.UsesEnvironment(screenId)) EnableEnvironment(screenId == "pause_menu");
            _canvas.scaleFactor = ViewScale(Screen.width, Screen.height);
            var root = credits ? FrontEndCredits.CreateLayoutRoot(transform) : Instantiate(prefab!, transform, false);
            _screen = root.AddComponent<FrontEndScreen>();
            _screen.Initialize(this);
            CurrentScreenId = screenId;
            _changedFrame = Time.frameCount;
            return true;
        }

        /// <summary>Disables the old screen immediately so asynchronous callbacks cannot route through it.</summary>
        private void Clear(bool preservePause = false)
        {
            if (_screen == null) return;
            EventSystem.current?.SetSelectedGameObject(null!);
            var previous = _screen.gameObject;
            _screen = null;
            CurrentScreenId = "";
            _changedFrame = Time.frameCount;
            previous.SetActive(false);
            Destroy(previous);
            DisableEnvironment();
            if (!preservePause) ReleasePause();
        }

        private void EnableEnvironment(bool transparent)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (_menuCamera == null && !CreateEnvironmentCamera()) return;
            ResizeEnvironment();
            _canvas.renderMode = RenderMode.ScreenSpaceCamera;
            _canvas.worldCamera = _menuCamera;
            _canvas.planeDistance = 1;
            _menuOutput!.gameObject.SetActive(true);
            _menuCamera!.backgroundColor = transparent ? Color.clear : Color.black;
            _menuCamera!.enabled = true;
        }

        private bool CreateEnvironmentCamera()
        {
            var cameraObject = new GameObject("FrontEndEnvironmentCamera");
            DontDestroyOnLoad(cameraObject);
            // Frame only the menu canvas. The camera's short depth range excludes gameplay at z = 0.
            cameraObject.transform.position = new Vector3(0, 0, -100);
            var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.orthographic = true;
            camera.farClipPlane = 2;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            if (!cameraObject.AddComponent<FrontEndGlow>().Available)
            {
                Destroy(cameraObject);
                return false;
            }

            var output = new GameObject("FrontEndEnvironmentOutput", typeof(RectTransform), typeof(Canvas));
            DontDestroyOnLoad(output);
            var canvas = output.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = _canvas.sortingOrder;
            var image = new GameObject("Menu", typeof(RectTransform), typeof(RawImage));
            image.transform.SetParent(output.transform, false);
            var rect = (RectTransform)image.transform;
            // Both corners: a new RectTransform is anchored at the centre, which filled only a quarter.
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            _menuOutput = image.GetComponent<RawImage>();
            _menuOutput.raycastTarget = false;
            _menuCamera = camera;
            return true;
        }

        private void ResizeEnvironment()
        {
            int width = Mathf.Max(1, Screen.width);
            int height = Mathf.Max(1, Screen.height);
            if (_menuTexture != null && _menuTexture.width == width && _menuTexture.height == height) return;
            var previous = _menuTexture;
            _menuTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "FrontEndEnvironment",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _menuCamera!.targetTexture = _menuTexture;
            _menuOutput!.texture = _menuTexture;
            if (previous != null) Destroy(previous);
        }

        private void DisableEnvironment()
        {
            if (_menuCamera == null) return;
            _menuCamera.enabled = false;
            _menuOutput!.gameObject.SetActive(false);
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.worldCamera = null;
        }

        /// <summary>Restores simulation settings before the new scene begins running.</summary>
        internal void ReleasePause()
        {
            var resume = _resume;
            _resume = null;
            if (resume != null) _pauseFocus = null;
            resume?.Invoke();
            WardlineScore.SetPaused(false);
        }

        /// <summary>Updates expand scaling and dispatches the unified keyboard and controller actions.</summary>
        private void Update()
        {
            if (_screen == null) return;
            if (_menuCamera != null && _menuCamera.enabled) ResizeEnvironment();
            _canvas.scaleFactor = ViewScale(Screen.width, Screen.height);
            if (_changedFrame == Time.frameCount) return;
            var actions = InputPromptService.Instance?.Actions;
            if (actions != null) _screen.RouteInput(actions);
        }

        /// <summary>Releases persistent state and any paused simulation when the root is destroyed.</summary>
        private void OnDestroy()
        {
            if (_screen != null) WardlineScore.Release(_screen);
            WardlineScore.Release(this);
            ReleasePause();
            if (_menuCamera != null) Destroy(_menuCamera.gameObject);
            if (_menuOutput != null) Destroy(_menuOutput.transform.parent.gameObject);
            if (_menuTexture != null) Destroy(_menuTexture);
            if (ReferenceEquals(Instance, this)) Instance = null;
        }
    }
}
