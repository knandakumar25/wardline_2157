class_name WorldSave
extends RefCounted
## Versioned exploration snapshot, stored as a document of the account's save slot. Treat as a value:
## use [method copy] before changing a field you did not create. The JSON layout matches the C#
## record's (PascalCase names, the same nesting) so existing saves load unchanged.

var version: int = 1
## World identity, for example "neo-los-angeles-v1" (or the legacy "neo-kyoto-v1").
var world: String = ""
var position: WorldPoint
## Map waypoint, or null.
var waypoint: WorldPoint = null
var last_extraction: WorldPoint
## "world" or "mission".
var resume: String = "world"
## Last campaign mission cleared (1..12).
var mission: int = 1
var operative: String = ""
## quest id -> chosen branch id (String) or null.
var completed_quests: Dictionary = {}
## quest id -> objective index.
var active_quests: Dictionary = {}
## region id (int) -> chosen branch id.
var district_choices: Dictionary = {}
## Vehicle ids owned (a Dictionary used as a set).
var unlocked_vehicles: Dictionary = {}
## Active vehicle id, or "".
var active_vehicle: String = ""
var world_time_minutes: float = 0.0
## faction id -> reputation.
var faction_reputation: Dictionary = {}
## HQ amenity ids unlocked (set).
var unlocked_hq_amenities: Dictionary = {}
## City the player is in (Los Angeles' record stores which), or "".
var current_city: String = ""
## operation id -> times cleared.
var operation_clears: Dictionary = {}


## A first arrival in a city. Used only for cities other than Los Angeles, each of which keeps its
## own record, so quest progress and region-numbered choices cannot collide between cities.
static func arrival_in(city: WorldDefinition, p_mission: int, p_operative: String) -> WorldSave:
	var s := WorldSave.new()
	s.world = city.identity
	s.position = city.skyport
	s.last_extraction = city.skyport
	s.mission = LevelCatalog.clamp_number(p_mission)
	s.operative = OperativeRoster.normalize(p_operative)
	s.unlocked_vehicles = {"veh_starter_bike": true}
	return s


## Creates a safe post-mission arrival; completion, including Mission 12, always resumes exploration.
static func after_mission(p_mission: int, p_operative: String = OperativeRoster.STARTER) -> WorldSave:
	var number := LevelCatalog.clamp_number(p_mission)
	var entrance: WorldPoint = WorldCatalog.entrances()[number - 1].position
	var safe: WorldPoint = WorldCatalog.nearest_station(entrance).position
	var s := WorldSave.new()
	s.world = WorldCatalog.IDENTITY
	s.position = safe
	s.last_extraction = safe
	s.mission = number
	s.operative = OperativeRoster.normalize(p_operative)
	s.unlocked_vehicles = {"veh_starter_bike": true}
	return s


## An independent copy (collections are duplicated; points are shared because they are immutable).
func copy() -> WorldSave:
	var s := WorldSave.new()
	s.version = version
	s.world = world
	s.position = position
	s.waypoint = waypoint
	s.last_extraction = last_extraction
	s.resume = resume
	s.mission = mission
	s.operative = operative
	s.completed_quests = completed_quests.duplicate()
	s.active_quests = active_quests.duplicate()
	s.district_choices = district_choices.duplicate()
	s.unlocked_vehicles = unlocked_vehicles.duplicate()
	s.active_vehicle = active_vehicle
	s.world_time_minutes = world_time_minutes
	s.faction_reputation = faction_reputation.duplicate()
	s.unlocked_hq_amenities = unlocked_hq_amenities.duplicate()
	s.current_city = current_city
	s.operation_clears = operation_clears.duplicate()
	return s


## Rejects unsupported identities, unsafe coordinates and unknown modes instead of overwriting future
## saves. Accepts both neo-los-angeles-v1 and legacy neo-kyoto-v1 saves.
func valid() -> bool:
	var city := CityRegistry.for_identity(world)
	if version != 1 or city == null or position == null or last_extraction == null:
		return false
	return city.in_bounds(position) and city.in_bounds(last_extraction) \
		and (waypoint == null or city.in_bounds(waypoint)) \
		and (resume == "world" or resume == "mission") \
		and mission >= 1 and mission <= LevelCatalog.count() \
		and OperativeRoster.ROSTER_ORDER.has(operative) \
		and (current_city.is_empty() or CityRegistry.by_id(current_city) != null)


