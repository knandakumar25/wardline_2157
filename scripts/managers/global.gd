extends Node

# ─── Global Game State ──────────────────────────────────────────────────────────
# These variables track overarching game progress across different scenes.

var reached_finish = false
var selected_character = "Cyber Shogun"  # Default character
var unlocked_levels = 1  # Highest mission reached (set from the save on Continue, raised by unlock_next_level)
var current_display_mode: String = "Windowed Fullscreen"
## The language the game was started in: the operating system's, or Godot's --language option.
var system_locale: String = "en"

# Settings and keybindings are stored on the signed-in account through SessionManager (2026-11-18).

# Global menu music player reference.
var menu_music_player: AudioStreamPlayer = null

# ─── Lifecycle ──────────────────────────────────────────────────────────────────
func _ready() -> void:
	# Read before anything changes it: at start-up this is the OS language (or --language).
	system_locale = TranslationServer.get_locale()
	# Global is registered before SessionManager; defer until all autoloads exist, then reload
	# whenever an account signs in (its settings live on the account) or out (back to defaults).
	call_deferred("_connect_account_settings")
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE

	if DisplayServer.get_name() != "headless":
		apply_display_mode(current_display_mode)
		# Prevent the OS from putting the device to sleep during gameplay.
		DisplayServer.screen_set_keep_on(true)
		print("Global: Screen keep-awake enabled (prevents device sleep)")

	_register_all_translations()

	# Use ISO locale for Godot text direction/shaping; LocaleCatalog maps legacy column names.
	# Unsupported languages resolve to English. A language picked in Settings replaces this once the
	# local save has loaded.
	TranslationServer.set_locale(LocaleCatalog.resolve(system_locale).iso)
	print("Global: Locale set to '", TranslationServer.get_locale(), "' (system: '", system_locale, "')")

	# Configure Cairo & NotoSans as universal fallbacks for sci-fi fonts (Orbitron / Rajdhani)
	# to ensure correct rendering of Arabic, Hebrew, and CJK characters.
	update_font_for_locale(TranslationServer.get_locale())

	# Connect Joypad detection signals for gamepad hardware (Logitech F310, Xbox, DualShock).
	Input.joy_connection_changed.connect(_on_joy_connection_changed)
	_check_initial_gamepads()
	InputPromptService.prompts_changed.connect(_on_prompts_changed)
	_setup_prompt_banner()

# ─── Localization & Fonts ──────────────────────────────────────────────────────
# Registers all .translation files found in the translations directory.
func _register_all_translations() -> void:
	var translations_dir = "res://assets/translations/"
	var dir = DirAccess.open(translations_dir)
	if dir != null:
		dir.list_dir_begin()
		var file_name = dir.get_next()
		while file_name != "":
			if not dir.current_is_dir() and file_name.ends_with(".translation"):
				var full_path = translations_dir + file_name
				if ResourceLoader.exists(full_path):
					var trans = load(full_path)
					if trans is Translation:
						LocaleService.register_source_aliases(trans)
						TranslationServer.add_translation(trans)
						var raw = trans.locale
						var iso = LocaleService.iso(raw)
						if iso != raw:
							# Duplicate translation to register it under the ISO code as well.
							var iso_trans = trans.duplicate()
							iso_trans.locale = iso
							TranslationServer.add_translation(iso_trans)
						print("Global: Registered translation for locale: '", raw, "' (ISO: '", iso, "')")
			file_name = dir.get_next()
		dir.list_dir_end()

# Checks for connected gamepads on startup.
func _check_initial_gamepads() -> void:
	var joypads = Input.get_connected_joypads()
	if not joypads.is_empty():
		var device = joypads[0]
		var joy_name = Input.get_joy_name(device)
		print("Global: Detected connected gamepad: Device ", device, " - ", joy_name)

# ─── Input Device Management ──────────────────────────────────────────────────
signal input_device_changed(is_gamepad: bool)

var is_gamepad_mode: bool = false
# A RichTextLabel (button images for controller prompts); tests may substitute a plain Label.
var _prompt_label: Control = null

