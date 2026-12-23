class_name TestJudgmentDayMission
extends GdUnitTestSuite
## Mission 12 runtime contracts: Citadel Summit & Void Singularity Chamber, all 6 operatives, coolant vents, laser grids, Void Commander boss phases, core containment override, and campaign victory extraction.

const SCENE := "res://scenes/gameplay/level12.tscn"


func _mission() -> Node:
	## Each test instantiates a clean mission outside saved session state.
	var catalog = load("res://scripts/managers/level_catalog_bridge.gd").new()
	catalog.prepare_mission(12)
	catalog = null
	var mission: Node = load(SCENE).instantiate()
	add_child(mission)
	return mission


func test_mission_initializes_with_all_six_operatives_and_mission_header() -> void:
	## Mission 12 deploys the full 6-operative squad together; title card contains JUDGMENT DAY.
	var mission := _mission()
	var bridge = load("res://scripts/managers/level_catalog_bridge.gd").new()
	assert_int(bridge.unlocked_count()).is_equal(6)
	for op_name in ["Cyber Shogun", "Surya Prime", "Oceanus", "Apex Titan", "Aura Phoenicia", "Mirage Blade"]:
		assert_bool(bridge.is_operative_unlocked(op_name)).is_true()
	bridge = null

	assert_int(mission.call("fragment_total")).is_equal(3)
	var title_card: Node = mission.get_node("MissionHUD/HUDRoot/TitleCard")
	assert_str(title_card.get_node("MissionHeading").text).contains("JUDGMENT DAY")
	mission.free()


func test_hazards_and_objectives_registered_correctly() -> void:
	## Cryogenic coolant vents, void barrier laser grid, core containment terminal, and extraction threshold are present.
	var mission := _mission()
	var vent1: Node = mission.get_node("Actors/SiphonCoolantVent1")
	assert_that(vent1).is_not_null()
	assert_bool(vent1.get("is_neutralized")).is_false()
	vent1.call("neutralize")
	assert_bool(vent1.get("is_neutralized")).is_true()

	var laser: Node = mission.get_node("Actors/VoidBarrierLaserGrid")
	assert_that(laser).is_not_null()

	var core_terminal: Node = mission.get_node("Actors/CoreContainmentTerminal")
	assert_that(core_terminal).is_not_null()

	var exit_beacon: Node = mission.get_node("Actors/ExtractionGate")
	assert_that(exit_beacon).is_not_null()
	mission.free()


func test_boss_and_extraction_gating() -> void:
	## Milestone sequence enforces sector gates; extraction is blocked until Void Commander defeat and core containment.
	var mission := _mission()
	var exit_beacon: Node = mission.get_node("Actors/ExtractionGate")
	assert_that(exit_beacon).is_not_null()

	# Initial extraction is blocked
	assert_bool(mission.call("can_extract")).is_false()

	# Sector 1
	for id in ["ingress1", "ingress2"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "ingress_secured")

	# Sector 2
	mission.call("try_complete_combat_event", "encounter:siphon1")
	mission.call("commit_objective", "siphon_coolant_doused")
	mission.call("try_complete_combat_event", "encounter:siphon2")
	mission.call("commit_objective", "siphon_clamp_shattered")
	mission.call("try_complete_combat_event", "encounter:siphon3")
	mission.call("commit_objective", "siphon_grid_neutralized")

	# Sector 3
	mission.call("try_complete_combat_event", "encounter:barrier1")
	mission.call("commit_objective", "laser_curtain_phased")
	mission.call("try_complete_combat_event", "encounter:barrier2")
	mission.call("commit_objective", "cosmic_vent_absorbed")
	mission.call("try_complete_combat_event", "encounter:barrier3")
	mission.call("commit_objective", "barrier_corridor_cleared")

	# Sector 4
	mission.call("try_complete_combat_event", "encounter:vault1")
	mission.call("commit_objective", "harmonic_lock_resonated")
	mission.call("try_complete_combat_event", "encounter:vault2")
	mission.call("commit_objective", "cathedral_vault_scaled")

	# Sector 5: Boss phases
	mission.call("try_complete_combat_event", "encounter:boss1")
	mission.call("commit_objective", "void_commander_phase:1")
	mission.call("try_complete_combat_event", "encounter:boss2")
	mission.call("commit_objective", "void_commander_phase:2")
	mission.call("try_complete_combat_event", "encounter:boss3")
	mission.call("commit_objective", "void_commander_phase:3")

	# Sector 6: Core containment override
	mission.call("try_complete_combat_event", "encounter:citadel_remnant1")
	mission.call("commit_objective", "core_containment_initiated")

	assert_bool(mission.call("can_extract")).is_true()
	mission.free()
