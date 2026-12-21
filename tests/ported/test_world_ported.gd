## Geography, deterministic generation, bounded streaming, save validation and world storage of the Los
## Angeles world. Ported by hand from the NUnit `WorldTests` and `WorldStorageTests` (record `with` became
## `copy()` plus field changes, JSON round-trips became `to_json_dict`, C# exceptions became error strings).
extends "res://tests/support/nunit_suite.gd"

var _store: InMemorySaveStore = null


## A fresh store per test.
func before_test() -> void:
	AccountDocs.clear()
	_store = InMemorySaveStore.new()


## Creates a slot in this test's store.
func _campaign() -> int:
	return _store.create_slot("world-fixture").id


## The promised region is finite, fully named and has exactly the announced destinations.
func test_geography_and_destinations_match_the_world_contract() -> void:
	nu_equal(WorldCatalog.SIZE * WorldCatalog.SIZE / 1000000, 16384)
	nu_equal(WorldCatalog.regions().size(), 16)
	nu_equal(WorldCatalog.landmarks().size(), 48)
	nu_equal(nu_distinct(WorldCatalog.landmarks().map(func(l): return l.name)).size(), 48)
	nu_equal(WorldCatalog.stations().size(), 256)
	nu_equal(WorldCatalog.region(WorldPoint.new(1, 1)).name, "Angeles Crest Highlands")
	nu_equal(WorldCatalog.region(WorldPoint.new(127999, 127999)).name, "Ballona Reclamation Wetlands")
	nu_equal(WorldCatalog.entrances().map(func(e): return WorldCatalog.region(e.position).id), [5, 9, 13, 10, 6, 6, 14, 10, 10, 10, 10, 10])


## Large logical positions round-trip through bounded local coordinates, including negative ones.
func test_chunk_coordinates_round_trip(x: float, y: float,
		test_parameters := [[127999.99, 127999.99], [-0.25, -128.5], [128.0, 256.0]]) -> void:
	var chunk := WorldPoint.new(x, y).chunk()
	var local_x := x - chunk.x * 128
	var local_y := y - chunk.y * 128
	nu_in_range(local_x, 0.0, 127.999999)
	nu_in_range(local_y, 0.0, 127.999999)
	nu_within(chunk.x * 128 + local_x, x, 0.0000001)
	nu_within(chunk.y * 128 + local_y, y, 0.0000001)


## All transit and mission arrivals lie on connected arterials with no water or prop blockage close by.
func test_arrival_positions_are_safe_and_near_transit() -> void:
	for station in WorldCatalog.stations():
		nu_true(WorldCatalog.in_bounds(station.position))
		nu_true(WorldCatalog.arterial(station.position))
		nu_false(WorldCatalog.water(station.position))
	for entrance in WorldCatalog.entrances():
		var near := WorldCatalog.nearby_entrance(entrance.position)
		nu_equal(near.mission if near != null else -1, entrance.mission, "Closely spaced Spire terminals must select their own mission.")
		nu_true(WorldCatalog.in_bounds(entrance.position))
		nu_less_or_equal(WorldCatalog.nearest_station(entrance.position).position.distance(entrance.position.with_layer(0)), 64)
		var data := WorldGeneration.generate(entrance.position.chunk())
		var x := fmod(entrance.position.x, 128.0)
		var y := fmod(entrance.position.y, 128.0)
		nu_false(data.props.any(func(p): return absf(p.x - x) < p.width / 2 + 1 and absf(p.y - y) < p.depth / 2 + 1))
	# Every row and column of the arterial grid is continuous, including bridge crossings.
	for i in range(16):
		for step in range(1000):
			nu_true(WorldCatalog.route(WorldPoint.new(4000 + i * 8000, step * 128)))
			nu_true(WorldCatalog.route(WorldPoint.new(step * 128, 4000 + i * 8000)))


## Generation does not depend on call order or prior cache contents, and routes join at seams.
func test_generation_is_stable_across_order_and_seams() -> void:
	nu_equal(WorldGeneration.hash_cell(1, 2, 0), 564085346)
	for address in [Vector3i(0, 0, 0), Vector3i(343, 343, 0), Vector3i(999, 999, 0), Vector3i(531, 343, 1)]:
		var first := WorldGeneration.generate(address)
		WorldGeneration.generate(Vector3i(100, 200, 0))
		var second := WorldGeneration.generate(address)
		nu_equal(second.terrain, first.terrain)
		nu_equal(second.props.size(), first.props.size())
		for i in first.props.size():
			nu_equal([second.props[i].x, second.props[i].y, second.props[i].kind], [first.props[i].x, first.props[i].y, first.props[i].kind])
		nu_true(first.props.all(func(p): return p.x - p.width / 2 >= 0 and p.x + p.width / 2 < 128 and p.y - p.depth / 2 >= 0 and p.y + p.depth / 2 < 128))
	for c in range(0, 1000, 17):
		var left := WorldGeneration.generate(Vector3i(c, 343, 0))
		var right := WorldGeneration.generate(Vector3i(c + 1, 343, 0))
		# The y=32 local street crosses both outer cell columns identically.
		nu_equal(left.terrain[4 * 16 + 15], right.terrain[4 * 16])