const GoStyleBoxCutScript = preload("res://addons/gohud/widgets/go_stylebox_cut.gd")

# Creates a persistent GoHUD sci-fi tactical telemetry bar at the top of the screen
# informing the player of the active control scheme (Keyboard vs Gamepad).
func _setup_prompt_banner() -> void:
	if DisplayServer.get_name() == "headless":
		return
	var canvas = CanvasLayer.new()
	canvas.layer = 90

	var root_ctrl = Control.new()
	root_ctrl.mouse_filter = Control.MOUSE_FILTER_IGNORE
	root_ctrl.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	canvas.add_child(root_ctrl)

	var margin = MarginContainer.new()
	margin.mouse_filter = Control.MOUSE_FILTER_IGNORE
	margin.set_anchors_and_offsets_preset(Control.PRESET_TOP_WIDE)
	margin.add_theme_constant_override("margin_top", 10)
	margin.add_theme_constant_override("margin_left", 28)
	margin.add_theme_constant_override("margin_right", 28)
	root_ctrl.add_child(margin)

	var center_row = HBoxContainer.new()
	center_row.mouse_filter = Control.MOUSE_FILTER_IGNORE
	center_row.alignment = BoxContainer.ALIGNMENT_CENTER
	margin.add_child(center_row)

	var panel = PanelContainer.new()
	panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	panel.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	var style = GoStyleBoxCutScript.new()
	style.bg_color = Color(0.02, 0.055, 0.12, 0.88)
	style.border_color = Color(0.0, 0.78, 0.96, 0.72)
	style.border_width = 1.5
	style.cut = 10.0
	style.cut_corners = GoStyleBoxCutScript.DIAGONAL
	style.edge_color = Color(0.0, 0.95, 1.0, 0.95)
	style.edge_width = 2.5
	style.edge_side = SIDE_TOP
	style.glow_color = Color(0.0, 0.88, 1.0, 0.22)
	style.glow_size = 5.0
	style.content_margin_top = 7.0
	style.content_margin_bottom = 7.0
	style.content_margin_left = 18.0
	style.content_margin_right = 18.0
	panel.add_theme_stylebox_override("panel", style)

	var inner_hbox = HBoxContainer.new()
	inner_hbox.mouse_filter = Control.MOUSE_FILTER_IGNORE
	inner_hbox.add_theme_constant_override("separation", 14)
	panel.add_child(inner_hbox)

	var orbitron_font = load("res://assets/fonts/Orbitron-VariableFont.ttf")

	var sys_tag = Label.new()
	sys_tag.text = "◆ AXIOM-OS v4.7"
	if orbitron_font != null:
		sys_tag.add_theme_font_override("font", orbitron_font)
	sys_tag.add_theme_font_size_override("font_size", 12)
	sys_tag.add_theme_color_override("font_color", Color(1.0, 0.15, 0.58, 0.92))
	inner_hbox.add_child(sys_tag)

	var rich := RichTextLabel.new()
	rich.bbcode_enabled = true
	rich.fit_content = true
	rich.scroll_active = false
	rich.mouse_filter = Control.MOUSE_FILTER_IGNORE
	# Button images are 128 px shrunk to text height; mipmaps keep them smooth.
	rich.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	rich.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	rich.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	rich.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	rich.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	if orbitron_font != null:
		rich.add_theme_font_override("normal_font", orbitron_font)
	rich.add_theme_font_size_override("normal_font_size", 13)
	rich.add_theme_color_override("default_color", Color(0.0, 0.95, 1.0, 0.95))
	_prompt_label = rich
	inner_hbox.add_child(_prompt_label)

	center_row.add_child(panel)
	add_child(canvas)
	_update_prompt_text()

# Updates the control prompt text based on the active input device.
func update_prompt_text() -> void:
	if not is_instance_valid(_prompt_label):
		return
	if _prompt_label is RichTextLabel:
		# BBCode with controller button images, 18 px tall to sit with the 13 px text.
		_prompt_label.text = InputPromptService.get_rich_context_text(18)
	elif _prompt_label is Label:
		_prompt_label.text = InputPromptService.get_context_text()