## Returns a copy with a quest marked as completed, updating any chosen branch.
func with_quest_completed(quest_id: String, branch_choice: Variant) -> WorldSave:
	var s := copy()
	s.completed_quests[quest_id] = branch_choice
	s.active_quests.erase(quest_id)
	if branch_choice != null and not String(branch_choice).is_empty():
		var quest := CityRegistry.find_quest(quest_id)
		if quest != null:
			s.district_choices[quest.region_id] = branch_choice
	return s


## Value equality with nested collections; null and empty collections are the same.
func equals(other: WorldSave) -> bool:
	if other == null:
		return false
	if version != other.version or world != other.world or not WorldPoint.same(position, other.position) \
			or not WorldPoint.same(waypoint, other.waypoint) or not WorldPoint.same(last_extraction, other.last_extraction) \
			or resume != other.resume or mission != other.mission or operative != other.operative \
			or absf(world_time_minutes - other.world_time_minutes) > 0.0001 or active_vehicle != other.active_vehicle \
			or current_city != other.current_city:
		return false
	return operation_clears == other.operation_clears and completed_quests == other.completed_quests \
		and active_quests == other.active_quests and district_choices == other.district_choices \
		and unlocked_vehicles == other.unlocked_vehicles and faction_reputation == other.faction_reputation \
		and unlocked_hq_amenities == other.unlocked_hq_amenities


## The save-file form (PascalCase, as the C# record serialized it: sets as arrays, integer keys as text).
func to_json_dict() -> Dictionary:
	var choices := {}
	for key in district_choices:
		choices[str(key)] = district_choices[key]
	return {
		"Version": version, "World": world, "Position": position.to_dict(),
		"Waypoint": waypoint.to_dict() if waypoint != null else null,
		"LastExtraction": last_extraction.to_dict(), "Resume": resume, "Mission": mission, "Operative": operative,
		"CompletedQuests": completed_quests.duplicate(), "ActiveQuests": active_quests.duplicate(),
		"DistrictChoices": choices, "UnlockedVehicles": unlocked_vehicles.keys(),
		"ActiveVehicle": active_vehicle if not active_vehicle.is_empty() else null,
		"WorldTimeMinutes": world_time_minutes, "FactionReputation": faction_reputation.duplicate(),
		"UnlockedHqAmenities": unlocked_hq_amenities.keys(),
		"CurrentCity": current_city if not current_city.is_empty() else null,
		"OperationClears": operation_clears.duplicate()}


## Reads a record from its save-file form; returns null when the JSON is not a world record.
static func from_json_dict(data: Variant) -> WorldSave:
	if not data is Dictionary:
		return null
	var s := WorldSave.new()
	s.version = int(data.get("Version", 0))
	s.world = str(data.get("World", ""))
	s.position = WorldPoint.from_dict(data.get("Position"))
	s.waypoint = WorldPoint.from_dict(data.get("Waypoint"))
	s.last_extraction = WorldPoint.from_dict(data.get("LastExtraction"))
	s.resume = str(data.get("Resume", ""))
	s.mission = int(data.get("Mission", 0))
	s.operative = str(data.get("Operative", ""))
	s.completed_quests = _dict_or_empty(data.get("CompletedQuests"))
	var active := _dict_or_empty(data.get("ActiveQuests"))
	for key in active:
		s.active_quests[key] = int(active[key])
	var choices := _dict_or_empty(data.get("DistrictChoices"))
	for key in choices:
		s.district_choices[int(key)] = choices[key]
	s.unlocked_vehicles = _set_from(data.get("UnlockedVehicles"))
	s.active_vehicle = str(data["ActiveVehicle"]) if data.get("ActiveVehicle") != null else ""
	s.world_time_minutes = float(data.get("WorldTimeMinutes", 0.0))
	var reputation := _dict_or_empty(data.get("FactionReputation"))
	for key in reputation:
		s.faction_reputation[key] = int(reputation[key])
	s.unlocked_hq_amenities = _set_from(data.get("UnlockedHqAmenities"))
	s.current_city = str(data["CurrentCity"]) if data.get("CurrentCity") != null else ""
	var clears := _dict_or_empty(data.get("OperationClears"))
	for key in clears:
		s.operation_clears[key] = int(clears[key])
	return s


## A Dictionary, or an empty one when the value is missing or another type.
static func _dict_or_empty(value: Variant) -> Dictionary:
	return value if value is Dictionary else {}


## A set (Dictionary of true) from a JSON array; anything else gives an empty set.
static func _set_from(value: Variant) -> Dictionary:
	var result := {}
	if value is Array:
		for item in value:
			result[str(item)] = true
	return result
