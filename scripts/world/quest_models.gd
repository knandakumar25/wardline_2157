class_name QuestModels
extends RefCounted
## Quest data shapes: categories, status, objective kinds, and the authored records.

## Categorization of quests across the living-resistance world.
enum QuestCategory { DISTRICT, OPERATIVE, FACTION }

## Status state machine for an authored quest.
enum QuestStatus { NOT_STARTED, ACTIVE, READY_TO_TURN_IN, COMPLETED, FAILED }

## Distinct objective types within a quest chain.
enum ObjectiveType { INTERACT, INVESTIGATE, DEFEAT_HOSTILES, REPAIR_CONDUIT, DELIVER_PAYLOAD, MAKE_CONSEQUENTIAL_CHOICE }


## A single authored objective step within a quest.
class QuestObjective:
	var id: String
	var description: String
	var type: ObjectiveType
	var target_location: WorldPoint
	var interaction_radius: float
	## Entity the objective targets, or "" for none.
	var target_entity_id: String
	var required_count: int

	## Creates an objective.
	func _init(p_id: String, p_description: String, p_type: ObjectiveType, p_target: WorldPoint,
			p_radius: float = 16.0, p_entity: String = "", p_count: int = 3) -> void:
		id = p_id
		description = p_description
		type = p_type
		target_location = p_target
		interaction_radius = p_radius
		target_entity_id = p_entity
		required_count = p_count


## A consequential narrative and gameplay branch choice offering visible tradeoffs.
class QuestBranchChoice:
	var choice_id: String
	var title: String
	var description: String
	var consequence_summary: String
	var unlocked_service_id: String

	## Creates a branch choice.
	func _init(p_choice_id: String, p_title: String, p_description: String, p_consequence: String, p_service: String) -> void:
		choice_id = p_choice_id
		title = p_title
		description = p_description
		consequence_summary = p_consequence
		unlocked_service_id = p_service


## One-time completion rewards awarded upon committing a quest turn-in.
class QuestReward:
	var hero_sparks: int
	var city_credits: int
	var bonus_module_id: String
	var bonus_gadget_id: String
	var faction_id: String
	var faction_reputation: int

	## Creates a reward; empty strings or null mean "none" (the catalogs pass null for unused ids).
	func _init(p_sparks: int, p_credits: int, p_module: Variant = "", p_gadget: Variant = "",
			p_faction: Variant = "", p_reputation: int = 0) -> void:
		hero_sparks = p_sparks
		city_credits = p_credits
		bonus_module_id = "" if p_module == null else String(p_module)
		bonus_gadget_id = "" if p_gadget == null else String(p_gadget)
		faction_id = "" if p_faction == null else String(p_faction)
		faction_reputation = p_reputation


## Complete authored specification for a quest.
class QuestDefinition:
	var id: String
	var title: String
	var summary: String
	var region_id: int
	var category: QuestCategory
	var min_campaign_mission: int
	## Quest that must be finished first, or "".
	var prerequisite_quest_id: String
	## Operative required, or "".
	var required_operative: String
	var objectives: Array
	## Array of QuestBranchChoice, or an empty array when there is no branch.
	var branch_choices: Array
	var reward: QuestReward

	## Creates a quest definition.
	func _init(p_id: String, p_title: String, p_summary: String, p_region_id: int, p_category: QuestCategory,
			p_min_mission: int, p_prerequisite: String, p_operative: String, p_objectives: Array,
			p_branches: Array, p_reward: QuestReward) -> void:
		id = p_id
		title = p_title
		summary = p_summary
		region_id = p_region_id
		category = p_category
		min_campaign_mission = p_min_mission
		prerequisite_quest_id = p_prerequisite
		required_operative = p_operative
		objectives = p_objectives
		branch_choices = p_branches
		reward = p_reward


## Runtime progress state for a single quest within a campaign.
class QuestProgressState:
	var quest_id: String = ""
	var status: QuestStatus = QuestStatus.NOT_STARTED
	var current_objective_index: int = 0
	var chosen_branch_id: String = ""
	var completion_receipt_token: String = ""
	var completed_at_unix_seconds: int = 0

	## True once the quest is completed.
	func is_complete() -> bool:
		return status == QuestStatus.COMPLETED
