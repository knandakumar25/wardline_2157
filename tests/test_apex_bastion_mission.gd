class_name TestApexBastionMission
extends GdUnitTestSuite
## Mission 11 runtime contracts: stratospheric summit fortress infiltration, all 6 operatives, coolant vents, laser grids, Bastion Praetor boss phases, citadel blast doors breach, and throne room ascent extraction.

const SCENE := "res://scenes/gameplay/level11.tscn"


func _mission() -> Node:
	## Each test instantiates a clean mission outside saved session state.
	var catalog = load("res://scripts/managers/level_catalog_bridge.gd").new()
	catalog.prepare_mission(11)
	catalog = null
	var mission: Node = load(SCENE).instantiate()
	add_child(mission)
	return mission


func test_mission_initializes_with_all_six_operatives_and_mission_header() -> void:
	## Mission 11 deploys the full 6-operative squad together; title card contains THE APEX BASTION.
	var mission := _mission()
	var bridge = load("res://scripts/managers/level_catalog_bridge.gd").new()
	assert_int(bridge.unlocked_count()).is_equal(6)
	for op_name in ["Cyber Shogun", "Surya Prime", "Oceanus", "Apex Titan", "Aura Phoenicia", "Mirage Blade"]:
		assert_bool(bridge.is_operative_unlocked(op_name)).is_true()
	bridge = null

	assert_int(mission.call("fragment_total")).is_equal(3)
	var title_card: Node = mission.get_node("MissionHUD/HUDRoot/TitleCard")
	assert_str(title_card.get_node("MissionHeading").text).contains("THE APEX BASTION")
	mission.free()


func test_hazards_and_objectives_registered_correctly() -> void:
	## Cryogenic coolant vents, redoubt laser grid, breach terminal, and throne room ascent trigger are present.
	var mission := _mission()
	var vent1: Node = mission.get_node("Actors/FlakCoolantVent1")
	assert_that(vent1).is_not_null()
	assert_bool(vent1.get("is_neutralized")).is_false()
	vent1.call("neutralize")
	assert_bool(vent1.get("is_neutralized")).is_true()

	var laser: Node = mission.get_node("Actors/RedoubtLaserGrid")
	assert_that(laser).is_not_null()

	var breach_terminal: Node = mission.get_node("Actors/CitadelBreachTerminal")
	assert_that(breach_terminal).is_not_null()

	var exit_beacon: Node = mission.get_node("Actors/ThroneRoomAscentTrigger")
	assert_that(exit_beacon).is_not_null()
	mission.free()


func test_boss_and_extraction_gating() -> void:
	## Milestone sequence enforces sector gates; extraction is blocked until Bastion Praetor defeat and blast doors breach.
	var mission := _mission()
	var exit_beacon: Node = mission.get_node("Actors/ThroneRoomAscentTrigger")
	assert_that(exit_beacon).is_not_null()

	# Initial extraction is blocked
	assert_bool(mission.call("can_extract")).is_false()

	# Sector 1
	for id in ["summit1", "summit2"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "staging_secured")

	# Sector 2
	mission.call("try_complete_combat_event", "encounter:flak1")
	mission.call("commit_objective", "flak_coolant_doused")
	mission.call("try_complete_combat_event", "encounter:flak2")
	mission.call("commit_objective", "titan_clamp_shattered")
	mission.call("try_complete_combat_event", "encounter:flak3")
	mission.call("commit_objective", "flak_battery_neutralized")

	# Sector 3
	mission.call("try_complete_combat_event", "encounter:redoubt1")
	mission.call("commit_objective", "laser_curtain_phased")
	mission.call("try_complete_combat_event", "encounter:redoubt2")
	mission.call("commit_objective", "thermal_vent_absorbed")
	mission.call("try_complete_combat_event", "encounter:redoubt3")
	mission.call("commit_objective", "lower_redoubt_cleared")

	# Sector 4
	mission.call("try_complete_combat_event", "encounter:praetorian1")
	mission.call("commit_objective", "acoustic_lock_resonated")
	mission.call("try_complete_combat_event", "encounter:praetorian2")
	mission.call("commit_objective", "elevator_shaft_scaled")

	# Sector 5: Boss phases
	mission.call("try_complete_combat_event", "encounter:arena1")
	mission.call("commit_objective", "bastion_praetor_phase:1")
	mission.call("try_complete_combat_event", "encounter:arena2")
	mission.call("commit_objective", "bastion_praetor_phase:2")
	mission.call("try_complete_combat_event", "encounter:arena3")
	mission.call("commit_objective", "bastion_praetor_phase:3")

	# Sector 6: Blast doors breach
	mission.call("try_complete_combat_event", "encounter:breach1")
	mission.call("commit_objective", "citadel_blast_doors_breached")

	assert_bool(mission.call("can_extract")).is_true()
	mission.free()
