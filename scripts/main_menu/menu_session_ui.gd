class_name MenuSessionUI
extends Node
## The main menu's New Game / Continue / delete-confirmation popups. [method initialize] hands it the
## scene's popup nodes. It reads saved sessions through the SessionManager autoload (snake_case API of
## the GDScript port, so it works once the autoload is switched), and continues or starts a campaign.

const CyberButton := preload("res://scripts/ui/cyber_button.gd")
const LoadingScreen := preload("res://scripts/ui/loading_screen.gd")

var _new_game_popup: Panel
var _continue_popup: Panel
var _sessions_container: VBoxContainer
var _continue_button: Control
var _confirm_popup: Panel
var _confirm_label: Label


## Stores the popup nodes owned by the main menu scene.
func initialize(new_game_popup: Panel, continue_popup: Panel, sessions_container: VBoxContainer,
		continue_button: Control, confirm_popup: Panel, confirm_label: Label) -> void:
	_new_game_popup = new_game_popup
	_continue_popup = continue_popup
	_sessions_container = sessions_container
	_continue_button = continue_button
	_confirm_popup = confirm_popup
	_confirm_label = confirm_label


## The SessionManager autoload, or null in a bare test.
func _sessions() -> Node:
	return get_node_or_null("/root/SessionManager")


## Fades and scales a popup in.
func _show_popup_animated(popup: Panel) -> void:
	if popup == null:
		return
	popup.visible = true
	popup.modulate = Color(1, 1, 1, 0)
	popup.scale = Vector2(0.95, 0.95)
	popup.pivot_offset = popup.size / 2.0
	var tween := get_tree().create_tween().set_parallel(true)
	tween.tween_property(popup, "modulate", Color(1, 1, 1, 1), 0.2).set_trans(Tween.TRANS_SINE)
	tween.tween_property(popup, "scale", Vector2(1, 1), 0.2).set_trans(Tween.TRANS_SINE)


## Shows the New Game confirmation and focuses its Confirm button.
func open_new_game() -> void:
	_show_popup_animated(_new_game_popup)
	var confirm := _new_game_popup.get_node_or_null("VBoxContainer/ButtonContainer/ConfirmButton") as Button
	if confirm != null:
		confirm.call_deferred("grab_focus")


## Fills and shows the saved-games list.
func open_continue() -> void:
	_populate_sessions()
	_show_popup_animated(_continue_popup)
	_focus_first_session_button()


## Hides every popup.
func close_all() -> void:
	for popup in [_new_game_popup, _continue_popup, _confirm_popup]:
		if popup != null:
			popup.visible = false


## Rebuilds the list: an empty-state label, or a purge-all row and one card plus delete button per save.
func _populate_sessions() -> void:
	for child in _sessions_container.get_children():
		_sessions_container.remove_child(child)
		child.queue_free()
	var sessions: Array = _sessions().call("get_all_sessions")
	if sessions.is_empty():
		var empty := Label.new()
		empty.text = tr("No saved games found")
		empty.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		empty.add_theme_font_size_override("font_size", 24)
		empty.add_theme_font_override("font", load("res://assets/fonts/Rajdhani-Medium.ttf") as Font)
		empty.add_theme_color_override("font_color", Color(0.7, 0.8, 0.95, 0.8))
		_sessions_container.add_child(empty)
		return
	var action_row := HBoxContainer.new()
	action_row.alignment = BoxContainer.ALIGNMENT_END
	var delete_all := _make_delete_button(tr("// PURGE ALL RECORDS"))
	delete_all.pressed.connect(_on_delete_all_pressed)
	action_row.add_child(delete_all)
	_sessions_container.add_child(action_row)
	_sessions_container.add_child(_spacer())
	var idx := 1
	for session: Dictionary in sessions:
		var session_id: int = session["id"]
		var last_played: String = _sessions().call("format_datetime", str(session["last_played"]))
		var row := HBoxContainer.new()
		row.add_theme_constant_override("separation", 12)
		var session_button = CyberButton.new()
		session_button.main_text = "[%02d] %s" % [idx, tr(str(session["character"]))]
		session_button.sub_text = "%s %d   |   %s %d   |   %s" % [tr("Level"), session["current_level"], tr("Score"), session["total_score"], last_played]
		session_button.index_text = "00"
		session_button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		session_button.custom_minimum_size = Vector2(0, 68)
		session_button.pressed.connect(func() -> void: _on_session_selected(session_id, session))
		row.add_child(session_button)
		var delete_button = CyberButton.new()
		delete_button.main_text = "✕"
		delete_button.sub_text = "// DEL"
		delete_button.index_text = "!"
		delete_button.custom_minimum_size = Vector2(70, 68)
		delete_button.add_theme_color_override("font_color", Color(1, 0.3, 0.45, 1))
		delete_button.pressed.connect(func() -> void: _on_delete_one_pressed(session_id))
		row.add_child(delete_button)
		_sessions_container.add_child(row)
		_sessions_container.add_child(_spacer())
		idx += 1


func _spacer() -> Control:
	var spacer := Control.new()
	spacer.custom_minimum_size = Vector2(0, 10)
	return spacer


func _make_delete_button(text: String) -> Control:
	var button = CyberButton.new()
	button.main_text = text
	button.sub_text = "// SYSTEM PURGE"
	button.index_text = "!!"
	button.custom_minimum_size = Vector2(200, 44)
	button.add_theme_color_override("font_color", Color(1, 0.4, 0.5, 1))
	return button


