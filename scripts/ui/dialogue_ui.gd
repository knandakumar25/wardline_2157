class_name DialogueUI
extends Control
## Presents narrative lines with a typewriter effect. Expects the scene nodes Panel/VBox/TextLabel
## and Panel/VBox/SpeakerLabel.

@export var typewriter_speed: float = 0.03
@export var line_delay: float = 1.0

var _text_label: Label
var _speaker_label: Label
var _is_typing: bool = false
var _full_text: String = ""


## Finds the labels and starts hidden.
func _ready() -> void:
	_text_label = get_node("Panel/VBox/TextLabel")
	_speaker_label = get_node("Panel/VBox/SpeakerLabel")
	visible = false


## Shows one line styled by [param type] ("title_card", "internal" or "vo") and types it out.
## Await it to wait for the typing to finish.
func display_line(speaker: String, text: String, type: String) -> void:
	_full_text = text
	_text_label.text = ""
	_speaker_label.text = speaker
	_apply_style(type)
	visible = true
	await _run_typewriter()


## Title cards hide the speaker and centre; internal thoughts centre; voice lines are left-aligned.
func _apply_style(type: String) -> void:
	match type:
		"title_card":
			_speaker_label.visible = false
			_text_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		"internal":
			_speaker_label.visible = true
			_text_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		_:
			_speaker_label.visible = true
			_text_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_LEFT


## Adds one character at a time. Stops early when [method skip_typewriter] ends it.
func _run_typewriter() -> void:
	_is_typing = true
	for i in _full_text.length():
		if not _is_typing:
			return
		_text_label.text += _full_text[i]
		await get_tree().create_timer(typewriter_speed).timeout
	_is_typing = false


## Shows the whole line at once.
func skip_typewriter() -> void:
	if _is_typing:
		_text_label.text = _full_text
		_is_typing = false


## Hides the panel.
func hide_ui() -> void:
	visible = false
