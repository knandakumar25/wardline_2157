## GdUnit4 tests for the GDScript CharacterProgressionManager (rules only; saving is off for a
## node outside the tree, as in the C# standalone tests). The spark curve follows the C# formula.
extends GdUnitTestSuite

const CPM := preload("res://scripts/managers/character_progression_manager.gd")


## The spark curve follows the C# formula (its source comment lists different numbers, but the formula gives these), then 0 at the cap.
func test_spark_curve() -> void:
	var expected := [100, 250, 420, 610, 820, 1050, 1300, 1570, 1860]
	for i in expected.size():
		assert_int(CPM.get_required_sparks_for_level(i + 1)).is_equal(expected[i])
	assert_int(CPM.get_required_sparks_for_level(10)).is_equal(0)


## Level-up spends sparks, gives a point, and a point buys a rank up to rank 5; respec refunds.
func test_level_upgrade_and_respec() -> void:
	var m: Node = auto_free(CPM.new())
	m.add_sparks("Cyber Shogun", 100)
	assert_bool(m.can_level_up("Cyber Shogun")).is_true()
	assert_bool(m.level_up("Cyber Shogun")).is_true()
	var hero: Dictionary = m.get_operative_data("Cyber Shogun")
	assert_int(hero["level"]).is_equal(2)
	assert_int(hero["points"]).is_equal(1)
	assert_bool(m.purchase_upgrade("Cyber Shogun", 0)).is_true()
	assert_bool(m.purchase_upgrade("Cyber Shogun", 0)).is_false()
	assert_bool(m.purchase_upgrade("Cyber Shogun", 3)).is_false()
	m.respec_upgrades("Cyber Shogun")
	assert_int(hero["points"]).is_equal(1)
	assert_int(hero["ranks"][0]).is_equal(0)


## Modifiers: level scaling plus the damage track; Phoenicia is an alias of Aura Phoenicia.
func test_modifiers_and_alias() -> void:
	var m: Node = auto_free(CPM.new())
	var hero: Dictionary = m.get_operative_data("Cyber Shogun")
	hero["level"] = 3
	hero["ranks"][0] = 2
	var mods: Dictionary = m.get_effective_modifiers("Cyber Shogun")
	assert_float(mods["health"]).is_equal_approx(0.06, 0.0001)
	assert_float(mods["damage"]).is_equal_approx(0.05 + 0.24, 0.0001)
	assert_bool(m.get_operative_data("Phoenicia") == m.get_operative_data("Aura Phoenicia")).is_true()


## The UI sound synthesiser builds a 16-bit stream of the expected length.
func test_ui_sound_tone() -> void:
	var wav: AudioStreamWAV = preload("res://scripts/managers/ui_sound_manager.gd")._synth_tone(1200.0, 1600.0, 0.04, 0.4)
	assert_int(wav.data.size()).is_equal(int(44100 * 0.04) * 2)
	assert_int(wav.format).is_equal(AudioStreamWAV.FORMAT_16_BITS)
