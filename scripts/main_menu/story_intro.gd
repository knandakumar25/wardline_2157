extends Control
## The Mission 1 briefing: a typed-out transmission of four voiced lines (English voice-over, subtitles
## in the chosen language), then the first mission. Port of StoryIntro.cs. It is a scene script, so it
## has no class_name. Space/Enter/A/X advance, Escape/Start/Back/Y skip.

const LoadingScreen := preload("res://scripts/ui/loading_screen.gd")

var _robot_sprite: AnimatedSprite2D
var _dialogue_box: Panel
var _dialogue_label: RichTextLabel
## The CyberDialogueBubble node (duck-typed: the scene still carries its C# script until the switch).
var _cyber_bubble: Control
var _continue_button: Button
var _skip_button: Button

var _dialogue_lines: Array[String] = []
var _current_line_index := 0
var _typewriter_speed := 0.03
var _is_typing := false
var _current_text := ""
var _current_char_index := 0
var _typewriter_timer := 0.0
var _voice_player: AudioStreamPlayer


func _ready() -> void:
	# Prevent the device sleeping during the briefing.
	DisplayServer.screen_set_keep_on(true)
	_robot_sprite = get_node_or_null("HBoxContainer/RobotContainer/RobotSprite")
	_dialogue_box = get_node_or_null("HBoxContainer/DialogueBox")
	_dialogue_label = get_node_or_null("HBoxContainer/DialogueBox/MarginContainer/DialogueLabel")
	_cyber_bubble = get_node_or_null("HBoxContainer/CyberDialogueBubble")
	_continue_button = get_node_or_null("ContinueButton")
	_skip_button = get_node_or_null("SkipButton")
	if _cyber_bubble != null:
		_connect_either(_cyber_bubble, "line_completed", "LineCompleted", _on_line_completed)
		_connect_either(_cyber_bubble, "advance_requested", "AdvanceRequested", _on_continue_button_pressed)
		if _dialogue_label == null:
			var label: Variant = _call_bubble("dialogue_label")
			if label is RichTextLabel:
				_dialogue_label = label
			elif _cyber_bubble.call("dialogue_label") is RichTextLabel:
				_dialogue_label = _cyber_bubble.call("dialogue_label")
	# The Act I cinematic bed replaces the menu theme and sits under the voice-over.
	var global := get_node_or_null("/root/Global")
	if global != null:
		global.call("play_cinematic_score", 1)
	# Dedicated voice player on the limited Voice bus; each line's gain is set on play.
	_voice_player = AudioStreamPlayer.new()
	_voice_player.bus = VoiceGain.bus()
	add_child(_voice_player)
	_refresh_written_lines()
	var title_banner := get_node_or_null("TitleBanner") as Label
	if title_banner != null:
		title_banner.text = TranslationServer.translate("MISSION BRIEFING TRANSMISSION")
	if _continue_button != null:
		_continue_button.visible = false
	else:
		push_error("StoryIntro: ContinueButton node not found")
	if _dialogue_label != null:
		_dialogue_label.visible_characters = 0
	else:
		push_error("StoryIntro: DialogueLabel node not found")
	if _continue_button != null:
		_continue_button.pressed.connect(_on_continue_button_pressed)
	if _skip_button != null:
		_skip_button.pressed.connect(_on_skip_button_pressed)
	if _robot_sprite != null and _robot_sprite.sprite_frames != null:
		_robot_sprite.play()
	var prompts := get_node_or_null("/root/InputPromptService")
	if prompts != null:
		CyberShogun._call_either(prompts, "set_context", ["cinematic", ["story_advance", "story_skip"]])
	InputPromptBinding.track(self, _update_story_prompts)
	_update_story_prompts()
	_start_next_line()


## Connects a signal found under its snake_case or PascalCase name.
static func _connect_either(node: Object, snake: String, pascal: String, target: Callable) -> void:
	if node.has_signal(snake):
		node.connect(snake, target)
	elif node.has_signal(pascal):
		node.connect(pascal, target)


