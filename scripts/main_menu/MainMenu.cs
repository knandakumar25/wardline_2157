using Godot;
using Godot.Collections;
using System;
using System.Collections.Generic;

namespace Wardline;

/// <summary>
/// MainMenu acts as the central coordinator for the main menu UI.
/// It delegates specific responsibilities to specialized manager components:
/// - MenuBackgroundManager: Atmospheric visuals.
/// - MenuSettingsManager: System settings and styling.
/// - MenuInputManager: Key-rebinding system.
/// - MenuSessionUI: Saved game session management.
/// </summary>
public partial class MainMenu : Control
{
	// ─── Coordinator References ────────────────────────────────────────────────
	private MenuBackgroundManager _backgroundManager;
	private MenuSettingsManager   _settingsManager;
	private MenuInputManager      _inputManager;
	private MenuSessionUI        _sessionUI;

	// ─── Local UI References (for coordinating popups) ──────────────────────────
	private Panel       _quitPopup;
	private ColorRect   _quitBackground;
	private Panel       _instructionsPopup;
	private HBoxContainer _titleContainer;
	// Rich label so controller prompts show button images.
	private RichTextLabel _navPromptLabel;

	// ─── Lifecycle ───────────────────────────────────────────────────────────
	/// <summary>Initialize menu presentation, guest navigation, profile display and browser sign-in controls.</summary>
	public override void _Ready()
	{
		Cutscene3D.Backdrop(this, GetNodeOrNull<Control>("AnimatedBackdrop"), 0.2f);
		GD.Print("main_menu: _ready() start");
		Global.Instance?.PlayMenuMusic();

		try
		{
			// 1. Resolve root-level UI references.
			_quitPopup          = GetNode<Panel>("QuitPopup");
			_quitBackground     = GetNode<ColorRect>("QuitBackground");
			_instructionsPopup  = GetNode<Panel>("InstructionsPopup");
			_titleContainer     = GetNode<HBoxContainer>("TitleContainer");

			// 2. Instantiate and Initialize Managers.
			InitializeManagers();
			if (GetNodeOrNull<Label>("VersionLabel") is { } version)
				version.Text = "v" + ProjectSettings.GetSetting("application/config/version", "").AsString();

			// 3. General Setup.
			ApplyCustomCursor();
			_titleContainer.Visible = true;

			MoveChild(_titleContainer, GetChildCount() - 1);

			// Play and Squad stay disabled until the local saves have loaded (a moment after start-up).
			ApplyAccountGate();
			if (SessionManager.Instance != null) SessionManager.Instance.AccountLoaded += OnAccountLoaded;

			// Initial styling pass.
			_settingsManager.ApplyCyberpunkPanelStyles(this);

			// Wire up primary menu buttons.
			var playBtn = GetNodeOrNull<CyberButton>("ButtonContainer/Play");
			if (playBtn != null)
			{
				playBtn.Pressed += _on_play_pressed;
				playBtn.CallDeferred(Control.MethodName.GrabFocus);
			}
			var contBtn = GetNodeOrNull<CyberButton>("ButtonContainer/ContinueButton");
			if (contBtn != null) contBtn.Pressed += _on_continue_pressed;

			var rosterBtn = GetNodeOrNull<CyberButton>("ButtonContainer/Roster");
			if (rosterBtn != null) rosterBtn.Pressed += _on_roster_pressed;

			var instBtn = GetNodeOrNull<CyberButton>("ButtonContainer/Instructions");
			if (instBtn != null) instBtn.Pressed += _on_instructions_pressed;

			var setBtn = GetNodeOrNull<CyberButton>("ButtonContainer/Settings");
			if (setBtn != null) setBtn.Pressed += _on_settings_pressed;

			var quitBtn = GetNodeOrNull<CyberButton>("ButtonContainer/QuitButton");
			if (quitBtn != null) quitBtn.Pressed += _on_quit_button_pressed;

			// Wire popup sub-buttons.
			WireButtonSignal(_quitPopup, "VBoxContainer/ButtonContainer/YesButton", _on_yes_pressed);
			WireButtonSignal(_quitPopup, "VBoxContainer/ButtonContainer/NoButton", _on_no_pressed);

			// Session confirmation buttons are handled inside MenuSessionUI.
			// Settings/Instructions/NewGame buttons handled by their respective managers.
			WireButtonSignal(_instructionsPopup, "VBoxContainer/CloseButton", _on_close_instructions_pressed);

			EnsureUISoundManager();
			UISoundManager.AutoWireButtons(this);
			SetupNavPromptFooter();
			InputPromptService.Instance?.SetContext("menu", "ui_up", "ui_down", "ui_accept", "ui_cancel");
			InputPromptBinding.Track(this, UpdateLocalization);

			GD.Print("main_menu: _ready() complete successfully");
		}
		catch (System.Exception ex)
		{
			GD.PrintErr($"main_menu: CRITICAL ERROR in _ready(): {ex.Message}\n{ex.StackTrace}");
		}
	}

