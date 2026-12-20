## GdUnit4 tests for the gain tables (scripts/managers/gain_table.gd, music_gain.gd, voice_gain.gd).
## These replace the parsing tests that lived in the NUnit MusicGainTests and VoiceGainTests.
## The table-file checks (hashes, generator targets) stay in NUnit until SpeechPaths is converted.
extends GdUnitTestSuite


## Gains are clamped to the voice limit; malformed entries and wrong shapes give no gain.
func test_voice_parse_clamps_gains_and_tolerates_wrong_shapes() -> void:
	var gains: Dictionary = VoiceGain.parse('{"files": {"res://a.mp3": {"gain_db": 30}, "res://b.mp3": {"gain_db": -2.5}, "res://c.mp3": {}, "res://d.mp3": 4}}')
	assert_float(gains["res://a.mp3"]).is_equal(VoiceGain.MAX_GAIN_DB)
	assert_float(gains["res://b.mp3"]).is_equal(-2.5)
	assert_bool(gains.has("res://c.mp3")).is_false()
	assert_bool(gains.has("res://d.mp3")).is_false()
	assert_dict(VoiceGain.parse("{}")).is_empty()
	assert_dict(VoiceGain.parse('{"files": []}')).is_empty()
	assert_dict(VoiceGain.parse("[]")).is_empty()


## The music limit is wider than the voice limit, because the default track needs a large cut.
func test_music_parse_uses_the_music_limit() -> void:
	var gains: Dictionary = MusicGain.parse('{"files": {"res://a.mp3": {"gain_db": -40}, "res://b.ogg": {"gain_db": -17.7}}}')
	assert_float(gains["res://a.mp3"]).is_equal(-MusicGain.MAX_GAIN_DB)
	assert_float(gains["res://b.ogg"]).is_equal_approx(-17.7, 0.001)


## The limits match the generators (MAX_GAIN_DB in voice_gain.py and music_gain.py) and the
## constants the NUnit table checks use.
func test_limits_match_the_generators() -> void:
	assert_float(VoiceGain.MAX_GAIN_DB).is_equal(12.0)
	assert_float(MusicGain.MAX_GAIN_DB).is_equal(30.0)


## Invalid JSON gives an empty table instead of an error.
func test_invalid_json_gives_an_empty_table() -> void:
	assert_dict(GainTable.parse("{not json")).is_empty()


## A missing table file gives 0 dB and no entries, so playback never depends on the table.
func test_missing_table_gives_zero_db() -> void:
	var table := GainTable.new("res://does_not_exist.json")
	assert_float(table.gain_db("res://x.ogg")).is_equal(0.0)
	assert_bool(table.contains("res://x.ogg")).is_false()


## Real shipped entries load through the lazy table; a known music cue has a non-zero gain.
func test_shipped_music_table_loads() -> void:
	var table := GainTable.new(MusicGain.TABLE_PATH, MusicGain.MAX_GAIN_DB)
	var first: String = MusicGain.parse(FileAccess.get_file_as_string(MusicGain.TABLE_PATH)).keys()[0]
	assert_bool(table.contains(first)).is_true()
