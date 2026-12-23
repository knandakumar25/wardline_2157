class_name CyberDialogueBubble
extends Control
## Holographic speech terminal for AXIOM-7: shader frame, animated scanlines, audio-visualizer bars,
## avatar breathing, pointer bob, typewriter with teletype blips and an advance prompt.
## Port of CyberDialogueBubble.cs. Node paths are the scene's; every one is optional.

## Emitted when a line has finished typing.
signal line_completed
## Emitted when the player clicks a finished line to move on.
signal advance_requested

@export var typewriter_speed: float = 0.024
@export var enable_typing_sound: bool = true

var _frame_background: NinePatchRect
var _frame_material: ShaderMaterial
var _avatar_icon: TextureRect
var _status_dot: Label
var _speaker_label: Label
var _channel_label: Label
var _dialogue_label: RichTextLabel
var _visualizer_container: Control
var _visualizer_bars: Array[ColorRect] = []
var _holo_pointer: TextureRect
var _advance_prompt: Control
var _prompt_text: Label
var _prompt_chevron: Label
var _is_transmitting := false
var _is_typing := false
var _typewriter_timer := 0.0
var _current_char_index := 0
var _total_char_count := 0
var _time := 0.0
var _pointer_init_x := 0.0
var _typewriter_audio: AudioStreamPlayer
var _typewriter_click: AudioStreamWAV


## True while the line is still typing.
func is_typing() -> bool:
	return _is_typing


## The dialogue label, for tests.
func dialogue_label() -> RichTextLabel:
	return _dialogue_label


## Finds the (optional) scene nodes, loads the frame art if it exists and sets up the typing blip.
func _ready() -> void:
	_frame_background = get_node_or_null("FrameBackground")
	_holo_pointer = get_node_or_null("HoloPointer")
	# The frame and pointer images were deleted on 2026-11-12 and await SpriteCook regeneration
	# (docs/ART_REGENERATION.md); until then they draw nothing and the text still shows.
	if _frame_background != null:
		_frame_background.texture = OptionalArt.texture("res://assets/textures/cyber_speech_frame.png")
	if _holo_pointer != null:
		_holo_pointer.texture = OptionalArt.texture("res://assets/textures/cyber_speech_pointer.png")
	_avatar_icon = get_node_or_null("ContentMargin/VBoxContainer/HeaderBar/AvatarIcon")
	_status_dot = get_node_or_null("ContentMargin/VBoxContainer/HeaderBar/HeaderInfoVBox/StatusLineHBox/StatusDot")
	_speaker_label = get_node_or_null("ContentMargin/VBoxContainer/HeaderBar/HeaderInfoVBox/StatusLineHBox/SpeakerNameLabel")
	_channel_label = get_node_or_null("ContentMargin/VBoxContainer/HeaderBar/HeaderInfoVBox/ChannelLabel")
	_visualizer_container = get_node_or_null("ContentMargin/VBoxContainer/HeaderBar/AudioVisualizer")
	_dialogue_label = get_node_or_null("ContentMargin/VBoxContainer/DialogueLabel")
	_advance_prompt = get_node_or_null("ContentMargin/VBoxContainer/FooterBar/PromptIndicator")
	_prompt_text = get_node_or_null("ContentMargin/VBoxContainer/FooterBar/PromptIndicator/PromptText")
	_prompt_chevron = get_node_or_null("ContentMargin/VBoxContainer/FooterBar/PromptIndicator/PromptChevron")
	if _frame_background != null:
		_frame_background.mouse_filter = Control.MOUSE_FILTER_PASS
		if _frame_background.material is ShaderMaterial:
			_frame_material = _frame_background.material
	if _dialogue_label != null:
		_dialogue_label.mouse_filter = Control.MOUSE_FILTER_PASS
	if _holo_pointer != null:
		_pointer_init_x = _holo_pointer.position.x
	if _visualizer_container != null:
		for child in _visualizer_container.get_children():
			if child is ColorRect:
				_visualizer_bars.append(child)
	_setup_typewriter_audio()
	show_advance_prompt(false)


## Synthesises a soft 1200 Hz, 25 ms sine blip for the typewriter.
func _setup_typewriter_audio() -> void:
	_typewriter_audio = AudioStreamPlayer.new()
	_typewriter_audio.name = "TypewriterAudio"
	_typewriter_audio.bus = "Master"
	_typewriter_audio.volume_db = -22.0 # subtle background clicks
	add_child(_typewriter_audio)
	var rate := 22050
	var count := int(rate * 0.025)
	var data := PackedByteArray()
	data.resize(count * 2)
	for i in count:
		var t := float(i) / rate
		var env := 1.0 - float(i) / count
		data.encode_s16(i * 2, int(sin(t * 1200.0 * TAU) * env * 0.35 * 32767.0))
	_typewriter_click = AudioStreamWAV.new()
	_typewriter_click.format = AudioStreamWAV.FORMAT_16_BITS
	_typewriter_click.mix_rate = rate
	_typewriter_click.stereo = false
	_typewriter_click.data = data


