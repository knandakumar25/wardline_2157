extends Control
## The "press any key" home screen shown before the main menu: title logo, pulsing prompt, version
## line and fade transitions. Autoload calls go through [method CyberShogun._call_either] because the
## autoloads are still C# until the final switch.

var _title_logo: TextureRect
## Upgraded from the scene's Label so a controller prompt can show its button image.
var _prompt_label: RichTextLabel
var _version_label: Label
var _fade_overlay: ColorRect
var _is_transitioning := false
var _pulse_timer := 0.0


## Starts the home music, loads the title art, wires the prompt and fades in from black.
func _ready() -> void:
	var global_node := get_node_or_null("/root/Global")
	if global_node != null:
		global_node.call("play_home_music")
	_title_logo = get_node_or_null("CenterContainer/VBoxContainer/TitleLogo")
	var prompt := get_node_or_null("CenterContainer/VBoxContainer/PromptLabel") as Label
	_prompt_label = null if prompt == null else InputGlyphText.upgrade(prompt)
	_version_label = get_node_or_null("BottomMarginContainer/VersionLabel")
	_fade_overlay = get_node_or_null("FadeOverlay")
	var rajdhani := load("res://assets/fonts/Rajdhani-Bold.ttf") as Font
	if _title_logo != null:
		var path := TitleLogo.get_localized_title_2d_path()
		# The title art can be missing until regenerated; the logo slot then stays empty.
		var tex := OptionalArt.texture(path)
		if tex != null:
			_title_logo.texture = tex
		elif FileAccess.file_exists(path):
			var img := Image.load_from_file(ProjectSettings.globalize_path(path))
			if img != null:
				_title_logo.texture = ImageTexture.create_from_image(img)
	var prompts := get_node_or_null("/root/InputPromptService")
	if prompts != null:
		CyberShogun._call_either(prompts, "set_context", ["menu", ["home_start"]])
	InputPromptBinding.track(self, _update_prompt_label)
	_update_prompt_label()
	if _version_label != null:
		_version_label.text = "v1.0.4  |  %s  |  %s" % [tr("RESISTANCE PROTOCOL ACTIVE"), tr("AXIOM FORCE")]
		if rajdhani != null:
			_version_label.add_theme_font_override("font", rajdhani)
		_version_label.add_theme_font_size_override("font_size", 14)
		_version_label.add_theme_color_override("font_color", Color(0.7, 0.8, 0.95, 0.6))
	if _fade_overlay != null:
		_fade_overlay.mouse_filter = Control.MOUSE_FILTER_IGNORE
		_fade_overlay.visible = true
		_fade_overlay.modulate = Color(1, 1, 1, 1)
		var tween := create_tween()
		tween.tween_property(_fade_overlay, "modulate:a", 0.0, 0.6)
		tween.tween_callback(func() -> void:
			if _fade_overlay != null:
				_fade_overlay.visible = false
				_fade_overlay.mouse_filter = Control.MOUSE_FILTER_IGNORE)


## Pulses the prompt opacity.
func _process(delta: float) -> void:
	if _is_transitioning:
		return
	_pulse_timer += delta
	if _prompt_label != null:
		var alpha := 0.35 + 0.65 * (sin(_pulse_timer * 3.5) * 0.5 + 0.5)
		_prompt_label.modulate = Color(1, 1, 1, alpha)


## Any key, pad button, strong stick push or left click starts the transition.
func _input(event: InputEvent) -> void:
	var prompts := get_node_or_null("/root/InputPromptService")
	if prompts != null:
		CyberShogun._call_either(prompts, "observe_input", [event])
	if _is_transitioning:
		return
	var pad: bool = (event is InputEventJoypadButton and event.pressed) \
		or (event is InputEventJoypadMotion and absf(event.axis_value) > 0.5)
	var key: bool = event is InputEventKey and event.pressed and not event.echo
	var click: bool = event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT and event.pressed
	if key or pad or click:
		_trigger_start_transition()
		get_viewport().set_input_as_handled()


## Plays the click and transition sounds, flashes the prompt, fades to black and opens the main menu.
func _trigger_start_transition() -> void:
	_is_transitioning = true
	var sounds := get_node_or_null("/root/UISoundManager")
	if sounds != null:
		CyberShogun._call_either(sounds, "play_click_sound")
		CyberShogun._call_either(sounds, "play_transition_sound")
	if _prompt_label != null:
		_prompt_label.modulate = Color(1, 0, 0.5, 1)
		InputGlyphText.set_label(_prompt_label, tr("// SYSTEM INITIALIZED //"))
	if _fade_overlay != null:
		_fade_overlay.visible = true
		_fade_overlay.mouse_filter = Control.MOUSE_FILTER_STOP
		var tween := create_tween()
		tween.tween_property(_fade_overlay, "modulate:a", 1.0, 0.4)
		await tween.finished
	get_tree().change_scene_to_file("res://scenes/main_menu/main_menu.tscn")


## Rebuilds the prompt text and style for the current input device.
func _update_prompt_label() -> void:
	if _prompt_label == null:
		return
	var orbitron := load("res://assets/fonts/Orbitron-VariableFont.ttf") as Font
	if orbitron != null:
		_prompt_label.add_theme_font_override("normal_font", orbitron)
	_prompt_label.add_theme_font_size_override("normal_font_size", 20)
	_prompt_label.add_theme_color_override("default_color", Color(0, 0.94, 1, 0.95))
	var global_node := get_node_or_null("/root/Global")
	if global_node != null and global_node.has_method("get_home_prompt_rich"):
		# Already BBCode (escaped text plus button images), so it is assigned directly.
		_prompt_label.set_meta(InputGlyphText.PLAIN_META, str(global_node.call("get_home_prompt")))
		_prompt_label.text = str(global_node.call("get_home_prompt_rich", 27))
	else:
		InputGlyphText.set_label(_prompt_label, tr("// PRESS ANY KEY OR CLICK TO INITIALIZE SYSTEM //"))
