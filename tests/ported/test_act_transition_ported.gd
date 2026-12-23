## Act II end screen, Act III start screen and Stratos Docks intro: the scenes exist, the catalog
## registers Mission 8, and the intro's cue file matches its 90 second length. Ported by hand from the
## NUnit `ActTransitionTests` (its file and JSON calls have no direct translation).
extends "res://tests/support/nunit_suite.gd"


## The four scenes the act transition needs are on disk.
func test_act_transition_scenes_exist_on_disk() -> void:
	for path in ["res://scenes/ui/act_ii_end_screen.tscn", "res://scenes/ui/act_iii_start_screen.tscn",
			"res://scenes/cutscenes/stratos_docks_intro.tscn", "res://scenes/gameplay/level8.tscn"]:
		nu_true(FileAccess.file_exists(path), "scene missing at " + path)


## The level catalog registers Mission 8 with all six abilities required.
func test_level_catalog_registers_mission8_stratos_docks() -> void:
	nu_greater_or_equal(LevelCatalog.count(), 8)
	var entry = LevelCatalog.get_entry(8)
	nu_equal(entry["number"], 8)
	nu_equal(entry["title"], "Stratos Docks")
	nu_equal(entry["scene_path"], "res://scenes/gameplay/level8.tscn")
	nu_equal(entry["abilities"].size(), 6)


## The intro runs 90 seconds and its cue file holds nine ordered cues ending at 90 seconds.
func test_stratos_docks_intro_cues_schema_matches90_seconds_duration() -> void:
	nu_equal(StratosDocksIntro.DURATION, 90.0)
	var cues_path := "res://assets/cutscenes/stratos_docks_intro/cues.json"
	nu_true(FileAccess.file_exists(cues_path), "cues.json missing at " + cues_path)
	var cues = JSON.parse_string(FileAccess.get_file_as_string(cues_path))
	nu_true(cues is Array)
	nu_equal(cues.size(), 9)
	var last_end := 0.0
	for cue in cues:
		for key in ["speaker", "text", "start", "end"]:
			nu_true(cue.has(key), "cue lacks " + key)
		var start: float = cue["start"]
		var end: float = cue["end"]
		nu_greater_or_equal(start, last_end - 0.01)
		nu_greater(end, start)
		last_end = end
	nu_equal(last_end, 90.0)
