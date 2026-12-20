class_name WorldModels
extends RefCounted
## Small read-only data records shared by the open-world code: districts, landmarks, stations,
## mission terminals, sea edges, lakes and a city's authored content. Each is a plain class that
## fills its fields once in [code]_init[/code]; nothing changes them afterwards.

## Which map edge a stretch of sea runs along.
enum SeaSide { NORTH, SOUTH, WEST, EAST }


## Authored district identity and terrain family, in north-up row-major order.
class Region:
	var id: int
	var name: String
	var biome: String

	## Creates a district record.
	func _init(p_id: int, p_name: String, p_biome: String) -> void:
		id = p_id
		name = p_name
		biome = p_biome


## Named, permanently visible destination; [member kind] is plaza, architecture or scenic.
class Landmark:
	var id: int
	var name: String
	var kind: String
	var position: WorldPoint

	## Creates a landmark record.
	func _init(p_id: int, p_name: String, p_kind: String, p_position: WorldPoint) -> void:
		id = p_id
		name = p_name
		kind = p_kind
		position = p_position


## Free surface transit endpoint. Two stations also serve underground elevator lobbies.
class Station:
	var id: int
	var position: WorldPoint

	## Creates a station record.
	func _init(p_id: int, p_position: WorldPoint) -> void:
		id = p_id
		position = p_position


## Story-gated mission terminal, adjacent to its extraction and transit endpoint.
class Entrance:
	var mission: int
	var position: WorldPoint

	## Creates a mission terminal record.
	func _init(p_mission: int, p_position: WorldPoint) -> void:
		mission = p_mission
		position = p_position


## Open sea along one map edge, reaching [member depth] metres inland.
class SeaEdge:
	var side: SeaSide
	var depth: float

	## Creates a sea edge.
	func _init(p_side: SeaSide, p_depth: float) -> void:
		side = p_side
		depth = p_depth


## An ellipse of open water that only applies inside one region. Radii are in metres.
class LakeFootprint:
	var region_id: int
	var center_x: float
	var center_y: float
	var radius_x: float
	var radius_y: float

	## Creates a lake footprint.
	func _init(p_region_id: int, p_center_x: float, p_center_y: float, p_radius_x: float, p_radius_y: float) -> void:
		region_id = p_region_id
		center_x = p_center_x
		center_y = p_center_y
		radius_x = p_radius_x
		radius_y = p_radius_y


## The authored people, places and activities of one city. Quest, resident, interior and operation
## IDs must be unique across all cities, because saves and receipts store only the ID.
class CityContent:
	var quests: Array = []
	var residents: Array = []
	var interiors: Array = []
	## Safehouse ids listed on the map (a Dictionary used as a set: id -> true).
	var listed_safehouse_ids: Dictionary = {}
	var operations: Array = []
	## Written conversations by objective id (Dictionary), or null.
	var conversations: Variant = null

	## Creates a content record.
	func _init(p_quests: Array, p_residents: Array, p_interiors: Array, p_safehouses: Dictionary,
			p_operations: Array, p_conversations: Variant = null) -> void:
		quests = p_quests
		residents = p_residents
		interiors = p_interiors
		listed_safehouse_ids = p_safehouses
		operations = p_operations
		conversations = p_conversations
