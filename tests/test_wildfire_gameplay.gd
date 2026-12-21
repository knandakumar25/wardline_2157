class_name TestWildfireGameplay
extends GdUnitTestSuite
const ART := preload("res://tests/support/cutscene_art.gd")  # Cutscene art may await SpriteCook regeneration.
## Real scene tests for local safety, shield logic, transient cleanup, repeat events and device-aware lessons.


func _mission() -> Node:
	## Fresh solo Shogun route; this suite explicitly skips the independently covered cinematic.
	var catalog = load("res://scripts/managers/level_catalog_bridge.gd").new()
	catalog.prepare_mission(2)
	var mission := scene_runner("res://scenes/gameplay/level2.tscn").scene()
	mission.get_node("ConcreteWildfireIntro").call("finish")
	return mission


func _defeat(mission: Node, id: String) -> void:
	## Defeat the actual authored members, exercising their production callbacks and completion ledger.
	var encounter := mission.get_node("Actors/Encounter_" + id)
	encounter.call("activate")
	for enemy in encounter.get_children():
		if enemy.has_method("take_damage"):
			enemy.call("take_damage", 1000.0)


func test_encounter_boundaries_and_completed_groups_never_respawn() -> void:
	## No group is globally awake; crossing one local boundary activates just that formation.
	var mission := _mission()
	var encounter := mission.get_node("Actors/Encounter_road-parry")
	assert_bool(encounter.get("active")).is_false()
	mission.get_node("Actors/CyberShogun").position = Vector2(800, 554)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(encounter.get("active")).is_true()
	assert_bool(mission.get_node("Actors/Encounter_road-dash").get("active")).is_false()
	_defeat(mission, "road-parry")
	await get_tree().process_frame
	encounter.call("reset_incomplete")
	encounter.call("activate")
	assert_bool(encounter.call("completed")).is_true()
	assert_int(encounter.get_child_count()).is_equal(0)
	mission.free()


func test_rescue_requires_combat_and_fire_then_permanently_secures_route() -> void:
	## Dousing alone cannot release civilians. Once combat is cleared, the route can never reignite beneath them.
	var mission := _mission()
	var fire := mission.get_node("Actors/ResidentialRouteFire")
	var group := mission.get_node("Actors/Rescue_residential")
	fire.call("receive_ability", "douse", fire.position + Vector2(-180, -50), 1.0)
	group.call("_physics_process", 0.1)
	assert_bool(group.get("route_secured")).is_false()
	_defeat(mission, "residential-route")
	group.call("_physics_process", 0.1)
	assert_bool(group.get("route_secured")).is_true()
	assert_bool(fire.get("permanently_safe")).is_true()
	fire.call("_physics_process", 12.0)
	assert_bool(fire.get("cleared")).is_true()
	group.call("_physics_process", 6.0)
	group.call("_physics_process", 6.0)
	assert_bool(group.call("evacuated")).is_true()
	assert_int(mission.call("civilian_groups_evacuated")).is_equal(1)
	mission.free()


func test_traversal_fire_reignites_and_wrong_abilities_fail() -> void:
	## Ordinary challenges retain temporary dousing; route-only permanence cannot clear a burning gate for free.
	var mission := _mission()
	var fire := mission.get_node("Actors/FireCorridor1")
	assert_bool(fire.call("secure_for_evacuation")).is_false()
	assert_bool(fire.call("receive_ability", "slam", fire.position, 1.0)).is_false()
	assert_bool(fire.call("receive_ability", "douse", fire.position + Vector2(-200, -50), 1.0)).is_true()
	fire.call("_physics_process", 8.1)
	assert_bool(fire.get("cleared")).is_false()
	mission.free()


