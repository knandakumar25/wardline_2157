## Tests for the achievement rules (AchievementRules) and the Achievements autoload's local file.
## A headless or scripted run is not the same as playing: nothing here proves that EOS accepts an unlock.
extends GdUnitTestSuite


## Mission clear helper: no flawless, one operative, no cities.
func _clear(rules: AchievementRules, mission: int, flawless := false, operatives := 1, cities := 0, far := 0) -> Array[String]:
	return rules.mission_cleared(mission, flawless, operatives, cities, far)


## The first defeated enemy unlocks First Blood once.
func test_first_blood_unlocks_once() -> void:
	var rules := AchievementRules.new()
	assert_array(rules.enemy_defeated()).contains_exactly(["first_blood"])
	assert_array(rules.enemy_defeated()).is_empty()


## Act markers unlock at missions 4, 8 and 12 and not before.
func test_act_markers() -> void:
	var rules := AchievementRules.new()
	assert_array(_clear(rules, 3)).contains_exactly(["open_world"])
	assert_array(_clear(rules, 4)).contains_exactly(["act_1_clear"])
	assert_array(_clear(rules, 8)).contains_exactly(["act_2_clear"])
	assert_array(_clear(rules, 12)).contains_exactly(["act_3_clear"])
	assert_int(rules.stats()["missions_cleared"]).is_equal(12)


## The mission count never goes down when an earlier mission is replayed.
func test_replay_does_not_lower_missions_cleared() -> void:
	var rules := AchievementRules.new()
	_clear(rules, 6)
	_clear(rules, 2)
	assert_int(rules.stats()["missions_cleared"]).is_equal(6)


## Flawless only unlocks when no damage was taken.
func test_flawless_mission() -> void:
	var rules := AchievementRules.new()
	assert_array(_clear(rules, 1, false)).contains_exactly(["open_world"])
	assert_array(_clear(rules, 2, true)).contains_exactly(["flawless_mission"])


## Defeating Vanguard-X unlocks its achievement; all seven distinct bosses unlock All Bosses.
func test_bosses() -> void:
	var rules := AchievementRules.new()
	assert_array(rules.boss_defeated("CyberBossMech2D")).contains_exactly(["vanguard_x_down"])
	assert_array(rules.boss_defeated("CyberBossMech2D")).is_empty()
	assert_array(rules.boss_defeated("NotABoss")).is_empty()
	for boss in ["AeroCenturionBoss2D", "BastionPraetorBoss2D", "IgnisColossusBoss2D", "NexusOverseerBoss2D", "SpireSentinelBoss2D"]:
		assert_array(rules.boss_defeated(boss)).is_empty()
	assert_array(rules.boss_defeated("VoidCommanderBoss2D")).contains_exactly(["all_bosses"])
	assert_int(rules.stats()["bosses_defeated"]).is_equal(7)


## Parry Master needs 50 parries and Mirage Blade Dash needs 100 dashes.
func test_counters_unlock_at_their_targets() -> void:
	var rules := AchievementRules.new()
	for i in range(49):
		assert_array(rules.parry_landed()).is_empty()
	assert_array(rules.parry_landed()).contains_exactly(["parry_master"])
	assert_array(rules.parry_landed()).is_empty()
	for i in range(99):
		assert_array(rules.mirage_dashed()).is_empty()
	assert_array(rules.mirage_dashed()).contains_exactly(["mirage_blade_dash"])
	assert_int(rules.stats()["parries_landed"]).is_equal(51)


## Squad, Skyport and far cities unlock from the counts passed at a mission clear.
func test_squad_and_cities() -> void:
	var rules := AchievementRules.new()
	assert_array(_clear(rules, 5, false, 6, 1, 0)).contains_exactly_in_any_order(["open_world", "act_1_clear", "squad_complete", "skyport_open"])
	assert_array(_clear(rules, 12, false, 6, 10, 4)).contains_exactly_in_any_order(["act_2_clear", "act_3_clear", "far_cities"])
	var stats := rules.stats()
	assert_int(stats["operatives_unlocked"]).is_equal(6)
	assert_int(stats["cities_unlocked"]).is_equal(10)


## State survives the file round trip, and a damaged file gives clean defaults.
func test_round_trip_and_damaged_data() -> void:
	var rules := AchievementRules.new()
	rules.enemy_defeated()
	rules.boss_defeated("CyberBossMech2D")
	rules.parry_landed()
	rules.add_playtime(61.5)
	var copy := AchievementRules.from_dict(JSON.parse_string(JSON.stringify(rules.to_dict())))
	assert_array(copy.unlocked.keys()).contains_exactly_in_any_order(["first_blood", "vanguard_x_down"])
	assert_int(copy.parries_landed).is_equal(1)
	assert_int(copy.stats()["total_playtime_seconds"]).is_equal(61)
	var bad := AchievementRules.from_dict({"unlocked": "nope", "missions_cleared": 999, "parries_landed": -5, "bosses": [1, "x"]})
	assert_dict(bad.unlocked).is_empty()
	assert_int(bad.missions_cleared).is_equal(12)
	assert_int(bad.parries_landed).is_equal(0)
	assert_dict(AchievementRules.from_dict(null).unlocked).is_empty()


## The autoload keeps its file apart in tests, saves and reloads, and clears flawless state per run.
func test_autoload_file_and_run_state() -> void:
	var path := "user://test_achievements.json"
	Achievements.use_file_for_tests(path)
	Achievements.enemy_defeated()
	Achievements.save_file()
	Achievements.use_file_for_tests(path)
	Achievements.load_file()
	assert_bool(Achievements.rules.unlocked.has("first_blood")).is_true()
	Achievements.player_damaged()
	assert_bool(Achievements.damage_taken).is_true()
	Achievements.run_started()
	assert_bool(Achievements.damage_taken).is_false()
	DirAccess.remove_absolute(path)
	Achievements.use_file_for_tests("user://never_written_by_tests.json")
	Achievements._persist = false
