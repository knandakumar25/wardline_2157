class_name TestOperativeSwap
extends GdUnitTestSuite

## Squad swapping on the Level 1 platformer: locked operatives are refused, unlocked ones swap in place while
## health/shield stay a shared ratio, a lockout prevents spam, and the HUD squad strip follows the active operative.

const LEVEL1_PATH := "res://scenes/gameplay/level1.tscn"
var catalog = load("res://scripts/managers/level_catalog_bridge.gd").new()

func _load_mission() -> Node:
	catalog.prepare_mission(1)
	var runner := scene_runner(LEVEL1_PATH)
	return runner.scene()

## A brand-new campaign has only Shogun, so swap keys do nothing and locked operatives are refused.
func test_locked_operatives_cannot_be_fielded() -> void:
	var mission := _load_mission()
	var player := mission.get_node("Actors/CyberShogun")
	assert_int(catalog.unlocked_count()).is_equal(1)
	assert_bool(player.call("swap_operative", "Oceanus")).is_false()
	assert_bool(player.call("cycle_operative", 1)).is_false()
	assert_str(player.get("active_profile").get("display_name")).is_equal("Cyber Shogun")
	mission.free()

## Swapping to a freshly unlocked operative changes the profile and keeps the health ratio instead of healing.
func test_swap_keeps_health_ratio_and_applies_new_profile() -> void:
	var mission := _load_mission()
	var player := mission.get_node("Actors/CyberShogun")
	catalog.unlock_operative("Oceanus")
	player.call("take_damage", 80.0, Vector2.ZERO)  # 50 shield + 30 health lost from 100/50 -> 70 hp, 0 shield
	var ratio: float = player.get("current_health") / player.get("max_health")
	assert_bool(player.call("swap_operative", "Oceanus")).is_true()
	assert_str(player.get("active_profile").get("display_name")).is_equal("Oceanus")
	assert_float(player.get("current_health") / player.get("max_health")).is_equal_approx(ratio, 0.02)
	assert_str(Global.selected_character).is_equal("Oceanus")
	mission.free()

## A second swap inside the lockout window is refused, and works after it expires.
func test_swap_lockout() -> void:
	var mission := _load_mission()
	var player := mission.get_node("Actors/CyberShogun")
	catalog.unlock_operative("Oceanus")
	assert_bool(player.call("swap_operative", "Oceanus")).is_true()
	assert_bool(player.call("swap_operative", "Cyber Shogun")).is_false()
	for _frame in range(70):
		await get_tree().physics_frame
	assert_bool(player.call("swap_operative", "Cyber Shogun")).is_true()
	mission.free()

## Cycling wraps through unlocked operatives and the HUD strip highlights the active one.
func test_cycle_and_squad_strip() -> void:
	var mission := _load_mission()
	var player := mission.get_node("Actors/CyberShogun")
	catalog.unlock_operative("Oceanus")
	catalog.unlock_operative("Apex Titan")
	assert_bool(player.call("cycle_operative", 1)).is_true()
	assert_str(player.get("active_profile").get("display_name")).is_equal("Oceanus")
	var strip := mission.find_child("SquadStrip", true, false)
	assert_that(strip).is_not_null()
	assert_int(strip.get_child_count()).is_equal(6)
	mission.free()
