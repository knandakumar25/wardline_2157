class_name TestNamesWithoutNumbers
extends GdUnitTestSuite
const ART := preload("res://tests/support/cutscene_art.gd")  # Cutscene art may await SpriteCook regeneration.
## Mission 5 runtime contracts: deployment, protected terminals, checkpoint recovery, pause and final results.

const SCENE := "res://scenes/gameplay/level5.tscn"


func _mission() -> Node:
	## Each test owns a fresh scene, with no saved session and no shared mission ledger.
	var mission: Node = load(SCENE).instantiate()
	add_child(mission)
	return mission


func _advance_to_core(mission: Node) -> void:
	## Simulate designated defeat notifications and completed operative devices before testing the core lifecycle.
	for id in ["service1", "service2"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "phase")
	for id in ["hall1", "hall2", "hall3"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "signal")
	for id in ["utility1", "utility2", "utility3"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "coolant")
	mission.call("commit_objective", "maintenance")
	for record in range(1, 4):
		for suffix in ["a", "b"]:
			mission.call("try_complete_combat_event", "encounter:archive%d%s" % [record, suffix])
		mission.call("commit_objective", "record:%d" % record)


func test_surya_cannot_be_fielded_and_records_have_no_hurtbox() -> void:
	## Both player direct swaps and the visible squad strip must respect mission deployment.
	var mission := _mission()
	var player: Node = mission.get_node("Actors/CyberShogun")
	assert_bool(player.call("swap_operative", "Surya Prime")).is_false()
	for index in range(1, 4):
		var terminal: Node = mission.get_node("Actors/Terminalrecord_%d" % index)
		assert_bool(terminal.has_method("take_damage")).is_false()
		assert_bool(terminal.call("try_interact")).is_false()
	assert_int(mission.call("fragment_total")).is_equal(3)
	var title_card: Node = mission.get_node("MissionHUD/HUDRoot/TitleCard")
	assert_str(title_card.get_node("ActHeading").text).contains("ACT II")
	assert_str(title_card.get_node("MissionHeading").text).contains("NAMES WITHOUT NUMBERS")
	mission.free()


func test_context_terminals_require_proximity_and_completed_defenders() -> void:
	## An authenticated terminal accepts once in range; remote and premature requests never advance recovery.
	var mission := _mission()
	var terminal: Node2D = mission.get_node("Actors/Terminalisolate")
	assert_bool(terminal.call("try_interact")).is_false()
	_advance_to_core(mission)
	assert_bool(terminal.call("try_interact")).is_false()
	var player: Node2D = mission.get_node("Actors/CyberShogun")
	player.position = terminal.position + Vector2(0, -46)
	assert_bool(terminal.call("try_interact")).is_true()
	assert_bool(terminal.call("try_interact")).is_false()
	assert_bool(mission.call("commit_objective", "defense:2")).is_false()
	assert_bool(mission.call("commit_objective", "extract")).is_false()
	mission.free()


func test_pointer_and_touch_operate_only_a_ready_nearby_console() -> void:
	## Synthetic pointer events follow the real terminal hit region; distant or locked consoles cannot be tapped.
	for use_touch in [false, true]:
		var mission := _mission()
		_advance_to_core(mission)
		var terminal: Node2D = mission.get_node("Actors/Terminalisolate")
		var point := terminal.get_global_transform_with_canvas() * Vector2(0, -60)
		var input: InputEvent
		if use_touch:
			var touch := InputEventScreenTouch.new()
			touch.pressed = true
			touch.position = point
			input = touch
		else:
			var mouse := InputEventMouseButton.new()
			mouse.pressed = true
			mouse.button_index = MOUSE_BUTTON_LEFT
			mouse.position = point
			input = mouse
		terminal.call("_input", input)
		assert_bool(mission.call("has_objective", "isolate")).is_false()
		mission.get_node("Actors/CyberShogun").position = terminal.position + Vector2(0, -46)
		terminal.call("_input", input)
		terminal.call("_input", input)
		assert_bool(mission.call("has_objective", "isolate")).is_true()
		mission.free()


