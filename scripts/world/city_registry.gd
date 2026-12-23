class_name CityRegistry
extends RefCounted
## Finds cities and their authored content. IDs are global, so a save can name them directly.

static var _all: Array = []


## Every open world, Los Angeles first.
static func all() -> Array:
	if _all.is_empty():
		_all = [WorldCatalog.definition(), KyotoCity.definition(), MumbaiCity.definition(), HonoluluCity.definition(),
			DubaiCity.definition(), LuandaCity.definition(), BeirutCity.definition(), RioCity.definition(),
			ReykjavikCity.definition(), SydneyCity.definition(), MothershipCity.definition()]
	return _all


## Whether a city can be flown to. A city with a home operative opens once that operative is on the
## squad; a city with an unlock mission opens once [param missions_cleared] (the last campaign mission
## finished) is at least that mission. A city with neither is always open. Never gates the campaign.
## [param is_recruited] is Callable(operative_name) -> bool.
static func is_open(city: WorldDefinition, is_recruited: Callable, missions_cleared: int = 0) -> bool:
	if city.unlock_after_mission > 0:
		return missions_cleared >= city.unlock_after_mission
	return city.unlock_operative.is_empty() or is_recruited.call(city.unlock_operative)


## Finds a city's written conversation for an objective, or null if none exists.
static func find_conversation(objective_id: String) -> WorldDialogueCatalog.Conversation:
	for city: WorldDefinition in all():
		var talks: Variant = city.content().conversations
		if talks is Dictionary and talks.has(objective_id):
			return talks[objective_id]
	return null


## Returns a city by short key, or null if unknown.
static func by_id(id: String) -> WorldDefinition:
	for city: WorldDefinition in all():
		if city.id == id:
			return city
	return null


## Returns the city a save identity belongs to. Legacy "neo-kyoto-v1" records are Los Angeles.
static func for_identity(identity: String) -> WorldDefinition:
	if identity == WorldCatalog.LEGACY_IDENTITY:
		return WorldCatalog.definition()
	for city: WorldDefinition in all():
		if city.identity == identity:
			return city
	return null


## Whether a save identity is the Los Angeles world, including its legacy name.
static func is_los_angeles(identity: String) -> bool:
	return identity == WorldCatalog.IDENTITY or identity == WorldCatalog.LEGACY_IDENTITY


## Finds a quest in any city, including Los Angeles quests that are not playable yet.
static func find_quest(id: String) -> QuestModels.QuestDefinition:
	for quest: QuestModels.QuestDefinition in WorldContentCatalog.quests():
		if quest.id == id:
			return quest
	for city: WorldDefinition in all():
		for quest: QuestModels.QuestDefinition in city.content().quests:
			if quest.id == id:
				return quest
	return null


## Returns the city that owns a quest. Quests outside the city lists belong to Los Angeles.
static func city_of_quest(quest_id: String) -> WorldDefinition:
	for city: WorldDefinition in all():
		if city != WorldCatalog.definition():
			for quest: QuestModels.QuestDefinition in city.content().quests:
				if quest.id == quest_id:
					return city
	return WorldCatalog.definition()


## Finds a resident in any city, or null.
static func find_resident(id: String) -> WorldContentModels.NamedResident:
	for resident: WorldContentModels.NamedResident in WorldContentCatalog.residents():
		if resident.id == id:
			return resident
	for city: WorldDefinition in all():
		for resident: WorldContentModels.NamedResident in city.content().residents:
			if resident.id == id:
				return resident
	return null


## Finds a playable city operation and the city that owns it: {"city": WorldDefinition, "operation": ...},
## or an empty Dictionary when none matches.
static func find_operation(id: String) -> Dictionary:
	for city: WorldDefinition in all():
		for operation: WorldContentModels.SideOperationDefinition in city.content().operations:
			if operation.id == id:
				return {"city": city, "operation": operation}
	return {}
