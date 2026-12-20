## GdUnit4 tests for the small gameplay props: objective marker, skyline hash and palettes,
## and the registry scanner's damage window. Headless; drawing is not checked.
extends GdUnitTestSuite


## A beacon objective loses health, then neutralises exactly once.
func test_beacon_neutralises_once() -> void:
	var o := IsometricLevelObjective.new()
	o.kind = "Beacon"
	auto_free(o)
	add_child(o)
	var fired := [0]
	o.neutralized.connect(func() -> void: fired[0] += 1)
	o.take_damage(100.0)
	assert_float(o.current_health).is_equal(160.0)
	o.take_damage(1000.0)
	o.take_damage(1000.0)
	assert_int(fired[0]).is_equal(1)


## Non-beacons ignore damage.
func test_fragment_ignores_damage() -> void:
	var o := IsometricLevelObjective.new()
	auto_free(o)
	add_child(o)
	o.take_damage(500.0)
	assert_float(o.current_health).is_equal(260.0)


## The skyline hash is stable and in range; every palette gives seven colours.
func test_skyline_hash_and_palettes() -> void:
	assert_float(SkylineBackdrop._hash(3.0, 4.0)).is_equal(SkylineBackdrop._hash(3.0, 4.0))
	assert_bool(SkylineBackdrop._hash(7.0, 1.0) >= 0.0 and SkylineBackdrop._hash(7.0, 1.0) < 1.0).is_true()
	var s := SkylineBackdrop.new()
	auto_free(s)
	for p in SkylineBackdrop.Palette.values():
		s.palette = p
		assert_int(s._colours().size()).is_equal(7)
