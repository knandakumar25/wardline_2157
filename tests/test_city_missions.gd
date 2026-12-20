## GdUnit4 tests for the converted city operation missions' definitions (ids, bounds, positions,
## texts). The missions are not built: that needs the player scene, which still carries the C#
## script until the final switch.
extends GdUnitTestSuite

const MISSIONS := [
	"res://scripts/gameplay/beirut_broadcast_tower_mission.gd", "res://scripts/gameplay/beirut_cedar_depot_mission.gd",
	"res://scripts/gameplay/dubai_salt_plant_mission.gd", "res://scripts/gameplay/honolulu_pumping_station_mission.gd",
	"res://scripts/gameplay/luanda_power_station_mission.gd", "res://scripts/gameplay/mothership_engine_core_mission.gd",
	"res://scripts/gameplay/mothership_growth_spire_mission.gd", "res://scripts/gameplay/mumbai_viaduct_grid_mission.gd",
	"res://scripts/gameplay/palace_vault_mission.gd", "res://scripts/gameplay/reservoir_sluice_mission.gd",
	"res://scripts/gameplay/reykjavik_steam_works_mission.gd", "res://scripts/gameplay/rio_cable_station_mission.gd",
	"res://scripts/gameplay/solar_substation_mission.gd", "res://scripts/gameplay/storm_observatory_mission.gd",
	"res://scripts/gameplay/sydney_botany_terminal_mission.gd", "res://scripts/gameplay/kyoto_kamo_locks_mission.gd",
]


## Every operation has a unique id, a title, texts, a start position inside its world and an exit
## to the east of its beacon.
func test_definitions() -> void:
	var ids := {}
	for path in MISSIONS:
		var m: CityOperationMission = load(path).new()
		auto_free(m)
		assert_bool(m.is_city_operation()).is_true()
		assert_int(m.mission_number()).is_equal(0)
		assert_bool(m.operation_id().begins_with("op_") or m.operation_id().begins_with("side_op_")).is_true()
		assert_bool(ids.has(m.operation_id())).is_false()
		ids[m.operation_id()] = true
		assert_str(m.city_operation_title()).is_not_empty()
		assert_str(m.intro_line()).is_not_empty()
		assert_str(m.completion_line()).starts_with("OPERATION COMPLETE")
		var bounds := m.world_bounds()
		assert_bool(bounds.has_point(Vector2i(m.start_position()))).is_true()
		if m is BeaconOperationMission:
			var b := m as BeaconOperationMission
			assert_bool(b.exit_position().x > b.beacon_position().x).is_true()
			assert_bool(b.beacon_zone_x() < b.beacon_position().x).is_true()
			assert_str(b.approach_objective()).is_not_empty()
			assert_str(b.beacon_objective()).is_not_empty()
	assert_int(ids.size()).is_equal(16)


## Shrines are {"name","position"} dictionaries inside the world.
func test_shrines() -> void:
	for path in MISSIONS:
		var m: CityOperationMission = load(path).new()
		auto_free(m)
		for s: Dictionary in m.shrines():
			assert_str(s["name"]).starts_with("Checkpoint")
			assert_bool(m.world_bounds().has_point(Vector2i(s["position"]))).is_true()


## The Luanda geometry loop produced seven container platforms in the expected order (a spot check
## that loop bodies converted correctly): building geometry into a bare node needs the world node.
func test_geometry_builds_into_world() -> void:
	var m: LuandaPowerStationMission = LuandaPowerStationMission.new()
	auto_free(m)
	# The mission stays out of the tree so its _ready (which needs the player scene) never runs.
	m.world = Node2D.new()
	m.actors = Node2D.new()
	m.add_child(m.world)
	m.add_child(m.actors)
	m.build_geometry()
	# wall + dock + 7 containers + ground after the crane + gate + east wall = 12 static platforms (the mover is separate).
	var platforms := 0
	for child in m.world.get_children():
		if child is PalacePlatform and not (child is PalaceMovingPlatform):
			platforms += 1
	assert_int(platforms).is_equal(12)
