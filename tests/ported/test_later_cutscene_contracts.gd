## Contract checks for the later-mission cutscenes (Missions 6-12 intros and aftermaths), ported from the
## NUnit classes `*IntroTests` and `*AftermathTests`: the overlay's duration constant, that its scene and cue
## file exist, that the cue file names the expected speakers and keywords, that intro cues are ordered and end
## on the duration, and that the level catalog row for each intro's mission is right. Behaviour (skip, finish,
## audio) is covered by the per-cutscene `test_*_intro.gd` / `test_*_aftermath.gd` suites.
extends GdUnitTestSuite

## One row per cutscene. `cue_count` is -1 when the old test did not check it; `mission` is 0 when the old
## test did not check the level catalog; `tolerance` is how far a cue may start before the previous one ends.
const ROWS: Array[Dictionary] = [
	{"script": "apex_bastion_aftermath", "duration": 90.0, "scene": "apex_bastion_aftermath", "contains": ["AXIOM-7", "TITAN", "OCEANUS", "SURYA", "AURA", "MIRAGE", "KAITO", "Praetor", "throne room", "Judgment Day"], "cue_count": -1, "mission": 0, "title": "", "tolerance": 0.0},
	{"script": "apex_bastion_intro", "duration": 90.0, "scene": "apex_bastion_intro", "contains": [], "cue_count": 9, "mission": 11, "title": "The Apex Bastion", "tolerance": 0.0},
	{"script": "cyber_grave_aftermath", "duration": 90.0, "scene": "cyber_grave_aftermath", "contains": ["AXIOM-7", "OCEANUS", "AURA", "TITAN", "MIRAGE", "SURYA", "KAITO", "Spire"], "cue_count": -1, "mission": 0, "title": "", "tolerance": 0.0},
	{"script": "cyber_grave_intro", "duration": 120.0, "scene": "cyber_grave_intro", "contains": ["Cyber-Grave", "AXIOM-7", "KAITO", "OCEANUS"], "cue_count": -1, "mission": 0, "title": "", "tolerance": 0.0},
	{"script": "cyber_nexus_aftermath", "duration": 90.0, "scene": "cyber_nexus_aftermath", "contains": ["AXIOM-7", "MIRAGE", "TITAN", "OCEANUS", "SURYA", "AURA", "KAITO", "Overseer", "Apex Bastion"], "cue_count": -1, "mission": 0, "title": "", "tolerance": 0.0},
	{"script": "cyber_nexus_intro", "duration": 90.0, "scene": "cyber_nexus_intro", "contains": [], "cue_count": 9, "mission": 10, "title": "The Cyber-Nexus", "tolerance": 0.01},
	{"script": "foundry_forge_aftermath", "duration": 90.0, "scene": "foundry_forge_aftermath", "contains": ["AXIOM-7", "TITAN", "OCEANUS", "AURA", "MIRAGE", "SURYA", "KAITO", "Stratos Docks"], "cue_count": -1, "mission": 0, "title": "", "tolerance": 0.0},
	{"script": "foundry_forge_intro", "duration": 90.0, "scene": "foundry_forge_intro", "contains": ["AXIOM-7", "KAITO", "TITAN", "OCEANUS", "AURA", "MIRAGE", "SURYA", "Foundry Forge", "sky-shields"], "cue_count": -1, "mission": 0, "title": "", "tolerance": 0.0},
	{"script": "judgment_day_aftermath", "duration": 90.0, "scene": "judgment_day_aftermath", "contains": ["AXIOM-7", "MIRAGE", "TITAN", "OCEANUS", "SURYA", "AURA", "KAITO", "Singularity", "free"], "cue_count": -1, "mission": 0, "title": "", "tolerance": 0.0},
	{"script": "judgment_day_intro", "duration": 90.0, "scene": "judgment_day_intro", "contains": [], "cue_count": 9, "mission": 12, "title": "Judgment Day", "tolerance": 0.0},
	{"script": "spire_outer_hull_aftermath", "duration": 90.0, "scene": "spire_outer_hull_aftermath", "contains": ["AXIOM-7", "TITAN", "OCEANUS", "SURYA", "AURA", "MIRAGE", "KAITO", "Sentinel", "Cyber-Nexus"], "cue_count": -1, "mission": 0, "title": "", "tolerance": 0.0},
	{"script": "spire_outer_hull_intro", "duration": 90.0, "scene": "spire_outer_hull_intro", "contains": [], "cue_count": 9, "mission": 9, "title": "Spire Outer Hull", "tolerance": 0.01},
	{"script": "stratos_docks_aftermath", "duration": 90.0, "scene": "stratos_docks_aftermath", "contains": ["AXIOM-7", "TITAN", "OCEANUS", "AURA", "MIRAGE", "SURYA", "KAITO", "ion thrusters", "outer hull"], "cue_count": -1, "mission": 0, "title": "", "tolerance": 0.0},
]


