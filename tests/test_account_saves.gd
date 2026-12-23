extends GdUnitTestSuite
## Account-linked saves (2026-11-18): SessionManager over the save store, and the main menu's
## sign-in gate. Uses an in-memory store with the server's commit rules, so no network, no
## database and no real account is touched.

var _sessions: Node


func before_test() -> void:
	_sessions = get_node("/root/SessionManager")
	_sessions.call("use_in_memory_store_for_tests")


func after_test() -> void:
	_sessions.set("current_session_id", -1)
	_sessions.call("use_service_store")


## A slot round-trips across manager instances, and progress adds up without lowering the level.
func test_campaign_round_trip_across_managers() -> void:
	var script = load("res://scripts/managers/session_manager.gd")
	var writer = script.new()
	var reader = script.new()
	var id: int = writer.create_new_session("store-integration")
	assert_int(id).is_greater(0)
	writer.update_session(id, 2, 40, 3)
	writer.update_session(id, 1, 10, 1)
	var saved: Dictionary = reader.get_session(id)
	assert_int(int(saved.get("current_level", 0))).is_equal(2)
	assert_int(int(saved.get("total_score", 0))).is_equal(50)
	assert_int(int(saved.get("collectables", 0))).is_equal(4)
	assert_int(writer.get_all_sessions().size()).is_equal(1)
	writer.delete_session(id)
	assert_dict(reader.get_session(id)).is_empty()
	writer.free()
	reader.free()


## The menu gate follows whether the local saves have loaded: until then New Game and Squad are disabled, Continue is
## hidden and a hint explains why; once they have loaded the buttons are enabled and the hint is hidden.
func test_main_menu_gate_follows_save_readiness() -> void:
	var runner = scene_runner("res://scenes/main_menu/main_menu.tscn")
	var menu = runner.scene()
	await get_tree().process_frame
	var ready: bool = _sessions.get("account_ready")
	assert_bool(menu.get_node("ButtonContainer/Play").get("is_disabled")).is_equal(not ready)
	assert_bool(menu.get_node("ButtonContainer/Roster").get("is_disabled")).is_equal(not ready)
	var hint: Label = menu.get_node("ButtonContainer/SignInHint")
	assert_bool(hint.visible).is_equal(not ready)
	assert_str(hint.text).is_not_empty()
	if not ready:
		# Pressing New Game before the saves load opens nothing.
		menu.call("_on_play_pressed")
		await get_tree().process_frame
		assert_bool(menu.get_node("NewGamePopup").visible).is_false()
