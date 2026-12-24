class_name MainMenu
extends Control
## The title menu: New Game, Continue, Squad, Instructions, Settings and Quit, plus the popups they
## open. It only coordinates: settings and styling live in [MenuSettingsManager], key rebinding in
## [MenuInputManager], saved games in [MenuSessionUI]. Port of MainMenu.cs. Scene nodes and the
## SessionManager/InputPromptService autoloads are still C# until the final switch, so they are
## reached by snake_case or PascalCase name.

const LoadingScreen := preload("res://scripts/ui/loading_screen.gd")

var _background_manager: MenuBackgroundManager
var _settings_manager: MenuSettingsManager
var _input_manager: MenuInputManager
var _session_ui: MenuSessionUI

var _quit_popup: Panel
var _quit_background: ColorRect
var _instructions_popup: Panel
var _title_container: HBoxContainer
## Rich label so controller prompts show button images.
var _nav_prompt_label: RichTextLabel


func _ready() -> void:
	var global := get_node_or_null("/root/Global")
	if global != null:
		global.call("play_menu_music")
	_quit_popup = get_node("QuitPopup")
	_quit_background = get_node("QuitBackground")
	_instructions_popup = get_node("InstructionsPopup")
	_title_container = get_node("TitleContainer")
	_initialize_managers()
	_apply_custom_cursor()
	_title_container.visible = true
	move_child(_title_container, get_child_count() - 1)
	# Play and Squad stay disabled until the local saves have loaded (a moment after start-up).
	apply_account_gate()
	var sessions := _sessions()
	if sessions != null:
		var signal_name := "account_loaded" if sessions.has_signal("account_loaded") else "AccountLoaded"
		sessions.connect(signal_name, _on_account_loaded)
	_settings_manager.apply_cyberpunk_panel_styles(self)
	var play := get_node_or_null("ButtonContainer/Play")
	if play != null:
		_connect_pressed(play, _on_play_pressed)
		play.call_deferred("grab_focus")
	_connect_pressed(get_node_or_null("ButtonContainer/ContinueButton"), _on_continue_pressed)
	_connect_pressed(get_node_or_null("ButtonContainer/Roster"), _on_roster_pressed)
	_connect_pressed(get_node_or_null("ButtonContainer/Instructions"), _on_instructions_pressed)
	_connect_pressed(get_node_or_null("ButtonContainer/Settings"), _on_settings_pressed)
	_connect_pressed(get_node_or_null("ButtonContainer/QuitButton"), _on_quit_button_pressed)
	_wire_button_signal(_quit_popup, "VBoxContainer/ButtonContainer/YesButton", _on_yes_pressed)
	_wire_button_signal(_quit_popup, "VBoxContainer/ButtonContainer/NoButton", _on_no_pressed)
	_wire_button_signal(_instructions_popup, "VBoxContainer/CloseButton", _on_close_instructions_pressed)
	_ensure_ui_sound_manager()
	var sounds := get_node_or_null("/root/UISoundManager")
	if sounds != null:
		MenuSettingsManager._call(sounds, "auto_wire_buttons", [self])
	_setup_nav_prompt_footer()
	var prompts := get_node_or_null("/root/InputPromptService")
	if prompts != null:
		MenuSettingsManager._call(prompts, "set_context", ["menu", ["ui_up", "ui_down", "ui_accept", "ui_cancel"]])
	InputPromptBinding.track(self, update_localization)


func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED:
		update_localization()


## Creates the four helper nodes and hands them their scene nodes.
func _initialize_managers() -> void:
	_background_manager = MenuBackgroundManager.new()
	_background_manager.name = "MenuBackgroundManager"
	add_child(_background_manager)
	_settings_manager = MenuSettingsManager.new()
	_settings_manager.name = "MenuSettingsManager"
	add_child(_settings_manager)
	var audio := "SettingsPopup/VBoxContainer/AudioOptions/VBoxContainer/"
	_settings_manager.initialize(get_node("SettingsPopup"), get_node(audio + "LanguageDropdown"),
		get_node_or_null(audio + "DisplayDropdown"))
	_settings_manager.populate_language_buttons()
	_settings_manager.populate_display_mode_buttons()
	_add_account_button()
	_watch_cloud_saves()
	_input_manager = MenuInputManager.new()
	_input_manager.name = "MenuInputManager"
	add_child(_input_manager)
	_input_manager.initialize(
		get_node_or_null(audio + "ControlsButton"),
		get_node_or_null("KeybindingsPopup"),
		get_node_or_null("KeybindingsPopup/VBoxContainer/ScrollContainer/RowsContainer"),
		get_node_or_null("KeybindingsPopup/VBoxContainer/ButtonContainer/ResetDefaultsButton"),
		get_node_or_null("KeybindingsPopup/VBoxContainer/ButtonContainer/CloseKeybindingsButton"),
		get_node_or_null("KeyDetectModal"),
		get_node_or_null("KeyDetectModal/VBoxContainer/PromptLabel"),
		get_node_or_null("KeyDetectModal/VBoxContainer/DetectedKeyLabel"),
		get_node_or_null("KeyDetectModal/VBoxContainer/ButtonContainer/AcceptButton"),
		get_node_or_null("KeyDetectModal/VBoxContainer/ButtonContainer/CancelButton"),
		_settings_manager)
	_session_ui = MenuSessionUI.new()
	_session_ui.name = "MenuSessionUI"
	add_child(_session_ui)
	_session_ui.initialize(get_node("NewGamePopup"), get_node("ContinuePopup"),
		get_node("ContinuePopup/VBoxContainer/ScrollContainer/SessionsContainer"),
		get_node("ButtonContainer/ContinueButton"), get_node("ConfirmPopup"),
		get_node("ConfirmPopup/VBoxContainer/ConfirmLabel"))