## Calls a bubble method under either spelling; null when absent.
func _call_bubble(snake: String, args: Array = []) -> Variant:
	if _cyber_bubble == null:
		return null
	if _cyber_bubble.has_method(snake):
		return _cyber_bubble.callv(snake, args)
	var pascal := snake.to_pascal_case()
	if _cyber_bubble.has_method(pascal):
		return _cyber_bubble.callv(pascal, args)
	return null


## The bubble finished typing a line: show Continue.
func _on_line_completed() -> void:
	_is_typing = false
	if _continue_button != null:
		_continue_button.visible = true


## Builds the four briefing lines from the current language. The voice gain table covers exactly
## SpeechPaths.BRIEFING_LINE_COUNT recordings.
func _refresh_written_lines() -> void:
	_dialogue_lines = [
		"[center][color=#00FF00]%s[/color][/center]\n\n%s" % [TranslationServer.translate("STORY_LINE_1"), TranslationServer.translate("STORY_LINE_1_INTRO")],
		TranslationServer.translate("STORY_LINE_2"),
		TranslationServer.translate("STORY_LINE_3"),
		TranslationServer.translate("STORY_LINE_4"),
	]
	if _dialogue_lines.size() != SpeechPaths.BRIEFING_LINE_COUNT:
		push_warning("StoryIntro: %d lines but SpeechPaths.BRIEFING_LINE_COUNT is %d; update it and re-run tools/assets/voice_gain.py" % [_dialogue_lines.size(), SpeechPaths.BRIEFING_LINE_COUNT])


## Re-translates the current line in place, keeping the typing progress.
func _notification(what: int) -> void:
	if what != NOTIFICATION_TRANSLATION_CHANGED or _dialogue_lines.is_empty():
		return
	var fraction := float(_current_char_index) / _current_text.length() if _current_text.length() > 0 else 0.0
	_refresh_written_lines()
	if _current_line_index >= _dialogue_lines.size():
		return
	_current_text = _dialogue_lines[_current_line_index]
	_current_char_index = clampi(int(_current_text.length() * fraction), 0, _current_text.length())
	if _cyber_bubble != null:
		_call_bubble("relocalize_line", [_current_text])
	elif _dialogue_label != null:
		_dialogue_label.text = _current_text
		_dialogue_label.visible_characters = _current_char_index if _is_typing else -1
	_update_story_prompts()


## Updates the Skip and Continue captions with the current input glyphs.
func _update_story_prompts() -> void:
	if _skip_button != null:
		_skip_button.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		_skip_button.grow_horizontal = Control.GROW_DIRECTION_BEGIN
		_skip_button.offset_left = -440
		_skip_button.offset_right = -24
		_skip_button.offset_bottom = _skip_button.offset_top + 90
		InputGlyphText.set_button(_skip_button, InputPromptBinding.marked("story_skip", "Skip") + " >>>")
	if _continue_button != null:
		InputGlyphText.set_button(_continue_button, InputPromptBinding.marked("story_advance", "Continue") + " >>>")


## Typewriter reveal, used only when there is no dialogue bubble.
func _process(delta: float) -> void:
	if _cyber_bubble != null or not _is_typing:
		return
	_typewriter_timer += delta
	if _typewriter_timer < _typewriter_speed:
		return
	_typewriter_timer = 0.0
	_current_char_index += 1
	if _current_char_index <= _current_text.length():
		if _dialogue_label != null:
			_dialogue_label.visible_characters = _current_char_index
	else:
		_is_typing = false
		if _continue_button != null:
			_continue_button.visible = true


