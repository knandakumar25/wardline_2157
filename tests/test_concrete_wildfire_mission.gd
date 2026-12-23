## GdUnit4 tests for the converted ConcreteWildfireMission and PalaceMission definitions. The
## missions stay out of the tree (their _ready needs the player scene, still C# until the final
## switch), so this builds the geometry and objectives into bare containers and counts the parts.
extends GdUnitTestSuite


## Gives a mission its two containers without running _ready.
func _bare(m: CodeLevel) -> CodeLevel:
	auto_free(m)
	m.world = Node2D.new()
	m.actors = Node2D.new()
	m.add_child(m.world)
	m.add_child(m.actors)
	return m


## The wildfire route has nine gates, three spires, three rescue groups, twenty encounters, one
## battery and artillery on six lanes.
func test_wildfire_parts() -> void:
	var m := _bare(ConcreteWildfireMission.new()) as ConcreteWildfireMission
	m.build_geometry()
	m.build_objectives()
	m.spawn_enemies()
	m.build_hazards()
	var gates := 0
	var spires := 0
	var rescues := 0
	var encounters := 0
	for child in m.actors.get_children():
		if child is AbilityGate:
			gates += 1
		elif child is PalaceObjective and (child as PalaceObjective).kind == "Beacon":
			spires += 1
		elif child is WildfireRescueGroup:
			rescues += 1
		elif child is WildfireEncounter:
			encounters += 1
	assert_int(gates).is_equal(9)
	assert_int(spires).is_equal(3)
	assert_int(rescues).is_equal(3)
	assert_int(encounters).is_equal(20)
	assert_object(m.battery).is_not_null()
	assert_int(m.artillery.lanes.size()).is_equal(6)
	assert_bool(m.battery.reinforcements.manual_activation).is_true()
	assert_str(m.music_path()).is_equal("res://assets/music/wardline/mission-02.ogg")
	assert_int(m.mission_number()).is_equal(2)


## The ledger gates extraction: the membrane needs three spires, extraction needs rescues and the core.
func test_wildfire_ledger_rules() -> void:
	var m := _bare(ConcreteWildfireMission.new()) as ConcreteWildfireMission
	assert_bool(m.membrane_open()).is_false()
	assert_bool(m.extraction_ready()).is_false()
	for id in ["street", "tower", "courtyard"]:
		m.progress.complete("encounter:spire-" + id)
		m.progress.complete("spire:" + id)
	assert_bool(m.membrane_open()).is_true()
	assert_int(m.spires_disabled()).is_equal(3)
	assert_bool(m.has_combat_event("encounter:x")).is_false()
	assert_bool(m.can_activate_encounter(4)).is_true()


## Mission 1 builds its zones and its objectives with the documented shield and parts.
func test_palace_parts() -> void:
	var m := _bare(PalaceMission.new()) as PalaceMission
	m.build_geometry()
	assert_int(m.fragment_positions().size()).is_equal(3)
	assert_int(m.shrines().size()).is_equal(3)
	var names := []
	for child in m.world.get_children():
		names.append(str(child.name))
	for expected in ["DojoGate", "GorgeLedge6", "ArchiveShelf4", "BeaconDais", "SkyFerry", "EastWall"]:
		assert_bool(names.has(expected)).is_true()
	assert_str(m.music_path()).is_equal("res://assets/music/wardline/mission-01.ogg")
	assert_str(m.fragment_log(3)).contains("Data-Blade")


## Shattered Aegis: the floor profile, the seals and the encounter budget.
func test_aegis_parts() -> void:
	assert_float(ShatteredAegisMission.route_floor(100.0)).is_equal(600.0)
	assert_float(ShatteredAegisMission.route_floor(12000.0)).is_equal(500.0)
	assert_float(ShatteredAegisMission.route_floor(16000.0)).is_equal(0.0)
	assert_float(ShatteredAegisMission.route_floor(17000.0)).is_equal(100.0)
	assert_float(ShatteredAegisMission.route_floor(21000.0)).is_equal(600.0)
	var m := _bare(ShatteredAegisMission.new()) as ShatteredAegisMission
	m.build_geometry()
	m.spawn_enemies()
	assert_int(m._seals.size()).is_equal(7)
	assert_int(m._encounters.size()).is_equal(14)
	assert_bool(m.can_activate_encounter(4)).is_true()
	assert_bool(m.can_activate_encounter(5)).is_false()
	assert_str(m.music_path()).is_equal("res://assets/music/wardline/mission-04.ogg")
	assert_bool(m.boss_defeated()).is_false()


