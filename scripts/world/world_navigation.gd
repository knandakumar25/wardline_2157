class_name WorldNavigation
extends RefCounted
## Campaign menu/world handoff. Every transition is stored before leaving; errors keep the current
## screen open. Port of WorldNavigation.cs. Saves are synchronous, so nothing here is async and
## failures come back as error text instead of exceptions.

const LoadingScreen := preload("res://scripts/ui/loading_screen.gd")


## Restores an interrupted mission through its story entry, or opens the committed/legacy
## exploration state. Returns the scene path to load, or "" with [param error_out][0] set when the
## re-save failed (the C# version threw; callers keep the menu open).
static func resume_path(session: int, progress: int, operative: String, error_out: Array = []) -> String:
	var state := WorldStorage.load_active(session, progress, null, operative)
	if state == null:
		return LevelCatalog.scene_path(1)
	if state.resume == "mission":
		CampaignProgress.prepare_mission(state.mission, state.operative)
		return WorldMissionRouting.launch_path(state.mission)
	var error := WorldStorage.save_record(session, state)
	if not error.is_empty():
		error_out.append(error)
		return ""
	return WorldCatalog.SCENE


## Mission selection sets a waypoint to the entrance; launching still requires walking to and
## interacting with it. Returns "" on success or when the call is ignored, else the error text
## (the caller shows [method show_save_error]).
static func select_entrance(owner: Node, mission: int) -> String:
	if not is_instance_valid(owner) or not owner.is_inside_tree():
		return ""
	var global := owner.get_node_or_null("/root/Global")
	var progress: int = int(global.get("unlocked_levels")) if global != null else 1
	if mission < 1 or mission > progress or mission > LevelCatalog.count():
		return ""
	if progress == 1 and mission == 1:
		CampaignProgress.prepare_mission(1)
		LoadingScreen.load_scene(owner.get_tree(), WorldMissionRouting.launch_path(1))
		return ""
	var sessions := owner.get_node_or_null("/root/SessionManager")
	var session: int = int(sessions.get("current_session_id")) if sessions != null else -1
	var loaded: WorldSave = WorldStorage.load_active(session, progress) if session > 0 else null
	var state: WorldSave = loaded if loaded != null else WorldSave.after_mission(maxi(1, progress - 1))
	var next := state.copy()
	# Mission terminals are all in Los Angeles, so choosing one brings the player back from any city.
	next.resume = "world"
	next.waypoint = WorldCatalog.entrances()[mission - 1].position
	next.current_city = ""
	if session > 0:
		var error := WorldStorage.save_record(session, next)
		if not error.is_empty():
			return error
	if is_instance_valid(owner) and owner.is_inside_tree():
		LoadingScreen.load_scene(owner.get_tree(), WorldCatalog.SCENE)
	return ""


## Shows a dismissible error; repeating the original selection retries without discarding the committed state.
static func show_save_error(owner: Node) -> void:
	if not is_instance_valid(owner) or not owner.is_inside_tree():
		return
	var dialog := AcceptDialog.new()
	dialog.dialog_text = WorldText.get_text("Save failed. Retry to continue.")
	owner.add_child(dialog)
	dialog.confirmed.connect(dialog.queue_free)
	dialog.canceled.connect(dialog.queue_free)
	dialog.popup_centered()
