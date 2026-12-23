class_name CyberVictoryScorecard
extends CanvasLayer
## Post-mission results terminal: combat grade (S / A / B), score and combo, the fanfare, the
## save-status line with Retry, and navigation (Continue to the world, Replay, Level select, Main
## menu). Port of CyberVictoryScorecard.cs. Saving is synchronous here, so the "pending" state of the
## C# version only exists for the instant of the call; navigation stays blocked until the save is
## confirmed or the campaign has none.

var _root_panel: Control
var _title_label: Label
var _rank_label: Label
var _score_label: Label
var _combo_label: Label
var _operative_label: Label
var _replay_btn: Button
var _level_select_btn: Button
var _main_menu_btn: Button
var _jingle_player: AudioStreamPlayer
var _continue_btn: Button
var _preview_btn: Button
var _save_label: Label
var _retry_save_btn: Button
var _next_mission := 0
var _navigating := false
var _save_configured := false
var _save_pending := false
var _save_result: CampaignSettlement.CompletionSaveResult
var _save_mission := 0
var _save_score := 0
var _save_session := 0
var _run_token := ""
var _previous_mouse_mode: Input.MouseMode
var _previous_prompt_visible := true


## Resolves the terminal controls and adds the save-status label and Retry button. Detached scene
## tests skip the live global prompt lookup.
func _ready() -> void:
	_previous_mouse_mode = Input.mouse_mode
	if is_inside_tree():
		var global := get_node_or_null("/root/Global")
		var prompt: Variant = global.get("_prompt_label") if global != null else null
		if prompt is CanvasItem:
			_previous_prompt_visible = (prompt as CanvasItem).is_visible_in_tree()
	_root_panel = get_node_or_null("RootPanel")
	_title_label = get_node_or_null("RootPanel/MainVBox/TitleLabel")
	_rank_label = get_node_or_null("RootPanel/MainVBox/RankPanel/RankLabel")
	_score_label = get_node_or_null("RootPanel/MainVBox/StatsGrid/ScoreLabel")
	_combo_label = get_node_or_null("RootPanel/MainVBox/StatsGrid/ComboLabel")
	_operative_label = get_node_or_null("RootPanel/MainVBox/StatsGrid/OperativeLabel")
	_replay_btn = get_node_or_null("RootPanel/MainVBox/ButtonsHBox/ReplayBtn")
	_level_select_btn = get_node_or_null("RootPanel/MainVBox/ButtonsHBox/LevelSelectBtn")
	_main_menu_btn = get_node_or_null("RootPanel/MainVBox/ButtonsHBox/MainMenuBtn")
	_jingle_player = get_node_or_null("JinglePlayer")
	_continue_btn = get_node_or_null("RootPanel/MainVBox/ContinueBtn")
	_preview_btn = get_node_or_null("RootPanel/MainVBox/PreviewBtn")
	var box: VBoxContainer = get_node_or_null("RootPanel/MainVBox")
	if box != null:
		_save_label = Label.new()
		_save_label.name = "SaveStatus"
		_save_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		_save_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		box.add_child(_save_label)
		box.move_child(_save_label, 2)
		_retry_save_btn = Button.new()
		_retry_save_btn.name = "RetrySave"
		_retry_save_btn.text = "RETRY SAVE"
		_retry_save_btn.visible = false
		_retry_save_btn.pressed.connect(_persist_completion)
		box.add_child(_retry_save_btn)
		box.move_child(_retry_save_btn, 3)
	if _preview_btn != null:
		_preview_btn.pressed.connect(_on_preview_pressed)
	if _continue_btn != null:
		_continue_btn.pressed.connect(_on_continue_pressed)
	if _replay_btn != null:
		_replay_btn.pressed.connect(_on_replay_pressed)
	if _level_select_btn != null:
		_level_select_btn.pressed.connect(_on_level_select_pressed)
	if _main_menu_btn != null:
		_main_menu_btn.pressed.connect(_on_main_menu_pressed)
	if _root_panel != null:
		_root_panel.visible = false


## Shows the victory scorecard, grades the run and plays the fanfare.
func show_scorecard(score: int, max_combo: int, operative: String = "KAITO KUROGANE // CYBER SHOGUN") -> void:
	_render_scorecard(score, max_combo, operative, 0)


## Progression entry point with an explicit next mission.
func show_mission_scorecard(score: int, max_combo: int, operative: String, next_mission: int) -> void:
	_render_scorecard(score, max_combo, operative, next_mission)