func test_battery_shield_relay_duplicates_and_permanent_artillery_stop() -> void:
	## The core ignores all damage until both distinct relays fall; repeated relay signals cannot remove both charges.
	var mission := _mission()
	var battery := mission.get_node("Actors/SiegeBattery")
	var core := battery.get_node("Core")
	core.call("take_damage", 1000.0)
	assert_float(core.get("current_health")).is_equal(210.0)
	var west := battery.get_node("Relay_west")
	west.call("take_damage", 1000.0)
	west.emit_signal("neutralized")
	assert_int(core.get("shield_charges")).is_equal(1)
	assert_bool(mission.get_node("Actors/Encounter_battery-reinforcements").get("active")).is_true()
	battery.get_node("Relay_east").call("take_damage", 1000.0)
	assert_bool(core.call("is_shielded")).is_false()
	core.call("take_damage", 1000.0)
	core.emit_signal("neutralized")
	assert_bool(battery.call("destroyed")).is_true()
	assert_bool(mission.get_node("Actors/Artillery").get("stopped")).is_true()
	assert_bool(mission.call("extraction_ready")).is_false()
	mission.free()


func test_artillery_locks_target_rejects_safe_zones_and_cancels_before_fall() -> void:
	## Warning remains at its original location when the player moves and cannot survive recovery.
	var mission := _mission()
	var artillery := mission.get_node("Actors/Artillery")
	for point in [Vector2(5400, 554), Vector2(5700, 554), Vector2(9800, 554), Vector2(15600, 554), Vector2(28300, 554)]:
		assert_bool(artillery.call("try_warn", point)).is_false()
	assert_bool(artillery.call("try_warn", Vector2(2900, 554))).is_true()
	assert_float(artillery.get("warning_remaining")).is_greater_equal(2.0)
	var target: Vector2 = artillery.get("locked_target")
	var player := mission.get_node("Actors/CyberShogun")
	player.position = Vector2(3000, 554)
	artillery.call("_physics_process", 0.1)
	assert_vector(artillery.get("locked_target")).is_equal(target)
	player.position.y = 3000
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_float(artillery.get("warning_remaining")).is_equal(0.0)
	assert_float(player.position.y).is_less(1000.0)
	mission.free()


func test_recovery_restarts_incomplete_group_without_duplicate_rewards() -> void:
	## A partial group resets its surviving actors but its already awarded member cannot be farmed.
	var mission := _mission()
	var encounter := mission.get_node("Actors/Encounter_road-dash")
	encounter.call("activate")
	encounter.get_child(0).call("take_damage", 1000.0)
	var points: int = mission.get_node("GameManager").get("points")
	mission.get_node("Actors/CyberShogun").position.y = 3000
	await get_tree().physics_frame
	await get_tree().physics_frame
	encounter.call("activate")
	encounter.get_child(0).call("take_damage", 1000.0)
	assert_int(mission.get_node("GameManager").get("points")).is_equal(points)
	mission.free()


func test_recruits_precede_required_gates_and_device_prompts_follow_input() -> void:
	## Lessons remain reachable by solo Shogun and controller instructions do not ask for a keyboard key.
	var mission := _mission()
	var recruit := mission.get_node("Actors/OceanusJoins")
	assert_float(recruit.position.x).is_less(mission.get_node("Actors/FireCorridor1").position.x)
	assert_float(mission.get_node("Actors/TitanJoins").position.x).is_less(mission.get_node("Actors/TitanPracticeRubble").position.x)
	recruit.call("trigger")
	var pad := InputEventJoypadButton.new()
	pad.pressed = true
	pad.button_index = JOY_BUTTON_Y
	recruit.call("_input", pad)
	recruit.call("_physics_process", 0.01)
	assert_str(mission.call("prompt_text")).contains(get_node("/root/InputPromptService").call("get_binding_for_device", "squad_next", true))
	assert_str(mission.call("prompt_text")).not_contains("press Q")
	var touch := InputEventScreenTouch.new()
	touch.pressed = true
	recruit.call("_input", touch)
	recruit.call("_physics_process", 0.01)
	assert_str(mission.call("prompt_text")).contains("Ability")
	mission.free()


