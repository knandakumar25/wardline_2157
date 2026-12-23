class_name TestStratosDocksMission
extends GdUnitTestSuite
## Mission 8 runtime contracts: high-altitude deployment, all 6 operatives, cryo vents, radar laser grids, boss phases, and VTOL extraction.

const SCENE := "res://scenes/gameplay/level8.tscn"


func _mission() -> Node:
	## Each test instantiates a clean mission outside saved session state.
	var catalog = load("res://scripts/managers/level_catalog_bridge.gd").new()
	catalog.prepare_mission(8)
	catalog = null
	var mission: Node = load(SCENE).instantiate()
	add_child(mission)
	return mission


func test_mission_initializes_with_all_six_operatives_and_mission_header() -> void:
	## Mission 8 deploys the full 6-operative squad together; title card contains STRATOS DOCKS.
	var mission := _mission()
	var bridge = load("res://scripts/managers/level_catalog_bridge.gd").new()
	assert_int(bridge.unlocked_count()).is_equal(6)
	for op_name in ["Cyber Shogun", "Surya Prime", "Oceanus", "Apex Titan", "Aura Phoenicia", "Mirage Blade"]:
		assert_bool(bridge.is_operative_unlocked(op_name)).is_true()
	bridge = null

	assert_int(mission.call("fragment_total")).is_equal(3)
	var title_card: Node = mission.get_node("MissionHUD/HUDRoot/TitleCard")
	assert_str(title_card.get_node("MissionHeading").text).contains("STRATOS DOCKS")
	mission.free()


func test_hazards_and_objectives_registered_correctly() -> void:
	## Cryo vents, flight deck laser grid, VTOL terminal, and boarding ramp exit are present in the actor container.
	var mission := _mission()
	var vent1: Node = mission.get_node("Actors/CryoVent1")
	assert_that(vent1).is_not_null()
	assert_bool(vent1.get("is_neutralized")).is_false()
	vent1.call("neutralize")
	assert_bool(vent1.get("is_neutralized")).is_true()

	var laser: Node = mission.get_node("Actors/FlightDeckLaserGrid")
	assert_that(laser).is_not_null()

	var terminal: Node = mission.get_node("Actors/VtolTerminal")
	assert_that(terminal).is_not_null()

	var exit_beacon: Node = mission.get_node("Actors/VtolBoardingRampTrigger")
	assert_that(exit_beacon).is_not_null()
	mission.free()


func test_boss_and_extraction_gating() -> void:
	## Milestone sequence enforces sector gates; extraction is blocked until Aero-Centurion phase 3 defeat.
	var mission := _mission()
	var exit_beacon: Node = mission.get_node("Actors/VtolBoardingRampTrigger")
	assert_that(exit_beacon).is_not_null()

	# Initial extraction is blocked
	assert_bool(mission.call("can_extract")).is_false()

	# Sector 1
	for id in ["catwalk1", "catwalk2"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "perimeter_ingress")

	# Sector 2
	mission.call("try_complete_combat_event", "encounter:fuel1")
	mission.call("commit_objective", "cryo_fuel_douse")
	mission.call("try_complete_combat_event", "encounter:fuel2")
	mission.call("commit_objective", "titan_clamp_shatter")
	mission.call("try_complete_combat_event", "encounter:fuel3")
	mission.call("commit_objective", "fuel_conduits_secured")

	# Sector 3
	mission.call("try_complete_combat_event", "encounter:scanner1")
	mission.call("commit_objective", "scanner_grid_phase")
	mission.call("try_complete_combat_event", "encounter:scanner2")
	mission.call("commit_objective", "radar_resonance_disable")
	mission.call("try_complete_combat_event", "encounter:scanner3")
	mission.call("commit_objective", "scanner_array_cleared")

	# Sector 4
	for id in ["gantry1", "gantry2"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "flak_bulwark_breach")
	mission.call("try_complete_combat_event", "encounter:gantry3")
	mission.call("commit_objective", "hangar_overlook_breach")

	# Sector 5: Boss phases
	mission.call("try_complete_combat_event", "encounter:hangar1")
	mission.call("commit_objective", "aero_guardian_phase:1")
	mission.call("try_complete_combat_event", "encounter:hangar2")
	mission.call("commit_objective", "aero_guardian_phase:2")
	mission.call("try_complete_combat_event", "encounter:hangar3")
	mission.call("commit_objective", "aero_guardian_phase:3")

	assert_bool(mission.call("can_extract")).is_true()
	mission.free()
