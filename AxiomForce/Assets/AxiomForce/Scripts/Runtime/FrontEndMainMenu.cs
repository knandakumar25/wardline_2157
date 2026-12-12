using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static AxiomForce.FrontEndMenuWidgets;

namespace AxiomForce
{
    /// <summary>Coordinates the menu's authored panels, focus restoration, localization and account gate.</summary>
    public sealed class FrontEndMainMenu : MonoBehaviour
    {
        internal const string Box = "/VBoxContainer/";
        internal const string Actions = "/VBoxContainer/ButtonContainer/";
        private const string Primary = "ButtonContainer/";
        private static readonly string[] Panels = { "QuitPopup", "SettingsPopup", "KeybindingsPopup", "KeyDetectModal",
            "InstructionsPopup", "NewGamePopup", "ContinuePopup", "ConfirmPopup" };
        private readonly Dictionary<TMP_Text, string> _localized = new();
        private FrontEndScreen _screen;
        private FrontEndMenuAccount _account;
        private FrontEndMenuSettings _settings;
        private Button _play, _continue, _roster;
        private TMP_Text _hint, _footer;
        private long _lastGeneration;
        private string _storageError;
        private Coroutine _panelMotion;
        private CanvasGroup _activeFade;

        /// <summary>Attaches one menu controller and connects the authored main and popup buttons.</summary>
        public static void Bind(FrontEndScreen screen)
        {
            var menu = screen.gameObject.AddComponent<FrontEndMainMenu>();
            menu._screen = screen;
            menu.Initialize();
        }

        /// <summary>Starts the visible menu and observes changes to persistent account and presentation services.</summary>
        private void Initialize()
        {
            foreach (var label in GetComponentsInChildren<TMP_Text>(true))
                if (!string.IsNullOrWhiteSpace(label.text)) _localized[label] = label.text;
            FrontEndBackdrop.Bind(Node("AnimatedBackdrop"), commandBay: false);
            Node("TitleContainer")?.SetAsLastSibling();
            Global.Instance?.PlayMenuMusic();

            _account = gameObject.AddComponent<FrontEndMenuAccount>();
            _account.Initialize(this);
            _settings = gameObject.AddComponent<FrontEndMenuSettings>();
            _settings.Initialize(this);
            _screen.InterceptInput = _settings.CaptureKey;
            _lastGeneration = SessionManager.Instance?.AccountGeneration ?? -1;
            UISoundManager.AutoWireButtons(transform, customButtonsClickTwice: true);

            _play = WirePrimary("Play", () => { if (AccountReady) Open("NewGamePopup", Actions + "ConfirmButton", animate: true); },
                highlightDisabledSelection: true);
            _continue = WirePrimary("ContinueButton", _account.OpenHistory);
            _roster = WirePrimary("Roster", () => { if (AccountReady) _screen.Host.Load("app://scenes/main_menu/character_selection.scene"); },
                highlightDisabledSelection: true);
            var instructions = WirePrimary("Instructions", () => Open("InstructionsPopup", Box + "CloseButton"));
            var settings = WirePrimary("Settings", _settings.OpenSettings);
            var quit = WirePrimary("QuitButton", () => Open("QuitPopup", Actions + "NoButton"));
            _screen.SetVerticalColumn(_play, _continue, _roster, instructions, settings, quit);
            _screen.SetHorizontalPair(_play, _account.SignInButton);
            Wire("QuitPopup" + Actions + "YesButton", Application.Quit);
            Wire("QuitPopup" + Actions + "NoButton", Close);
            Wire("InstructionsPopup" + Box + "CloseButton", Close);

            _hint = Label(Node("ButtonContainer"), "SignInHint", "", 18, new Color(1f, .81f, .54f), TextAlignmentOptions.Midline);
            var hintSize = _hint.gameObject.AddComponent<LayoutElement>();
            hintSize.minHeight = 28;
            _footer = Label(transform, "NavPromptFooter", "", 16, Cyan, TextAlignmentOptions.Midline, "Orbitron-VariableFont.ttf");
            // The original's MainMenu.SetupNavPromptFooter calls SetAnchorsPreset(BottomWide), which moves the anchors to the
            // bottom edge but keeps zero offsets; the 48-pixel MarginContainer then grows downward from there, so the
            // reference footer sits just below the screen and is never seen (the banner shows the same prompt at the
            // top). The label keeps its text for locale and binding refreshes but takes the same off-screen place.
            Bounds(_footer.rectTransform, Vector2.zero, Vector2.right, 0, 0, 0, 32);
            _screen.Back = Back;
            if (SessionManager.Instance is { } session) session.AccountLoaded += AccountLoaded;
            if (AuthManager.Instance is { } auth) auth.OnProfileUpdated += ProfileChanged;
            if (LocaleService.Instance is { } locale) locale.LanguageChanged += RefreshLocale;
            if (InputPromptService.Instance is { } prompts)
            {
                prompts.SetContext("menu", "ui_up", "ui_down", "ui_accept", "ui_cancel");
                prompts.PromptsChanged += RefreshPrompts;
            }
            Close();
            RefreshLocale("");
        }