	public override void _Notification(int what)
	{
		base._Notification(what);
		if (what == NotificationTranslationChanged)
		{
			UpdateLocalization();
		}
	}

	/// <summary>
	/// Puts an Account button between Apply and Close in the settings popup. Windows only: the sign-in
	/// returns to a listener on this computer, which has not been built or tried for other systems.
	/// </summary>
	private void AddAccountButton()
	{
		var row = GetNodeOrNull<HBoxContainer>("SettingsPopup/VBoxContainer/ButtonContainer");
		if (row == null || !OS.HasFeature("windows"))
			return;
		var button = new Button { Name = "AccountButton", Text = Tr("Account"), CustomMinimumSize = new Vector2(180, 60) };
		MenuSettingsManager.StyleCyberButton(button, GD.Load<Font>("res://assets/fonts/Orbitron-VariableFont.ttf"), new Color(0f, 0.94f, 1f, 0.85f));
		row.AddChild(button);
		row.MoveChild(button, 1);
		var spacer = new Control { CustomMinimumSize = new Vector2(20, 0) };
		row.AddChild(spacer);
		row.MoveChild(spacer, 2);
		button.Pressed += OnAccountPressed;
	}

	/// <summary>Opens the account panel when cloud saves need the player's choice, now or later.</summary>
	private void WatchCloudSaves()
	{
		if (!OS.HasFeature("windows") || GameAchievements.Instance == null)
			return;
		GameAchievements.Instance.CloudConflict += OnAccountPressed;
		TreeExiting += () => GameAchievements.Instance.CloudConflict -= OnAccountPressed;
		if (GameAchievements.Instance.Conflict != null)
			Callable.From(OnAccountPressed).CallDeferred();
	}

	/// <summary>Opens the account panel, over the settings popup or the menu.</summary>
	private void OnAccountPressed()
	{
		if (HasNode("AccountPanel"))
			return;
		var panel = new AccountPanel { Name = "AccountPanel" };
		panel.Closed += () =>
		{
			var button = GetNodeOrNull<Control>("SettingsPopup/VBoxContainer/ButtonContainer/AccountButton");
			if (button != null && button.IsVisibleInTree())
				button.GrabFocus();
			else
				RestoreMainMenuFocus();
		};
		AddChild(panel);
	}