## Act II finale results (Mission 7, The Foundry Forge).
func show_act_ii_scorecard(score: int, max_combo: int, operative: String) -> void:
	_render_scorecard(score, max_combo, operative, 0)
	if _title_label != null:
		_title_label.text = "ACT II COMPLETE"


## Finale results return to exploration after the aftermath and keep Replay.
func show_campaign_complete_scorecard(score: int, max_combo: int, operative: String) -> void:
	_render_scorecard(score, max_combo, operative, 0)
	if _title_label != null:
		_title_label.text = "CAMPAIGN COMPLETE"


## Act I results return to extraction; the Act II opening belongs to Mission 5's entrance.
func show_act_scorecard(score: int, max_combo: int, operative: String) -> void:
	_render_scorecard(score, max_combo, operative, 0)
	if _title_label != null:
		_title_label.text = "ACT I COMPLETE"


## Renders the captured results and shows Continue. Grade: S needs score >= 120 and combo >= 3;
## A needs score >= 50 or combo >= 2; otherwise B.
func _render_scorecard(score: int, max_combo: int, operative: String, next_mission: int) -> void:
	if _root_panel == null:
		return
	if _title_label != null:
		_title_label.text = "MISSION COMPLETE"
	if _preview_btn != null:
		_preview_btn.visible = false
	_next_mission = next_mission if next_mission > 0 and next_mission <= LevelCatalog.count() else 0
	# Every result, including act/finale results, returns to the committed nearby extraction.
	if _continue_btn != null:
		_continue_btn.visible = true
		_continue_btn.text = WorldText.get_text("Return to Neo-Los Angeles")
	_refresh_save_status()
	_root_panel.visible = true
	var global := get_node_or_null("/root/Global")
	if is_inside_tree():
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
		if global != null:
			global.call("set_control_prompt_visible", false)
		var focus_target := _continue_btn if _next_mission > 0 else _replay_btn
		if focus_target != null:
			focus_target.grab_focus()
	var rank_text := "B RANK // OPERATIVE"
	var rank_color := Color(0.9, 0.4, 0.9, 1)
	if score >= 120 and max_combo >= 3:
		rank_text = "S RANK // FLAWLESS"
		rank_color = Color(1.0, 0.85, 0.1, 1)
	elif score >= 50 or max_combo >= 2:
		rank_text = "A RANK // VANGUARD"
		rank_color = Color(0, 0.94, 1, 1)
	if _rank_label != null:
		_rank_label.text = rank_text
		_rank_label.modulate = rank_color
	if _score_label != null:
		WildfireText.set_text(_score_label, "text", "UI_CYBERVICTORYSCORECARD_RENDERSCORECARD_EF1F4E5A", "FINAL SCORE: {0} PTS", [score])
	if _combo_label != null:
		WildfireText.set_text(_combo_label, "text", "UI_CYBERVICTORYSCORECARD_RENDERSCORECARD_D0D59A16", "PEAK COMBO: {0}x STRIKE", [max_combo])
	if _operative_label != null:
		WildfireText.set_text(_operative_label, "text", "UI_CYBERVICTORYSCORECARD_RENDERSCORECARD_DF6F8A63", "OPERATIVE: {0}", [WildfireText.display_value(operative, true)])
	if is_inside_tree():
		if _jingle_player != null:
			_jingle_player.play()
		# Results bed under the scorecard, 8 dB lower while the fanfare plays.
		if global != null:
			var length := 3.0
			if _jingle_player != null and _jingle_player.stream != null:
				length = _jingle_player.stream.get_length()
			global.call("play_results_score", length)
		_root_panel.modulate = Color(1, 1, 1, 0)
		_root_panel.scale = Vector2(0.95, 0.95)
		var tween := create_tween()
		tween.tween_property(_root_panel, "modulate:a", 1.0, 0.25)
		tween.parallel().tween_property(_root_panel, "scale", Vector2.ONE, 0.25)
	else:
		_root_panel.modulate = Color(1, 1, 1, 1)
		_root_panel.scale = Vector2.ONE


## Returns to the extraction saved with settlement. The last mission's results lead to the credits once.
func _on_continue_pressed() -> void:
	if not is_inside_tree() or _navigating or not _can_leave_results():
		return
	_navigate(CampaignCredits.SCENE_PATH if _save_configured and _save_mission >= LevelCatalog.count() else WorldCatalog.SCENE)