## Asks to confirm deleting one save.
func _on_delete_one_pressed(session_id: int) -> void:
	_confirm_label.text = tr("Delete this saved game?") + "\n" + tr("This cannot be undone.")
	_confirm_popup.set_meta("delete_mode", "one")
	_confirm_popup.set_meta("delete_session_id", session_id)
	_continue_popup.visible = false
	_show_popup_animated(_confirm_popup)
	_focus_confirm("NoButton")


## Asks to confirm deleting every save.
func _on_delete_all_pressed() -> void:
	_confirm_label.text = tr("Delete ALL saved games?") + "\n" + tr("This cannot be undone.")
	_confirm_popup.set_meta("delete_mode", "all")
	_continue_popup.visible = false
	_show_popup_animated(_confirm_popup)
	_focus_confirm("NoButton")


## Asks to confirm continuing the chosen save.
func _on_session_selected(session_id: int, session_data: Dictionary) -> void:
	var last_played: String = _sessions().call("format_datetime", str(session_data["last_played"]))
	_confirm_label.text = "%s  |  %s %d\n%s\n%s: %s" % [session_data["character"], tr("Level"),
		session_data["current_level"], tr("Continue this game?"), tr("Last played"), last_played]
	_confirm_popup.set_meta("delete_mode", "none")
	_confirm_popup.set_meta("session_id", session_id)
	_confirm_popup.set_meta("session_data", session_data)
	_continue_popup.visible = false
	_show_popup_animated(_confirm_popup)
	_focus_confirm("YesButton")


func _focus_confirm(button_name: String) -> void:
	var button := _confirm_popup.get_node_or_null("VBoxContainer/ButtonContainer/" + button_name) as Button
	if button != null:
		button.call_deferred("grab_focus")


## Runs whatever the confirmation popup was opened for: delete one, delete all, or continue a save.
func confirm_action() -> void:
	var mode: String = _confirm_popup.get_meta("delete_mode", "none")
	var sessions := _sessions()
	if mode == "one":
		sessions.call("delete_session", int(_confirm_popup.get_meta("delete_session_id")))
		_confirm_popup.visible = false
		if sessions.call("has_sessions"):
			_populate_sessions()
			_continue_popup.visible = true
			_focus_first_session_button()
		else:
			close_empty_history()
		return
	if mode == "all":
		sessions.call("delete_all_sessions")
		close_empty_history()
		return
	var session_id := int(_confirm_popup.get_meta("session_id"))
	var data: Dictionary = _confirm_popup.get_meta("session_data")
	if not sessions.call("load_session", session_id):
		WorldNavigation.show_save_error(self)
		return
	# Older sessions may point at the removed tutorial (0) or retired missions; the catalog clamps them.
	var level_number := LevelCatalog.clamp_number(int(data["current_level"]))
	# The squad is rebuilt from progress, so the saved character is honoured only if unlocked by this mission.
	CampaignProgress.prepare_mission(level_number, str(data["character"]))
	var error: Array = []
	var level_scene := WorldNavigation.resume_path(session_id, level_number, str(data["character"]), error)
	if level_scene.is_empty():
		WorldNavigation.show_save_error(self)
		return
	_confirm_popup.visible = false
	LoadingScreen.load_scene(get_tree(), level_scene)


## Cancels the confirmation and returns to the list.
func cancel_action() -> void:
	_confirm_popup.visible = false
	_continue_popup.visible = true
	_focus_first_session_button()


## Deleting the final save, or purging all, returns to the plain main menu.
func close_empty_history() -> void:
	close_all()
	if _continue_button != null:
		_continue_button.visible = false
	var menu := get_parent()
	if is_inside_tree() and menu != null and menu.has_method("restore_main_menu_focus"):
		menu.call("restore_main_menu_focus")
	elif is_inside_tree() and menu != null and menu.has_method("restore_main_menu_focus"):
		menu.call("restore_main_menu_focus")


## Starts a new campaign and opens the deployment cutscene, or shows the storage error.
func confirm_new_game() -> void:
	_new_game_popup.visible = false
	var session_id := CampaignProgress.start_new_campaign()
	if session_id <= 0:
		var sessions := _sessions()
		var stored := "" if sessions == null else str(sessions.get("last_storage_error"))
		var dialog := AcceptDialog.new()
		dialog.dialog_text = stored if not stored.is_empty() \
			else "Your campaign could not be created. Check your connection and sign-in, then try again."
		add_child(dialog)
		dialog.confirmed.connect(dialog.queue_free)
		dialog.canceled.connect(dialog.queue_free)
		dialog.popup_centered()
		return
	LoadingScreen.load_scene(get_tree(), "res://scenes/main_menu/deployment_cutscene.tscn")


func cancel_new_game() -> void:
	_new_game_popup.visible = false


## Focuses the first usable session card, or the Back button when there is none.
func _focus_first_session_button() -> void:
	if _sessions_container == null:
		return
	for child in _sessions_container.get_children():
		if child is HBoxContainer:
			for c in child.get_children():
				if c is Control and _can_focus_session_control(c):
					c.call_deferred("grab_focus")
					return
		elif child is Control and _can_focus_session_control(child):
			child.call_deferred("grab_focus")
			return
	if _continue_popup != null:
		var back := _continue_popup.get_node_or_null("VBoxContainer/BackButton") as Button
		if back != null:
			back.call_deferred("grab_focus")


static func _can_focus_session_control(control: Control) -> bool:
	if not control.is_inside_tree() or not control.is_visible_in_tree() \
			or control.is_queued_for_deletion() or control.focus_mode == Control.FOCUS_NONE:
		return false
	if control.get("is_disabled") != null:
		return not bool(control.get("is_disabled"))
	return control is Button and not (control as Button).disabled