## Returns the overlay's `DURATION` constant from its script.
func _duration_of(script_name: String) -> float:
	var script: Script = load("res://scripts/ui/%s.gd" % script_name)
	return float(script.get_script_constant_map()["DURATION"])


## Reads a cue file as parsed JSON, or null when it is missing or invalid.
func _cues(scene: String) -> Variant:
	var path := "res://assets/cutscenes/%s/cues.json" % scene
	if not FileAccess.file_exists(path):
		return null
	return JSON.parse_string(FileAccess.get_file_as_string(path))


## Every overlay's timeline is the exact length its audio and subtitles were authored for.
func test_every_cutscene_has_its_authored_duration() -> void:
	for row in ROWS:
		assert_float(_duration_of(row["script"])).override_failure_message(row["script"]).is_equal(row["duration"])


## The standalone scene file sits in scenes/cutscenes, and each intro's mission scene exists too.
func test_scene_files_exist() -> void:
	for row in ROWS:
		assert_bool(FileAccess.file_exists("res://scenes/cutscenes/%s.tscn" % row["scene"])) \
				.override_failure_message("scene missing for %s" % row["script"]).is_true()
		if row["mission"] > 0:
			assert_bool(FileAccess.file_exists("res://scenes/gameplay/level%d.tscn" % row["mission"])).is_true()


## The cue file mentions the speakers and keywords the story relies on.
func test_cue_files_name_the_expected_speakers_and_keywords() -> void:
	for row in ROWS:
		if row["contains"].is_empty():
			continue
		var path := "res://assets/cutscenes/%s/cues.json" % row["scene"]
		assert_bool(FileAccess.file_exists(path)).override_failure_message("cues.json missing for %s" % row["script"]).is_true()
		var text := FileAccess.get_file_as_string(path)
		for word in row["contains"]:
			assert_bool(word in text).override_failure_message("%s: cues.json lacks \"%s\"" % [row["script"], word]).is_true()


## Intro cues are an ordered list that fills the whole timeline and carries speaker-tagged subtitles.
func test_intro_cues_are_ordered_and_end_on_the_duration() -> void:
	for row in ROWS:
		if row["cue_count"] < 0:
			continue
		var cues: Variant = _cues(row["scene"])
		assert_bool(cues is Array).override_failure_message("%s cues are not a list" % row["script"]).is_true()
		assert_int(cues.size()).is_equal(row["cue_count"])
		var last_end := 0.0
		for cue in cues:
			var start := float(cue["start"])
			var finish := float(cue["end"])
			assert_bool(start >= last_end - row["tolerance"]).is_true()
			assert_bool(finish > start).is_true()
			assert_bool(str(cue["speaker"]).is_empty()).is_false()
			assert_bool(str(cue["text"]).is_empty()).is_false()
			assert_bool(str(cue["subtitle"]).begins_with(str(cue["speaker"]) + ":")).is_true()
			last_end = finish
		assert_float(last_end).is_equal(row["duration"])


## The catalog row for each intro's mission has the right number, title, scene and six required abilities.
func test_level_catalog_rows_for_later_missions() -> void:
	for row in ROWS:
		if row["mission"] <= 0:
			continue
		assert_int(LevelCatalog.count()).is_greater_equal(row["mission"])
		var entry := LevelCatalog.get_entry(row["mission"])
		assert_int(entry["number"]).is_equal(row["mission"])
		assert_str(entry["title"]).is_equal(row["title"])
		assert_str(entry["scene_path"]).is_equal("res://scenes/gameplay/level%d.tscn" % row["mission"])
		assert_int(OperativeRoster.for_level_start(row["mission"]).available().size()).is_equal(6)
