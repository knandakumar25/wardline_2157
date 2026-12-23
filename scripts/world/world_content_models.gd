class_name WorldContentModels
extends RefCounted
## Data shapes for authored open-world content: activity pockets, residents, interiors, vehicles,
## challenges and side operations. Each is filled once in [code]_init[/code] and never changed.

## Regional challenge types spanning races, operative traversal puzzles and discovery trails.
enum ChallengeType { RACE, OPERATIVE_PUZZLE, DISCOVERY_TRAIL }


## An authored activity pocket within a region: a dense cluster of residents, services, interiors
## and nearby activities.
class ActivityPocket:
	var id: String
	var name: String
	var region_id: int
	var center: WorldPoint
	var radius_metres: float
	var is_safe_zone: bool
	var resident_ids: Array
	var interior_ids: Array
	var activity_ids: Array

	## Creates a pocket record.
	func _init(p_id: String, p_name: String, p_region_id: int, p_center: WorldPoint, p_radius: float,
			p_safe: bool, p_residents: Array, p_interiors: Array, p_activities: Array) -> void:
		id = p_id
		name = p_name
		region_id = p_region_id
		center = p_center
		radius_metres = p_radius
		is_safe_zone = p_safe
		resident_ids = p_residents
		interior_ids = p_interiors
		activity_ids = p_activities


## A named resident with authored daily routines and faction ties.
class NamedResident:
	var id: String
	var name: String
	var title: String
	var faction: String
	var region_id: int
	var home_pocket_id: String
	var day_location: WorldPoint
	var evening_location: WorldPoint
	var greeting_dialogue: String
	var dialog_graph_id: String

	## Creates a resident record.
	func _init(p_id: String, p_name: String, p_title: String, p_faction: String, p_region_id: int,
			p_home_pocket: String, p_day: WorldPoint, p_evening: WorldPoint, p_greeting: String, p_graph: String) -> void:
		id = p_id
		name = p_name
		title = p_title
		faction = p_faction
		region_id = p_region_id
		home_pocket_id = p_home_pocket
		day_location = p_day
		evening_location = p_evening
		greeting_dialogue = p_greeting
		dialog_graph_id = p_graph


## An enterable building interior such as a resistance safehouse, medical clinic or workshop.
class InteriorDefinition:
	var id: String
	var name: String
	var pocket_id: String
	var entrance_location: WorldPoint
	var interior_kind: String
	var provided_services: Array

	## Creates an interior record.
	func _init(p_id: String, p_name: String, p_pocket: String, p_entrance: WorldPoint, p_kind: String, p_services: Array) -> void:
		id = p_id
		name = p_name
		pocket_id = p_pocket
		entrance_location = p_entrance
		interior_kind = p_kind
		provided_services = p_services


## A traversal vehicle specification.
class VehicleDefinition:
	var id: String
	var name: String
	var max_speed_metres_per_sec: float
	var acceleration: float
	var handling: float
	var can_enter_water: bool
	var unlock_cost_credits: int

	## Creates a vehicle record.
	func _init(p_id: String, p_name: String, p_speed: float, p_acceleration: float, p_handling: float,
			p_water: bool, p_cost: int) -> void:
		id = p_id
		name = p_name
		max_speed_metres_per_sec = p_speed
		acceleration = p_acceleration
		handling = p_handling
		can_enter_water = p_water
		unlock_cost_credits = p_cost


## An authored regional challenge with time thresholds and repeatable rewards.
class RegionalChallenge:
	var id: String
	var name: String
	var region_id: int
	var type: ChallengeType
	var start_location: WorldPoint
	var gold_time_seconds: float
	var silver_time_seconds: float
	var first_clear_sparks: int
	var repeat_credits: int

	## Creates a challenge record.
	func _init(p_id: String, p_name: String, p_region_id: int, p_type: ChallengeType, p_start: WorldPoint,
			p_gold: float, p_silver: float, p_sparks: int, p_credits: int) -> void:
		id = p_id
		name = p_name
		region_id = p_region_id
		type = p_type
		start_location = p_start
		gold_time_seconds = p_gold
		silver_time_seconds = p_silver
		first_clear_sparks = p_sparks
		repeat_credits = p_credits


## A replayable side-scrolling resistance operation.
class SideOperationDefinition:
	var id: String
	var name: String
	var operation_family: String
	var region_id: int
	var terminal_location: WorldPoint
	var scene_path: String
	var first_clear_sparks: int
	var repeat_credits: int

	## Creates an operation record.
	func _init(p_id: String, p_name: String, p_family: String, p_region_id: int, p_terminal: WorldPoint,
			p_scene: String, p_sparks: int, p_credits: int) -> void:
		id = p_id
		name = p_name
		operation_family = p_family
		region_id = p_region_id
		terminal_location = p_terminal
		scene_path = p_scene
		first_clear_sparks = p_sparks
		repeat_credits = p_credits
