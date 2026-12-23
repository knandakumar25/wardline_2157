## Neo Kyoto's authored data is reachable and consistent, and city travel cannot disturb Los Angeles
## records. Ported by hand from the Kyoto-only tests of the NUnit `KyotoCityTests` (the per-city loops are in
## `test_kyoto_city_ported.gd`).
extends "res://tests/support/nunit_suite.gd"

var _kyoto: WorldDefinition = null


## Resolves Kyoto once per test.
func before_test() -> void:
	_kyoto = KyotoCity.definition()


## All Kyoto quests.
func _quests() -> Array:
	return _kyoto.content().quests


## A point is usable if it is on the map and not in the river.
func _assert_standable(p: WorldPoint, what: String) -> void:
	nu_true(_kyoto.in_bounds(p), "%s out of bounds" % what)
	nu_false(_kyoto.water(p), "%s in water" % what)


## Kyoto is compact and each of its four districts has two quests, two residents and two landmarks.
func test_geography_is_compact_and_every_district_is_populated() -> void:
	nu_equal(_kyoto.size, 32000)
	nu_equal(_kyoto.regions.map(func(r): return r.id), [0, 1, 2, 3])
	nu_equal(_kyoto.stations.size(), 16)
	for region in _kyoto.regions:
		nu_equal(nu_count_where(_quests(), func(q): return q.region_id == region.id), 2, region.name)
		nu_equal(nu_count_where(_kyoto.content().residents, func(r): return r.region_id == region.id), 2, region.name)
		nu_equal(nu_count_where(_kyoto.landmarks, func(l): return _kyoto.region(l.position).id == region.id), 2, region.name)


## Every authored point is on the map, out of the water and inside its own district.
func test_every_authored_point_is_standable_and_in_its_own_district() -> void:
	for s in _kyoto.stations:
		_assert_standable(s.position, "station %s" % s.id)
		nu_true(_kyoto.arterial(s.position))
	for l in _kyoto.landmarks:
		_assert_standable(l.position, l.name)
	_assert_standable(_kyoto.skyport, "skyport")
	nu_true(_kyoto.arterial(_kyoto.skyport))
	for quest in _quests():
		for objective in quest.objectives:
			_assert_standable(objective.target_location, objective.id)
			nu_equal(_kyoto.region(objective.target_location).id, quest.region_id, objective.id)
	for r in _kyoto.content().residents:
		_assert_standable(r.day_location, r.id)
		_assert_standable(r.evening_location, r.id)
		nu_equal(_kyoto.region(r.day_location).id, r.region_id, r.id)
	for i in _kyoto.content().interiors:
		_assert_standable(i.entrance_location, i.id)
	for o in _kyoto.content().operations:
		_assert_standable(o.terminal_location, o.id)
		nu_equal(_kyoto.region(o.terminal_location).id, o.region_id, o.id)


## Generated props stay at least 32 m from every authored place.
func test_generated_props_never_cover_authored_places() -> void:
	for point in _kyoto.clear_areas():
		var chunk := WorldGeneration.generate(point.chunk(), _kyoto)
		for prop in chunk.props:
			var world_point := WorldPoint.new(chunk.address.x * 128 + prop.x, chunk.address.y * 128 + prop.y)
			nu_greater_or_equal(world_point.distance(point), 32)


## Generation is deterministic and uses only Kyoto's eight prop kinds.
func test_generation_is_stable_and_uses_only_kyoto_art() -> void:
	var a := Vector3i(100, 100, 0)
	nu_equal(_kyoto.region(WorldPoint.new(a.x * 128, a.y * 128)).id, 0)
	nu_equal(WorldGeneration.generate(a, _kyoto).terrain, WorldGeneration.generate(a, _kyoto).terrain)
	for x in range(20, 240, 20):
		for y in range(20, 240, 20):
			for prop in WorldGeneration.generate(Vector3i(x, y, 0), _kyoto).props:
				nu_in_range(prop.kind, 0, 7)


