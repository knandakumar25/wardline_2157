## Geographic contract and chunk coordinates of the Los Angeles world. Ported by hand from the NUnit
## `WorldTests`. Not ported: arrival-position safety, generation stability, the streaming soak, and the
## save-version / finale-return tests (they use record `with`, JSON object round-trips or C# exceptions).
extends "res://tests/support/nunit_suite.gd"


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
