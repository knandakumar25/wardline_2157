class_name CityBuilder
extends RefCounted
## Turns a [CityBuilder.CitySpec] into a playable city with the same layout rules everywhere: four
## 16 km districts around central hubs, each hub's people and fights within a short walk, kept clear
## of props. The spec classes below are the data the city files fill in.

## The middle step of a quest. VOTE replaces the usual fight with a saved decision.
enum QuestShape { REPAIR, INVESTIGATE, DELIVER, VOTE }

## The central station of each district, in region order.
const HUB_STATIONS: Array[int] = [5, 6, 9, 10]

static var _stations: Array = []


## A district: its name, ground type, whether it is built up, allowed art modules and two landmarks.
class DistrictSpec:
	var name: String
	var biome: String
	var urban: bool
	var prop_kinds: Array
	var building: String
	var scenic: String

	## Creates a district spec.
	func _init(p_name: String, p_biome: String, p_urban: bool, p_prop_kinds: Array, p_building: String, p_scenic: String) -> void:
		name = p_name
		biome = p_biome
		urban = p_urban
		prop_kinds = p_prop_kinds
		building = p_building
		scenic = p_scenic


## A resident. Person N lives in district N/2; odd and even people stand on opposite sides of the hub.
class PersonSpec:
	var key: String
	var name: String
	var title: String
	var faction: String
	var greeting: String

	## Creates a person spec.
	func _init(p_key: String, p_name: String, p_title: String, p_faction: String, p_greeting: String) -> void:
		key = p_key
		name = p_name
		title = p_title
		faction = p_faction
		greeting = p_greeting


## One quest, written as story only; [CityBuilder] places it. Slot 0 comes first in its district and
## slot 1 requires it. The speaker is person district*2+slot, who also gives the opening conversation.
class QuestSpec:
	var district: int
	var slot: int
	var title: String
	var summary: String
	var shape: QuestShape
	var talk_goal: String
	var talk_lines: Array
	var step_goal: String
	var step_speaker: String
	var step_lines: Array
	var final_goal: String
	## Closing lines of a vote quest, or null.
	var vote_closing_lines: Variant
	## Array of QuestModels.QuestBranchChoice for a vote quest, or null.
	var choices: Variant
	var for_city_operative: bool

	## Creates a quest spec.
	func _init(p_district: int, p_slot: int, p_title: String, p_summary: String, p_shape: QuestShape,
			p_talk_goal: String, p_talk_lines: Array, p_step_goal: String, p_step_speaker: String,
			p_step_lines: Array, p_final_goal: String, p_vote_closing: Variant = null,
			p_choices: Variant = null, p_for_city_operative: bool = false) -> void:
		district = p_district
		slot = p_slot
		title = p_title
		summary = p_summary
		shape = p_shape
		talk_goal = p_talk_goal
		talk_lines = p_talk_lines
		step_goal = p_step_goal
		step_speaker = p_step_speaker
		step_lines = p_step_lines
		final_goal = p_final_goal
		vote_closing_lines = p_vote_closing
		choices = p_choices
		for_city_operative = p_for_city_operative


## A second replayable operation in a city: its name, family, the district whose hub it stands
## beside, and its scene.
class OperationSpec:
	var name: String
	var family: String
	var district: int
	var scene: String

	## Creates an operation spec.
	func _init(p_name: String, p_family: String, p_district: int, p_scene: String) -> void:
		name = p_name
		family = p_family
		district = p_district
		scene = p_scene


## Everything that differs between compact cities.
class CitySpec:
	var id: String
	var prefix: String
	var display_name: String
	## Home operative, or "" for none.
	var operative: String
	var districts: Array
	var people: Array
	var quests: Array
	var safehouse_name: String
	var skyport_district: int
	var operation_name: String
	var operation_family: String
	var operation_district: int
	var operation_scene: String
	var river: Array
	var sea: Array
	## Mission that must be cleared before the city opens; 0 means none.
	var unlock_after_mission: int = 0
	## A second OperationSpec, or null.
	var second_operation: Variant = null

	## Creates a city spec. [param opts] may hold "unlock_after_mission" and "second_operation".
	func _init(p_id: String, p_prefix: String, p_display_name: String, p_operative: Variant, p_districts: Array,
			p_people: Array, p_quests: Array, p_safehouse: String, p_skyport_district: int, p_op_name: String,
			p_op_family: String, p_op_district: int, p_op_scene: String, p_river: Array, p_sea: Array,
			opts: Dictionary = {}) -> void:
		id = p_id
		prefix = p_prefix
		display_name = p_display_name
		operative = "" if p_operative == null else String(p_operative)
		districts = p_districts
		people = p_people
		quests = p_quests
		safehouse_name = p_safehouse
		skyport_district = p_skyport_district
		operation_name = p_op_name
		operation_family = p_op_family
		operation_district = p_op_district
		operation_scene = p_op_scene
		river = p_river
		sea = p_sea
		unlock_after_mission = int(opts.get("unlock_after_mission", 0))
		second_operation = opts.get("second_operation", null)


