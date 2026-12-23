## GdUnit4 tests for the GDScript operative table and the open-world player rules
## (operative_registry.gd, exploration_player.gd). The player is used without entering the scene
## tree, so only the rules are tested, not movement or drawing.
extends GdUnitTestSuite


## Names, aliases and blanks resolve like the C# registry.
func test_registry_lookup_and_aliases() -> void:
	assert_str(OperativeRegistry.get_profile("oceanus").display_name).is_equal("Oceanus")
	assert_str(OperativeRegistry.get_profile("Kaito").display_name).is_equal("Cyber Shogun")
	assert_str(OperativeRegistry.get_profile("King Tariq").display_name).is_equal("Apex Titan")
	assert_str(OperativeRegistry.get_profile("Phoenicia").display_name).is_equal("Aura Phoenicia")
	assert_str(OperativeRegistry.get_profile("").display_name).is_equal("Cyber Shogun")
	assert_str(OperativeRegistry.get_profile("nobody").display_name).is_equal("Cyber Shogun")
	assert_int(OperativeRegistry.all_profiles().size()).is_equal(6)


## The stats in the project notes are unchanged.
func test_registry_stats_match_the_design_notes() -> void:
	var surya := OperativeRegistry.get_profile("Surya Prime")
	assert_float(surya.max_health).is_equal(140.0)
	assert_float(surya.max_shield).is_equal(80.0)
	assert_float(surya.damage_reduction).is_equal(0.15)
	var mirage := OperativeRegistry.get_profile("Mirage Blade")
	assert_float(mirage.move_speed).is_equal(460.0)
	assert_float(mirage.dash_speed).is_equal(1000.0)
	assert_float(mirage.dash_cooldown).is_equal(0.6)
	assert_float(OperativeRegistry.get_profile("Oceanus").shield_regen_rate).is_equal(25.0)
	assert_float(OperativeRegistry.get_profile("Apex Titan").max_health).is_equal(160.0)
	assert_float(OperativeRegistry.get_profile("Aura Phoenicia").dash_cooldown).is_equal(0.85)
	assert_str(OperativeRegistry.get_profile("Aura Phoenicia").class_tag).is_equal("PRISMATIC RESONANCE // SOUND WEAVER")


## Stand-in sound and texture lookups stay empty for missing files.
func test_stand_in_assets_are_null_when_files_are_missing() -> void:
	assert_object(StandInAssets.texture("res://nope.png")).is_null()
	assert_object(StandInAssets.add_player(auto_free(Node.new()), "res://nope.ogg", 0.0)).is_null()


## The bike and boat are exclusive, need the right terrain and cannot be used in interiors.
func test_mount_rules() -> void:
	var player: ExplorationPlayer = auto_free(ExplorationPlayer.new())
	var land := WorldPoint.new(64000, 64000)
	var water := WorldPoint.new(0, 0)
	for candidate: WorldPoint in [WorldPoint.new(1000, 1000), WorldPoint.new(30000, 30000), WorldPoint.new(100000, 100000), WorldPoint.new(5000, 120000)]:
		if player.city.water(candidate):
			water = candidate
		else:
			land = candidate
	assert_bool(player.city.water(land)).is_false()
	assert_bool(player.toggle_boat_at_point(land)).override_failure_message("a boat needs water").is_false()
	assert_bool(player.toggle_bike_at_point(land)).is_true()
	assert_bool(player.is_riding_bike).is_true()
	assert_bool(player.toggle_boat_at_point(water)).override_failure_message("not while on the bike").is_false()
	assert_bool(player.execute_attack()).override_failure_message("no attack while mounted").is_false()
	assert_bool(player.execute_dodge()).is_false()
	assert_bool(player.toggle_bike_at_point(land)).is_true()
	assert_bool(player.is_riding_bike).is_false()
	player.in_interior = true
	assert_bool(player.toggle_bike_at_point(land)).override_failure_message("no bike indoors").is_false()


## Damage goes to the shield first, is mitigated by armour and halved by guarding, and defeat fires once.
func test_damage_shield_guard_and_single_defeat_signal() -> void:
	var player: ExplorationPlayer = auto_free(ExplorationPlayer.new())
	player._operative = "Cyber Shogun"
	var count := [0]
	player.defeated.connect(func(): count[0] += 1)
	player.take_damage(30.0)
	assert_float(player.current_shield).is_equal(20.0)
	assert_float(player.current_health).is_equal(100.0)
	player.is_defending = true
	player.take_damage(40.0)
	assert_float(player.current_shield).is_equal(0.0)
	assert_float(player.current_health).is_equal(100.0)
	player.is_defending = false
	player.take_damage(500.0)
	player.take_damage(500.0)
	assert_float(player.current_health).is_equal(0.0)
	assert_int(count[0]).override_failure_message("defeat is raised once").is_equal(1)
	player.restore_full_vitals()
	assert_float(player.current_health).is_equal(player.max_health)
	player.take_damage(500.0)
	assert_int(count[0]).is_equal(2)


## Attacks have a cooldown, and dodging makes the player immune for its burst.
func test_attack_cooldown_and_dodge_immunity() -> void:
	var player: ExplorationPlayer = auto_free(ExplorationPlayer.new())
	player._operative = "Cyber Shogun"
	assert_bool(player.execute_attack()).is_true()
	assert_bool(player.execute_attack()).is_false()
	assert_bool(player.execute_dodge()).is_true()
	assert_bool(player.execute_dodge()).override_failure_message("dodge cooldown").is_false()
	assert_bool(player.is_dodging()).is_true()
	player.take_damage(50.0)
	assert_float(player.current_shield).override_failure_message("immune while dodging").is_equal(50.0)


## Local offsets use the angled ground plane.
func test_projection() -> void:
	assert_vector(ExplorationPlayer.project(10, 10)).is_equal_approx(Vector2(160.0, 104.0), Vector2(0.001, 0.001))