func _on_prompts_changed() -> void:
	var current: bool = InputPromptService.is_gamepad
	is_gamepad_mode = current
	update_prompt_text()
	# Legacy consumers also need a refresh for bindings, family, context and language.
	input_device_changed.emit(is_gamepad_mode)

func _update_prompt_text() -> void:
	update_prompt_text()

func _on_joy_connection_changed(device: int, connected: bool) -> void:
	if connected:
		var joy_name = Input.get_joy_name(device)
		print("Global: Gamepad connected: Device ", device, " - ", joy_name)
		show_gamepad_toast("🎮 GAMEPAD CONNECTED: " + joy_name)
	else:
		print("Global: Gamepad disconnected: Device ", device)
		show_gamepad_toast("⚠️ GAMEPAD DISCONNECTED")

# Compatibility prompt methods use the shared binding formatter.
func get_nav_prompt() -> String:
	return tr("Navigate") + ": [ " + InputPromptService.get_binding("ui_up") + " / " + InputPromptService.get_binding("ui_down") + " ]   |   " + tr("Select") + ": [ " + InputPromptService.get_binding("ui_accept") + " ]   |   " + tr("Back") + ": [ " + InputPromptService.get_binding("ui_cancel") + " ]"

func get_home_prompt() -> String:
	return tr("Select") + ": [ " + InputPromptService.get_binding("home_start") + " ]"

## BBCode versions for rich labels: controller bindings become button images `height` px tall.
func get_nav_prompt_rich(height: int) -> String:
	return _rich_text(tr("Navigate")) + ": [lb] " + InputPromptService.get_rich_binding("ui_up", height) + " / " + InputPromptService.get_rich_binding("ui_down", height) + " [rb]   |   " + _rich_text(tr("Select")) + ": [lb] " + InputPromptService.get_rich_binding("ui_accept", height) + " [rb]   |   " + _rich_text(tr("Back")) + ": [lb] " + InputPromptService.get_rich_binding("ui_cancel", height) + " [rb]"

func get_home_prompt_rich(height: int) -> String:
	return _rich_text(tr("Select")) + ": [lb] " + InputPromptService.get_rich_binding("home_start", height) + " [rb]"

## Escapes translated text for BBCode so brackets are shown, not read as tags.
func _rich_text(text: String) -> String:
	var out := ""
	for c in text:
		out += "[lb]" if c == "[" else ("[rb]" if c == "]" else c)
	return out

func get_story_prompt() -> String:
	return tr("Advance") + ": [ " + InputPromptService.get_binding("story_advance") + " ]   |   " + tr("Skip") + ": [ " + InputPromptService.get_binding("story_skip") + " ]"

# Displays a temporary, animated notification toast when a gamepad is connected/disconnected.
func show_gamepad_toast(message: String) -> void:
	if DisplayServer.get_name() == "headless":
		return
	var root = get_tree().root
	if root == null: return

	var canvas = CanvasLayer.new()
	canvas.layer = 100

	var margin = MarginContainer.new()
	margin.anchors_preset = Control.PRESET_TOP_WIDE
	margin.add_theme_constant_override("margin_top", 20)
	margin.add_theme_constant_override("margin_left", 300)
	margin.add_theme_constant_override("margin_right", 300)

	var panel = PanelContainer.new()
	var style = StyleBoxFlat.new()
	style.bg_color = Color(0.05, 0.15, 0.25, 0.95)
	style.border_color = Color(0.0, 0.9, 1.0, 0.9) # Cyber cyan border
	style.set_border_width_all(2)
	style.set_corner_radius_all(6)
	style.content_margin_top = 8
	style.content_margin_bottom = 8
	style.content_margin_left = 16
	style.content_margin_right = 16
	panel.add_theme_stylebox_override("panel", style)

	var label = Label.new()
	label.text = message
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	label.add_theme_color_override("font_color", Color(0.0, 1.0, 0.8)) # Bright cyber green/cyan
	label.add_theme_font_size_override("font_size", 20)

	panel.add_child(label)
	margin.add_child(panel)
	canvas.add_child(margin)
	root.add_child(canvas)

	# Animate fade in and fade out using a Tween.
	var tween = canvas.create_tween()
	tween.tween_property(margin, "modulate:a", 1.0, 0.3).from(0.0)
	tween.tween_interval(2.5)
	tween.tween_property(margin, "modulate:a", 0.0, 0.5)
	tween.tween_callback(canvas.queue_free)