## The last campaign mission that exists. The late-game places unlock when it is cleared, so adding
## missions moves their unlock automatically.
static func final_mission() -> int:
	return LevelCatalog.count()


## The sixteen stations of a compact city, on the shared arterial grid.
static func stations() -> Array:
	if _stations.is_empty():
		for i in 16:
			_stations.append(WorldModels.Station.new(i, WorldPoint.new(4000 + (i % 4) * 8000, 4000 + (i / 4) * 8000)))
	return _stations


## Places two landmarks at each hub along the road, so stations stay clear. Built sites are even,
## scenic odd.
static func landmarks(names: Array) -> Array:
	var result: Array = []
	for i in names.size():
		var hub: WorldPoint = stations()[HUB_STATIONS[i / 2]].position
		result.append(WorldModels.Landmark.new(i, names[i], "architecture" if i % 2 == 0 else "scenic",
			hub.with_x(hub.x + (i % 2 + 1) * 128)))
	return result


## Everywhere the player must be able to stand, kept free of generated props (no duplicates).
static func clear_areas(content: WorldModels.CityContent) -> Array:
	var all: Array = []
	for quest: QuestModels.QuestDefinition in content.quests:
		for objective: QuestModels.QuestObjective in quest.objectives:
			all.append(objective.target_location)
	for resident: WorldContentModels.NamedResident in content.residents:
		all.append(resident.day_location)
		all.append(resident.evening_location)
	for interior: WorldContentModels.InteriorDefinition in content.interiors:
		all.append(interior.entrance_location)
	for operation: WorldContentModels.SideOperationDefinition in content.operations:
		all.append(operation.terminal_location)
	var unique: Array = []
	for point: WorldPoint in all:
		if not unique.any(func(existing: WorldPoint) -> bool: return existing.equals(point)):
			unique.append(point)
	return unique


## Builds the definition. Content is created on first use, like every other city.
static func build(spec: CitySpec) -> WorldDefinition:
	var definition := WorldDefinition.new(func() -> WorldModels.CityContent: return _content(spec), clear_areas)
	definition.id = spec.id
	definition.identity = "%s-2157-v1" % spec.id
	definition.display_name = spec.display_name
	definition.map_title = "%s 2157 · 32 × 32 km" % spec.display_name
	definition.size = 32000
	definition.region_columns = 2
	definition.region_size = 16000
	for i in spec.districts.size():
		var d: DistrictSpec = spec.districts[i]
		definition.regions.append(WorldModels.Region.new(i, d.name, d.biome))
		if d.urban:
			definition.urban_region_ids[i] = true
	definition.stations = stations()
	var names: Array = []
	for d: DistrictSpec in spec.districts:
		names.append(d.building)
		names.append(d.scenic)
	definition.landmarks = landmarks(names)
	definition.river = spec.river
	definition.river_half_width = 70.0
	definition.sea_edges = spec.sea
	# High hash bits, because the low ones already set each prop's position.
	definition.prop_kind = func(region: int, _urban: bool, hash_value: int) -> int:
		var kinds: Array = spec.districts[region].prop_kinds
		return kinds[(hash_value >> 8) % kinds.size()]
	definition.art_folder = "res://assets/world/%s/" % spec.id
	definition.skyport = _hub_point(spec.skyport_district, 0.0, 60.0)
	definition.unlock_operative = spec.operative
	definition.unlock_after_mission = spec.unlock_after_mission
	return definition


## A point relative to a district's hub, with no mirroring.
static func _hub_point(district: int, dx: float, dy: float) -> WorldPoint:
	var hub: WorldPoint = stations()[HUB_STATIONS[district]].position
	return WorldPoint.new(hub.x + dx, hub.y + dy)


## Adds an offset to a point; north-side districts flip Y so people stay on their half of the hub.
static func _near(district: int, dx: float, dy: float) -> WorldPoint:
	return _hub_point(district, dx, -dy if district < 2 else dy)


## Where person [param i] stands by day.
static func _person_at(i: int) -> WorldPoint:
	return _near(i / 2, 130.0 if i % 2 == 0 else -140.0, 110.0)


