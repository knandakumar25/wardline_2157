class_name MenuSettingsManager
extends Node
## The main menu's settings popup logic and the neon styling shared by every menu popup: language and
## display-mode drop-downs, master volume, Apply/Close, re-translation of every menu label, and the
## cyberpunk panel/button/slider looks. Port of MenuSettingsManager.cs. The drop-downs, buttons and
## menu root are duck-typed (snake_case or PascalCase) because the scenes still carry C# scripts
## until the final switch.

const CYAN := Color(0, 0.94, 1, 0.85)
const PINK := Color(1, 0, 0.5, 1)
const ORBITRON := "res://assets/fonts/Orbitron-VariableFont.ttf"
const RAJDHANI := "res://assets/fonts/Rajdhani-Bold.ttf"
const AUDIO := "VBoxContainer/AudioOptions"

var _settings_popup: Panel
var _language_dropdown: Control
var _display_dropdown: Control
var _pending_selected_language := ""
var _pending_selected_display_mode := ""


## Stores the popup and its two drop-downs.
func initialize(settings_popup: Panel, language_dropdown: Control, display_dropdown: Control) -> void:
	_settings_popup = settings_popup
	_language_dropdown = language_dropdown
	_display_dropdown = display_dropdown


## Calls [param snake] on a node when it has that method; returns null when it does not (or the node is null).
static func _call(target: Object, snake: String, args: Array = []) -> Variant:
	if target == null:
		return null
	if target.has_method(snake):
		return target.callv(snake, args)
	return null


## Connects the drop-down's item_selected / ItemSelected signal to [param handler] exactly once.
static func _connect_selected(dropdown: Object, handler: Callable) -> void:
	var signal_name := "item_selected" if dropdown.has_signal("item_selected") else "ItemSelected"
	if not dropdown.is_connected(signal_name, handler):
		dropdown.connect(signal_name, handler)


## The Global autoload's current display mode, "Windowed Fullscreen" when unknown.
func _current_display_mode() -> String:
	var global := get_node_or_null("/root/Global")
	if global != null and global.get("current_display_mode") != null:
		return str(global.get("current_display_mode"))
	return "Windowed Fullscreen"


## Opens the popup with the saved language and display mode selected, on top, focusing Apply.
func open_settings() -> void:
	if _settings_popup == null:
		return
	var audio_options := _settings_popup.get_node(AUDIO)
	_pending_selected_language = str(audio_options.get("selected_language"))
	if _language_dropdown != null and not _pending_selected_language.is_empty():
		_call(_language_dropdown, "select_item_by_text", [_pending_selected_language])
	if _display_dropdown != null:
		_pending_selected_display_mode = _current_display_mode()
		_call(_display_dropdown, "select_item_by_text", [tr(_pending_selected_display_mode)])
	_settings_popup.visible = true
	var parent := _settings_popup.get_parent()
	if parent != null:
		parent.move_child(_settings_popup, parent.get_child_count() - 1)
	var apply_btn := _settings_popup.get_node_or_null("VBoxContainer/ButtonContainer/ApplyButton") as Control
	if apply_btn != null:
		apply_btn.call_deferred("grab_focus")


## Closes the popup without applying and resets the language selection to the saved one.
func close_settings() -> void:
	if _settings_popup == null:
		return
	_call(_language_dropdown, "close_popup")
	_call(_display_dropdown, "close_popup")
	_settings_popup.visible = false
	var current_lang := str(_settings_popup.get_node(AUDIO).get("selected_language"))
	_pending_selected_language = current_lang
	if _language_dropdown != null and not current_lang.is_empty():
		_call(_language_dropdown, "select_item_by_text", [current_lang])


## Applies volume, language and display mode, then closes the popup.
func apply_settings() -> void:
	var slider := _settings_popup.get_node(AUDIO + "/VBoxContainer/MasterSlider") as HSlider
	AudioServer.set_bus_volume_db(0, linear_to_db(slider.value))
	var audio_options := _settings_popup.get_node(AUDIO)
	if not _pending_selected_language.is_empty():
		audio_options.set("selected_language", _pending_selected_language)
		var chosen := str((audio_options.get("languages") as Dictionary).get(_pending_selected_language, ""))
		# Only a change counts as a pick, so pressing Apply for the volume does not pin the language.
		var changed := not chosen.is_empty() and chosen != LocaleCatalog.resolve(TranslationServer.get_locale()).key
		audio_options.call("apply_language_change")
		var saver := get_node_or_null("/root/Global")
		if changed and saver != null:
			saver.call("save_language", chosen)
	if not _pending_selected_display_mode.is_empty():
		var global := get_node_or_null("/root/Global")
		if global != null:
			global.call("apply_display_mode", _pending_selected_display_mode)
	_call(_language_dropdown, "close_popup")
	_call(_display_dropdown, "close_popup")
	_settings_popup.visible = false


