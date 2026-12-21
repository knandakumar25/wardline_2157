## The optional side missions: which operations exist, that their ids and scenes are consistent, and that the
## "Side missions" list offers only what the player can start and has earned access to. Pure data checks.
## Ported by hand from the NUnit `SideMissionsTests`.
extends "res://tests/support/nunit_suite.gd"

const NEW_OPERATION_IDS := ["side_op_floodgate_sluice", "side_op_storm_observatory", "side_op_palace_vault",
		"side_op_solar_station_purge", "op_beirut_2", "op_mothership_2"]


## A save record with the given last-cleared mission and operation clears, everything else neutral.
func _record(mission: int, clears: Dictionary = {}) -> WorldSave:
	var s := WorldSave.new()
	s.world = "world"
	s.mission = mission
	s.operation_clears = clears
	return s


## The ids of the entries in [param list].
func _ids(list: Array) -> Array:
	return list.map(func(e): return e.operation.id)


## Every operation id across all places, including the six new ones, is unique.
func test_operation_ids_are_unique_across_all_places() -> void:
	var ids := nu_select_many(CityRegistry.all(), func(c): return c.content().operations).map(func(o): return o.id)
	nu_unique(ids)
	for id in NEW_OPERATION_IDS:
		nu_contains(ids, id, id)
	nu_equal(ids.size(), CityRegistry.all().size() - 1 + 4 + 2, "one operation per other place, plus the four built Los Angeles levels and two second operations.")


## Only the four built Los Angeles operations are playable there; the other twelve stay catalog data.
func test_los_angeles_offers_exactly_the_four_built_operations() -> void:
	var ids := WorldCatalog.definition().content().operations.map(func(o): return o.id)
	nu_equivalent(ids, WorldContentCatalog.BUILT_SIDE_OPERATION_IDS.keys())
	nu_equal(WorldContentCatalog.side_operations().size(), 16, "The catalog keeps all 16 entries.")


## Beirut and the Mothership each have a second operation whose terminal stands apart from the first.
func test_second_operations_stand_apart_from_the_first() -> void:
	for city in [BeirutCity.definition(), MothershipCity.definition()]:
		var ops: Array = city.content().operations
		nu_equal(ops.size(), 2, city.id)
		nu_greater(ops[0].terminal_location.distance(ops[1].terminal_location), 100, city.id)


## No record, or Mission 1 not yet cleared, means an empty list.
func test_list_is_empty_before_mission_one_is_cleared() -> void:
	nu_empty(SideMissionList.entries(null, func(_n): return true, func(_c): return null))
	nu_empty(SideMissionList.entries(_record(0), func(_n): return true, func(_c): return null))


## After Mission 1 the four Los Angeles levels are listed, with their saved clear counts.
func test_list_shows_the_los_angeles_levels_with_clear_counts() -> void:
	var list := SideMissionList.entries(_record(1, {"side_op_palace_vault": 3}), func(_n): return false, func(_c): return null)
	nu_equivalent(_ids(list), WorldContentCatalog.BUILT_SIDE_OPERATION_IDS.keys())
	nu_equal(nu_first(list, func(e): return e.operation.id == "side_op_palace_vault").clears, 3)
	nu_equal(nu_first(list, func(e): return e.operation.id == "side_op_storm_observatory").clears, 0)


## A place never visited has no record, so its levels are hidden even when it is open.
func test_unvisited_places_are_hidden() -> void:
	var list := SideMissionList.entries(_record(12), func(_n): return true, func(_c): return null)
	nu_true(list.all(func(e): return e.city == WorldCatalog.definition()))


## The late-game places appear only once the final mission is cleared and the place has been visited.
func test_late_game_places_need_the_final_mission_and_a_visit() -> void:
	var visited := func(_c): return _record(1, {"op_mothership_2": 1})
	var before := SideMissionList.entries(_record(LevelCatalog.count() - 1), func(_n): return true, visited)
	nu_false(before.any(func(e): return e.city == MothershipCity.definition()))
	var after := SideMissionList.entries(_record(LevelCatalog.count()), func(_n): return true, visited)
	var mothership := after.filter(func(e): return e.city == MothershipCity.definition())
	nu_equivalent(_ids(mothership), ["op_mothership", "op_mothership_2"])
	nu_equal(nu_first(mothership, func(e): return e.operation.id == "op_mothership_2").clears, 1)


## An operative-locked place stays hidden until that operative has joined.
func test_operative_places_need_their_operative() -> void:
	var visited := func(_c): return _record(1)
	var without := SideMissionList.entries(_record(1), func(_n): return false, visited)
	var joined := SideMissionList.entries(_record(1), func(_n): return true, visited)
	nu_false(without.any(func(e): return e.city == BeirutCity.definition()))
	nu_equal(nu_count_where(joined, func(e): return e.city == BeirutCity.definition()), 2)


## Each operation's scene is a gameplay scene file that exists on disk.
func test_every_operation_scene_file_exists() -> void:
	for city in CityRegistry.all():
		for op in city.content().operations:
			nu_true(FileAccess.file_exists(op.scene_path), "%s: %s -> %s" % [city.id, op.id, op.scene_path])
