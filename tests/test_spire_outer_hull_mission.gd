class_name TestSpireOuterHullMission
extends GdUnitTestSuite
## Mission 9 runtime contracts: high-altitude ascent (2,500m), all 6 operatives, coolant vents, laser grids, Spire Sentinel boss phases, and core airlock extraction.

const SCENE := "res://scenes/gameplay/level9.tscn"


func _mission() -> Node:
	## Each test instantiates a clean mission outside saved session state.
	var catalog = load("res://scripts/managers/level_catalog_bridge.gd").new()
	catalog.prepare_mission(9)
	catalog = null
	var mission: Node = load(SCENE).instantiate()
	add_child(mission)
	return mission


func test_mission_initializes_with_all_six_operatives_and_mission_header() -> void:
	## Mission 9 deploys the full 6-operative squad together; title card contains SPIRE OUTER HULL.
	var mission := _mission()
	var bridge = load("res://scripts/managers/level_catalog_bridge.gd").new()
	assert_int(bridge.unlocked_count()).is_equal(6)
	for op_name in ["Cyber Shogun", "Surya Prime", "Oceanus", "Apex Titan", "Aura Phoenicia", "Mirage Blade"]:
		assert_bool(bridge.is_operative_unlocked(op_name)).is_true()
	bridge = null

	assert_int(mission.call("fragment_total")).is_equal(3)
	var title_card: Node = mission.get_node("MissionHUD/HUDRoot/TitleCard")
	assert_str(title_card.get_node("MissionHeading").text).contains("SPIRE OUTER HULL")
	mission.free()


func test_hazards_and_objectives_registered_correctly() -> void:
	## Cryogenic coolant vents, flak perimeter laser grid, airlock terminal, and airlock trigger are present.
	var mission := _mission()
	var vent1: Node = mission.get_node("Actors/CryoVent1")
	assert_that(vent1).is_not_null()
	assert_bool(vent1.get("is_neutralized")).is_false()
	vent1.call("neutralize")
	assert_bool(vent1.get("is_neutralized")).is_true()

	var laser: Node = mission.get_node("Actors/FlakPerimeterLaser")
	assert_that(laser).is_not_null()

	var terminal: Node = mission.get_node("Actors/AirlockTerminal")
	assert_that(terminal).is_not_null()

	var exit_beacon: Node = mission.get_node("Actors/AirlockBreachTrigger")
	assert_that(exit_beacon).is_not_null()
	mission.free()


func test_boss_and_extraction_gating() -> void:
	## Milestone sequence enforces sector gates; extraction is blocked until Spire Sentinel phase 3 defeat.
	var mission := _mission()
	var exit_beacon: Node = mission.get_node("Actors/AirlockBreachTrigger")
	assert_that(exit_beacon).is_not_null()

	# Initial extraction is blocked
	assert_bool(mission.call("can_extract")).is_false()

	# Sector 1
	for id in ["gantry1", "gantry2"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "gantry_ingress")

	# Sector 2
	mission.call("try_complete_combat_event", "encounter:exhaust1")
	mission.call("commit_objective", "coolant_shaft_douse")
	mission.call("try_complete_combat_event", "encounter:exhaust2")
	mission.call("commit_objective", "clamp_brace_shatter")
	mission.call("try_complete_combat_event", "encounter:exhaust3")
	mission.call("commit_objective", "exhaust_conduits_cleared")

	# Sector 3
	mission.call("try_complete_combat_event", "encounter:flak1")
	mission.call("commit_objective", "laser_grid_phase")
	mission.call("try_complete_combat_event", "encounter:flak2")
	mission.call("commit_objective", "flak_barrier_deflect")
	mission.call("try_complete_combat_event", "encounter:flak3")
	mission.call("commit_objective", "battery_deck_cleared")

	# Sector 4
	for id in ["shaft1", "shaft2"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "relay_resonance_disable")
	mission.call("try_complete_combat_event", "encounter:shaft3")
	mission.call("commit_objective", "elevator_ascent_breach")

	# Sector 5: Boss phases
	mission.call("try_complete_combat_event", "encounter:summit1")
	mission.call("commit_objective", "spire_sentinel_phase:1")
	mission.call("try_complete_combat_event", "encounter:summit2")
	mission.call("commit_objective", "spire_sentinel_phase:2")
	mission.call("try_complete_combat_event", "encounter:summit3")
	mission.call("commit_objective", "spire_sentinel_phase:3")

	assert_bool(mission.call("can_extract")).is_true()
	mission.free()