## Names Without Numbers: 17 formations of three, nine terminals and devices, eight seals.
func test_names_parts() -> void:
	var m := _bare(NamesWithoutNumbersMission.new()) as NamesWithoutNumbersMission
	m.build_geometry()
	m.build_objectives()
	m.build_hazards()
	m.spawn_enemies()
	assert_int(m._encounters.size()).is_equal(17)
	for e in m._encounters:
		assert_int(e.members.size()).is_equal(3)
	assert_int(m._seals.size()).is_equal(8)
	assert_int(m._terminals.size()).is_equal(6)
	assert_float(NamesWithoutNumbersMission.enemy_floor(100.0)).is_equal(600.0)
	assert_float(NamesWithoutNumbersMission.enemy_floor(2250.0)).is_equal(520.0)
	assert_float(NamesWithoutNumbersMission.enemy_floor(2450.0)).is_equal(500.0)
	assert_str(m.music_path()).is_equal("res://assets/music/wardline/mission-05.ogg")
	assert_str(m.compute_objective()).contains("service defenders")


## Neon Rust: floor profile, 8 sectors of finite groups, seals for required defenses.
func test_neon_rust_parts() -> void:
	assert_float(NeonRustMission.route_floor(100.0)).is_equal(600.0)
	assert_float(NeonRustMission.route_floor(29000.0)).is_equal(500.0)
	assert_float(NeonRustMission.route_floor(36000.0)).is_equal(-500.0)
	assert_float(NeonRustMission.route_floor(50000.0)).is_equal(600.0)
	var m := _bare(NeonRustMission.new()) as NeonRustMission
	m.build_geometry()
	m.build_objectives()
	m.spawn_enemies()
	assert_int(m._encounters.size()).is_equal(30)
	assert_int(m._targets.size()).is_equal(10)
	# 2 objective interlocks + 9 combat seals
	assert_int(m._seals.size()).is_equal(11)
	assert_str(m.music_path()).is_equal("res://assets/music/wardline/mission-03.ogg")


## Cyber-Grave: 15 encounters, 3 manual, 2 pods, 2 vents, 4 gates.
func test_cyber_grave_parts() -> void:
	var m := _bare(CyberGraveMission.new()) as CyberGraveMission
	m.build_geometry()
	m.spawn_enemies()
	assert_int(m._encounters.size()).is_equal(15)
	var manual := 0
	for e in m._encounters:
		if e.manual_activation:
			manual += 1
	assert_int(manual).is_equal(3)
	assert_str(m.music_path()).is_equal("res://assets/music/wardline/mission-06.ogg")
	assert_str(m.compute_objective()).is_not_empty()


## Foundry Forge: 14 encounters, 3 manual boss waves, mission 7 music.
func test_foundry_parts() -> void:
	var m := _bare(FoundryForgeMission.new()) as FoundryForgeMission
	m.build_geometry()
	m.spawn_enemies()
	assert_int(m._encounters.size()).is_equal(14)
	var manual := 0
	for e in m._encounters:
		if e.manual_activation:
			manual += 1
	assert_int(manual).is_equal(3)
	assert_str(m.music_path()).is_equal("res://assets/music/wardline/mission-07.ogg")
	assert_str(m.compute_objective()).is_not_empty()


## The five generated finale missions (8 to 12): each builds 14 encounters with 3 manual boss waves,
## reports its mission number and music literal, and returns a non-empty objective.
func test_generated_finale_missions() -> void:
	var cases := [[StratosDocksMission, 8], [SpireOuterHullMission, 9], [CyberNexusMission, 10],
		[ApexBastionMission, 11], [JudgmentDayMission, 12]]
	for c in cases:
		var m := _bare(c[0].new()) as CodeLevel
		m.build_geometry()
		m.spawn_enemies()
		var total := 0
		var manual := 0
		for child in m.actors.get_children():
			if child is WildfireEncounter:
				total += 1
				if (child as WildfireEncounter).manual_activation:
					manual += 1
		assert_int(total).is_equal(14)
		assert_int(manual).is_equal(3)
		assert_int(m.mission_number()).is_equal(c[1])
		assert_str(m.music_path()).is_equal("res://assets/music/wardline/mission-%02d.ogg" % c[1])
		assert_str(m.compute_objective()).is_not_empty()


## Isometric operation: seven boundary walls plus ten cover blocks, and per-operative opening lines.
func test_isometric_walls_and_lines() -> void:
	var m := auto_free(IsometricMission.new()) as IsometricMission
	m._collision_root = Node2D.new()
	m.add_child(m._collision_root)
	m._build_world_bounds()
	m._build_cover_collisions()
	assert_int(m._collision_root.get_child_count()).is_equal(17)
	assert_str(IsometricMission._dialogue_for("Surya Prime")).starts_with("SURYA:")
	assert_str(IsometricMission._dialogue_for("unknown")).starts_with("AXIOM-7:")