func test_extraction_portal_rejects_incomplete_mission() -> void:
	## Walking into the last portal cannot skip rescues, spires, relays or the final barrier.
	var mission := _mission()
	mission.get_node("Actors/CyberShogun").position = Vector2(35100, 554)
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(mission.get("mission_complete")).is_false()
	assert_bool(mission.call("extraction_ready")).is_false()
	mission.free()


func _fall_and_recover(mission: Node) -> void:
	## Exercise the shared production fall path; tests never call a test-only objective-state setter.
	mission.get_node("Actors/CyberShogun").position.y = 3000
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_float(mission.get_node("Actors/CyberShogun").position.y).is_less(1000.0)


func test_complete_objective_chain_survives_recovery_at_every_milestone() -> void:
	if not ART.available("res://scripts/ui/wildfire_aftermath_stage.gd", self):
		return  # Playback needs art awaiting SpriteCook regeneration (docs/ART_REGENERATION.md).
	## Replay the mission's actual callbacks, recovering before/after recruits, rescues, spires, relays and core.
	var mission := _mission()
	var player := mission.get_node("Actors/CyberShogun")
	var catalog = load("res://scripts/managers/level_catalog_bridge.gd").new()
	await _fall_and_recover(mission)
	assert_int(catalog.unlocked_count()).is_equal(1)
	mission.get_node("Actors/OceanusJoins").call("trigger")
	await _fall_and_recover(mission)
	assert_bool(catalog.is_operative_unlocked("Oceanus")).is_true()
	for id in ["residential", "overpass"]:
		_defeat(mission, id + "-route" if id == "residential" else "overpass-exit")
		var fire := mission.get_node("Actors/ResidentialRouteFire" if id == "residential" else "Actors/OverpassRouteFire")
		fire.call("receive_ability", "douse", fire.position + Vector2(-180, -50), 1.0)
		var group := mission.get_node("Actors/Rescue_" + id)
		group.call("_physics_process", 6.0)
		await _fall_and_recover(mission)
		assert_bool(group.call("evacuated")).is_true()
		assert_bool(fire.get("permanently_safe")).is_true()
	assert_int(mission.call("civilian_groups_evacuated")).is_equal(2)
	player.position = Vector2(16000, 554)
	mission.call("_physics_process", 0.01)
	await _fall_and_recover(mission)
	assert_float(player.position.x).is_equal_approx(16000.0, 2.0)
	var count := 0
	for id in ["street", "tower", "courtyard"]:
		_defeat(mission, "spire-" + id)
		mission.call("_physics_process", 0.01)
		var spire := mission.get_node("Actors/BiometricSpire%d" % (count + 1))
		spire.call("take_damage", 1000.0)
		spire.emit_signal("neutralized")
		count += 1
		await _fall_and_recover(mission)
		assert_int(mission.call("spires_disabled")).is_equal(count)
	assert_bool(mission.call("membrane_open")).is_true()
	mission.get_node("Actors/TitanJoins").call("trigger")
	await _fall_and_recover(mission)
	assert_bool(catalog.is_operative_unlocked("Apex Titan")).is_true()
	for wall in ["TitanPracticeRubble", "DefendedRubble"]:
		var barrier := mission.get_node("Actors/" + wall)
		barrier.call("receive_ability", "slam", barrier.position + Vector2(-120, -50), 1.0)
		await _fall_and_recover(mission)
		assert_bool(barrier.get("cleared")).is_true()
	var battery := mission.get_node("Actors/SiegeBattery")
	for relay in ["Relay_west", "Relay_east"]:
		battery.get_node(relay).call("take_damage", 1000.0)
		await _fall_and_recover(mission)
		assert_bool(battery.get_node(relay).get("collected")).is_true()
	battery.get_node("Core").call("take_damage", 1000.0)
	await _fall_and_recover(mission)
	assert_bool(battery.call("destroyed")).is_true()
	assert_bool(mission.get_node("Actors/Artillery").get("stopped")).is_true()
	var wall := mission.get_node("Actors/MembraneRubble")
	wall.call("receive_ability", "slam", wall.position + Vector2(-120, -50), 1.0)
	_defeat(mission, "extraction-guard")
	mission.get_node("Actors/Rescue_extraction").call("_physics_process", 6.0)
	await _fall_and_recover(mission)
	assert_int(mission.call("civilian_groups_evacuated")).is_equal(3)
	assert_bool(mission.call("extraction_ready")).is_true()
	for id in ["road-parry", "road-dash", "residential-roofs", "overpass-center", "compound-approach"]:
		assert_bool(mission.call("has_combat_event", "encounter:" + id)).is_false()
	var manager := mission.get_node("GameManager")
	manager.set("points", 150)
	player.emit_signal("combo_changed", 4)
	player.position = Vector2(35100, 554)
	mission.call("_physics_process", 0.01)
	mission.call("_physics_process", 0.01)
	assert_bool(mission.get("mission_complete")).is_true()
	await get_tree().process_frame
	var overlay := mission.get_node("WildfireAftermath")
	overlay.set_process(false)
	assert_int(mission.find_children("WildfireAftermath", "", false, false).size()).is_equal(1)
	assert_bool(player.can_process()).is_false()
	assert_bool(mission.get_node("CanvasLayer/PauseMenu").can_process()).is_false()
	assert_bool(mission.get_node("MissionHUD").visible).is_false()
	assert_bool(mission.get_node("AudioStreamPlayer").playing).is_false()
	var frozen: Vector2 = player.position
	var health: float = player.get("current_health")
	for _frame in range(5):
		await get_tree().physics_frame
	assert_vector(player.position).is_equal(frozen)
	assert_float(player.get("current_health")).is_equal(health)
	# External mutations cannot rewrite the immutable extraction snapshot.
	manager.set("points", 999)
	player.emit_signal("combo_changed", 20)
	overlay.call("finish")
	overlay.call("finish")
	await get_tree().process_frame
	var card := mission.get_node("CyberVictoryScorecard")
	assert_bool(card.get_node("RootPanel").visible).is_true()
	assert_str(card.get_node("RootPanel/MainVBox/StatsGrid/ScoreLabel").text).contains("150 PTS")
	assert_str(card.get_node("RootPanel/MainVBox/StatsGrid/ComboLabel").text).contains("4x STRIKE")
	assert_bool(card.get_node("RootPanel/MainVBox/ContinueBtn").visible).is_true()
	mission.free()


