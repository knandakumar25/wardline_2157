class_name WorldQuestRules
extends RefCounted
## Engine-free rules for the playable quest slice (Little Tokyo and Concrete Wards). Quests outside
## [constant PLAYABLE_QUEST_IDS] remain catalog data and are never offered.

## The eight quests with complete runtime support. The other 64 are data only (a set).
const PLAYABLE_QUEST_IDS := {
	"quest_ok_01": true, "quest_ok_02": true, "quest_ok_03": true,
	"quest_cw_01": true, "quest_cw_02": true, "quest_cw_03": true,
	"quest_op_shogun": true, "quest_op_oceanus": true}

static var _playable: Array = []


## One quest step the player can act on now: the quest, its current index and that objective.
class QuestAction:
	var quest: QuestModels.QuestDefinition
	var objective_index: int
	var objective: QuestModels.QuestObjective

	## Creates an action.
	func _init(p_quest: QuestModels.QuestDefinition, p_index: int, p_objective: QuestModels.QuestObjective) -> void:
		quest = p_quest
		objective_index = p_index
		objective = p_objective


## Slice quests in catalog order. Cached because the world reads this several times per frame.
static func playable_quests() -> Array:
	if _playable.is_empty():
		for quest: QuestModels.QuestDefinition in WorldContentCatalog.quests():
			if PLAYABLE_QUEST_IDS.has(quest.id):
				_playable.append(quest)
	return _playable


## Whether a quest belongs to a city other than Los Angeles; those are always fully playable.
static func _is_city_quest(id: String) -> bool:
	for city: WorldDefinition in CityRegistry.all():
		if city != WorldCatalog.definition():
			for quest: QuestModels.QuestDefinition in city.content().quests:
				if quest.id == id:
					return true
	return false


## The quests in play in the city this save belongs to. Each city's progress stays in its own record.
static func quests_for(state: WorldSave) -> Array:
	var city := CityRegistry.for_identity(state.world)
	return (city if city != null else WorldCatalog.definition()).content().quests


## Whether the world clock is in its daytime half, which selects resident positions.
static func is_day(world_minutes: float) -> bool:
	return fmod(world_minutes, 48.0) < 24.0


## Decides whether a quest may be offered. [param progress] is the highest unlocked mission, so a
## quest gated on "after mission N" needs a value above N. A required operative must be recruited.
## [param is_recruited] is Callable(name) -> bool.
static func is_available(quest: QuestModels.QuestDefinition, state: WorldSave, progress: int, is_recruited: Callable) -> bool:
	if not PLAYABLE_QUEST_IDS.has(quest.id) and not _is_city_quest(quest.id):
		return false
	if state.completed_quests.has(quest.id):
		return false
	if progress <= quest.min_campaign_mission:
		return false
	if not quest.prerequisite_quest_id.is_empty() and not state.completed_quests.has(quest.prerequisite_quest_id):
		return false
	return quest.required_operative.is_empty() or is_recruited.call(quest.required_operative)


## Returns the current objective of an available quest, or null when its steps are used up.
static func current(quest: QuestModels.QuestDefinition, state: WorldSave) -> QuestAction:
	var index: int = state.active_quests.get(quest.id, 0)
	if index >= 0 and index < quest.objectives.size():
		return QuestAction.new(quest, index, quest.objectives[index])
	return null


## Resolves where an objective is right now; a resident target follows the day/evening schedule.
static func objective_point(objective: QuestModels.QuestObjective, day: bool) -> WorldPoint:
	var resident := CityRegistry.find_resident(objective.target_entity_id) if not objective.target_entity_id.is_empty() else null
	if resident == null:
		return objective.target_location
	return resident.day_location if day else resident.evening_location


## Finds the first non-combat objective the player can complete by interacting at this point. A quest
## that requires an operative only responds while that operative is active.
static func find_interactable(state: WorldSave, point: WorldPoint, progress: int, day: bool, active_operative: String, is_recruited: Callable) -> QuestAction:
	for action in _candidates(state, progress, active_operative, is_recruited):
		if action.objective.type == QuestModels.ObjectiveType.DEFEAT_HOSTILES:
			continue
		if objective_point(action.objective, day).distance(point) <= action.objective.interaction_radius:
			return action
	return null


## Finds a combat objective whose encounter should start because the player is within [param range_m] metres.
static func find_combat(state: WorldSave, point: WorldPoint, progress: int, active_operative: String, is_recruited: Callable, range_m: float = 40.0) -> QuestAction:
	for action in _candidates(state, progress, active_operative, is_recruited):
		if action.objective.type == QuestModels.ObjectiveType.DEFEAT_HOSTILES and action.objective.target_location.distance(point) <= range_m:
			return action
	return null


## Chooses the quest shown on the HUD: the last one advanced if still open, otherwise the first available.
static func tracked(state: WorldSave, preferred_quest_id: String, progress: int, is_recruited: Callable) -> QuestAction:
	var open: Array = []
	for quest: QuestModels.QuestDefinition in quests_for(state):
		if is_available(quest, state, progress, is_recruited):
			open.append(quest)
	if open.is_empty():
		return null
	var chosen: QuestModels.QuestDefinition = open[0]
	for quest: QuestModels.QuestDefinition in open:
		if quest.id == preferred_quest_id:
			chosen = quest
			break
	return current(chosen, state)


## Lists the current step of each available quest the active operative may attempt.
static func _candidates(state: WorldSave, progress: int, active_operative: String, is_recruited: Callable) -> Array:
	var result: Array = []
	for quest: QuestModels.QuestDefinition in quests_for(state):
		if not is_available(quest, state, progress, is_recruited):
			continue
		if not quest.required_operative.is_empty() and quest.required_operative != active_operative:
			continue
		var action := current(quest, state)
		if action != null:
			result.append(action)
	return result
