extends Node
## Autoload (no class_name: autoloads must not declare one). Procedural cyberpunk UI sounds: it
## synthesises three short "synth blips" at start-up and plays them through a circular pool of
## AudioStreamPlayers, so rapid hovers overlap instead of cutting each other off.
## Port of UISoundManager.cs. Other scripts reach it through the "/root/UISoundManager" node.

## Number of players in the circular pool.
const POOL_SIZE := 8
const _SAMPLE_RATE := 44100

## The running instance (singleton), used by [method auto_wire_buttons].
static var instance: Node

var _pool: Array[AudioStreamPlayer] = []
var _next := 0
var _hover: AudioStreamWAV
var _click: AudioStreamWAV
var _transition: AudioStreamWAV


## Enforces the singleton, builds the player pool and synthesises the sounds.
func _ready() -> void:
	if instance != null and instance != self:
		queue_free()
		return
	instance = self
	for i in POOL_SIZE:
		var player := AudioStreamPlayer.new()
		player.name = "UIAudioPlayer_%d" % i
		player.bus = "Master"
		player.volume_db = 2.0
		add_child(player)
		_pool.append(player)
	_hover = _synth_tone(1200.0, 1600.0, 0.04, 0.4)       # high blip for hover
	_click = _synth_tone(400.0, 900.0, 0.06, 0.7)         # mid thud for clicks
	_transition = _synth_tone(700.0, 250.0, 0.14, 0.5)    # descending slide for scene changes


## Clears the singleton reference when the node leaves the tree.
func _exit_tree() -> void:
	if instance == self:
		instance = null


## Builds a 16-bit mono PCM tone: a linear frequency sweep (chirp) under a sine envelope, which
## stops audible clicks at the start and end. [param volume_scale] is the amplitude multiplier.
static func _synth_tone(start_freq: float, end_freq: float, seconds: float, volume_scale: float) -> AudioStreamWAV:
	var total := int(_SAMPLE_RATE * seconds)
	var buffer := PackedByteArray()
	buffer.resize(total * 2)
	var phase := 0.0
	for i in total:
		var t := float(i) / total
		phase += TAU * lerpf(start_freq, end_freq, t) / _SAMPLE_RATE
		var value := sin(phase) * sin(t * PI) * volume_scale
		buffer.encode_s16(i * 2, clampi(int(value * 32767.0), -32768, 32767))
	var wav := AudioStreamWAV.new()
	wav.format = AudioStreamWAV.FORMAT_16_BITS
	wav.mix_rate = _SAMPLE_RATE
	wav.stereo = false
	wav.loop_mode = AudioStreamWAV.LOOP_DISABLED
	wav.data = buffer
	return wav


## Plays the hover blip.
func play_hover_sound() -> void:
	_play(_hover)


## Plays the click sound.
func play_click_sound() -> void:
	_play(_click)


## Plays the scene-transition slide.
func play_transition_sound() -> void:
	_play(_transition)


## Gives the stream to the next player in the pool and plays it.
func _play(stream: AudioStreamWAV) -> void:
	if stream == null or _pool.is_empty():
		return
	var player := _pool[_next]
	_next = (_next + 1) % POOL_SIZE
	player.stream = stream
	player.play()


## Recursively connects every Button under [param root] to the UI sounds, once per button. A
## CyberButton plays its own hover sound, so it only gets the click.
static func auto_wire_buttons(root: Node) -> void:
	if root == null or instance == null:
		return
	for child in root.get_children():
		if child is Button and not child.has_meta("ui_sound_wired"):
			var button := child as Button
			button.set_meta("ui_sound_wired", true)
			if not _is_cyber_button(button):
				button.focus_entered.connect(func() -> void: instance.play_hover_sound())
			button.pressed.connect(func() -> void: instance.play_click_sound())
		auto_wire_buttons(child)


## True when the button's script is the CyberButton class (C# file now, GDScript after the switch).
static func _is_cyber_button(button: Button) -> bool:
	var script: Script = button.get_script()
	return script != null and script.resource_path.get_file().to_lower().replace("_", "").begins_with("cyberbutton")