## Animates the pointer, avatar, status dot, equalizer bars, shader pulse, typewriter and chevron.
func _process(delta: float) -> void:
	_time += delta
	if _holo_pointer != null:
		_holo_pointer.position = Vector2(_pointer_init_x + sin(_time * 3.5) * 6.0, _holo_pointer.position.y)
		_holo_pointer.modulate = Color(1, 1, 1, 0.75 + sin(_time * 4.0) * 0.25)
	if _avatar_icon != null:
		_avatar_icon.pivot_offset = _avatar_icon.size / 2.0
		_avatar_icon.rotation_degrees = sin(_time * 2.0) * 4.5
	if _status_dot != null:
		var alpha := (0.6 + sin(_time * 10.0) * 0.4) if _is_transmitting else 1.0
		_status_dot.modulate = Color(0.0, 1.0, 0.45, alpha)
	for i in _visualizer_bars.size():
		var bar := _visualizer_bars[i]
		var target := 3.0 # idle baseline
		if _is_transmitting:
			var noise := sin(_time * (8.0 + i * 4.0) + i * 1.35) * 0.5 + 0.5
			target = lerpf(4.0, 24.0, noise)
		bar.custom_minimum_size = Vector2(bar.custom_minimum_size.x, target)
		bar.size = Vector2(bar.size.x, target)
	if _frame_material != null:
		var current: float = _frame_material.get_shader_parameter("transmission_pulse")
		_frame_material.set_shader_parameter("transmission_pulse", move_toward(current, 1.0 if _is_transmitting else 0.0, delta * 4.0))
	if _is_typing:
		_typewriter_timer += delta
		if _typewriter_timer >= typewriter_speed:
			_typewriter_timer = 0.0
			_current_char_index += 1
			if _dialogue_label != null:
				_dialogue_label.visible_characters = _current_char_index
				# A subtle teletype click on every second character.
				if enable_typing_sound and _current_char_index % 2 == 0 and _typewriter_audio != null and _typewriter_click != null:
					_typewriter_audio.stream = _typewriter_click
					_typewriter_audio.pitch_scale = 0.95 + randf_range(0.0, 0.15)
					_typewriter_audio.play()
				var total := _dialogue_label.get_total_character_count()
				if total <= 0:
					total = _total_char_count
				if _current_char_index >= total and total > 0:
					complete_typing()
	if _prompt_chevron != null and _advance_prompt != null and _advance_prompt.visible:
		var pulse := sin(_time * 6.0) * 0.5 + 0.5
		_prompt_chevron.modulate = Color(0.0, 0.94, 1.0, 0.4 + pulse * 0.6)


## Shows a line with the typewriter effect and a holographic glitch.
func set_dialogue_line(raw_text: String, speaker_name: String = "AXIOM-7 // TRANSMISSION ONLINE") -> void:
	if _speaker_label != null:
		_speaker_label.text = speaker_name
	if _dialogue_label != null:
		_dialogue_label.bbcode_enabled = true
		_dialogue_label.text = raw_text
		_dialogue_label.visible_characters = 0
		_total_char_count = _dialogue_label.get_total_character_count()
		if _total_char_count <= 0:
			_total_char_count = raw_text.length()
	_current_char_index = 0
	_typewriter_timer = 0.0
	_is_typing = true
	set_transmitting(true)
	show_advance_prompt(false)
	trigger_holo_glitch()


## Replaces the written text at the same reveal fraction; does not replay audio, restart the
## transmission or emit completion.
func relocalize_line(text: String) -> void:
	if _dialogue_label == null:
		return
	var fraction := float(_current_char_index) / _total_char_count if _total_char_count > 0 else 0.0
	_dialogue_label.text = text
	_total_char_count = _dialogue_label.get_total_character_count()
	_current_char_index = clampi(int(_total_char_count * fraction), 0, _total_char_count)
	_dialogue_label.visible_characters = _current_char_index if _is_typing else -1


## A brief chromatic-aberration and scanline glitch on line reveal.
func trigger_holo_glitch() -> void:
	if _frame_material == null:
		return
	_frame_material.set_shader_parameter("glitch_intensity", 0.75)
	var tween := create_tween()
	tween.tween_property(_frame_material, "shader_parameter/glitch_intensity", 0.0, 0.22).set_ease(Tween.EASE_OUT).set_trans(Tween.TRANS_QUAD)


## Turns the transmission effects on or off.
func set_transmitting(transmitting: bool) -> void:
	_is_transmitting = transmitting


## Finishes the typewriter at once and shows the advance prompt.
func complete_typing() -> void:
	if not _is_typing and (_dialogue_label == null or _dialogue_label.visible_characters == -1):
		return
	_is_typing = false
	set_transmitting(false)
	if _dialogue_label != null:
		_dialogue_label.visible_characters = -1
	show_advance_prompt(true)
	line_completed.emit()


## Shows (fading in) or hides the advance prompt.
func show_advance_prompt(shown: bool) -> void:
	if _advance_prompt == null:
		return
	if shown:
		_advance_prompt.visible = true
		_advance_prompt.modulate = Color(1, 1, 1, 0)
		create_tween().tween_property(_advance_prompt, "modulate:a", 1.0, 0.35)
	else:
		_advance_prompt.visible = false


## A left click fast-forwards the typewriter, or asks to advance when the line is done.
func _gui_input(event: InputEvent) -> void:
	if event is InputEventMouseButton and (event as InputEventMouseButton).pressed and (event as InputEventMouseButton).button_index == MOUSE_BUTTON_LEFT:
		if _is_typing:
			complete_typing()
		else:
			advance_requested.emit()
		accept_event()