# ─── System Settings & Rendering ────────────────────────────────────────────────
## Configures explicit script fonts and shared sci-fi font fallbacks after a locale change.
func update_font_for_locale(locale_code: String) -> void:
	var loc: String = LocaleService.canonical(locale_code)
	var is_arabic: bool = loc == "arabic"
	var cairo_font = load("res://assets/fonts/Cairo.ttf")
	var arabic_font = load("res://assets/fonts/NotoSansArabic.ttf")
	var noto_font = load(LocaleService.font_path(loc))

	var fallbacks_list: Array[Font] = []
	if noto_font != null: fallbacks_list.append(noto_font)
	if arabic_font != null and arabic_font != noto_font: fallbacks_list.append(arabic_font)

	if is_arabic and cairo_font != null:
		ThemeDB.fallback_font = cairo_font
		print("Global: Set ThemeDB.fallback_font to Cairo.ttf for Arabic")
	elif noto_font != null:
		ThemeDB.fallback_font = noto_font
		print("Global: Locale font: ", LocaleService.font_path(loc))

	# Patch custom theme resource cyber_shogun.tres so Buttons and Labels in CharacterSelection switch fonts for Arabic.
	if ResourceLoader.exists("res://assets/themes/cyber_shogun.tres"):
		var cyber_theme = load("res://assets/themes/cyber_shogun.tres")
		if cyber_theme != null and cyber_theme is Theme:
			if is_arabic and cairo_font != null:
				cyber_theme.default_font = cairo_font
				cyber_theme.set_font("font", "Label", cairo_font)
				cyber_theme.set_font("font", "Button", cairo_font)
				cyber_theme.set_font("font", "LineEdit", cairo_font)
				print("Global: Updated cyber_shogun.tres theme fonts to Cairo.ttf for Arabic")
			else:
				var raj_med = load("res://assets/fonts/Rajdhani-Medium.ttf")
				var raj_bold = load("res://assets/fonts/Rajdhani-Bold.ttf")
				if raj_med != null: cyber_theme.default_font = raj_med
				if raj_med != null: cyber_theme.set_font("font", "Label", raj_med)
				if raj_bold != null: cyber_theme.set_font("font", "Button", raj_bold)

	if fallbacks_list.size() > 0:
		var fonts_to_patch = [
			"res://assets/fonts/Orbitron-VariableFont.ttf",
			"res://assets/fonts/Rajdhani-Bold.ttf",
			"res://assets/fonts/Rajdhani-Medium.ttf",
			"res://assets/fonts/Rajdhani-Regular.ttf"
		]
		for font_path in fonts_to_patch:
			if ResourceLoader.exists(font_path):
				var f = load(font_path)
				if f != null and f is FontFile:
					f.fallbacks = fallbacks_list
		print("Global: Configured explicit script fallbacks for sci-fi fonts")


func apply_display_mode(mode_name: String) -> void:
	current_display_mode = mode_name
	save_user_settings()
	match mode_name:
		"Windowed Fullscreen":
			DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED)
			DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_MAXIMIZED)
		"Windowed":
			DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED)
			DisplayServer.window_set_size(Vector2i(1280, 720))
			var screen_size = DisplayServer.screen_get_size()
			var window_size = Vector2i(1280, 720)
			DisplayServer.window_set_position(Vector2i((screen_size.x - window_size.x) / 2, (screen_size.y - window_size.y) / 2))
		_: # "Fullscreen" (Default)
			DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_FULLSCREEN)

# ─── Persistence & Input Customization ──────────────────────────────────────────
## Follows account sign-in so the account's settings apply as soon as they load.
func _connect_account_settings() -> void:
	var sessions := get_node_or_null("/root/SessionManager")
	if sessions != null and not sessions.is_connected("account_loaded", _on_account_loaded):
		sessions.connect("account_loaded", _on_account_loaded)
	load_saved_settings()

