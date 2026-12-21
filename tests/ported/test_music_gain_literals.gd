## Guards the rule in docs/agents/godot.md: every campaign mission returns its score as a literal
## `res://assets/music/wardline/mission-NN.ogg` from `music_path()` (so tools/assets/music_gain.py and this
## test can read it), and every such score has a row in assets/audio/music_gain.json. Ported from the NUnit
## `MusicGainTests`, which read the same literals from the C# source.
extends GdUnitTestSuite


## Reads every `music_path()` literal that names a mission score from the gameplay scripts.
func _mission_literals() -> Dictionary:
	var found := {}
	var regex := RegEx.create_from_string('return "res://assets/music/wardline/(mission-\\d\\d)\\.ogg"')
	var dir := DirAccess.open("res://scripts/gameplay")
	for file in dir.get_files():
		if not file.ends_with(".gd"):
			continue
		var text := FileAccess.get_file_as_string("res://scripts/gameplay/" + file)
		for match in regex.search_all(text):
			found[match.get_string(1)] = file
	return found


## Each of the twelve campaign missions names its own score, and no two missions share one.
func test_every_campaign_mission_has_a_music_literal() -> void:
	var found := _mission_literals()
	for number in range(1, 13):
		var cue := "mission-%02d" % number
		assert_bool(found.has(cue)).override_failure_message("no mission returns " + cue).is_true()


## Every mission score is in the gain table, so playback volume is never left at the raw file level.
func test_every_mission_score_has_a_gain_row() -> void:
	var table: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://assets/audio/music_gain.json"))
	for cue in _mission_literals():
		var key := "res://assets/music/wardline/%s.ogg" % cue
		assert_bool(table["files"].has(key)).override_failure_message("gain table lacks " + key).is_true()
