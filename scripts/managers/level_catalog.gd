class_name LevelCatalog
extends RefCounted
## The single ordered list of campaign missions. Level selection, save/resume, level-to-level
## transitions and the operative unlock schedule all read this so that adding a mission is one new
## row plus one scene.
##
## Each entry is a Dictionary with: "number" (1-based; also the value stored in a save's
## current_level), "title" (display title for level cards), "scene_path" (mission scene),
## "narrative_key" (key into assets/narrative/*.json "levels"; a String because the JSON uses
## string keys), "grants" (operative display names that join the squad during the mission, in
## order) and "abilities" (signature-ability tags the mission's required route needs; every one
## must belong to an operative unlocked by the time the gate appears).

## Ability tags for each operative's signature ability (see OperativeRoster.ability_tag_of).
const PARRY := "parry"
const DOUSE := "douse"
const SLAM := "slam"
const RESONATE := "resonate"
const PHASE := "phase"
const BULWARK := "bulwark"

## Every ability tag, in the order the late missions list them.
const ALL_ABILITIES: Array[String] = [PARRY, DOUSE, SLAM, RESONATE, PHASE, BULWARK]

## All missions in play order. Built once by [method all].
static var _entries: Array[Dictionary] = []


## Builds one mission row.
static func _entry(number: int, title: String, grants: Array[String], abilities: Array[String]) -> Dictionary:
	return {
		"number": number,
		"title": title,
		"scene_path": "res://scenes/gameplay/level%d.tscn" % number,
		"narrative_key": str(number),
		"grants": grants,
		"abilities": abilities,
	}


## All missions in play order.
static func all() -> Array[Dictionary]:
	if _entries.is_empty():
		var none: Array[String] = []
		_entries = [
			_entry(1, "Ghost in the Gridlock", none, [PARRY]),
			_entry(2, "The Concrete Wildfire", ["Oceanus", "Apex Titan"], [PARRY, DOUSE, SLAM]),
			_entry(3, "Neon Rust and Data Dust", ["Aura Phoenicia", "Mirage Blade"], [SLAM, RESONATE, PHASE]),
			_entry(4, "Shattered Aegis", ["Surya Prime"], [PHASE, BULWARK]),
			_entry(5, "Names Without Numbers", none, [PHASE, RESONATE, DOUSE, SLAM]),
			_entry(6, "Cyber-Grave Labs", none, ALL_ABILITIES),
			_entry(7, "The Foundry Forge", none, ALL_ABILITIES),
			_entry(8, "Stratos Docks", none, ALL_ABILITIES),
			_entry(9, "Spire Outer Hull", none, ALL_ABILITIES),
			_entry(10, "The Cyber-Nexus", none, ALL_ABILITIES),
			_entry(11, "The Apex Bastion", none, ALL_ABILITIES),
			_entry(12, "Judgment Day", none, ALL_ABILITIES),
		]
	return _entries


## Number of playable missions.
static func count() -> int:
	return all().size()


## Clamps any saved or requested number into the valid 1..count range (old saves may hold 0 or
## retired 5-9).
static func clamp_number(number: int) -> int:
	return clampi(number, 1, count())


## Returns the entry for a (clamped) mission number.
static func get_entry(number: int) -> Dictionary:
	return all()[clamp_number(number) - 1]


## Scene path for a (clamped) mission number.
static func scene_path(number: int) -> String:
	return get_entry(number)["scene_path"]


## True when a mission follows [param number].
static func has_next(number: int) -> bool:
	return number < count()


## Operatives that have joined by the *start* of a mission: everyone granted in earlier missions.
static func granted_before(number: int) -> Array[String]:
	var joined: Array[String] = []
	for entry in all():
		if entry["number"] < number:
			joined.append_array(entry["grants"])
	return joined