## Applies the loaded account's settings, or the defaults after sign-out.
func _on_account_loaded(_signed_in: bool) -> void:
	load_saved_settings()

## Restores display/input preferences from the signed-in account (defaults before sign-in).
func load_saved_settings() -> void:
	load_custom_keybindings()
	var data: Dictionary = get_node("/root/SessionManager").read_state("user_settings")
	if data.get("display_mode") is String:
		current_display_mode = data["display_mode"]
		if DisplayServer.get_name() != "headless":
			apply_display_mode(current_display_mode)
	# Headless runs (tests, tools) keep their start-up language whatever the player has picked.
	if DisplayServer.get_name() != "headless":
		apply_saved_language(data)

## Applies the language picked in Settings, or the system's when none was picked.
func apply_saved_language(data: Dictionary) -> void:
	var picked: Variant = data.get("language")
	var wanted := LocaleCatalog.resolve(picked if picked is String else system_locale)
	if LocaleCatalog.resolve(TranslationServer.get_locale()) != wanted:
		LocaleService.apply_locale(wanted.key)

## Remembers a language picked in Settings, keeping the other saved settings.
func save_language(key: String) -> void:
	_save_user_setting("language", key)

## Saves the selected display mode to the signed-in account (not saved before sign-in).
func save_user_settings() -> void:
	_save_user_setting("display_mode", current_display_mode)

## Writes one entry of the saved settings, leaving the others as they are.
func _save_user_setting(key: String, value: String) -> void:
	var sessions := get_node("/root/SessionManager")
	var data: Dictionary = sessions.read_state("user_settings")
	data[key] = value
	if not sessions.write_state("user_settings", data):
		push_warning("Settings were not saved: the local save is not loaded yet.")

## Restores supported keyboard mappings from the account document.
func load_custom_keybindings() -> void:
	InputPromptService.apply_keyboard_bindings(get_node("/root/SessionManager").read_state("user_keybindings"))

## Commits keyboard bindings without altering controller bindings or creating a local save.
func save_custom_keybindings() -> void:
	if not get_node("/root/SessionManager").write_state("user_keybindings", InputPromptService.capture_keyboard_bindings()):
		push_warning("Keybindings were not saved: sign in to keep them on your account.")
	InputPromptService.notify_bindings_changed()

func load_mp3_stream(res_path: String) -> AudioStream:
	if ResourceLoader.exists(res_path):
		var res = load(res_path)
		if res != null:
			if res is AudioStreamMP3:
				res.loop = true
			return res
	var global_path = ProjectSettings.globalize_path(res_path)
	if FileAccess.file_exists(global_path):
		var file = FileAccess.open(global_path, FileAccess.READ)
		if file != null:
			var buffer = file.get_buffer(file.get_length())
			file.close()
			if not buffer.is_empty():
				var mp3 = AudioStreamMP3.new()
				mp3.data = buffer
				mp3.loop = true
				return mp3
	return null

func play_audio_track(_res_path: String) -> void:
	pass

## Plays one Wardline score cue (for example "menu" or "exploration") on the Music bus, looping, at its
## measured gain from assets/audio/music_gain.json. Asking for the cue that is already playing does nothing,
## so the music carries on between related screens. A missing file is silent and logged once by Godot's loader.
func play_score(cue: String) -> void:
	var path := "res://assets/music/wardline/%s.ogg" % cue
	if menu_music_player != null and menu_music_player.playing and menu_music_player.stream != null \
			and menu_music_player.stream.resource_path == path:
		return
	if not ResourceLoader.exists(path):
		push_warning("Global.play_score: no score file for cue '%s'" % cue)
		return
	if menu_music_player == null:
		menu_music_player = AudioStreamPlayer.new()
		menu_music_player.name = "ScorePlayer"
		menu_music_player.bus = "Music"
		# Keep playing under screens that pause the tree (scorecard, act cards).
		menu_music_player.process_mode = Node.PROCESS_MODE_ALWAYS
		add_child(menu_music_player)
	menu_music_player.stream = load(path)
	register_score_player(menu_music_player, _score_gain_db(path))
	menu_music_player.play()