## Ids stay unique when Kyoto's content is added to Los Angeles'.
func test_ids_are_unique_across_all_cities() -> void:
	var la_quests := WorldContentCatalog.quests()
	nu_unique((la_quests + _quests()).map(func(q): return q.id))
	nu_unique(nu_select_many(la_quests + _quests(), func(q): return q.objectives).map(func(o): return o.id))
	nu_unique((WorldContentCatalog.residents() + _kyoto.content().residents).map(func(r): return r.id))
	nu_unique((WorldContentCatalog.interiors() + _kyoto.content().interiors).map(func(i): return i.id))


## Every non-combat step has written lines and every prerequisite is a real Kyoto quest.
func test_every_non_combat_step_has_written_lines_and_every_quest_ends_in_reachable_order() -> void:
	for quest in _quests():
		if quest.prerequisite_quest_id != "":
			nu_true(_quests().any(func(q): return q.id == quest.prerequisite_quest_id), quest.id)
		for o in quest.objectives:
			if o.type != QuestModels.ObjectiveType.DEFEAT_HOSTILES:
				nu_true(WorldDialogueCatalog.has_authored_lines(o.id), o.id)


## All eight quests can be played through in order and the district choice is recorded.
func test_all_quests_can_be_played_through_in_order() -> void:
	var state := WorldSave.arrival_in(_kyoto, 1, OperativeRoster.STARTER)
	var done := {}
	var rounds := 0
	while rounds < 16 and done.size() < _quests().size():
		for quest in _quests().filter(func(q): return not done.has(q.id) and WorldQuestRules.is_available(q, state, 2, func(_n): return true)):
			var choice = nu_first(quest.branch_choices)
			state = state.with_quest_completed(quest.id, choice.choice_id if choice != null else null)
			done[quest.id] = true
		rounds += 1
	nu_equal(done.size(), 8)
	nu_equal(state.district_choices[3], "choice_kyoto_pumps")


## Kyoto quests show only in Kyoto.
func test_kyoto_quests_only_appear_in_kyoto() -> void:
	var los_angeles := WorldSave.after_mission(1)
	nu_false(WorldQuestRules.tracked(los_angeles, "", 3, func(_n): return true).quest.id.begins_with("kq_"))
	nu_true(WorldQuestRules.tracked(WorldSave.arrival_in(_kyoto, 1, OperativeRoster.STARTER), "", 3, func(_n): return true).quest.id.begins_with("kq_"))


## Identities resolve without confusing Kyoto with the old Los Angeles name.
func test_resolves_identities_without_confusing_kyoto_and_the_old_los_angeles_name() -> void:
	nu_same(CityRegistry.for_identity("neo-kyoto-v1"), WorldCatalog.definition())
	nu_same(CityRegistry.for_identity("neo-los-angeles-v1"), WorldCatalog.definition())
	nu_same(CityRegistry.for_identity(_kyoto.identity), _kyoto)
	nu_null(CityRegistry.for_identity("unknown"))


## Each city has its own save key; Los Angeles keeps the original.
func test_each_city_has_its_own_save_key_and_los_angeles_keeps_the_original() -> void:
	nu_equal(WorldStorage.state_key(7, null), "world:7")
	nu_equal(WorldStorage.state_key(7, WorldCatalog.definition()), "world:7")
	nu_equal(WorldStorage.state_key(7, _kyoto), "world:7:kyoto")


## Old records written before the city fields existed still load, under either Los Angeles name.
func test_old_save_records_without_city_fields_still_load() -> void:
	for identity in ["neo-kyoto-v1", "neo-los-angeles-v1"]:
		var record := WorldSave.after_mission(2)
		record.world = identity
		var data := record.to_json_dict()
		data.erase("CurrentCity")
		data.erase("OperationClears")
		var store := InMemorySaveStore.new()
		var slot: int = store.create_slot("old-record").id
		var commit := SaveStore.SlotCommit.new(0)
		commit.docs = [SaveStore.SlotDocWrite.new(WorldStorage.doc_key(null), JSON.stringify(data))]
		store.commit(slot, commit)
		var loaded := WorldStorage.read(store.get_slot(slot))
		nu_not_null(loaded, identity)
		nu_true(loaded.valid(), identity)
		nu_equal(loaded.current_city, "")


