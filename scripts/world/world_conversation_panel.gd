class_name WorldConversationPanel
extends PanelContainer
## Bottom-of-screen conversation box for the open world. Shows lines one at a time, then optional
## consequence choices. All actions are focusable buttons, so keyboard and controller work through
## normal UI navigation. Nothing is saved here: the owner applies the result in its callback, and
## cancelling changes nothing. Port of WorldConversationPanel.cs.

var _speaker: Label
var _text: Label
var _actions: HBoxContainer
var _lines: Array = []
var _choices: Array = []
var _finished: Callable
var _cancelled: Callable
var _extra_label: String = ""
var _extra_action: Callable
var _line: int = 0


## True while a conversation is on screen; the world pauses play during that time.
func is_open() -> bool:
	return visible


## Builds the controls once. The panel starts hidden.
func _ready() -> void:
	name = "WorldConversationPanel"
	visible = false
	set_anchors_and_offsets_preset(Control.PRESET_BOTTOM_WIDE)
	offset_left = 120
	offset_right = -120
	offset_top = -250
	offset_bottom = -24
	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.05, 0.09, 0.15, 0.95)
	style.content_margin_left = 20
	style.content_margin_right = 20
	style.content_margin_top = 16
	style.content_margin_bottom = 16
	add_theme_stylebox_override("panel", style)
	var box := VBoxContainer.new()
	add_child(box)
	_speaker = Label.new()
	_speaker.modulate = Color("ffea75")
	_speaker.add_theme_font_size_override("font_size", 20)
	box.add_child(_speaker)
	_text = Label.new()
	_text.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_text.size_flags_vertical = Control.SIZE_EXPAND_FILL
	box.add_child(_text)
	_actions = HBoxContainer.new()
	_actions.name = "Actions"
	box.add_child(_actions)


## Opens a conversation. [param finished] receives the chosen branch id, or null when no choice was
## offered. [param extra_label] adds a second action (used when a resident stands at a door so the
## same interaction can still reach the building). [param choices] is an Array of
## [QuestModels.QuestBranchChoice]; callbacks are Callables (cancelled and extra_action may be invalid).
func open(speaker: String, lines: Array, choices: Array, finished: Callable, cancelled: Callable = Callable(), extra_label: String = "", extra_action: Callable = Callable()) -> void:
	_lines = lines
	_choices = choices
	_finished = finished
	_cancelled = cancelled
	_extra_label = extra_label
	_extra_action = extra_action
	_line = 0
	_speaker.text = WorldText.get_text(speaker)
	visible = true
	_show_line()


## Closes without applying anything, as when the player presses Cancel.
func cancel() -> void:
	if not visible:
		return
	var callback := _cancelled
	_close()
	if callback.is_valid():
		callback.call()


## Shows the current line and the buttons valid for it.
func _show_line() -> void:
	_clear_actions()
	_text.text = WorldText.get_text(_lines[mini(_line, _lines.size() - 1)]) if _lines.size() > 0 else ""
	var last := _line >= _lines.size() - 1
	if not last:
		_add_action("ConversationContinue", "Continue", func() -> void:
			_line += 1
			_show_line())
	elif _choices.size() > 0:
		_add_action("ConversationContinue", "Decide", _show_choices)
	else:
		_add_action("ConversationContinue", "Continue", func() -> void: _finish(null))
	if last and not _extra_label.is_empty() and _extra_action.is_valid():
		var extra := _extra_action
		_add_action("ConversationExtra", _extra_label, func() -> void:
			_close()
			extra.call())
	_add_action("ConversationCancel", "Leave", cancel)
	_focus_first()


## Lists each option with its consequence, so the tradeoff is visible before committing.
func _show_choices() -> void:
	_clear_actions()
	var parts := PackedStringArray()
	for choice: QuestModels.QuestBranchChoice in _choices:
		parts.append("%s: %s %s" % [WorldText.get_text(choice.title), WorldText.get_text(choice.description), WorldText.get_text(choice.consequence_summary)])
		var id := choice.choice_id
		_add_action("Choice_" + id, choice.title, func() -> void: _finish(id))
	_text.text = "\n".join(parts)
	_add_action("ConversationCancel", "Leave", cancel)
	_focus_first()


## Closes, then reports the result. The order lets the callback open another panel.
func _finish(choice: Variant) -> void:
	var callback := _finished
	_close()
	if callback.is_valid():
		callback.call(choice)


## Hides the panel and drops callbacks so they cannot fire twice.
func _close() -> void:
	visible = false
	_finished = Callable()
	_cancelled = Callable()
	_extra_action = Callable()
	_clear_actions()


## Removes the old buttons. queue_free is needed because the press handler may belong to one of them.
func _clear_actions() -> void:
	for child in _actions.get_children():
		child.name = "Old%d" % child.get_instance_id()
		child.queue_free()


## Adds one localized button with a stable node name for tests.
func _add_action(action_name: String, label: String, action: Callable) -> void:
	var button := Button.new()
	button.name = action_name
	button.text = WorldText.get_text(label)
	button.pressed.connect(action)
	_actions.add_child(button)


## Puts focus on the newest primary action, skipping buttons waiting to be freed.
func _focus_first() -> void:
	if not is_inside_tree():
		return
	for child in _actions.get_children():
		if child is Button and not child.is_queued_for_deletion():
			child.grab_focus()
			return
