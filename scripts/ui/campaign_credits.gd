class_name CampaignCredits
extends Control
## The credits card shown once after the Mission 12 results. It lists who made the game, plays the
## 45-second credits cue once on the Music bus, and returns to the main menu when the cue ends or
## the player skips (cinematic_skip action or the Skip button). If the cue file is missing, the
## card stays for [constant SILENT_SECONDS] so the names can still be read. Port of CampaignCredits.cs.

## Scene this screen is loaded from; the final results screen opens it.
const SCENE_PATH := "res://scenes/ui/campaign_credits.tscn"
## Scene the player returns to when the credits end.
const MAIN_MENU_SCENE := "res://scenes/main_menu/main_menu.tscn"
## Resource path of the credits score cue.
const CUE_PATH := "res://assets/music/wardline/credits.ogg"
## How long the card stays up when the score file is missing, in seconds.
const SILENT_SECONDS := 45.0

## Role and name pairs. Roles are translation keys (all 17 locales are in the translation sheet); names are shown as written.
const ATTRIBUTIONS: Array = [
	["Game development", "Karthik Nandakumar"],
	["Pixel art tools", "SpriteCook"],
	["Voice synthesis", "ElevenLabs"],
	["Soundtrack generation", "ACE-Step"],
	["Controller prompt artwork", "Kenney · Input Prompts 1.5A"],
]

var _music: AudioStreamPlayer
var _silent_left := -1.0
var _finished := false


## Builds the card, starts the score cue and prepares the skip input.
func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	get_tree().paused = false
	# A mission or the menu may still be playing its own score; the credits cue replaces it.
	var global := get_node_or_null("/root/Global")
	if global != null:
		global.call("stop_menu_music")
	set_anchors_preset(Control.PRESET_FULL_RECT)
	_build_layout()
	_start_cue()


## Draws the dark background, the title, one role/name pair per attribution and the Skip button.
func _build_layout() -> void:
	var background := ColorRect.new()
	background.color = Color(.025, .045, .075)
	background.mouse_filter = Control.MOUSE_FILTER_STOP
	background.set_anchors_preset(Control.PRESET_FULL_RECT)
	add_child(background)
	var column := VBoxContainer.new()
	column.alignment = BoxContainer.ALIGNMENT_CENTER
	column.set_anchors_preset(Control.PRESET_FULL_RECT)
	column.add_theme_constant_override("separation", 10)
	add_child(column)
	column.add_child(_line("Wardline 2157", 66, Color(.86, .96, 1)))
	column.add_child(_line(tr("Credits"), 36, Color(0, .9, 1)))
	column.add_child(_spacer(24))
	for pair in ATTRIBUTIONS:
		column.add_child(_line(tr(pair[0]), 23, Color(0, .9, 1)))
		column.add_child(_line(pair[1], 31, Color(.86, .96, 1)))
		column.add_child(_spacer(14))
	var skip := Button.new()
	skip.text = tr("Skip")
	skip.custom_minimum_size = Vector2(450, 60)
	skip.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	skip.add_theme_font_size_override("font_size", 25)
	skip.pressed.connect(_finish)
	column.add_child(skip)
	skip.grab_focus()


## A blank control of the given height.
static func _spacer(height: float) -> Control:
	var c := Control.new()
	c.custom_minimum_size = Vector2(0, height)
	return c


## Creates one centred label of the given size and colour.
static func _line(text: String, font_size: int, tint: Color) -> Label:
	var label := Label.new()
	label.text = text
	label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	label.add_theme_font_size_override("font_size", font_size)
	label.add_theme_color_override("font_color", tint)
	return label


## Plays the cue once on the Music bus at its measured gain, or starts the silent timer when the file is missing.
func _start_cue() -> void:
	var stream: AudioStream = load(CUE_PATH) if ResourceLoader.exists(CUE_PATH) else null
	if stream == null:
		_silent_left = SILENT_SECONDS
		return
	_music = AudioStreamPlayer.new()
	_music.stream = stream
	_music.bus = MusicGain.BUS
	_music.volume_db = MusicGain.gain_db(CUE_PATH)
	_music.finished.connect(_finish)
	add_child(_music)
	_music.play()


## Counts down the silent card's reading time.
func _process(delta: float) -> void:
	if _finished or _silent_left < 0.0:
		return
	_silent_left -= delta
	if _silent_left <= 0.0:
		_finish()


## Skips with the shared cinematic skip input (keyboard or controller).
func _unhandled_input(event: InputEvent) -> void:
	if event.is_action_pressed("cinematic_skip"):
		get_viewport().set_input_as_handled()
		_finish()


## Stops the cue and returns to the main menu, once.
func _finish() -> void:
	if _finished:
		return
	_finished = true
	if _music != null:
		_music.stop()
	get_tree().change_scene_to_file.call_deferred(MAIN_MENU_SCENE)