## Generates IDs and positions for the people, quests and conversations.
static func _content(spec: CitySpec) -> WorldModels.CityContent:
	var p := spec.prefix
	var talks := {}
	var residents: Array = []
	for i in spec.people.size():
		var who: PersonSpec = spec.people[i]
		var day := _person_at(i)
		var evening := _near(i / 2, 100.0 if i % 2 == 0 else -110.0, 90.0)
		residents.append(WorldContentModels.NamedResident.new("%snpc_%s" % [p, who.key], who.name, who.title, who.faction,
			i / 2, "%s_hub_%d" % [spec.id, i / 2], day, evening, who.greeting, "dialog_%snpc_%s" % [p, who.key]))

	var quests: Array = []
	for q: QuestSpec in spec.quests:
		var person := q.district * 2 + q.slot
		var side := 1 if q.slot == 0 else -1
		var step_id := func(step: int) -> String: return "%sobj_%d%d_%d" % [p, q.district, q.slot, step]
		var talk_at := _person_at(person)
		var step_at := _near(q.district, side * 190.0, 150.0)
		var fight_at := _near(q.district, side * 340.0, 260.0)
		var talk := QuestModels.QuestObjective.new(step_id.call(1), q.talk_goal, QuestModels.ObjectiveType.INTERACT, talk_at, 14.0,
			"%snpc_%s" % [p, spec.people[person].key])
		talks[step_id.call(1)] = WorldDialogueCatalog.Conversation.new(spec.people[person].name, q.talk_lines)
		talks[step_id.call(2)] = WorldDialogueCatalog.Conversation.new(q.step_speaker, q.step_lines)
		var steps: Array
		if q.shape == QuestShape.VOTE:
			talks[step_id.call(3)] = WorldDialogueCatalog.Conversation.new(q.step_speaker, q.vote_closing_lines if q.vote_closing_lines != null else [])
			steps = [talk,
				QuestModels.QuestObjective.new(step_id.call(2), q.step_goal, QuestModels.ObjectiveType.MAKE_CONSEQUENTIAL_CHOICE, step_at, 14.0),
				QuestModels.QuestObjective.new(step_id.call(3), q.final_goal, QuestModels.ObjectiveType.INTERACT, step_at, 14.0)]
		else:
			var type := QuestModels.ObjectiveType.INVESTIGATE
			if q.shape == QuestShape.REPAIR:
				type = QuestModels.ObjectiveType.REPAIR_CONDUIT
			elif q.shape == QuestShape.DELIVER:
				type = QuestModels.ObjectiveType.DELIVER_PAYLOAD
			steps = [talk,
				QuestModels.QuestObjective.new(step_id.call(2), q.step_goal, type, step_at, 12.0),
				QuestModels.QuestObjective.new(step_id.call(3), q.final_goal, QuestModels.ObjectiveType.DEFEAT_HOSTILES, fight_at, 20.0)]
		var reward := QuestModels.QuestReward.new(200, 200) if q.for_city_operative \
			else QuestModels.QuestReward.new(110, 150) if q.slot == 0 else QuestModels.QuestReward.new(170, 240)
		quests.append(QuestModels.QuestDefinition.new("%sq_%d_%d" % [p, q.district, q.slot], q.title, q.summary, q.district,
			QuestModels.QuestCategory.OPERATIVE if q.for_city_operative else QuestModels.QuestCategory.DISTRICT, 1,
			"%sq_%d_0" % [p, q.district] if q.slot == 1 else "", spec.operative if q.for_city_operative else "",
			steps, q.choices if q.choices != null else [], reward))

	var safehouse := "safehouse_%s" % spec.id
	return WorldModels.CityContent.new(quests, residents,
		[WorldContentModels.InteriorDefinition.new(safehouse, spec.safehouse_name, "%s_hub_%d" % [spec.id, spec.skyport_district],
			_hub_point(spec.skyport_district, 25.0, 15.0), "safehouse", ["rest_heal", "squad_briefing"])],
		{safehouse: true}, _operations(spec), talks)


## The city's replayable operations: the first (id op_{city}) and, when the spec has one, a second
## (id op_{city}_2). The second stands beside a different district's hub so the two terminals never overlap.
static func _operations(spec: CitySpec) -> Array:
	var list: Array = [WorldContentModels.SideOperationDefinition.new("op_%s" % spec.id, spec.operation_name, spec.operation_family,
		spec.operation_district, _hub_point(spec.operation_district, 0.0, 60.0), spec.operation_scene, 250, 60)]
	if spec.second_operation != null:
		var second: OperationSpec = spec.second_operation
		list.append(WorldContentModels.SideOperationDefinition.new("op_%s_2" % spec.id, second.name, second.family, second.district,
			_hub_point(second.district, 0.0, 60.0), second.scene, 250, 60))
	return list