## Puts an Account button between Apply and Close in the settings popup. Windows only: the sign-in returns
## to a listener on this computer, which has not been built or tried for phones or other systems.
func _add_account_button() -> void:
	var row := get_node_or_null("SettingsPopup/VBoxContainer/ButtonContainer") as HBoxContainer
	if row == null or not OS.has_feature("windows"):
		return
	var button := Button.new()
	button.name = "AccountButton"
	button.text = tr("Account")
	button.custom_minimum_size = Vector2(180, 60)
	_settings_manager.style_cyber_button(button, load(MenuSettingsManager.ORBITRON) as Font, MenuSettingsManager.CYAN)
	row.add_child(button)
	row.move_child(button, 1)
	var spacer := Control.new()
	spacer.custom_minimum_size = Vector2(20, 0)
	row.add_child(spacer)
	row.move_child(spacer, 2)
	button.pressed.connect(_on_account_pressed)


## Opens the account panel when cloud saves need the player's choice, now or later.
func _watch_cloud_saves() -> void:
	if not OS.has_feature("windows"):
		return
	GameAchievements.cloud_conflict.connect(_on_account_pressed)
	if not GameAchievements.conflict().is_empty():
		_on_account_pressed.call_deferred()


## Opens the account panel, over the settings popup or the menu.
func _on_account_pressed() -> void:
	if has_node("AccountPanel"):
		return
	var panel := AccountPanel.new()
	panel.name = "AccountPanel"
	panel.closed.connect(func() -> void:
		var button := get_node_or_null("SettingsPopup/VBoxContainer/ButtonContainer/AccountButton") as Control
		if button != null and button.is_visible_in_tree():
			button.grab_focus()
		else:
			restore_main_menu_focus())
	add_child(panel)


## Translates [param text] (kept static so other menu scripts can share it).
static func translate_text(text: String) -> String:
	return TranslationServer.translate(text)


## Connects a button's pressed (or C# Pressed) signal once.
static func _connect_pressed(button: Object, callback: Callable) -> void:
	if button == null:
		return
	var signal_name := "pressed" if button.has_signal("pressed") else "Pressed"
	if not button.is_connected(signal_name, callback):
		button.connect(signal_name, callback)


## Connects the Pressed signal of the button at [param node_path] under [param parent].
func _wire_button_signal(parent: Node, node_path: String, callback: Callable) -> void:
	if parent != null:
		_connect_pressed(parent.get_node_or_null(node_path), callback)


## The SessionManager autoload, or null.
func _sessions() -> Node:
	return get_node_or_null("/root/SessionManager")


## True once the saves are loaded (property under either spelling).
func _account_ready() -> bool:
	var sessions := _sessions()
	if sessions == null:
		return false
	var value: Variant = sessions.get("account_ready")
	if value == null:
		value = sessions.get("account_ready")
	return value == true


func _has_sessions() -> bool:
	var sessions := _sessions()
	if sessions == null:
		return false
	return MenuSettingsManager._call(sessions, "has_sessions") == true


## Closes every popup and returns focus to New Game.
func close_all_popups() -> void:
	_settings_manager.close_settings()
	_input_manager.close_controls()
	_session_ui.close_all()
	if _instructions_popup != null:
		_instructions_popup.visible = false
	if _quit_popup != null:
		_quit_popup.visible = false
	if _quit_background != null:
		_quit_background.visible = false
	restore_main_menu_focus()


## Focuses New Game.
func restore_main_menu_focus() -> void:
	var play := get_node_or_null("ButtonContainer/Play")
	if play != null:
		play.call_deferred("grab_focus")