## Fills the language drop-down: English first, the rest alphabetical.
func populate_language_buttons() -> void:
	var audio_options := _settings_popup.get_node(AUDIO)
	var languages: Dictionary = audio_options.get("languages")
	var current_lang := str(audio_options.get("selected_language"))
	_call(_language_dropdown, "clear")
	_connect_selected(_language_dropdown, _on_language_dropdown_selected)
	var english_key := ""
	for key: String in languages:
		if str(languages[key]) == "english":
			english_key = key
			break
	if not english_key.is_empty():
		_call(_language_dropdown, "add_item", [english_key])
	var sorted: Array[String] = []
	for key: String in languages:
		if key != english_key:
			sorted.append(key)
	sorted.sort()
	for lang_name in sorted:
		_call(_language_dropdown, "add_item", [lang_name])
	if not current_lang.is_empty():
		_call(_language_dropdown, "select_item_by_text", [current_lang])


func _on_language_dropdown_selected(_index: int, lang_name: String) -> void:
	_pending_selected_language = lang_name


## Fills the display-mode drop-down and selects the current mode.
func populate_display_mode_buttons() -> void:
	if _display_dropdown == null:
		return
	_call(_display_dropdown, "clear")
	_connect_selected(_display_dropdown, _on_display_dropdown_selected)
	for mode in ["Fullscreen", "Windowed Fullscreen", "Windowed"]:
		_call(_display_dropdown, "add_item", [tr(mode)])
	_pending_selected_display_mode = _current_display_mode()
	_call(_display_dropdown, "select_item_by_text", [tr(_pending_selected_display_mode)])


## Maps the chosen (translated) label back to the Global display-mode name.
func _on_display_dropdown_selected(_index: int, mode_name: String) -> void:
	if mode_name == tr("Windowed Fullscreen"):
		_pending_selected_display_mode = "Windowed Fullscreen"
	elif mode_name == tr("Windowed"):
		_pending_selected_display_mode = "Windowed"
	else:
		_pending_selected_display_mode = "Fullscreen"


## Sets [param path]'s text under [param node] when it exists.
static func _set_text(node: Node, path: String, text: String) -> void:
	var target := node.get_node_or_null(path) if node != null else null
	if target != null:
		target.set("text", text)


## Re-translates every menu label after a language change.
func update_localized_texts(root: Control) -> void:
	var button_container := root.get_node_or_null("ButtonContainer")
	if button_container != null:
		for child in button_container.get_children():
			if child.has_method("update_localization"):
				_call(child, "update_localization")
	_set_text(root, "StatusTicker", tr("WARDLINE NET // STATUS: ONLINE // SYSTEM READY"))
	if _settings_popup != null:
		var title_path := "VBoxContainer/Title" if _settings_popup.has_node("VBoxContainer/Title") else "VBoxContainer/TitleLabel"
		_set_text(_settings_popup, title_path, tr("// SYSTEM CALIBRATION //"))
		var vol := _settings_popup.get_node_or_null(AUDIO + "/VBoxContainer/VolumeLabel") as Label
		if vol != null:
			var slider := _settings_popup.get_node_or_null(AUDIO + "/VBoxContainer/MasterSlider") as HSlider
			var pct := roundi(slider.value * 100.0) if slider != null else 100
			vol.text = "%s   [ %d%% ]" % [tr("Volume"), pct]
		_set_text(_settings_popup, AUDIO + "/VBoxContainer/LanguageLabel", tr("Language"))
		_set_text(_settings_popup, "VBoxContainer/ButtonContainer/ApplyButton", tr("Apply"))
		_set_text(_settings_popup, "VBoxContainer/ButtonContainer/CloseButton", tr("Close"))
		_set_text(_settings_popup, "VBoxContainer/ButtonContainer/AccountButton", tr("Account"))
		_set_text(_settings_popup, AUDIO + "/VBoxContainer/ControlsButton", tr("// REBIND CONTROLS"))
		_set_text(_settings_popup, AUDIO + "/VBoxContainer/DisplayLabel", tr("Display Mode"))
	populate_display_mode_buttons()
	var keybindings := root.get_node_or_null("KeybindingsPopup")
	_set_text(keybindings, "VBoxContainer/Title", tr("// CUSTOM CONTROLS REBIND //"))
	_set_text(keybindings, "VBoxContainer/ButtonContainer/ResetDefaultsButton", tr("Reset Defaults"))
	_set_text(keybindings, "VBoxContainer/ButtonContainer/CloseKeybindingsButton", tr("Close"))
	_set_text(root.get_node_or_null("InstructionsPopup"), "VBoxContainer/CloseButton", tr("Close"))
	var records := root.get_node_or_null("ContinuePopup")
	_set_text(records, "VBoxContainer/Title", tr("// OPERATIVE RECORDS MATRIX //"))
	_set_text(records, "VBoxContainer/BackButton", tr("Back"))
	var quit := root.get_node_or_null("QuitPopup")
	_set_text(quit, "VBoxContainer/Label", tr("Are you sure you want to quit?"))
	_set_text(quit, "VBoxContainer/ButtonContainer/YesButton", tr("Yes"))
	_set_text(quit, "VBoxContainer/ButtonContainer/NoButton", tr("No"))
	var global := root.get_node_or_null("/root/Global")
	if global != null and global.has_method("update_prompt_text"):
		global.call("update_prompt_text")
	_call(root, "update_localized_title")


