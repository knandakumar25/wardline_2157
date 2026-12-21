class_name TestFoundryForgeMission
extends GdUnitTestSuite
## Mission 7 runtime contracts: deployment, full squad synergy, coolant vents, laser grids, boss phases, and extraction.

const SCENE := "res://scenes/gameplay/level7.tscn"


func _mission() -> Node:
	## Each test instantiates a clean mission outside saved session state.
	var catalog = load("res://scripts/managers/level_catalog_bridge.gd").new()
	catalog.prepare_mission(7)
	catalog = null
	var mission: Node = load(SCENE).instantiate()
	add_child(mission)
	return mission


func test_mission_initializes_with_all_six_operatives_and_mission_header() -> void:
	## Mission 7 deploys the full 6-operative squad together; title card contains THE FOUNDRY FORGE.
	var mission := _mission()
	var bridge = load("res://scripts/managers/level_catalog_bridge.gd").new()
	assert_int(bridge.unlocked_count()).is_equal(6)
	for op_name in ["Cyber Shogun", "Surya Prime", "Oceanus", "Apex Titan", "Aura Phoenicia", "Mirage Blade"]:
		assert_bool(bridge.is_operative_unlocked(op_name)).is_true()
	bridge = null

	assert_int(mission.call("fragment_total")).is_equal(3)
	var title_card: Node = mission.get_node("MissionHUD/HUDRoot/TitleCard")
	assert_str(title_card.get_node("MissionHeading").text).contains("THE FOUNDRY FORGE")
	mission.free()


func test_hazards_and_objectives_registered_correctly() -> void:
	## Coolant vents, laser grid, core terminal, and exit gantry are present in the actor container.
	var mission := _mission()
	var vent1: Node = mission.get_node("Actors/Vent1")
	assert_that(vent1).is_not_null()
	assert_bool(vent1.get("is_neutralized")).is_false()
	vent1.call("neutralize")
	assert_bool(vent1.get("is_neutralized")).is_true()

	var laser: Node = mission.get_node("Actors/InductionLaserGrid")
	assert_that(laser).is_not_null()

	var terminal: Node = mission.get_node("Actors/CoreTerminal")
	assert_that(terminal).is_not_null()

	var exit_beacon: Node = mission.get_node("Actors/ExtractionGantry")
	assert_that(exit_beacon).is_not_null()
	mission.free()


func test_boss_and_extraction_gating() -> void:
	## Milestone sequence enforces sector gates; extraction is blocked until boss phase 3 core collapse.
	var mission := _mission()
	var exit_beacon: Node = mission.get_node("Actors/ExtractionGantry")
	assert_that(exit_beacon).is_not_null()

	# Initial extraction is blocked
	assert_bool(mission.call("can_extract")).is_false()

	# Sector 1
	for id in ["ingress1", "ingress2"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "ingress_breach")

	# Sector 2
	mission.call("try_complete_combat_event", "encounter:coolant1")
	mission.call("commit_objective", "coolant_douse")
	mission.call("try_complete_combat_event", "encounter:coolant2")
	mission.call("commit_objective", "valve_shatter")
	mission.call("try_complete_combat_event", "encounter:coolant3")
	mission.call("commit_objective", "turbines_overloaded")

	# Sector 3
	mission.call("try_complete_combat_event", "encounter:induction1")
	mission.call("commit_objective", "arc_phase")
	mission.call("try_complete_combat_event", "encounter:induction2")
	mission.call("commit_objective", "resonance_disable")
	mission.call("try_complete_combat_event", "encounter:induction3")
	mission.call("commit_objective", "conduits_severed")

	# Sector 4
	for id in ["containment1", "containment2"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "radiation_bulwark")
	mission.call("try_complete_combat_event", "encounter:containment3")
	mission.call("commit_objective", "core_overlook_breach")

	# Sector 5: Boss phases
	mission.call("try_complete_combat_event", "encounter:boss1")
	mission.call("commit_objective", "boss_phase:1")
	mission.call("try_complete_combat_event", "encounter:boss2")
	mission.call("commit_objective", "boss_phase:2")
	mission.call("try_complete_combat_event", "encounter:boss3")
	mission.call("commit_objective", "boss_phase:3")

	assert_bool(mission.call("can_extract")).is_true()
	mission.free()