## Shows the current line and plays its voice-over, or moves on to the mission after the last line.
func _start_next_line() -> void:
	if _current_line_index >= _dialogue_lines.size():
		_proceed_to_mission()
		return
	_current_text = _dialogue_lines[_current_line_index]
	if _cyber_bubble != null:
		_call_bubble("set_dialogue_line", [_current_text, "AXIOM-7 // TRANSMISSION ONLINE"])
	elif _dialogue_label != null:
		_dialogue_label.text = _current_text
		_dialogue_label.visible_characters = 0
	_current_char_index = 0
	_is_typing = true
	if _continue_button != null:
		_continue_button.visible = false
	_typewriter_timer = 0.0
	# Voice-over stays English in every language; subtitles follow the selected language.
	var audio_path := SpeechPaths.briefing(_current_line_index + 1)
	var stream := _load_audio_stream(audio_path)
	if stream != null and _voice_player != null:
		_voice_player.stream = stream
		# Level-matches this line with the others (0 dB if it is not in the table).
		_voice_player.volume_db = VoiceGain.gain_db(audio_path)
		_voice_player.play()
	else:
		push_error("StoryIntro: Failed to load audio stream at %s" % audio_path)


## Loads a voice file through the importer, or reads the raw MP3 bytes when it is not imported yet.
func _load_audio_stream(res_path: String) -> AudioStream:
	if ResourceLoader.exists(res_path):
		var res := load(res_path) as AudioStream
		if res != null:
			return res
	var global_path := ProjectSettings.globalize_path(res_path)
	if FileAccess.file_exists(global_path):
		var bytes := FileAccess.get_file_as_bytes(global_path)
		if bytes.size() > 0:
			var mp3 := AudioStreamMP3.new()
			mp3.data = bytes
			return mp3
	return null


## Continue pressed: finish typing the line, or go to the next one.
func _on_continue_button_pressed() -> void:
	if _is_typing:
		_call_bubble("complete_typing")
		if _dialogue_label != null and _cyber_bubble == null:
			_dialogue_label.visible_characters = -1
		_is_typing = false
		if _continue_button != null:
			_continue_button.visible = true
	else:
		_current_line_index += 1
		_start_next_line()


func _on_skip_button_pressed() -> void:
	_proceed_to_mission()


## Stops the voice, restores the menu music and loads mission 1.
func _proceed_to_mission() -> void:
	if _voice_player != null:
		_voice_player.stop()
	var global := get_node_or_null("/root/Global")
	if global != null and global.has_method("resume_menu_music"):
		global.call("resume_menu_music")
	LoadingScreen.load_scene(get_tree(), LevelCatalog.scene_path(1))


## Skip on Escape/cancel/Start/Back/Y; continue on Space/Enter/A/X (fast-forwarding a line that is typing).
func _input(event: InputEvent) -> void:
	var prompts := get_node_or_null("/root/InputPromptService")
	if prompts != null:
		CyberShogun._call_either(prompts, "observe_input", [event])
	if event.is_action_pressed("escape") or event.is_action_pressed("ui_cancel") \
			or (event is InputEventKey and event.pressed and not event.echo and event.keycode == KEY_ESCAPE):
		_proceed_to_mission()
		get_viewport().set_input_as_handled()
		return
	if event is InputEventJoypadButton and event.pressed:
		if event.button_index in [JOY_BUTTON_START, JOY_BUTTON_BACK, JOY_BUTTON_Y]:
			_proceed_to_mission()
			get_viewport().set_input_as_handled()
			return
	var triggered := false
	if event is InputEventKey and event.pressed and not event.echo:
		triggered = event.keycode == KEY_SPACE or event.keycode == KEY_ENTER
	elif event is InputEventJoypadButton and event.pressed:
		triggered = event.button_index == JOY_BUTTON_A or event.button_index == JOY_BUTTON_X
	if not triggered:
		return
	if _continue_button != null and _continue_button.visible:
		_on_continue_button_pressed()
	elif _is_typing:
		if _dialogue_label != null:
			_dialogue_label.visible_characters = -1
		_is_typing = false
		if _continue_button != null:
			_continue_button.visible = true
