class_name TestCyberGraveMission
extends GdUnitTestSuite
## Mission 6 runtime contracts: deployment, 6-operative squad, stasis pods, coolant vents, checkpoints, and extraction.

const SCENE := "res://scenes/gameplay/level6.tscn"


func _mission() -> Node:
	## Each test instantiates a clean mission outside saved session state.
	var catalog = load("res://scripts/managers/level_catalog_bridge.gd").new()
	catalog.prepare_mission(6)
	catalog = null
	var mission: Node = load(SCENE).instantiate()
	add_child(mission)
	return mission


func test_mission_initializes_with_all_six_operatives_and_mission_header() -> void:
	## Mission 6 deploys the full 6-operative squad together; Surya is available.
	var mission := _mission()
	var bridge = load("res://scripts/managers/level_catalog_bridge.gd").new()
	assert_int(bridge.unlocked_count()).is_equal(6)
	for op_name in ["Cyber Shogun", "Surya Prime", "Oceanus", "Apex Titan", "Aura Phoenicia", "Mirage Blade"]:
		assert_bool(bridge.is_operative_unlocked(op_name)).is_true()
	bridge = null

	assert_int(mission.call("fragment_total")).is_equal(3)
	var title_card: Node = mission.get_node("MissionHUD/HUDRoot/TitleCard")
	assert_str(title_card.get_node("MissionHeading").text).contains("CYBER-GRAVE LABS")
	mission.free()


func test_stasis_pods_and_coolant_vents_registered_correctly() -> void:
	## GenePods and CoolantVents are present in the actor container.
	var mission := _mission()
	var pod1: Node = mission.get_node("Actors/Pod1")
	assert_that(pod1).is_not_null()
	assert_bool(pod1.call("try_liberate")).is_false()

	var vent1: Node = mission.get_node("Actors/Vent1")
	assert_that(vent1).is_not_null()
	assert_bool(vent1.get("is_neutralized")).is_false()
	vent1.call("neutralize")
	assert_bool(vent1.get("is_neutralized")).is_true()
	mission.free()


func test_checkpoints_and_extraction_gating() -> void:
	## Shrines enforce sector prerequisites; extraction is blocked until vault override.
	var mission := _mission()
	var exit_beacon: Node = mission.get_node("Actors/ExtractionLift")
	assert_that(exit_beacon).is_not_null()

	# Initial extraction is blocked
	assert_bool(mission.call("can_extract")).is_false()

	# Simulate clearing through all sectors to unlock extraction
	for id in ["sump1", "sump2"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "sump_breach")

	for id in ["incubate1", "incubate2", "incubate3"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "pod:1")
	mission.call("commit_objective", "pod:2")
	mission.call("commit_objective", "incubation_cleared")

	for id in ["coolant1", "coolant2"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "coolant_override")

	for id in ["resonance1", "resonance2"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "resonance_bypass")

	mission.call("try_complete_combat_event", "encounter:laser1")
	mission.call("commit_objective", "grid_phase")

	for id in ["siphon1", "siphon2"]:
		mission.call("try_complete_combat_event", "encounter:" + id)
	mission.call("commit_objective", "siphon_contain")

	mission.call("try_complete_combat_event", "encounter:core1")
	mission.call("commit_objective", "core_defense:1")

	mission.call("try_complete_combat_event", "encounter:core2")
	mission.call("commit_objective", "core_defense:2")

	mission.call("try_complete_combat_event", "encounter:core3")
	mission.call("commit_objective", "core_defense:3")

	mission.call("commit_objective", "vault_override")
	assert_bool(mission.call("can_extract")).is_true()
	mission.free()
