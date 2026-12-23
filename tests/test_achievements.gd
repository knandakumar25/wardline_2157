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
	GameAchievements.use_file_for_tests(path)
	GameAchievements.enemy_defeated()
	GameAchievements.save_file()
	GameAchievements.use_file_for_tests(path)
	GameAchievements.load_file()
	assert_bool(GameAchievements.rules.unlocked.has("first_blood")).is_true()
	GameAchievements.player_damaged()
	assert_bool(GameAchievements.damage_taken).is_true()
	GameAchievements.run_started()
	assert_bool(GameAchievements.damage_taken).is_false()
	DirAccess.remove_absolute(path)
	GameAchievements.use_file_for_tests("user://never_written_by_tests.json")
	GameAchievements._persist = false


## A scripted stand-in for EosBackend: records calls and can refuse them.
class FakeBackend:
	extends RefCounted
	var accept := true
	var unlocked: Array = []
	var ingested: Array = []

	## Connects when accepting.
	func connect_async() -> bool:
		return accept

	## Records an unlock when accepting.
	func unlock_async(id: String) -> bool:
		if accept:
			unlocked.append(id)
		return accept

	## Records a stat increase when accepting.
	func ingest_async(stat_name: String, amount: int) -> bool:
		if accept:
			ingested.append([stat_name, amount])
		return accept


## Earned achievements are sent on connect, and stats are sent as increases only, across a reload too.
func test_backend_gets_unlocks_and_stat_increases() -> void:
	var path := "user://test_achievements_backend.json"
	GameAchievements.use_file_for_tests(path)
	var backend := FakeBackend.new()
	GameAchievements.enemy_defeated()
	await GameAchievements.start_backend(backend)
	assert_array(backend.unlocked).contains_exactly(["first_blood"])
	for i in range(3):
		GameAchievements.parry_landed()
	await GameAchievements._flush()
	GameAchievements.parry_landed()
	await GameAchievements._flush()
	# Stats that start above zero (one operative) are sent too; only the parry entries are checked here.
	var parries := backend.ingested.filter(func(entry: Array) -> bool: return entry[0] == "parries_landed")
	assert_array(parries).contains_exactly([["parries_landed", 3], ["parries_landed", 1]])
	GameAchievements.save_file()
	GameAchievements.use_file_for_tests(path)
	GameAchievements.load_file()
	var again := FakeBackend.new()
	await GameAchievements.start_backend(again)
	assert_array(again.ingested).is_empty()
	DirAccess.remove_absolute(path)
	GameAchievements.use_file_for_tests("user://never_written_by_tests.json")
	GameAchievements._persist = false


## A refused send is kept and goes out on a later flush.
func test_refused_sends_are_retried() -> void:
	GameAchievements.use_file_for_tests("user://test_achievements_retry.json")
	var backend := FakeBackend.new()
	await GameAchievements.start_backend(backend)
	backend.accept = false
	GameAchievements.enemy_defeated()
	GameAchievements.parry_landed()
	await GameAchievements._flush()
	assert_array(backend.unlocked).is_empty()
	backend.accept = true
	await GameAchievements._flush()
	assert_array(backend.unlocked).contains_exactly(["first_blood"])
	assert_array(backend.ingested).contains([["parries_landed", 1]])
	DirAccess.remove_absolute("user://test_achievements_retry.json")
	GameAchievements.use_file_for_tests("user://never_written_by_tests.json")
	GameAchievements._persist = false


## The config reader needs every id; a missing file or value gives nothing.
func test_config_needs_every_value() -> void:
	var path := "user://test_eos_config.cfg"
	var file := ConfigFile.new()
	for key in EosBackend.REQUIRED_KEYS:
		file.set_value("eos", key, "x")
	file.save(path)
	var paths: Array[String] = [path]
	assert_int(EosBackend.read_config(paths).size()).is_equal(5)
	file.set_value("eos", "client_secret", "")
	file.save(path)
	assert_dict(EosBackend.read_config(paths)).is_empty()
	DirAccess.remove_absolute(path)
	assert_dict(EosBackend.read_config(paths)).is_empty()
