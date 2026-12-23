class_name SideMissionList
extends RefCounted
## Decides which side missions the "Side missions" list on the mission select screen offers. Pure
## rules with no engine or save access, so tests can prove them; the screen supplies the saved records.


## One line of the list: the place, its operation and how many times it has been cleared.
class SideMissionEntry:
	var city: WorldDefinition
	var operation: WorldContentModels.SideOperationDefinition
	var clears: int

	## Creates an entry.
	func _init(p_city: WorldDefinition, p_operation: WorldContentModels.SideOperationDefinition, p_clears: int) -> void:
		city = p_city
		operation = p_operation
		clears = p_clears


## Lists every operation the player can start now, in registry order. A place is listed when it is
## open (Los Angeles once Mission 1 is cleared; other places by their unlock rule) and the player has
## been there, meaning its save record exists. That keeps the list from launching a level in a place
## with no record to settle the clear into.
## [param home_record] is the Los Angeles record or null; [param is_recruited] is Callable(name) -> bool;
## [param record_of] is Callable(WorldDefinition) -> WorldSave or null.
static func entries(home_record: WorldSave, is_recruited: Callable, record_of: Callable) -> Array:
	var list: Array = []
	if home_record == null:
		return list
	for city: WorldDefinition in CityRegistry.all():
		var is_home := city == WorldCatalog.definition()
		# Los Angeles needs at least one finished mission; every other place also needs its own unlock rule.
		if not is_home and not CityRegistry.is_open(city, is_recruited, home_record.mission):
			continue
		var record: WorldSave = home_record if is_home else record_of.call(city)
		if record == null or (is_home and home_record.mission < 1):
			continue
		for operation: WorldContentModels.SideOperationDefinition in city.content().operations:
			list.append(SideMissionEntry.new(city, operation, int(record.operation_clears.get(operation.id, 0))))
	return list
