## GdUnit4 tests for the converted Intro/Aftermath/Opening/Remembers overlays in scripts/ui.
##
## Each overlay is built inside the test tree (its _ready makes the stage, subtitle and Skip button) and then
## checked for the rules every one of them shares: seeking sets the timeline without finishing it, and
## finish() emits `finished` exactly once however many times it is called. This does not play the audio or
## check pixels; the pixel comparison against the C# originals is tools/convert/verify_stage.py.
extends GdUnitTestSuite

## Every converted overlay that has a timeline, a `finished` signal and `seek`.
const OVERLAYS := [
	"concrete_wildfire_intro", "neon_rust_intro", "shattered_aegis_intro", "apex_bastion_intro",
	"cyber_grave_intro", "cyber_nexus_intro", "foundry_forge_intro", "judgment_day_intro",
	"spire_outer_hull_intro", "stratos_docks_intro", "wildfire_aftermath", "neon_rust_aftermath",
	"names_without_numbers_aftermath", "apex_bastion_aftermath", "cyber_grave_aftermath",
	"cyber_nexus_aftermath", "foundry_forge_aftermath", "judgment_day_aftermath",
	"spire_outer_hull_aftermath", "stratos_docks_aftermath", "tokyo_remembers", "act_ii_opening",
]


## Builds one overlay by file name and adds it to the test tree.
func _make(file: String) -> Node:
	var script := load("res://scripts/ui/%s.cs" % file.to_pascal_case().replace("ActIi", "ActII")) as Script
	assert_object(script).is_not_null()
	var overlay := script.new() as Node
	add_child(overlay)
	return overlay


## Seeking moves the timeline to the requested second (inside the duration) and never finishes it.
func test_seek_sets_timeline_without_finishing() -> void:
	for file in OVERLAYS:
		var overlay := _make(file)
		overlay.set_process(false)
		overlay.call("Seek", 2.0)
		assert_float(float(overlay.get("Elapsed"))).override_failure_message(file).is_equal_approx(2.0, 0.001)
		assert_bool(bool(overlay.get("HasFinished"))).override_failure_message(file).is_false()
		overlay.free()


## finish() emits `finished` once; a second call (skip pressed twice) does nothing more. Most overlays hand
## over one frame later (so the skip press has left GUI dispatch), hence the wait before counting.
func test_finish_emits_once() -> void:
	for file in OVERLAYS:
		var overlay := _make(file)
		overlay.set_process(false)
		var count := [0]
		overlay.connect("Finished", func() -> void: count[0] += 1)
		overlay.call("Finish")
		overlay.call("Finish")
		assert_bool(bool(overlay.get("HasFinished"))).override_failure_message(file).is_true()
		await get_tree().process_frame
		await get_tree().process_frame
		assert_int(count[0]).override_failure_message(file).is_equal(1)
		if is_instance_valid(overlay):  # the overlays free themselves after handing over
			overlay.free()


## Seeking backwards is allowed (QA review) and clamps below zero to zero.
func test_seek_backwards_and_clamp() -> void:
	var overlay := _make("concrete_wildfire_intro")
	overlay.set_process(false)
	overlay.call("Seek", 30.0)
	overlay.call("Seek", 5.0)
	assert_float(float(overlay.get("Elapsed"))).is_equal_approx(5.0, 0.001)
	overlay.call("Seek", -3.0)
	assert_float(float(overlay.get("Elapsed"))).is_equal_approx(0.0, 0.001)
	overlay.free()
