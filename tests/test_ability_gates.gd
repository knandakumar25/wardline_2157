## GdUnit4 tests for AbilityGate and the timed hazards. Headless; damage on a live player body and
## drawing are not covered.
extends GdUnitTestSuite


## A gate of [param kind] at the origin, in the tree.
func _gate(kind: AbilityGate.Kind) -> AbilityGate:
	var g := AbilityGate.new()
	g.kind = kind
	auto_free(g)
	add_child(g)
	return g


## Only the matching ability, and only in range, clears a rubble wall; the signal fires once.
func test_rubble_needs_slam_in_range() -> void:
	var g := _gate(AbilityGate.Kind.RUBBLE_WALL)
	var fired := [0]
	g.gate_cleared.connect(func() -> void: fired[0] += 1)
	assert_bool(g.receive_ability(LevelCatalog.DOUSE, Vector2(0, 0), 1.0)).is_false()
	assert_bool(g.receive_ability(LevelCatalog.SLAM, Vector2(1000, 0), 1.0)).is_false()
	assert_bool(g.receive_ability(LevelCatalog.SLAM, Vector2(200, 0), 1.0)).is_true()
	assert_bool(g.cleared).is_true()
	assert_bool(g.receive_ability(LevelCatalog.SLAM, Vector2(200, 0), 1.0)).is_false()
	assert_int(fired[0]).is_equal(1)


## Fire must be ahead of the player; dousing is temporary unless secured for evacuation.
func test_fire_direction_and_evacuation() -> void:
	var g := _gate(AbilityGate.Kind.FIRE_VENT)
	assert_bool(g.receive_ability(LevelCatalog.DOUSE, Vector2(-400, 0), -1.0)).is_false() # facing away from the vent
	assert_bool(g.receive_ability(LevelCatalog.DOUSE, Vector2(-400, 0), 1.0)).is_true()
	assert_bool(g.secure_for_evacuation()).is_true()
	g._douse_remaining = 0.0
	g._physics_process(0.1)
	assert_bool(g.cleared).is_true()


## A refusing acceptance callback blocks any change.
func test_acceptance_blocks() -> void:
	var g := _gate(AbilityGate.Kind.SONIC_LOCK)
	g.acceptance = func() -> bool: return false
	assert_bool(g.receive_ability(LevelCatalog.RESONATE, Vector2(0, 0), 1.0)).is_false()
	assert_bool(g.cleared).is_false()


## Hazard timers cycle and the vent can be neutralised for good.
func test_hazard_cycles() -> void:
	var vent := CoolantVent.new()
	auto_free(vent)
	add_child(vent)
	assert_bool(vent.is_venting).is_true()
	vent._process(2.5)
	assert_bool(vent.is_venting).is_false()
	vent._process(2.0)
	assert_bool(vent.is_venting).is_true()
	vent.neutralize()
	vent._process(10.0)
	assert_bool(vent.is_venting).is_false()
	var grid := CyberLaserGrid2D.new()
	auto_free(grid)
	add_child(grid)
	assert_bool(grid.is_laser_active).is_true()
	grid._process(2.6)
	assert_bool(grid.is_laser_active).is_false()