## Switches from a mission's own score to the "results" bed: stops every registered mission player, then plays
## "results" 8 dB lower for [param fanfare_seconds] (the scorecard fanfare) before it returns to its normal level.
func play_results_score(fanfare_seconds: float) -> void:
	for player in _score_players.keys():
		if is_instance_valid(player) and player != menu_music_player:
			(player as AudioStreamPlayer).stop()
	play_score("results")
	set_score_duck("fanfare", -8.0)
	get_tree().create_timer(maxf(fanfare_seconds, 0.1), true).timeout.connect(clear_score_duck.bind("fanfare"))

## Cinematic bed for a campaign act (1 to 3), used under spoken scenes. Out-of-range acts are clamped.
func play_cinematic_score(act: int) -> void:
	play_score("cinematic-act-%d" % clampi(act, 1, 3))

## Score players whose level the duck table adjusts: player -> its own base gain in dB. Mission players register
## themselves (CodeLevel); the menu/exploration player registers in play_score.
var _score_players: Dictionary = {}
## Active ducks by source name (for example "pause" -9, "voice" -7, "fanfare" -8), in dB. They add together.
var _score_ducks: Dictionary = {}

## Registers a music player at its base gain and applies any ducks already active.
func register_score_player(player: AudioStreamPlayer, base_db: float) -> void:
	_score_players[player] = base_db
	_apply_score_ducks()

## Lowers every registered score player by [param db] (a negative number) until [method clear_score_duck] is
## called with the same [param source]. Several sources add together; setting a source again replaces it.
func set_score_duck(source: String, db: float) -> void:
	_score_ducks[source] = db
	_apply_score_ducks()

## Removes one duck source; the score returns to its normal level once no source is left.
func clear_score_duck(source: String) -> void:
	if _score_ducks.erase(source):
		_apply_score_ducks()

## Sets each live registered player to its base gain plus the sum of all active ducks, dropping freed players.
func _apply_score_ducks() -> void:
	var total := 0.0
	for v in _score_ducks.values():
		total += float(v)
	for player in _score_players.keys():
		if not is_instance_valid(player):
			_score_players.erase(player)
		else:
			(player as AudioStreamPlayer).volume_db = float(_score_players[player]) + total

## Looks up a score file's playback gain in dB; 0 when the table or the entry is missing.
func _score_gain_db(path: String) -> float:
	var text := FileAccess.get_file_as_string("res://assets/audio/music_gain.json")
	var table = JSON.parse_string(text)
	if table is Dictionary and table.has("files") and table["files"].has(path):
		return float(table["files"][path].get("gain_db", 0.0))
	return 0.0

## Home screen music: the same "menu" cue as the title and main menu.
func play_home_music() -> void:
	play_score("menu")

## Title, main menu, roster and mission-selection music.
func play_menu_music() -> void:
	play_score("menu")

## Stops whatever score cue this node is playing (menus leaving, or a mission taking over with its own player).
func stop_menu_music() -> void:
	if menu_music_player != null:
		menu_music_player.stop()

# ─── Level Progression ──────────────────────────────────────────────────────────
## Advances runtime level selection through the complete catalog without lowering replay progress or exposing Mission 13.
func unlock_next_level(current_level: int) -> void:
	var final_mission: int = LevelCatalog.count()
	if current_level >= unlocked_levels and current_level < final_mission:
		unlocked_levels = current_level + 1
	elif current_level == final_mission:
		print("Global: Campaign Complete! All sectors liberated.")

## Lets a scene with contextual gameplay instructions temporarily hide the generic menu prompt.
## The scene restores visibility on exit so other menus retain their existing guidance.
func set_control_prompt_visible(visible: bool) -> void:
	if is_instance_valid(_prompt_label):
		var canvas := _prompt_label.get_parent()
		while canvas != null and not canvas is CanvasLayer:
			canvas = canvas.get_parent()
		if canvas is CanvasLayer:
			canvas.visible = visible