        /// <summary>Returns a converted node by its stable authored path.</summary>
        internal Transform Node(string path) => _screen.Node(path);

        /// <summary>Returns the current menu-owned popup, or null for root navigation.</summary>
        internal string CurrentPanel { get; private set; }

        /// <summary>Lets a stepped capture advance straight to a panel's settled presentation.</summary>
        internal bool PanelMotionEnabled { get; set; } = true;

        /// <summary>Indicates that a signed-in account has loaded its campaign and preferences.</summary>
        internal static bool AccountReady => SessionManager.Instance?.AccountReady == true;

        /// <summary>Resolves the component created by the converter for an authored button path.</summary>
        internal Button GetButton(string path) => Node(path)?.GetComponent<Button>();

        /// <summary>Resolves the authored label attached to a stable node path.</summary>
        internal TMP_Text GetText(string path) => Node(path)?.GetComponent<TMP_Text>();

        /// <summary>Wires the converted button if the authored node is available.</summary>
        internal Button Wire(string path, Action clicked)
        {
            var button = GetButton(path);
            if (button != null) button.onClick.AddListener(() => clicked());
            return button;
        }

        /// <summary>Wires a primary action's cue and optionally highlights the row while it is gated and selected.</summary>
        private Button WirePrimary(string name, Action clicked, bool highlightDisabledSelection = false)
        {
            var button = Wire(Primary + name, () =>
            {
                PlayPopupResetCue();
                clicked();
            });
            if (highlightDisabledSelection && button != null && button.TryGetComponent(out AxControlStyle style))
                style.HighlightDisabledSelection = true;
            return button;
        }

        /// <summary>Plays the transient focus cue without routing input to the hidden settings subtree.</summary>
        private static void PlayPopupResetCue() => UISoundManager.Instance?.PlayHoverSound();

        /// <summary>Shows one panel, closes the previous one and restricts input to the new focus scope.</summary>
        internal void Open(string panel, string initialButton, bool animate = false)
        {
            var node = Node(panel);
            if (node == null) return;
            StopPanelAnimation();
            if (CurrentPanel != null) _screen.DismissModal(restoreFocus: false);
            foreach (string name in Panels) Node(name)?.gameObject.SetActive(name == panel);
            Node("QuitBackground")?.gameObject.SetActive(panel == "QuitPopup");
            if (panel == "QuitPopup") Node("QuitBackground")?.SetAsLastSibling();
            node.SetAsLastSibling();
            CurrentPanel = panel;
            _screen.SetModal(node, initialButton == null ? null : GetButton(panel + initialButton));
            if (!animate || !PanelMotionEnabled) return;
            // The shared modal scope retains existing groups and only changes their input flags.
            var visual = node.GetComponent<CanvasGroup>();
            if (visual == null) visual = node.gameObject.AddComponent<CanvasGroup>();
            _activeFade = visual;
            _panelMotion = StartCoroutine(AnimatePanel(node, visual));
        }

        /// <summary>Restores the default menu scope and focuses the first available action.</summary>
        internal void Close()
        {
            StopPanelAnimation();
            foreach (string name in Panels) Node(name)?.gameObject.SetActive(false);
            Node("QuitBackground")?.gameObject.SetActive(false);
            CurrentPanel = null;
            _screen.DismissModal(restoreFocus: false);
            ApplyAccountGate();
            FocusRoot();
        }

        /// <summary>Restores focus to the authored Play control, including while it is gated for guests.</summary>
        internal void FocusRoot() => _screen.Focus(_play);

        /// <summary>Delegates focus to the shared Phase 8 screen host.</summary>
        internal void Focus(Selectable item)
        {
            if (item != null && item.IsActive() && item.IsInteractable()) _screen.Focus(item);
        }

        /// <summary>Routes a new campaign through deployment and the mission-one briefing.</summary>
        internal void DeployNewCampaign() => _screen.Host.Deploy(new DeploymentRequest(LevelCatalog.ScenePath(1), ShowBriefing: true));

        /// <summary>Routes a continued campaign through the shared verified loading boundary.</summary>
        internal void Resume(string path) => _screen.Host.Load(path);

        /// <summary>Applies campaign gating and save availability without issuing an account request.</summary>
        internal void ApplyAccountGate()
        {
            bool ready = AccountReady;
            if (_play != null) _play.interactable = ready;
            if (_roster != null) _roster.interactable = ready;
            if (_continue != null) _continue.gameObject.SetActive(ready && SessionManager.Instance.HasSessions());
            if (_hint != null)
            {
                _hint.gameObject.SetActive(!ready);
                _hint.text = Translate(AuthManager.Instance?.CurrentUser == null
                    ? "Sign in to play. Your progress is saved to your account."
                    : "Loading your saves… If this takes long, check your connection.");
            }
        }

