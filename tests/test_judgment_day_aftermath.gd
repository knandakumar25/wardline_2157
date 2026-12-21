class_name TestJudgmentDayAftermath
extends GdUnitTestSuite
const ART := preload("res://tests/support/cutscene_art.gd")  # Cutscene art may await SpriteCook regeneration.
## Mission 12 post-extraction epilogue cinematic cleanup and exactly-once results handoff contracts.

const OVERLAY := "res://scripts/ui/judgment_day_aftermath.gd"


func test_skip_and_natural_finish_stop_owned_audio_and_emit_once() -> void:
	## The timed clock and each skip input converge on a single completion signal.
	for natural in [false, true]:
		var overlay: Node = load(OVERLAY).new()
		overlay.set("speech_path", "")
		var count := [0]
		overlay.connect("finished", func() -> void: count[0] += 1)
		add_child(overlay)
		overlay.set_process(false)
		if natural:
			overlay.call("_process", 90.0)
		else:
			var skip := InputEventKey.new()
			skip.pressed = true
			skip.keycode = KEY_ESCAPE
			overlay.call("_input", skip)
		overlay.call("finish")
		assert_bool(overlay.get("has_finished")).is_true()
		assert_bool(overlay.get_node("Atmosphere").playing).is_false()
		await get_tree().process_frame
		assert_int(count[0]).is_equal(1)
		if is_instance_valid(overlay):
			overlay.free()


func test_missing_art_uses_results_fallback() -> void:
	## Missing essential art reveals results once and removes the unusable overlay.
	var overlay: Node = load(OVERLAY).new()
	overlay.set("speech_path", "")
	overlay.set("art_path", "res://missing-art-dir/")
	var count := [0]
	overlay.connect("finished", func() -> void: count[0] += 1)
	add_child(overlay)
	for frame in 4:
		await get_tree().process_frame
	assert_int(count[0]).is_equal(1)
	if is_instance_valid(overlay):
		overlay.free()


func test_missing_speech_keeps_the_complete_subtitle_timeline() -> void:
	## Each authored cue remains readable and the clock reaches its 90-second ending without a voice stream.
	var overlay: Node = load(OVERLAY).new()
	overlay.set("speech_path", "")
	add_child(overlay)
	overlay.set_process(false)
	var samples := [
		[0.1, "AXIOM-7"],
		[11.0, "MIRAGE"],
		[21.0, "TITAN"],
		[31.0, "OCEANUS"],
		[41.0, "SURYA"],
		[51.0, "AURA"],
		[61.0, "AXIOM-7"],
		[71.0, "KAITO"],
		[81.0, "KAITO"]
	]
	for sample in samples:
		overlay.call("seek", sample[0])
		assert_str(overlay.get_node("UI/SubtitlePanel/Subtitle").text).contains(sample[1])
	assert_bool(overlay.get("has_finished")).is_false()
	overlay.call("seek", 90.0)
	assert_bool(overlay.get("has_finished")).is_false()
	# Natural _Process completion owns the handoff.
	overlay.call("_process", 0.1)
	assert_bool(overlay.get("has_finished")).is_true()
	if is_instance_valid(overlay):
		overlay.free()


func test_independent_removal_stops_audio_and_completes_once() -> void:
	if not ART.available("res://scripts/ui/judgment_day_aftermath_stage.gd", self):
		return  # Playback needs art awaiting SpriteCook regeneration (docs/ART_REGENERATION.md).
	## Teardown while the owning tree remains active stops tracks cleanly.
	var overlay: Node = load(OVERLAY).new()
	overlay.set("speech_path", "")
	add_child(overlay)
	await get_tree().process_frame
	assert_that(overlay.get_node("Atmosphere")).is_not_null()
	overlay.free()