## Rounded cyan-bordered panel look shared by every popup.
static func _panel_style() -> StyleBoxFlat:
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.04, 0.08, 0.18, 0.95)
	style.border_color = Color(0, 0.94, 1, 0.85)
	style.set_border_width_all(2)
	style.content_margin_left = 24
	style.content_margin_right = 24
	style.content_margin_top = 24
	style.content_margin_bottom = 24
	style.set_corner_radius_all(12)
	return style


## Fonts, size and colour for one label (null labels are ignored).
static func _style_label(label: Label, font: Font, size: int, color: Color) -> void:
	if label == null:
		return
	label.add_theme_font_override("font", font)
	label.add_theme_font_size_override("font_size", size)
	label.add_theme_color_override("font_color", color)


## Gives every menu popup the neon panel, fonts and button styles.
func apply_cyberpunk_panel_styles(root: Control) -> void:
	var orbitron := load(ORBITRON) as Font
	var rajdhani := load(RAJDHANI) as Font
	var panel := _panel_style()
	var white := Color(0.9, 0.95, 1, 0.9)
	var records := root.get_node_or_null("ContinuePopup") as Panel
	if records != null:
		records.add_theme_stylebox_override("panel", panel)
		var title := records.get_node_or_null("VBoxContainer/Title") as Label
		if title != null:
			title.text = tr("// OPERATIVE RECORDS MATRIX //")
			_style_label(title, orbitron, 24, Color(0, 0.94, 1, 0.95))
		var back := records.get_node_or_null("VBoxContainer/BackButton") as Button
		if back != null:
			back.text = tr("Back")
			style_cyber_button(back, orbitron, CYAN)
	var confirm := root.get_node_or_null("ConfirmPopup") as Panel
	if confirm != null:
		confirm.add_theme_stylebox_override("panel", panel)
		_style_label(confirm.get_node_or_null("VBoxContainer/ConfirmLabel") as Label, rajdhani, 22, Color(0.95, 0.98, 1, 1))
		var yes := confirm.get_node_or_null("VBoxContainer/ButtonContainer/YesButton") as Button
		var no := confirm.get_node_or_null("VBoxContainer/ButtonContainer/NoButton") as Button
		if yes != null:
			style_cyber_button(yes, orbitron, PINK)
		if no != null:
			style_cyber_button(no, orbitron, CYAN)
	var new_game := root.get_node_or_null("NewGamePopup") as Panel
	if new_game != null:
		new_game.add_theme_stylebox_override("panel", panel)
		_style_label(new_game.get_node_or_null("VBoxContainer/Message") as Label, orbitron, 24, Color(0, 0.94, 1, 0.95))
		var ok := new_game.get_node_or_null("VBoxContainer/ButtonContainer/ConfirmButton") as Button
		var cancel := new_game.get_node_or_null("VBoxContainer/ButtonContainer/CancelButton") as Button
		if ok != null:
			style_cyber_button(ok, orbitron, CYAN)
		if cancel != null:
			style_cyber_button(cancel, orbitron, PINK)
	if _settings_popup != null:
		_settings_popup.add_theme_stylebox_override("panel", panel)
		var title := _settings_popup.get_node_or_null("VBoxContainer/Title") as Label
		if title != null:
			title.text = tr("// SYSTEM CALIBRATION //")
			_style_label(title, orbitron, 24, Color(0, 0.94, 1, 0.95))
		var vol := _settings_popup.get_node_or_null(AUDIO + "/VBoxContainer/VolumeLabel") as Label
		var lang := _settings_popup.get_node_or_null(AUDIO + "/VBoxContainer/LanguageLabel") as Label
		var disp := _settings_popup.get_node_or_null(AUDIO + "/VBoxContainer/DisplayLabel") as Label
		if vol != null:
			vol.text = tr("Volume") + " [ 100% ]"
			_style_label(vol, orbitron, 16, white)
		if lang != null:
			lang.text = tr("Language")
			_style_label(lang, orbitron, 16, white)
		if disp != null:
			disp.text = tr("Display Mode")
			_style_label(disp, orbitron, 16, white)
		var slider := _settings_popup.get_node_or_null(AUDIO + "/VBoxContainer/MasterSlider") as HSlider
		if slider != null:
			_style_cyber_slider(slider)
		var controls := _settings_popup.get_node_or_null(AUDIO + "/VBoxContainer/ControlsButton") as Button
		if controls != null:
			controls.text = tr("// REBIND CONTROLS")
			style_cyber_button(controls, orbitron, CYAN)
		var apply := _settings_popup.get_node_or_null("VBoxContainer/ButtonContainer/ApplyButton") as Button
		var close := _settings_popup.get_node_or_null("VBoxContainer/ButtonContainer/CloseButton") as Button
		if apply != null:
			style_cyber_button(apply, orbitron, CYAN)
		if close != null:
			style_cyber_button(close, orbitron, PINK)
	var keybindings := root.get_node_or_null("KeybindingsPopup") as Panel
	if keybindings != null:
		keybindings.add_theme_stylebox_override("panel", panel)
		var key_title := keybindings.get_node_or_null("VBoxContainer/Title") as Label
		if key_title != null:
			key_title.text = tr("// CUSTOM CONTROLS REBIND //")
			_style_label(key_title, orbitron, 24, Color(0, 0.94, 1, 0.95))