	/// <summary>Compose specialized menu managers and the menu-owned browser authentication panel.</summary>
	private void InitializeManagers()
	{
		// Background Manager.
		_backgroundManager = new MenuBackgroundManager { Name = "MenuBackgroundManager" };
		AddChild(_backgroundManager);

		// Settings Manager.
		_settingsManager = new MenuSettingsManager { Name = "MenuSettingsManager" };
		AddChild(_settingsManager);
		_settingsManager.Initialize(
			GetNode<Panel>("SettingsPopup"),
			GetNode<CyberDropdown>("SettingsPopup/VBoxContainer/AudioOptions/VBoxContainer/LanguageDropdown"),
			GetNodeOrNull<CyberDropdown>("SettingsPopup/VBoxContainer/AudioOptions/VBoxContainer/DisplayDropdown")
		);
		_settingsManager.PopulateLanguageButtons();
		_settingsManager.PopulateDisplayModeButtons();
		AddAccountButton();
		WatchCloudSaves();

		// Input Manager.
		_inputManager = new MenuInputManager { Name = "MenuInputManager" };
		AddChild(_inputManager);
		_inputManager.Initialize(
			GetNodeOrNull<Button>("SettingsPopup/VBoxContainer/AudioOptions/VBoxContainer/ControlsButton"),
			GetNodeOrNull<Panel>("KeybindingsPopup"),
			GetNodeOrNull<VBoxContainer>("KeybindingsPopup/VBoxContainer/ScrollContainer/RowsContainer"),
			GetNodeOrNull<Button>("KeybindingsPopup/VBoxContainer/ButtonContainer/ResetDefaultsButton"),
			GetNodeOrNull<Button>("KeybindingsPopup/VBoxContainer/ButtonContainer/CloseKeybindingsButton"),
			GetNodeOrNull<Panel>("KeyDetectModal"),
			GetNodeOrNull<Label>("KeyDetectModal/VBoxContainer/PromptLabel"),
			GetNodeOrNull<Label>("KeyDetectModal/VBoxContainer/DetectedKeyLabel"),
			GetNodeOrNull<Button>("KeyDetectModal/VBoxContainer/ButtonContainer/AcceptButton"),
			GetNodeOrNull<Button>("KeyDetectModal/VBoxContainer/ButtonContainer/CancelButton"), _settingsManager
		);

		// Session UI.
		_sessionUI = new MenuSessionUI { Name = "MenuSessionUI" };
		AddChild(_sessionUI);
		_sessionUI.Initialize(
			GetNode<Panel>("NewGamePopup"),
			GetNode<Panel>("ContinuePopup"),
			GetNode<VBoxContainer>("ContinuePopup/VBoxContainer/ScrollContainer/SessionsContainer"),
			GetNode<Control>("ButtonContainer/ContinueButton"),
			GetNode<Panel>("ConfirmPopup"),
			GetNode<Label>("ConfirmPopup/VBoxContainer/ConfirmLabel")
		);
	}

	// ─── Global Utilities ────────────────────────────────────────────────────────
	public static string Tr(string text) => TranslationServer.Translate(text);

	private void WireButtonSignal(Node parent, string nodePath, Action callback)
	{
		if (parent == null) return;
		var btn = parent.GetNodeOrNull<Button>(nodePath);
		if (btn != null)
		{
			var callable = Callable.From(callback);
			if (!btn.IsConnected(Button.SignalName.Pressed, callable))
			{
				btn.Pressed += callback;
			}
		}
	}

	public void CloseAllPopups()
	{
		_settingsManager.CloseSettings();
		_inputManager.CloseControls();
		_sessionUI.CloseAll();

		if (_instructionsPopup != null) _instructionsPopup.Visible = false;
		if (_quitPopup != null)         _quitPopup.Visible = false;
		if (_quitBackground != null)    _quitBackground.Visible = false;

		RestoreMainMenuFocus();
	}

	public void RestoreMainMenuFocus()
	{
		GetNodeOrNull<CyberButton>("ButtonContainer/Play")?.CallDeferred(Control.MethodName.GrabFocus);
	}

	/// <summary>Re-applies the sign-in gate when the account loads or signs out.</summary>
	private void OnAccountLoaded(bool signedIn) { if (IsInsideTree()) ApplyAccountGate(); }

