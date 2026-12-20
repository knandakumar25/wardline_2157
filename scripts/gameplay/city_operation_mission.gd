class_name CityOperationMission
extends CodeLevel
## Base class of the short city operations opened from the world map. They share the platformer
## mission machinery but never touch campaign progress or the scorecard: on completion they save
## the operation reward through [WorldTransactionService] and return to the world map.

# loading_screen.gd has no class_name until the final switch, so it is preloaded.
const LoadingScreen := preload("res://scripts/ui/loading_screen.gd")

var _result_text: Label
var _continue: Button
# One token for the whole finish, so pressing Retry can never pay the reward twice.
var _token := "%d-%d" % [Time.get_ticks_usec(), randi()]
var _saved := false


## The operation id the reward is recorded under (every operation overrides this).
func operation_id() -> String:
	return ""


## City operations are not campaign missions.
func is_city_operation() -> bool:
	return true


## Operations have no campaign number.
func mission_number() -> int:
	return 0


## Freezes the level and shows the results panel, then saves the reward on the next frame.
func on_city_operation_finished(_final_score: int) -> void:
	actors.process_mode = Node.PROCESS_MODE_DISABLED
	world.process_mode = Node.PROCESS_MODE_DISABLED
	(func() -> void:
		if is_inside_tree():
			_build_results()
			_save_reward()).call_deferred()


## Builds the centred results panel with a Continue / Retry button.
func _build_results() -> void:
	var layer := CanvasLayer.new()
	layer.name = "OperationResults"
	layer.layer = 40
	add_child(layer)
	var panel := PanelContainer.new()
	panel.name = "ResultsPanel"
	panel.set_anchors_and_offsets_preset(Control.PRESET_CENTER)
	panel.offset_left = -320
	panel.offset_right = 320
	panel.offset_top = -110
	panel.offset_bottom = 110
	layer.add_child(panel)
	var box := VBoxContainer.new()
	panel.add_child(box)
	_result_text = Label.new()
	_result_text.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_result_text.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_result_text.size_flags_vertical = Control.SIZE_EXPAND_FILL
	box.add_child(_result_text)
	_continue = Button.new()
	_continue.name = "OperationContinue"
	_continue.disabled = true
	_continue.pressed.connect(_on_continue)
	box.add_child(_continue)


## Records the reward once (the token makes a retry safe) and updates the panel.
func _save_reward() -> void:
	_continue.disabled = true
	_continue.text = WorldText.get_text("Saving campaign…")
	_result_text.text = WorldText.get_text("Operation complete")
	var session := _session_id()
	var ok := session <= 0
	if not ok:
		var receipt := WorldTransactionService.complete_operation(session, operation_id(), _token, OperativeRoster.current().active)
		ok = receipt.status == WorldTransactionService.TransactionStatus.SUCCESS \
			or receipt.status == WorldTransactionService.TransactionStatus.ALREADY_COMMITTED
	_saved = ok
	_continue.disabled = false
	_continue.text = WorldText.get_text("Continue" if ok else "Retry Save")
	if not ok:
		_result_text.text = WorldText.get_text("Save failed. Retry to continue.")
	_continue.grab_focus()


## Continue returns to the world map; after a failed save it retries the save instead.
func _on_continue() -> void:
	if not _saved:
		_save_reward()
		return
	LoadingScreen.load_scene(get_tree(), WorldCatalog.SCENE)
