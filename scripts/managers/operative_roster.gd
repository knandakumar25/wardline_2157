class_name OperativeRoster
extends RefCounted
## Tracks which operatives the player has earned, which one is active, and which ability lessons
## have been shown.
##
## The roster is deliberately *derived* from campaign progress instead of being stored separately:
## the squad at the start of mission N is the starter plus everyone granted by missions before N
## ([LevelCatalog]). Joins that happen mid-mission are applied live with [method unlock] and simply
## replay if the mission is reloaded, so nothing extra needs to be saved and old saves keep working.
##
## This class has no node dependencies so it can be unit tested directly.

## Raised after an operative is newly unlocked, with the operative's display name.
signal operative_unlocked(name: String)
## Raised after the active operative changes, with the new operative's display name.
signal active_changed(name: String)

## The operative every new campaign begins with (the story's lead).
const STARTER := "Cyber Shogun"

## Canonical roster order, used for cycling and for listing locked operatives.
const ROSTER_ORDER: Array[String] = [
	"Cyber Shogun", "Oceanus", "Apex Titan", "Aura Phoenicia", "Mirage Blade", "Surya Prime",
]

## Display name of the operative the player is controlling.
var active: String = STARTER

var _mission: int = 0
## Unlocked operative display names (used as a set).
var _unlocked: Dictionary = {}
## Operatives whose ability lesson has been shown (used as a set).
var _lessons_seen: Dictionary = {}

## The roster used by whatever mission is currently loaded; built on first use.
static var _current: OperativeRoster = null


## The roster used by whatever mission is currently loaded.
static func current() -> OperativeRoster:
	if _current == null:
		_current = for_level_start(1)
	return _current


## Signature-ability tag of each operative (see the [LevelCatalog] constants).
static func _ability_tags() -> Dictionary:
	return {
		"Cyber Shogun": LevelCatalog.PARRY,
		"Oceanus": LevelCatalog.DOUSE,
		"Apex Titan": LevelCatalog.SLAM,
		"Aura Phoenicia": LevelCatalog.RESONATE,
		"Mirage Blade": LevelCatalog.PHASE,
		"Surya Prime": LevelCatalog.BULWARK,
	}


## Unlocked operatives in canonical roster order.
func unlocked() -> Array[String]:
	var list: Array[String] = []
	for name in ROSTER_ORDER:
		if _unlocked.has(name):
			list.append(name)
	return list


## Unlocked operatives fielded on this mission; Surya remains at the civilian queue in Mission 5.
func available() -> Array[String]:
	var list: Array[String] = []
	for name in unlocked():
		if is_available(name):
			list.append(name)
	return list


## Separates story ownership from mission deployment without altering save data.
func is_available(name: String) -> bool:
	return is_unlocked(name) and not (_mission == 5 and normalize(name) == "Surya Prime")


## Explains a known operative's off-field role in squad UI.
func availability_reason(name: String) -> String:
	return "Protecting the queue" if is_unlocked(name) and not is_available(name) else ""


## Signature-ability tag of an operative (see the [LevelCatalog] constants), or "" if unknown.
static func ability_tag_of(operative: String) -> String:
	return _ability_tags().get(normalize(operative), "")


## Builds the roster a player has at the start of mission [param level] (earlier grants only).
static func for_level_start(level: int) -> OperativeRoster:
	var roster := OperativeRoster.new()
	roster._mission = level
	roster._unlocked[STARTER] = true
	for name in LevelCatalog.granted_before(level):
		roster._unlocked[normalize(name)] = true
	# Anyone who joined in an earlier mission already had their lesson there; the starter's lesson
	# belongs to mission 1.
	for name in roster._unlocked:
		if level > 1 or name != STARTER:
			roster._lessons_seen[name] = true
	return roster


## Replaces [method current] with the roster for the start of [param level] and returns it.
static func begin_level(level: int) -> OperativeRoster:
	_current = for_level_start(level)
	return _current


## Maps any alias ("titan", "Kaito", a civilian name...) to the operative's display name; unknown
## names become the starter. Mirrors the operative registry's matching but needs no engine state.
static func normalize(name: String) -> String:
	var trimmed := name.strip_edges()
	if trimmed.is_empty():
		return STARTER
	for known in ROSTER_ORDER:
		if known.nocasecmp_to(trimmed) == 0:
			return known
	var lower := trimmed.to_lower()
	if "surya" in lower or "arjun" in lower:
		return "Surya Prime"
	if "oceanus" in lower or "kiana" in lower:
		return "Oceanus"
	if "mirage" in lower or "zayd" in lower:
		return "Mirage Blade"
	if "titan" in lower or "tariq" in lower or "apex" in lower:
		return "Apex Titan"
	if "phoenicia" in lower or "maya" in lower or "aura" in lower:
		return "Aura Phoenicia"
	return STARTER


## True when the operative has joined the squad.
func is_unlocked(name: String) -> bool:
	return _unlocked.has(normalize(name))


## True when the squad contains an operative whose signature ability has this tag.
func has_ability(tag: String) -> bool:
	for name in _unlocked:
		if ability_tag_of(name) == tag:
			return true
	return false


## Adds an operative to the squad. Returns true only the first time (so recruit beats fire once).
func unlock(name: String) -> bool:
	var normalized := normalize(name)
	if _unlocked.has(normalized):
		return false
	_unlocked[normalized] = true
	operative_unlocked.emit(normalized)
	return true


## Makes an unlocked operative active. Locked operatives are refused so a locked hero can never be
## fielded.
func set_active(name: String) -> bool:
	var normalized := normalize(name)
	if not is_available(normalized):
		return false
	if active != normalized:
		active = normalized
		active_changed.emit(normalized)
	return true


## Steps to the next (+1) or previous (-1) unlocked operative in roster order, wrapping; returns
## the new active name.
func cycle(direction: int) -> String:
	var list := available()
	if list.size() <= 1:
		return active
	var index := list.find(active)
	var next := posmod(index + signi(direction), list.size())
	set_active(list[next])
	return active


## True once the operative's ability lesson has been shown (or was shown in an earlier mission).
func lesson_seen(operative: String) -> bool:
	return _lessons_seen.has(normalize(operative))


## Records that the operative's lesson is complete so it is never shown again this session.
func mark_lesson_seen(operative: String) -> void:
	_lessons_seen[normalize(operative)] = true