        /// <summary>Lets an open dropdown consume Back before closing its enclosing dialog.</summary>
        private void Back()
        {
            if (_account.ActionBusy || _settings.TryBack()) return;
            PlayPopupResetCue();
            if (CurrentPanel == "ConfirmPopup") _account.CancelConfirmation();
            else if (CurrentPanel == "NewGamePopup") _account.CancelNewGame();
            else if (CurrentPanel != null) Close();
            else if (AuthManager.Instance?.IsWaiting == true) _account.CancelSignIn();
            else FocusRoot();
        }

        /// <summary>Checks account-load failures that occur without a successful AccountLoaded event.</summary>
        private void Update()
        {
            var storageError = SessionManager.Instance?.LastStorageError;
            if (storageError == _storageError) return;
            _storageError = storageError;
            _account.RefreshRetry();
        }

        /// <summary>Clears the prior identity's dialogs as soon as its profile changes.</summary>
        private void ProfileChanged()
        {
            long generation = AuthManager.Instance?.AccountGeneration ?? -1;
            if (generation != _lastGeneration)
            {
                _lastGeneration = generation;
                _account.InvalidateAccount();
                if (CurrentPanel is "NewGamePopup" or "ContinuePopup" or "ConfirmPopup") Close();
            }
            ApplyAccountGate();
            _account.RefreshProfile();
        }

        /// <summary>Releases the account gate as soon as save history has completed loading.</summary>
        private void AccountLoaded(bool ready)
        {
            ApplyAccountGate();
            _account.RefreshRetry();
            if (ready && CurrentPanel == null && EventSystem.current?.currentSelectedGameObject == null) FocusRoot();
        }

        /// <summary>Translates authored content in place and updates dynamic widgets.</summary>
        private void RefreshLocale(string _)
        {
            foreach (var (label, key) in _localized)
            {
                if (label == null) continue;
                label.isRightToLeftText = LocaleService.Instance?.Language.Rtl == true;
                label.text = ArabicShaper.Shape(Translate(key), reverseArabicRuns: !label.isRightToLeftText);
            }
            _account.RefreshLocale();
            _settings.RefreshLocale();
            ApplyAccountGate();
            RefreshPrompts();
        }

        /// <summary>Renders navigation and instructions using the current binding and hardware family.</summary>
        private void RefreshPrompts()
        {
            var prompts = InputPromptService.Instance;
            if (prompts == null) return;
            string Binding(string action) => prompts.MarkedBinding(action);
            SetPrompt(_footer, $"{Translate("Navigate")}: [ {Binding("ui_up")} / {Binding("ui_down")} ]   |   "
                + $"{Translate("Select")}: [ {Binding("ui_accept")} ]   |   {Translate("Back")}: [ {Binding("ui_cancel")} ]",
                new Color(0, .94f, 1f, .85f), 22);
            _settings.RefreshInstructions();
        }

        /// <summary>Runs the session panel's short fade and scale animation in UI time.</summary>
        private static IEnumerator AnimatePanel(Transform panel, CanvasGroup visual)
        {
            var rect = (RectTransform)panel;
            var min = rect.offsetMin;
            var max = rect.offsetMax;
            rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = min;
            rect.offsetMax = max;
            for (float elapsed = 0; panel.gameObject.activeSelf && elapsed < .2f; elapsed += Time.unscaledDeltaTime)
            {
                float progress = Mathf.Cos(elapsed / .2f * Mathf.PI - Mathf.PI) * .5f + .5f;
                visual.alpha = progress;
                panel.localScale = Vector3.one * Mathf.Lerp(.95f, 1f, progress);
                yield return null;
            }
            visual.alpha = 1f;
            panel.localScale = Vector3.one;
        }

        /// <summary>Settles the previous panel fade before showing or hiding another dialog.</summary>
        private void StopPanelAnimation()
        {
            if (_panelMotion != null) StopCoroutine(_panelMotion);
            _panelMotion = null;
            if (_activeFade == null) return;
            _activeFade.alpha = 1f;
            _activeFade.transform.localScale = Vector3.one;
            _activeFade = null;
        }

        /// <summary>Disconnects the menu from persistent managers and stops screen-owned audio.</summary>
        private void OnDestroy()
        {
            if (SessionManager.Instance is { } session) session.AccountLoaded -= AccountLoaded;
            if (AuthManager.Instance is { } auth) auth.OnProfileUpdated -= ProfileChanged;
            if (LocaleService.Instance is { } locale) locale.LanguageChanged -= RefreshLocale;
            if (InputPromptService.Instance is { } prompts) prompts.PromptsChanged -= RefreshPrompts;
            Global.Instance?.StopMenuMusic();
        }
    }
}