func test_defeat_cancels_projectiles_and_restarts_incomplete_encounters() -> void:
	## The delayed death path cancels all pending damage before its timer, preserving the same scene and recruits.
	var mission := _mission()
	var encounter := mission.get_node("Actors/Encounter_road-parry")
	encounter.call("activate")
	var gunner := encounter.get_child(0)
	mission.call("launch_round", Vector2(1000, 550), Vector2.RIGHT, gunner)
	mission.get_node("Actors/Artillery").call("try_warn", Vector2(2900, 554))
	mission.get_node("Actors/CyberShogun").call("take_damage", 10000.0, Vector2.ZERO)
	assert_bool(mission.get("gameplay_suspended")).is_true()
	assert_float(mission.get_node("Actors/Artillery").get("warning_remaining")).is_equal(0.0)
	await get_tree().create_timer(1.1).timeout
	assert_bool(mission.get("gameplay_suspended")).is_false()
	assert_float(mission.get_node("Actors/CyberShogun").get("current_health")).is_greater(0.0)
	assert_int(get_tree().get_nodes_in_group("wildfire_rounds").size()).is_equal(0)
	assert_bool(encounter.get("active")).is_false()
	assert_bool(mission.get("arrival_active")).is_false()
	mission.free()


func test_gunner_round_uses_existing_parry_and_swept_cover_collision() -> void:
	## Real round collision reflects to the gunner through TakeDamageFrom; concrete blocks a second swept shot.
	var mission := _mission()
	var player := mission.get_node("Actors/CyberShogun")
	var encounter := mission.get_node("Actors/Encounter_road-parry")
	encounter.call("activate")
	var gunner := encounter.get_child(0)
	player.position = Vector2(800, 554)
	player.call("trigger_signature_ability")
	var health: float = player.get("current_health")
	mission.call("launch_round", Vector2(790, 554), Vector2.RIGHT, gunner)
	for frame in range(4):
		await get_tree().physics_frame
	assert_float(gunner.get("health")).is_equal(35.0)
	assert_float(player.get("current_health")).is_equal(health)
	mission.call("launch_round", Vector2(880, 550), Vector2.RIGHT, gunner)
	for frame in range(5):
		await get_tree().physics_frame
	assert_int(get_tree().get_nodes_in_group("wildfire_rounds").size()).is_equal(0)
	mission.free()


