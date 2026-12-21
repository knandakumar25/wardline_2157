## Guards the art regeneration list, the open-world expansion art and the later-campaign cutscene media.
## Ported by hand from the NUnit `ArtRegenerationSpecTests`, `ExpansionArtTests` and `LaterCampaignMediaTests`.
## Image sizes are read from each PNG header (IHDR width and height are big-endian at bytes 16-23).
extends "res://tests/support/nunit_suite.gd"

const FAMILIES := ["cyber_grave", "foundry_forge", "stratos_docks", "spire_outer_hull", "cyber_nexus", "apex_bastion", "judgment_day"]
const PLACES := ["rio", "reykjavik", "sydney", "mothership"]


## Parses a JSON file under res://.
func _json(path: String) -> Variant:
	return JSON.parse_string(FileAccess.get_file_as_string(path))


## Every image the regeneration list names, as dictionaries with path, width, height and status.
func _spec_images() -> Array:
	var images := []
	for group in _json("res://docs/art_regeneration.json")["groups"]:
		images.append_array(group["images"])
	return images


## Reads a PNG's [width, height] from its header, or [] when the file is not a PNG.
func _png_size(path: String) -> Array:
	var f := FileAccess.open(path, FileAccess.READ)
	var header := f.get_buffer(24)
	if header.size() < 24 or header.slice(1, 4).get_string_from_ascii() != "PNG":
		return []
	var w := (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19]
	var h := (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23]
	return [w, h]


## The list still describes every deleted image, once each.
func test_spec_lists_every_deleted_image_once() -> void:
	var images := _spec_images()
	nu_equal(images.size(), 537)
	nu_equal(nu_distinct(images.map(func(i): return i["path"])).size(), images.size())
	nu_true(images.all(func(i): return i["width"] > 0 and i["height"] > 0))


## Every image is "remake", "skip: ..." or a copy of a listed image that is itself remade.
func test_every_image_has_a_valid_status() -> void:
	var statuses := {}
	for image in _spec_images():
		statuses[image["path"]] = image["status"]
	for path in statuses:
		var status: String = statuses[path]
		if status == "remake" or status.begins_with("skip: "):
			continue
		nu_true(status.begins_with("copy of `"), path)
		var source := status.substr("copy of `".length()).rstrip("`")
		nu_equal(statuses.get(source, ""), "remake", path + " copies " + source)


## Each listed PNG is either absent or a PNG at exactly the listed size (JPG, ICO and SVG entries are skipped).
func test_regenerated_images_are_absent_or_the_listed_size() -> void:
	for image in _spec_images():
		var path: String = "res://" + image["path"]
		if not FileAccess.file_exists(path) or not path.to_lower().ends_with(".png"):
			continue
		var size := _png_size(path)
		nu_not_empty(size, path + " is not a PNG")
		if not size.is_empty():
			nu_equal(size, [image["width"], image["height"]], path)


## Each expansion place has 8 module and 8 landmark images, all 384x384 PNGs.
func test_every_place_has_its_sixteen_images_at_the_standard_size() -> void:
	for place in PLACES:
		for i in range(8):
			for kind in ["module", "landmark"]:
				var file := "res://assets/world/%s/%s_%d.png" % [place, kind, i]
				nu_true(FileAccess.file_exists(file), "%s/%s_%d.png is missing" % [place, kind, i])
				nu_equal(_png_size(file), [384, 384], file)


## The art folder a city definition points at is the folder checked above.
func test_every_place_definition_points_at_its_art_folder() -> void:
	for place in PLACES:
		var city := CityRegistry.by_id(place)
		nu_not_null(city, place)
		nu_equal(city.art_folder, "res://assets/world/%s/" % place)


## Every shipped audio hash matches its decoder report; atmosphere tracks are never duplicates.
func test_audio_hashes_match_fourteen_complete_timelines_and_distinct_beds() -> void:
	var report: Dictionary = _json("res://assets/cutscenes/later_campaign_validation.json")
	var atmosphere_hashes := {}
	nu_equal(report.size(), 14)
	for scene in report:
		for track in report[scene]:
			var name: String = track["track"]
			var hash := FileAccess.get_sha256("res://assets/cutscenes/%s/%s.ogg" % [scene, name])
			nu_equal(hash, track["sha256"], scene + "/" + name)
			nu_within(track["decoded_duration"], 120.0 if scene == "cyber_grave_intro" else 90.0, 0.03)
			nu_less(track["peak_dbfs"], -0.4)
			if name == "atmosphere":
				nu_false(atmosphere_hashes.has(hash))
				atmosphere_hashes[hash] = true


## All 117 new cues keep full natural-speed takes and resolve real cast voice ids.
func test_new_speech_uses_complete_unaccelerated_takes_and_established_voices() -> void:
	var count := 0
	for family in FAMILIES:
		for suffix in ["intro", "aftermath"]:
			var scene: String = family + "_" + suffix
			if scene == "cyber_grave_intro":
				continue # Preserve the existing accepted recording.
			var path := "res://assets/cutscenes/" + scene
			var timing: Dictionary = _json(path + "/dialogue_timing.json")
			var speech: Array = _json(path + "/speech_provenance.json")
			nu_equal(speech.size(), 9)
			for cue in timing["cues"]:
				nu_equal(cue["tempo"], 1)
				nu_true(cue["complete_take"])
				nu_less_or_equal(cue["end"], cue["window_end"])
				count += 1
			for voice in speech:
				var provenance := FileAccess.get_file_as_string("res://" + String(voice["cast_source"]))
				nu_contains(provenance, voice["voice_id"])
				nu_equal(voice["settings"]["speed"], 1)
	nu_equal(count, 117)