## A Kyoto record with a position outside Kyoto, or an unknown city, is rejected.
func test_kyoto_positions_are_rejected_outside_kyoto_bounds() -> void:
	var state := WorldSave.arrival_in(_kyoto, 1, OperativeRoster.STARTER)
	nu_true(state.valid())
	var far := state.copy()
	far.position = WorldPoint.new(60000, 60000)
	nu_false(far.valid())
	var atlantis := state.copy()
	atlantis.current_city = "atlantis"
	nu_false(atlantis.valid())


## Each city keeps its own quest progress when travelling.
func test_travel_keeps_each_citys_progress_separate() -> void:
	var home := WorldSave.after_mission(3).with_quest_completed("quest_ok_01", null)
	var visited := WorldSave.arrival_in(_kyoto, 3, OperativeRoster.STARTER).with_quest_completed("kq_gion_01", null)
	var in_kyoto := WorldStorage.travel_arrival(home, home, _kyoto, visited)
	nu_equal(in_kyoto.world, _kyoto.identity)
	nu_true(in_kyoto.position.equals(_kyoto.skyport))
	nu_equivalent(in_kyoto.completed_quests.keys(), ["kq_gion_01"])
	var home_in_kyoto := home.copy()
	home_in_kyoto.current_city = "kyoto"
	var back := WorldStorage.travel_arrival(home_in_kyoto, in_kyoto, WorldCatalog.definition(), null)
	nu_equal(back.world, WorldCatalog.IDENTITY)
	nu_equal(back.current_city, "")
	nu_true(back.position.equals(WorldCatalog.definition().skyport))
	nu_equivalent(back.completed_quests.keys(), ["quest_ok_01"])


## Flying out keeps the defeat return point of a city already visited.
func test_flying_keeps_the_defeat_return_point_of_an_already_visited_city() -> void:
	var safehouse := WorldPoint.new(44025, 76015)
	var home := WorldSave.after_mission(3)
	home.last_extraction = safehouse
	home.current_city = "kyoto"
	var kyoto := WorldSave.arrival_in(_kyoto, 3, OperativeRoster.STARTER)
	nu_true(WorldStorage.travel_arrival(home, kyoto, WorldCatalog.definition(), null).last_extraction.equals(safehouse))
	nu_true(kyoto.last_extraction.equals(_kyoto.skyport), "A first arrival returns to the Skyport.")


## Both skyports are on roads and clear of mission terminals.
func test_both_skyports_are_on_roads_and_clear_of_mission_terminals() -> void:
	var la := WorldCatalog.definition()
	nu_true(la.arterial(la.skyport))
	nu_false(la.water(la.skyport))
	nu_null(la.nearby_entrance(la.skyport, 20))
	nu_greater(la.content().interiors.map(func(i): return i.entrance_location.distance(la.skyport)).min(), 14)
	nu_greater(la.content().residents.map(func(r): return r.day_location.distance(la.skyport)).min(), 14)


## An operation pays Sparks once, then a bounded run of credits, then nothing.
func test_operation_rewards_are_one_time_then_bounded() -> void:
	var operation = _kyoto.content().operations[0]
	nu_equal(_kyoto.content().operations.size(), 1)
	nu_equal(WorldTransactionService.operation_reward(operation, 0), {"sparks": 250, "credits": 0})
	nu_equal(WorldTransactionService.operation_reward(operation, 1), {"sparks": 0, "credits": 60})
	nu_equal(WorldTransactionService.operation_reward(operation, WorldTransactionService.MAX_PAID_REPEAT_CLEARS), {"sparks": 0, "credits": 60})
	nu_equal(WorldTransactionService.operation_reward(operation, WorldTransactionService.MAX_PAID_REPEAT_CLEARS + 1), {"sparks": 0, "credits": 0})


## Kyoto has no campaign missions, no elevators, and is a single-layer city.
func test_kyoto_has_no_campaign_missions() -> void:
	nu_empty(_kyoto.entrances)
	nu_empty(_kyoto.elevators)
	nu_equal(_kyoto.unlock_operative, OperativeRoster.STARTER)
	nu_false(_kyoto.in_bounds(WorldPoint.new(100, 100, 1)))