	/// <summary>
	/// New Game and Squad are disabled, and Continue hidden, until the local saves have loaded (a moment after
	/// start-up). A hint below the buttons says why. There is no sign-in (removed 2026-12-16).
	/// </summary>
	public void ApplyAccountGate()
	{
		bool ready = SessionManager.Instance?.AccountReady ?? false;
		foreach (string path in new[] { "ButtonContainer/Play", "ButtonContainer/Roster" })
			if (GetNodeOrNull<CyberButton>(path) is { } button) button.IsDisabled = !ready;
		if (GetNodeOrNull<Control>("ButtonContainer/ContinueButton") is { } continueButton)
			continueButton.Visible = ready && (SessionManager.Instance?.HasSessions() ?? false);
		var hint = GetNodeOrNull<Label>("ButtonContainer/SignInHint");
		if (hint == null && GetNodeOrNull<Control>("ButtonContainer") is { } container)
		{
			hint = new Label { Name = "SignInHint", HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
			hint.AddThemeColorOverride("font_color", new Color(1f, 0.81f, 0.54f));
			container.AddChild(hint);
		}
		if (hint != null)
		{
			hint.Visible = !ready;
			hint.Text = Tr("Loading your saves…");
		}
		// A disabled button cannot take focus, so when the saves finish loading after the menu opened, a keyboard or
		// controller player would have nothing selected. Give New Game the focus then, but never steal it from a
		// control the player already moved to.
		if (ready && IsInsideTree() && GetViewport().GuiGetFocusOwner() == null)
			GetNodeOrNull<CyberButton>("ButtonContainer/Play")?.CallDeferred(Control.MethodName.GrabFocus);
	}

	// ─── Event Handlers ──────────────────────────────────────────────────────────
	public void _on_play_pressed()
	{
		if (SessionManager.Instance?.AccountReady != true) { ApplyAccountGate(); return; }
		CloseAllPopups();
		_sessionUI.OpenNewGame();
	}

	/// <summary>Opens the squad roster: earned operatives, locked silhouettes, upgrades and the active-operative choice.</summary>
	public void _on_roster_pressed()
	{
		if (SessionManager.Instance?.AccountReady != true) { ApplyAccountGate(); return; }
		CloseAllPopups();
		LoadingScreen.LoadScene(GetTree(), "res://scenes/main_menu/character_selection.tscn");
	}

	public void _on_continue_pressed()
	{
		if (SessionManager.Instance?.AccountReady != true) { ApplyAccountGate(); return; }
		CloseAllPopups();
		_sessionUI.OpenContinue();
	}

	public void _on_settings_pressed()
	{
		CloseAllPopups();
		_settingsManager.OpenSettings();
	}

	public void _on_instructions_pressed()
	{
		CloseAllPopups();
		UpdateInstructionsUI();
		_instructionsPopup.Visible = true;
		MoveChild(_instructionsPopup, GetChildCount() - 1);
		_instructionsPopup.GetNodeOrNull<Button>("VBoxContainer/CloseButton")?.CallDeferred(Control.MethodName.GrabFocus);
	}

	private void UpdateInstructionsUI()
	{
		var content = _instructionsPopup.GetNodeOrNull<Container>("VBoxContainer/ScrollContainer/MarginContainer/ContentContainer");
		if (content == null) return;

		var moveLbl  = RichControl(content, "ControlMove");
		var jumpLbl  = RichControl(content, "ControlJump");
		var pauseLbl = RichControl(content, "ControlPause");

		_inputManager.UpdateInstructionsControlsText(moveLbl, jumpLbl, pauseLbl);
		UpdateInstructionsAlignment();
	}

	private void UpdateInstructionsAlignment()
	{
		var audioOptions = GetNode<AudioOptions>("SettingsPopup/VBoxContainer/AudioOptions");
		var currentLang  = audioOptions.SelectedLanguage;
		var languages    = audioOptions.Languages;

		bool isRtl = false;
		if (languages.ContainsKey(Variant.From(currentLang)))
		{
			string locale = (string)languages[currentLang];
			isRtl = locale.ToLower() is "arabic" or "hebrew";
		}

		var content = _instructionsPopup.GetNode<Container>("VBoxContainer/ScrollContainer/MarginContainer/ContentContainer");
		var alignment = isRtl ? HorizontalAlignment.Right : HorizontalAlignment.Left;

		foreach (Node child in content.GetChildren())
		{
			if (child is Label lbl)
			{
				lbl.TextDirection       = Control.TextDirection.Auto;
				lbl.HorizontalAlignment = alignment;
			}
			else if (child is RichTextLabel rich)
			{
				rich.TextDirection       = Control.TextDirection.Auto;
				rich.HorizontalAlignment = alignment;
			}
		}
	}

	/// <summary>
	/// Returns an instructions line as a rich label, replacing the scene's Label the first time so
	/// controller bindings can be drawn as button images. Null when the node is missing.
	/// </summary>
	private static RichTextLabel RichControl(Node content, string name) => content.GetNodeOrNull<Control>(name) switch
	{
		RichTextLabel rich => rich,
		Label label => InputGlyphText.Upgrade(label),
		_ => null,
	};

	public void _on_quit_button_pressed()
	{
		CloseAllPopups();
		_quitBackground.Visible = true;
		_quitPopup.Visible = true;
		MoveChild(_quitPopup, GetChildCount() - 1);
		MoveChild(_quitBackground, GetChildCount() - 2);
		_quitPopup.GetNodeOrNull<Button>("VBoxContainer/ButtonContainer/NoButton")?.CallDeferred(Control.MethodName.GrabFocus);
	}

	public void _on_yes_pressed() => GetTree().Quit();
	public void _on_no_pressed()
	{
		_quitPopup.Visible = false;
		_quitBackground.Visible = false;
		RestoreMainMenuFocus();
	}

	public void _on_close_instructions_pressed()
	{
		_instructionsPopup.Visible = false;
		RestoreMainMenuFocus();
	}

	public void _on_apply_settings_pressed()
	{
		_settingsManager?.ApplySettings();
		UpdateLocalization();
		RestoreMainMenuFocus();
	}

	public virtual void UpdateLocalization()
	{
		_settingsManager?.UpdateLocalizedTexts(this);
		UpdateLocalizedTitle();
		if (_instructionsPopup != null && _inputManager != null) UpdateInstructionsUI();

		var global = GetNodeOrNull<Node>("/root/Global");
		if (_navPromptLabel != null && global != null && global.HasMethod("get_nav_prompt_rich"))
			SetNavPrompt(_navPromptLabel, global);
	}

	public void _on_close_settings_pressed()
	{
		_settingsManager?.CloseSettings();
		RestoreMainMenuFocus();
	}

	public void _on_confirm_yes_pressed() => _sessionUI?.ConfirmAction();
	public void _on_confirm_no_pressed() => _sessionUI?.CancelAction();
	public void _on_new_game_confirm_pressed() => _sessionUI?.ConfirmNewGame();
	public void _on_new_game_cancel_pressed()
	{
		_sessionUI?.CancelNewGame();
		RestoreMainMenuFocus();
	}
	public void _on_continue_back_pressed()
	{
		_sessionUI?.CloseAll();
		RestoreMainMenuFocus();
	}

	public virtual void UpdateLocalizedTitle()
	{
	}

	public override void _Input(InputEvent @event)
	{
		InputPromptService.Instance?.ObserveInput(@event);
		_inputManager.HandleInput(@event);

		if (@event.IsActionPressed("ui_cancel"))
		{
			CloseAllPopups();
			GetViewport()?.SetInputAsHandled();
		}
	}

	// ─── Visuals ────────────────────────────────────────────────────────────────
	private void ApplyCustomCursor()
	{
		Input.MouseMode = InputPromptService.Instance?.UsingController == true ? Input.MouseModeEnum.Hidden : Input.MouseModeEnum.Visible;
	}

	private Texture2D LoadImageTexture(string resPath)
	{
		if (ResourceLoader.Exists(resPath))
		{
			return GD.Load<Texture2D>(resPath);
		}
		return null;
	}

	private void SetupNavPromptFooter()
	{
		var footerContainer = new MarginContainer
		{
			Name = "NavPromptFooter",
			CustomMinimumSize = new Vector2(0, 48)
		};
		footerContainer.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
		footerContainer.AddThemeConstantOverride("margin_bottom", 16);

		var navPromptLabel = InputGlyphText.CreateLabel(16, new Color(0f, 0.94f, 1f, 0.85f),
			GD.Load<Font>("res://assets/fonts/Orbitron-VariableFont.ttf"));
		navPromptLabel.Name = "NavPromptLabel";
		navPromptLabel.HorizontalAlignment = HorizontalAlignment.Center;
		navPromptLabel.VerticalAlignment = VerticalAlignment.Center;

		_navPromptLabel = navPromptLabel;
		footerContainer.AddChild(navPromptLabel);
		AddChild(footerContainer);

		var global = GetNodeOrNull<Node>("/root/Global");
		if (global != null && global.HasMethod("get_nav_prompt_rich"))
			SetNavPrompt(navPromptLabel, global);
	}

	/// <summary>Shows Global's navigation prompt as BBCode (button images on a controller), keeping the plain text for tests.</summary>
	private static void SetNavPrompt(RichTextLabel label, Node global)
	{
		label.SetMeta(InputGlyphText.PlainMeta, (string)Global.Instance.GetNavPrompt());
		label.Text = (string)Global.Instance.GetNavPromptRich(22);
	}

	private void EnsureUISoundManager()
	{
		if (UISoundManager.Instance == null && !HasNode("UISoundManager"))
		{
			var snd = new UISoundManager { Name = "UISoundManager" };
			GetTree().Root.CallDeferred(Node.MethodName.AddChild, snd);
		}
	}

	/// <summary>Stops the menu music and stops listening to account changes when the menu closes.</summary>
	public override void _ExitTree()
	{
		base._ExitTree();
		if (SessionManager.Instance != null) SessionManager.Instance.AccountLoaded -= OnAccountLoaded;
		Global.Instance?.StopMenuMusic();
	}
}