func test_new_systems_remain_inactive_until_natural_arrival_handoff() -> void:
	## New components must honor the same freeze contract for natural completion as for Skip.
	var mission := scene_runner("res://scenes/gameplay/level2.tscn").scene()
	var encounter := mission.get_node("Actors/Encounter_road-parry")
	var artillery := mission.get_node("Actors/Artillery")
	var rescue := mission.get_node("Actors/Rescue_residential")
	assert_bool(encounter.can_process()).is_false()
	assert_bool(artillery.can_process()).is_false()
	assert_bool(rescue.can_process()).is_false()
	assert_int(encounter.get_child_count()).is_equal(0)
	mission.get_node("ConcreteWildfireIntro").call("seek", 60.0)
	mission.get_node("ConcreteWildfireIntro").call("_process", 0.1)
	assert_bool(mission.get("arrival_active")).is_false()
	assert_bool(encounter.can_process()).is_true()
	assert_bool(artillery.can_process()).is_true()
	assert_bool(rescue.can_process()).is_true()
	assert_bool(encounter.get("active")).is_false()
	assert_bool(rescue.get("route_secured")).is_false()
	mission.free()


func test_overpass_checkpoint_requires_shelter_safety() -> void:
	## Sprinting past the shelter cannot activate its checkpoint while its designated guards/fire remain active.
	var mission := _mission()
	var player := mission.get_node("Actors/CyberShogun")
	var shrine := mission.get_node("Actors/ShrineOverpass")
	player.position = Vector2(16000, 554)
	mission.call("_physics_process", 0.01)
	assert_bool(shrine.get("activated")).is_false()
	_defeat(mission, "overpass-exit")
	var fire := mission.get_node("Actors/OverpassRouteFire")
	fire.call("receive_ability", "douse", fire.position + Vector2(-180, -50), 1.0)
	mission.get_node("Actors/Rescue_overpass").call("_physics_process", 0.1)
	mission.call("_physics_process", 0.01)
	assert_bool(shrine.get("activated")).is_true()
	mission.free()


func test_gunner_warns_bursts_three_times_then_recovers() -> void:
	## Close-range gunfire has a visible aim window and finite burst, with no hidden continuous fire.
	var mission := _mission()
	var encounter := mission.get_node("Actors/Encounter_road-parry")
	encounter.call("activate")
	var gunner := encounter.get_child(0)
	mission.get_node("Actors/CyberShogun").position = Vector2(1200, 554)
	await get_tree().physics_frame
	gunner.call("_physics_process", 1.3)
	assert_str(gunner.get("state")).is_equal("aim")
	assert_int(get_tree().get_nodes_in_group("wildfire_rounds").size()).is_equal(0)
	gunner.call("_physics_process", 1.2)
	gunner.call("_physics_process", 0.23)
	gunner.call("_physics_process", 0.23)
	assert_str(gunner.get("state")).is_equal("recovery")
	assert_int(get_tree().get_nodes_in_group("wildfire_rounds").size()).is_equal(3)
	mission.free()