## Gives a button the neon look: dark fill, [param border_color] border, pink hover.
func style_cyber_button(btn: Button, font: Font, border_color: Color) -> void:
	btn.add_theme_font_override("font", font)
	btn.add_theme_font_size_override("font_size", 18)
	var normal := StyleBoxFlat.new()
	normal.bg_color = Color(0.06, 0.10, 0.22, 0.90)
	normal.border_color = border_color
	normal.set_border_width_all(2)
	normal.set_corner_radius_all(8)
	var hover := StyleBoxFlat.new()
	hover.bg_color = Color(0.12, 0.18, 0.38, 0.98)
	hover.border_color = Color(1, 0, 0.5, 1)
	hover.set_border_width_all(2)
	hover.set_corner_radius_all(8)
	btn.add_theme_stylebox_override("normal", normal)
	btn.add_theme_stylebox_override("hover", hover)
	btn.add_theme_stylebox_override("pressed", hover)
	btn.add_theme_color_override("font_color", Color(0.95, 0.98, 1, 1))


## Cyan track, pink-edged fill and a diamond grabber for the volume slider.
func _style_cyber_slider(slider: HSlider) -> void:
	var track := StyleBoxFlat.new()
	track.bg_color = Color(0.04, 0.08, 0.18, 0.95)
	track.border_color = Color(0, 0.94, 1, 0.65)
	track.set_border_width_all(2)
	track.content_margin_top = 6
	track.content_margin_bottom = 6
	track.set_corner_radius_all(4)
	var fill := StyleBoxFlat.new()
	fill.bg_color = Color(0, 0.85, 1, 0.90)
	fill.border_color = Color(1, 0, 0.5, 1)
	fill.set_border_width_all(1)
	fill.content_margin_top = 6
	fill.content_margin_bottom = 6
	fill.set_corner_radius_all(4)
	slider.add_theme_stylebox_override("slider", track)
	slider.add_theme_stylebox_override("grabber_area", fill)
	slider.add_theme_stylebox_override("grabber_area_highlight", fill)
	var grabber := _create_cyber_grabber_texture()
	slider.add_theme_icon_override("grabber", grabber)
	slider.add_theme_icon_override("grabber_highlight", grabber)


## Draws the 20x28 diamond slider grabber: cyan outline, dark body, pink centre.
static func _create_cyber_grabber_texture() -> Texture2D:
	var w := 20
	var h := 28
	var img := Image.create_empty(w, h, false, Image.FORMAT_RGBA8)
	img.fill(Color(0, 0, 0, 0))
	var cyan := Color(0, 0.94, 1, 1)
	var pink := Color(1, 0, 0.5, 1)
	var bg := Color(0.04, 0.08, 0.22, 1)
	for y in h:
		for x in w:
			var dx := absi(x - w / 2)
			var dy := absi(y - h / 2)
			if dx + dy / 2 <= w / 2 - 1:
				if dx + dy / 2 == w / 2 - 1 or x == 0 or x == w - 1 or y == 0 or y == h - 1:
					img.set_pixel(x, y, cyan)
				elif dx <= 1 and dy <= 3:
					img.set_pixel(x, y, pink)
				else:
					img.set_pixel(x, y, bg)
	return ImageTexture.create_from_image(img)
