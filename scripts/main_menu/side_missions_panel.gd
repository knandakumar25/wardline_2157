class_name SideMissionsPanel
extends Control
## The "Side missions" button on the mission select screen and its overlay listing every unlocked
## city operation with its clear count. Choosing one selects its city in the campaign save, prepares
## the mission and loads the operation scene. The GDScript save layer is synchronous, so the C#
## async methods became plain functions.

const LoadingScreen := preload("res://scripts/ui/loading_screen.gd")

var _opener: Button
var _overlay: Control
var _launching := false


## Builds the opener button in the bottom-right corner.
func _ready() -> void:
	name = "SideMissions"
	set_anchors_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_opener = Button.new()
	_opener.name = "SideMissionsButton"
	_opener.text = tr("Side missions")
	_opener.custom_minimum_size = Vector2(280, 52)
	_opener.set_anchors_preset(Control.PRESET_BOTTOM_RIGHT)
	_opener.position = Vector2(-320, -92)
	_opener.pressed.connect(func() -> void:
		if _overlay == null:
			_open())
	add_child(_opener)


## The active campaign slot, or -1. The autoload is C# until the final switch, so both spellings are read.
static func _current_slot(tree: SceneTree) -> int:
	var sessions := tree.root.get_node_or_null("SessionManager")
	if sessions == null:
		return -1
	var value = sessions.get("current_session_id")
	if value == null:
		value = sessions.get("current_session_id")
	return int(value) if value != null else -1


## The listed side missions for the active slot (empty without a campaign). Each entry is a
## SideMissionList.SideMissionEntry.
static func load_entries(tree: SceneTree) -> Array:
	var slot := _current_slot(tree)
	if slot <= 0:
		return []
	var loaded := WorldStorage.load_all_records(slot)
	var records: Dictionary = loaded["records"]
	return SideMissionList.entries(loaded["home"],
		func(operative_name: String) -> bool: return OperativeRoster.current().is_unlocked(operative_name),
		func(city: WorldDefinition) -> WorldSave: return records.get(city))


## Selects the entry's city for the operation and prepares the mission. Returns the scene path, or ""
## when there is no campaign, the save failed, or the active slot changed meanwhile.
static func select(tree: SceneTree, entry: SideMissionList.SideMissionEntry, unlocked_missions: int) -> String:
	var slot := _current_slot(tree)
	if slot <= 0:
		return ""
	var error := WorldStorage.select_city_for_operation(slot, entry.city)
	if not error.is_empty() or _current_slot(tree) != slot:
		return ""
	CampaignProgress.prepare_mission(maxi(1, unlocked_missions))
	return entry.operation.scene_path


func _open() -> void:
	_show_panel(load_entries(get_tree()), "")


func _show_panel(entries: Array, error: String) -> void:
	if _overlay != null:
		_overlay.queue_free()
	var overlay := ColorRect.new()
	overlay.name = "SideMissionsPanel"
	overlay.color = Color(0, 0, 0, 0.6)
	overlay.mouse_filter = Control.MOUSE_FILTER_STOP
	overlay.set_anchors_preset(Control.PRESET_FULL_RECT)
	_overlay = overlay
	add_child(overlay)
	var panel := PanelContainer.new()
	panel.custom_minimum_size = Vector2(1040, 0)
	panel.set_anchors_preset(Control.PRESET_CENTER)
	panel.grow_horizontal = Control.GROW_DIRECTION_BOTH
	panel.grow_vertical = Control.GROW_DIRECTION_BOTH
	overlay.add_child(panel)
	var column := VBoxContainer.new()
	column.add_theme_constant_override("separation", 6)
	panel.add_child(column)
	var title := Label.new()
	title.text = tr("Side missions")
	title.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	title.add_theme_font_size_override("font_size", 34)
	title.add_theme_color_override("font_color", Color(0, 0.9, 1))
	column.add_child(title)
	var first: Button = null
	if not error.is_empty() or entries.is_empty():
		var empty := Label.new()
		empty.text = tr(error if not error.is_empty() else "No side missions yet. Finish Mission 1 and visit the open world.")
		empty.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		empty.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		empty.custom_minimum_size = Vector2(0, 80)
		column.add_child(empty)
	for entry: SideMissionList.SideMissionEntry in entries:
		var state := "%s x%d" % [tr("Cleared"), entry.clears] if entry.clears > 0 \
			else "%s  +%d %s" % [tr("New"), entry.operation.first_clear_sparks, tr("Sparks")]
		var row := Button.new()
		row.name = "Row_" + entry.operation.id
		row.custom_minimum_size = Vector2(0, 38)
		row.text = "%s  -  %s   [%s]" % [tr(entry.operation.name), tr(entry.city.display_name), state]
		var chosen := entry
		row.pressed.connect(func() -> void: _launch(chosen))
		column.add_child(row)
		if first == null:
			first = row
	var close := Button.new()
	close.name = "Close"
	close.text = tr("Close")
	close.custom_minimum_size = Vector2(160, 44)
	close.size_flags_horizontal = Control.SIZE_SHRINK_CENTER
	close.pressed.connect(_close)
	column.add_child(close)
	(first if first != null else close).grab_focus()


func _close() -> void:
	if _launching:
		return
	if _overlay != null:
		_overlay.queue_free()
	_overlay = null
	_opener.grab_focus()


func _unhandled_input(event: InputEvent) -> void:
	if _overlay != null and event.is_action_pressed("ui_cancel"):
		get_viewport().set_input_as_handled()
		_close()


## Starts the chosen operation; a failed save re-shows the panel with an error line.
func _launch(chosen: SideMissionList.SideMissionEntry) -> void:
	if _launching:
		return
	_launching = true
	var global_node := get_node_or_null("/root/Global")
	var reached := 1
	if global_node != null and global_node.get("unlocked_levels") != null:
		reached = int(global_node.get("unlocked_levels"))
	var path := select(get_tree(), chosen, reached)
	if path.is_empty():
		_launching = false
		_show_panel([], "Save failed. Retry to continue.")
		return
	LoadingScreen.load_scene(get_tree(), path)
	_launching = false