func _on_account_loaded(_signed_in: bool) -> void:
	if is_inside_tree():
		apply_account_gate()


## Enables Play/Squad/Continue only when the saves are loaded and shows a "loading" hint until then.
func apply_account_gate() -> void:
	var ready := _account_ready()
	for path in ["ButtonContainer/Play", "ButtonContainer/Roster"]:
		var button := get_node_or_null(path)
		if button != null:
			# CyberButton exports is_disabled (IsDisabled on the C# node).
			button.set("is_disabled" if button.get("is_disabled") != null else "IsDisabled", not ready)
	var continue_button := get_node_or_null("ButtonContainer/ContinueButton") as Control
	if continue_button != null:
		continue_button.visible = ready and _has_sessions()
	var hint := get_node_or_null("ButtonContainer/SignInHint") as Label
	var container := get_node_or_null("ButtonContainer") as Control
	if hint == null and container != null:
		hint = Label.new()
		hint.name = "SignInHint"
		hint.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		hint.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		hint.add_theme_color_override("font_color", Color(1, 0.81, 0.54))
		container.add_child(hint)
	if hint != null:
		hint.visible = not ready
		hint.text = tr("Loading your saves…")
	# A disabled button cannot take focus: when the saves finish after the menu opened, give New Game
	# the focus, but never steal it from a control the player already moved to.
	if ready and is_inside_tree() and get_viewport().gui_get_focus_owner() == null:
		var play := get_node_or_null("ButtonContainer/Play")
		if play != null:
			play.call_deferred("grab_focus")


func _on_play_pressed() -> void:
	if not _account_ready():
		apply_account_gate()
		return
	close_all_popups()
	_session_ui.open_new_game()


func _on_roster_pressed() -> void:
	if not _account_ready():
		apply_account_gate()
		return
	close_all_popups()
	LoadingScreen.load_scene(get_tree(), "res://scenes/main_menu/character_selection.tscn")


func _on_continue_pressed() -> void:
	if not _account_ready():
		apply_account_gate()
		return
	close_all_popups()
	_session_ui.open_continue()


func _on_settings_pressed() -> void:
	close_all_popups()
	_settings_manager.open_settings()


func _on_instructions_pressed() -> void:
	close_all_popups()
	_update_instructions_ui()
	_instructions_popup.visible = true
	move_child(_instructions_popup, get_child_count() - 1)
	var close := _instructions_popup.get_node_or_null("VBoxContainer/CloseButton")
	if close != null:
		close.call_deferred("grab_focus")


## Fills the three control lines of the instructions popup with the current bindings.
func _update_instructions_ui() -> void:
	var content := _instructions_popup.get_node_or_null("VBoxContainer/ScrollContainer/MarginContainer/ContentContainer")
	if content == null:
		return
	_input_manager.update_instructions_controls_text(_rich_control(content, "ControlMove"),
		_rich_control(content, "ControlJump"), _rich_control(content, "ControlPause"))
	_update_instructions_alignment()


## Right-aligns the instruction text for right-to-left languages.
func _update_instructions_alignment() -> void:
	var audio_options := get_node("SettingsPopup/VBoxContainer/AudioOptions")
	var current_lang := str(audio_options.get("selected_language"))
	var languages: Dictionary = audio_options.get("languages")
	var is_rtl := false
	if languages.has(current_lang):
		var locale := str(languages[current_lang]).to_lower()
		is_rtl = locale == "arabic" or locale == "hebrew"
	var content := _instructions_popup.get_node("VBoxContainer/ScrollContainer/MarginContainer/ContentContainer")
	var alignment := HORIZONTAL_ALIGNMENT_RIGHT if is_rtl else HORIZONTAL_ALIGNMENT_LEFT
	for child in content.get_children():
		if child is Label or child is RichTextLabel:
			child.text_direction = Control.TEXT_DIRECTION_AUTO
			child.horizontal_alignment = alignment


## The rich-text label named [param node_name], upgrading a plain Label so it can show button images.
static func _rich_control(content: Node, node_name: String) -> RichTextLabel:
	var node := content.get_node_or_null(node_name)
	if node is RichTextLabel:
		return node
	if node is Label:
		return InputGlyphText.upgrade(node)
	return null


func _on_quit_button_pressed() -> void:
	close_all_popups()
	_quit_background.visible = true
	_quit_popup.visible = true
	move_child(_quit_popup, get_child_count() - 1)
	move_child(_quit_background, get_child_count() - 2)
	var no := _quit_popup.get_node_or_null("VBoxContainer/ButtonContainer/NoButton")
	if no != null:
		no.call_deferred("grab_focus")