func test_each_defense_stage_resets_incomplete_attempt_and_retains_prior_stages() -> void:
	## Defeat recovery clears transient actors and rebuilds only the interrupted finite stage, preserving completed records.
	for stage in range(1, 4):
		var mission := _mission()
		_advance_to_core(mission)
		var player: Node2D = mission.get_node("Actors/CyberShogun")
		player.position = Vector2(19800, 554)
		mission.call("_physics_process", 0.016)
		mission.call("commit_objective", "isolate")
		for previous in range(1, stage):
			mission.call("try_complete_combat_event", "encounter:core%d" % previous)
			mission.call("commit_objective", "defense:%d" % previous)
		mission.call("_physics_process", 0.016)
		var formation: Node = mission.get_node("Actors/Formationcore%d" % stage)
		assert_bool(formation.get("active")).is_true()
		player.call("take_damage", 99999.0, Vector2.ZERO)
		await await_millis(1200)
		assert_bool(mission.call("has_objective", "record:3")).is_true()
		for previous in range(1, stage):
			assert_bool(mission.call("has_objective", "defense:%d" % previous)).is_true()
		assert_bool(mission.call("has_objective", "defense:%d" % stage)).is_false()
		assert_vector(player.position).is_equal_approx(Vector2(19800, 550), Vector2(8, 10))
		assert_int(formation.call("living_members")).is_equal(3)
		mission.free()


func test_archive_defenders_spawn_above_solid_stairs_and_galleries() -> void:
	## Actual enemy bodies must stay outside structural collision so real melee can reach every mandatory defender.
	var mission := _mission()
	for id in ["service1", "service2"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "phase")
	for id in ["hall1", "hall2", "hall3"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "signal")
	for id in ["utility1", "utility2", "utility3"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "coolant")
	mission.call("commit_objective", "maintenance")
	for record in range(1, 4):
		for suffix in ["a", "b"]:
			var formation: Node = mission.get_node("Actors/Formationarchive%d%s" % [record, suffix])
			formation.call("activate")
			assert_int(formation.call("living_members")).is_equal(3)
			for enemy in formation.get_children():
				for platform in mission.get_node("PalaceGeometry").get_children():
					if not platform is StaticBody2D or platform.get("one_way") == true:
						continue
					var bounds := Rect2(platform.position, platform.get("size"))
					assert_bool(bounds.has_point(enemy.global_position + Vector2(0, -1))).is_false()
				enemy.call("take_damage", 1000.0)
		assert_bool(mission.call("commit_objective", "record:%d" % record)).is_true()
	mission.free()


func test_pause_blocks_context_and_mission_progress() -> void:
	## Paused gameplay cannot consume fresh context input or advance a recovery stage.
	var mission := _mission()
	get_tree().paused = true
	assert_bool(mission.call("commit_objective", "phase")).is_false()
	mission.call("_physics_process", 0.016)
	assert_bool(mission.call("has_objective", "phase")).is_false()
	get_tree().paused = false
	mission.free()


func test_mission_five_epilogue_precedes_results_without_new_progression() -> void:
	if not ART.available("res://scripts/ui/names_without_numbers_aftermath_stage.gd", self):
		return  # Playback needs art awaiting SpriteCook regeneration (docs/ART_REGENERATION.md).
	## Extraction freezes the mission and captures its score; the epilogue hands off once to the existing terminal card.
	var mission := _mission()
	_advance_to_core(mission)
	mission.call("commit_objective", "isolate")
	for stage in range(1, 4):
		mission.call("try_complete_combat_event", "encounter:core%d" % stage)
		mission.call("commit_objective", "defense:%d" % stage)
	assert_bool(mission.call("commit_objective", "commit")).is_true()
	assert_bool(mission.call("commit_objective", "extract")).is_true()
	assert_bool(mission.call("commit_objective", "extract")).is_false()
	await get_tree().process_frame
	await get_tree().process_frame
	var overlay: Node = mission.get_node("NamesWithoutNumbersAftermath")
	assert_bool(mission.get_node("Actors/CyberShogun").can_process()).is_false()
	assert_bool(mission.get_node("CyberVictoryScorecard/RootPanel").visible).is_false()
	var captured_points: int = mission.get_node("GameManager").get("points")
	overlay.call("finish")
	await get_tree().process_frame
	await get_tree().process_frame
	var card: Node = mission.get_node("CyberVictoryScorecard/RootPanel/MainVBox")
	assert_bool(mission.get_node("CyberVictoryScorecard/RootPanel").visible).is_true()
	assert_str(card.get_node("TitleLabel").text).is_equal("MISSION COMPLETE")
	assert_str(card.get_node("StatsGrid/ScoreLabel").text).is_equal("FINAL SCORE: %d PTS" % captured_points)
	assert_bool(card.get_node("ContinueBtn").visible).is_true()
	assert_str(card.get_node("ContinueBtn").text).is_equal(tr("Return to Neo-Los Angeles"))
	assert_bool(card.get_node("PreviewBtn").visible).is_false()
	assert_bool(card.get_node("ButtonsHBox/ReplayBtn").visible).is_true()
	assert_bool(card.get_node("ButtonsHBox/LevelSelectBtn").visible).is_true()
	assert_bool(card.get_node("ButtonsHBox/MainMenuBtn").visible).is_true()
	assert_str(mission.get_node("PalaceGeometry/AccessStatus").text).contains("ACCEPTED")
	mission.free()
