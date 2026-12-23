## GdUnit4 tests for the pure rules of CodeLevel and LaterCodeLevel (no mission is built: that
## needs the player scene, which still carries the C# script until the final switch).
extends GdUnitTestSuite


## A later-mission stand-in with a fixed number and ledger.
class FakeLater extends LaterCodeLevel:
	var number := 6
	var _ledger := NamesProgress.new()
	func mission_number() -> int:
		return number
	func ledger() -> LaterMissionProgress:
		return _ledger


## Every mission except 4 has an epilogue; the scorecards chain to the next mission.
func test_epilogue_table() -> void:
	for n in [1, 2, 3, 5, 6, 7, 8, 9, 10, 11, 12]:
		assert_bool(CodeLevel.EPILOGUES.has(n)).is_true()
	assert_bool(CodeLevel.EPILOGUES.has(4)).is_false()
	assert_str(CodeLevel.EPILOGUES[7]["next"]).is_equal("act2")
	assert_str(CodeLevel.EPILOGUES[12]["next"]).is_equal("campaign")
	assert_int(CodeLevel.EPILOGUES[9]["next"]).is_equal(10)
	assert_bool(CodeLevel.EPILOGUES[1]["defer"]).is_false()


## Each later mission maps to its art family.
func test_environment_family() -> void:
	var l := FakeLater.new()
	auto_free(l)
	var expected := {6: "cyber_grave", 7: "foundry_forge", 8: "stratos_docks", 9: "spire_outer_hull",
		10: "cyber_nexus", 11: "apex_bastion", 12: "judgment_day"}
	for n in expected:
		l.number = n
		assert_str(l.environment_family()).is_equal(expected[n])


## Evidence is only needed for actions the mission registered.
func test_action_evidence() -> void:
	var l := FakeLater.new()
	auto_free(l)
	assert_bool(l.has_action_evidence("x")).is_true()
	l._required_actions["x"] = true
	assert_bool(l.has_action_evidence("x")).is_false()
	l._actions["x"] = true
	assert_bool(l.has_action_evidence("x")).is_true()


## The span clamp accepts bounds in either order; the defaults are the documented ones.
func test_clamp_span_and_defaults() -> void:
	assert_float(CodeLevel._clamp_span(5.0, 10.0, 0.0)).is_equal(5.0)
	assert_float(CodeLevel._clamp_span(-5.0, 10.0, 0.0)).is_equal(0.0)
	assert_float(CodeLevel._clamp_span(50.0, 0.0, 10.0)).is_equal(10.0)
	var l := CodeLevel.new()
	auto_free(l)
	assert_that(l.world_bounds()).is_equal(Rect2i(0, -1300, 9460, 2120))
	assert_str(l.fragment_log(1)).contains("district")
	assert_str(l.music_path()).is_equal("res://assets/music/wardline/side-operation.ogg")