func _on_yes_pressed() -> void:
	get_tree().quit()


func _on_no_pressed() -> void:
	_quit_popup.visible = false
	_quit_background.visible = false
	restore_main_menu_focus()


func _on_close_instructions_pressed() -> void:
	_instructions_popup.visible = false
	restore_main_menu_focus()


## Settings Apply: applies, re-translates, returns focus.
func _on_apply_settings_pressed() -> void:
	if _settings_manager != null:
		_settings_manager.apply_settings()
	update_localization()
	restore_main_menu_focus()


## Re-translates every label after a language, device or binding change.
func update_localization() -> void:
	if _settings_manager != null:
		_settings_manager.update_localized_texts(self)
	update_localized_title()
	if _instructions_popup != null and _input_manager != null:
		_update_instructions_ui()
	var global := get_node_or_null("/root/Global")
	if _nav_prompt_label != null and global != null and global.has_method("get_nav_prompt_rich"):
		_set_nav_prompt(_nav_prompt_label, global)


func _on_close_settings_pressed() -> void:
	if _settings_manager != null:
		_settings_manager.close_settings()
	restore_main_menu_focus()


func _on_confirm_yes_pressed() -> void:
	if _session_ui != null:
		_session_ui.confirm_action()


func _on_confirm_no_pressed() -> void:
	if _session_ui != null:
		_session_ui.cancel_action()


func _on_new_game_confirm_pressed() -> void:
	if _session_ui != null:
		_session_ui.confirm_new_game()


func _on_new_game_cancel_pressed() -> void:
	if _session_ui != null:
		_session_ui.cancel_new_game()
	restore_main_menu_focus()


func _on_continue_back_pressed() -> void:
	if _session_ui != null:
		_session_ui.close_all()
	restore_main_menu_focus()


## Hook for a derived menu to retranslate its title art; the base menu has none.
func update_localized_title() -> void:
	pass


## Feeds the prompt service, the input manager's rebind capture, and closes popups on ui_cancel.
func _input(event: InputEvent) -> void:
	var prompts := get_node_or_null("/root/InputPromptService")
	if prompts != null:
		MenuSettingsManager._call(prompts, "observe_input", [event])
	_input_manager.handle_input(event)
	if event.is_action_pressed("ui_cancel"):
		close_all_popups()
		get_viewport().set_input_as_handled()


## Hides the mouse while a controller is in use.
func _apply_custom_cursor() -> void:
	var prompts := get_node_or_null("/root/InputPromptService")
	var using_controller: Variant = null
	if prompts != null:
		using_controller = prompts.get("using_controller")
		if using_controller == null:
			using_controller = prompts.get("using_controller")
	Input.mouse_mode = Input.MOUSE_MODE_HIDDEN if using_controller == true else Input.MOUSE_MODE_VISIBLE


## Adds the bottom navigation-prompt footer (arrow/accept/cancel hints).
func _setup_nav_prompt_footer() -> void:
	var footer := MarginContainer.new()
	footer.name = "NavPromptFooter"
	footer.custom_minimum_size = Vector2(0, 48)
	footer.set_anchors_preset(Control.PRESET_BOTTOM_WIDE)
	footer.add_theme_constant_override("margin_bottom", 16)
	var label := InputGlyphText.create_label(16, Color(0, 0.94, 1, 0.85), load("res://assets/fonts/Orbitron-VariableFont.ttf") as Font)
	label.name = "NavPromptLabel"
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_nav_prompt_label = label
	footer.add_child(label)
	add_child(footer)
	var global := get_node_or_null("/root/Global")
	if global != null and global.has_method("get_nav_prompt_rich"):
		_set_nav_prompt(label, global)


## Writes the nav prompt text and its plain-text fallback.
static func _set_nav_prompt(label: RichTextLabel, global: Node) -> void:
	label.set_meta(InputGlyphText.PLAIN_META, str(global.call("get_nav_prompt")))
	label.text = str(global.call("get_nav_prompt_rich", 22))


## Makes sure a UISoundManager autoload exists (a scene run on its own may lack one).
func _ensure_ui_sound_manager() -> void:
	if get_node_or_null("/root/UISoundManager") == null and not has_node("UISoundManager"):
		push_warning("MainMenu: the UISoundManager autoload is missing; menu sounds are off.")


func _exit_tree() -> void:
	var sessions := _sessions()
	if sessions != null:
		var signal_name := "account_loaded" if sessions.has_signal("account_loaded") else "AccountLoaded"
		if sessions.is_connected(signal_name, _on_account_loaded):
			sessions.disconnect(signal_name, _on_account_loaded)
	var global := get_node_or_null("/root/Global")
	if global != null:
		global.call("stop_menu_music")