## Reloads the still-current mission, after storing "resume this mission" in the world record.
func _on_replay_pressed() -> void:
	if not is_inside_tree() or _navigating or not _can_leave_results():
		return
	_navigating = true
	if _save_session > 0:
		var state := WorldStorage.load_active(_save_session, LevelCatalog.clamp_number(_save_mission + 1))
		if state != null:
			var next := state.copy()
			next.resume = "mission"
			next.mission = _save_mission
			var error := WorldStorage.save_record(_save_session, next)
			if not error.is_empty():
				_navigating = false
				WorldNavigation.show_save_error(self)
				return
	if not is_inside_tree():
		return
	get_tree().paused = false
	get_tree().reload_current_scene()


## Returns to the mission selector.
func _on_level_select_pressed() -> void:
	if _can_leave_results():
		_navigate("res://scenes/main_menu/level_selection.tscn")


## Returns to the main menu.
func _on_main_menu_pressed() -> void:
	_navigate("res://scenes/main_menu/main_menu.tscn")


## Compatibility action for older result scenes; same saved extraction route.
func _on_preview_pressed() -> void:
	_on_continue_pressed()


## Blocks repeated navigation and releases any legacy pause before changing scene.
func _navigate(path: String) -> void:
	if not is_inside_tree() or _navigating:
		return
	_navigating = true
	(func() -> void:
		if not is_inside_tree():
			return
		get_tree().paused = false
		get_tree().change_scene_to_file(path)).call_deferred()


## Captures one extraction snapshot and saves it while the aftermath plays. Only the first call counts.
func configure_completion(mission: int, score: int, run_token: String, session_id: int) -> void:
	if _save_configured:
		return
	_save_configured = true
	_save_mission = mission
	_save_score = score
	_run_token = run_token
	_save_session = session_id
	_persist_completion()


## Forward navigation is allowed only after a confirmed settlement, or in direct play with no campaign.
func _can_leave_results() -> bool:
	return not _save_configured or (not _save_pending and (_save_result == null or _save_result.status != CampaignSettlement.CompletionSaveStatus.FAILED))


## Saves the completion (also the Retry button). A retry reuses the captured run token, so a lost
## answer can never award the rewards twice.
func _persist_completion() -> void:
	if not _save_configured or _save_pending:
		return
	_save_pending = true
	_refresh_save_status()
	_save_result = CampaignProgress.complete_mission(_save_mission, _save_score, _run_token, _save_session)
	_save_pending = false
	_refresh_save_status()


## Shows the saved / failed / direct-play status beside the results and gates the navigation buttons.
func _refresh_save_status() -> void:
	var S := CampaignSettlement.CompletionSaveStatus
	if _save_label != null:
		if not _save_configured:
			_save_label.text = ""
		elif _save_pending:
			_save_label.text = "SAVING CAMPAIGN…"
		elif _save_result != null and _save_result.status == S.SAVED:
			_save_label.text = "CAMPAIGN SAVED"
		elif _save_result != null and _save_result.status == S.NO_ACTIVE_CAMPAIGN:
			_save_label.text = "DIRECT PLAY // NO ACTIVE CAMPAIGN"
		else:
			_save_label.text = "SAVE NOT CONFIRMED // RETRY SAVE OR RETURN TO MAIN MENU"
	if _retry_save_btn != null:
		_retry_save_btn.visible = not _save_pending and _save_result != null and _save_result.status == S.FAILED
	for button in [_continue_btn, _replay_btn, _level_select_btn, _preview_btn]:
		if button != null:
			button.disabled = not _can_leave_results()


## Handles pointer and direct touch before Global's legacy mouse suppression consumes them.
func _input(input: InputEvent) -> void:
	var prompts := get_node_or_null("/root/InputPromptService")
	if prompts != null:
		prompts.call("observe_input", input)
	if _root_panel == null or not _root_panel.visible or not is_inside_tree() or _navigating:
		return
	var point := Vector2.ZERO
	if input is InputEventScreenTouch and (input as InputEventScreenTouch).pressed:
		point = (input as InputEventScreenTouch).position
	elif input is InputEventMouseButton and (input as InputEventMouseButton).pressed and (input as InputEventMouseButton).button_index == MOUSE_BUTTON_LEFT:
		point = (input as InputEventMouseButton).position
	else:
		return
	for button in [_continue_btn, _preview_btn, _replay_btn, _level_select_btn, _main_menu_btn, _retry_save_btn]:
		if button == null or not button.visible or button.disabled or not button.get_global_rect().has_point(point):
			continue
		get_viewport().set_input_as_handled()
		button.pressed.emit()
		return


## Restores the gameplay cursor policy when the results overlay leaves.
func _exit_tree() -> void:
	Input.mouse_mode = _previous_mouse_mode
	var global := get_node_or_null("/root/Global")
	if global != null:
		global.call("set_control_prompt_visible", _previous_prompt_visible)