## A sweep with teleports and layer changes cannot grow the cache above 25 or the active window above nine.
func test_streaming_cache_remains_bounded_during_soak() -> void:
	var stream := WorldStream.new()
	for i in range(120):
		var center := Vector3i(i * 7 % 1000, i * 13 % 1000, i % 3)
		stream.request(center)
		var wait := 0
		while stream.busy() and wait < 1000:
			stream.pump(center)
			OS.delay_msec(1)
			wait += 1
		nu_false(stream.busy())
		nu_equal(stream.cache().size(), 25)
		nu_equivalent(stream.cache().keys(), WorldStream.window(center, 2))
		nu_equal(WorldStream.window(center, 1).size(), 9)


## Records validate by version, world identity and layer, round-trip through JSON, and route to the right scene.
func test_save_validation_and_finale_routing_are_versioned() -> void:
	for i in range(1, 13):
		var state := WorldSave.after_mission(i, "Mirage Blade")
		nu_true(state.valid())
		nu_equal(state.resume, "world")
		nu_true(WorldMissionRouting.launch_path(i).ends_with(".tscn"))
	var wrong_version := WorldSave.after_mission(1)
	wrong_version.version = 2
	nu_false(wrong_version.valid())
	var old_name := WorldSave.after_mission(1)
	old_name.world = "neo-kyoto-v1"
	nu_true(old_name.valid())
	var bad_world := WorldSave.after_mission(1)
	bad_world.world = "invalid-world"
	nu_false(bad_world.valid())
	var bad_layer := WorldSave.after_mission(1)
	bad_layer.position = WorldPoint.new(0, 0, 3)
	nu_false(bad_layer.valid())
	nu_true(WorldMissionRouting.launch_path(5).ends_with("act_ii_opening.tscn"))
	nu_true(WorldMissionRouting.launch_path(8).ends_with("act_ii_end_screen.tscn"))


## Every mission commits its extraction alongside rewards; replaying a receipt cannot overwrite later free transit.
func test_all_twelve_returns_are_atomic_and_retries_preserve_newer_world_state() -> void:
	var id := _campaign()
	for mission in range(1, 13):
		var token := nu_guid()
		var result := CampaignSettlement.save(id, mission, 10, token, _store, "Oceanus")
		nu_equal(result.status, CampaignSettlement.CompletionSaveStatus.SAVED)
		var state := WorldStorage.load_record(id, result.current_level, _store)
		nu_true(state.equals(WorldSave.after_mission(mission, "Oceanus")))
		var transit := state.copy()
		transit.position = WorldCatalog.stations()[255].position
		transit.waypoint = WorldPoint.new(1000, 1000)
		transit.resume = "mission"
		transit.mission = mission
		WorldStorage.save_record(id, transit, _store)
		CampaignSettlement.save(id, mission, 10, token, _store, "Oceanus")
		nu_true(WorldStorage.load_record(id, result.current_level, _store).equals(transit))
		# The next settlement preserves the waypoint, so clear it before comparing the next default arrival.
		var cleared := transit.copy()
		cleared.waypoint = null
		WorldStorage.save_record(id, cleared, _store)


## Campaigns without a record start after their last mission, independent campaigns never share positions,
## and an outage changes nothing.
func test_legacy_and_independent_campaigns_remain_isolated() -> void:
	var first := _campaign()
	var second := _campaign()
	nu_null(WorldStorage.load_record(first, 1, _store))
	nu_true(WorldStorage.load_record(first, 5, _store).equals(WorldSave.after_mission(4)))
	var state := WorldSave.after_mission(3)
	state.position = WorldCatalog.stations()[0].position
	WorldStorage.save_record(first, state, _store)
	nu_true(WorldStorage.load_record(second, 5, _store).equals(WorldSave.after_mission(4)))
	nu_true(WorldStorage.load_record(first, 5, _store).equals(state))
	_store.offline = true
	var moved := state.copy()
	moved.position = WorldPoint.new(100, 100)
	nu_not_empty(WorldStorage.save_record(first, moved, _store), "an outage must be reported, not hidden")
	_store.offline = false
	nu_true(WorldStorage.load_record(first, 5, _store).equals(state))


## A world document from a newer game version blocks settlement entirely and is never downgraded.
func test_unsupported_world_version_cannot_partially_settle_or_be_downgraded() -> void:
	var id := _campaign()
	var newer_record := WorldSave.after_mission(1)
	newer_record.version = 2
	var commit := SaveStore.SlotCommit.new(0)
	commit.docs = [SaveStore.SlotDocWrite.new("world", JSON.stringify(newer_record.to_json_dict()), 2)]
	_store.commit(id, commit)
	var settled := CampaignSettlement.save(id, 2, 40, nu_guid(), _store)
	nu_equal(settled.status, CampaignSettlement.CompletionSaveStatus.FAILED)
	nu_not_empty(WorldStorage.save_record(id, WorldSave.after_mission(2), _store))
	var slot := _store.get_slot(id)
	nu_equal(slot.slot.current_level, 1)
	nu_equal(slot.slot.total_score, 0)
	nu_equal(slot.docs["world"].schema_version, 2)
