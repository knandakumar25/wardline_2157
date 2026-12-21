class_name TestSignatureAbilities
extends GdUnitTestSuite

## Each operative's signature ability clears exactly its own gate (and only that one), and the timed
## defensive windows (parry, phase, bulwark) change what damage is taken.

const OPERATIVE := preload("res://scenes/gameplay/palace_operative.tscn")
var catalog = load("res://scripts/managers/level_catalog_bridge.gd").new()

## Builds a world holding one operative, with the full squad unlocked, swapped to `operative`.
func _spawn(operative: String) -> Node2D:
	catalog.prepare_mission(1)
	for name in ["Oceanus", "Apex Titan", "Aura Phoenicia", "Mirage Blade", "Surya Prime"]:
		catalog.unlock_operative(name)
	var player: Node2D = auto_free(OPERATIVE.instantiate())
	add_child(player)
	await get_tree().process_frame
	if operative != "Cyber Shogun":
		assert_bool(player.call("swap_operative", operative)).is_true()
	return player

func _gate(kind: int, at: Vector2) -> Node2D:
	var gate: Node2D = auto_free(load("res://scripts/gameplay/ability_gate.gd").new())
	gate.set("kind", kind)
	gate.position = at
	add_child(gate)
	return gate

## GateKind enum: 0 FireVent, 1 RubbleWall, 2 SonicLock, 3 HeatVent.
func test_each_operative_reports_its_own_ability_tag() -> void:
	var expected := {"Cyber Shogun": "parry", "Oceanus": "douse", "Apex Titan": "slam",
		"Aura Phoenicia": "resonate", "Mirage Blade": "phase", "Surya Prime": "bulwark"}
	for operative in expected:
		var player := await _spawn(operative)
		assert_str(player.get("ability_tag")).is_equal(expected[operative])

func test_titan_slam_breaks_rubble_but_shogun_cannot() -> void:
	var shogun := await _spawn("Cyber Shogun")
	var rubble := _gate(1, shogun.global_position + Vector2(120, 40))
	shogun.call("trigger_signature_ability")
	assert_bool(rubble.get("cleared")).is_false()
	var titan := await _spawn("Apex Titan")
	titan.global_position = shogun.global_position
	titan.call("trigger_signature_ability")
	assert_bool(rubble.get("cleared")).is_true()

func test_slam_out_of_range_does_nothing() -> void:
	var titan := await _spawn("Apex Titan")
	var rubble := _gate(1, titan.global_position + Vector2(900, 0))
	titan.call("trigger_signature_ability")
	assert_bool(rubble.get("cleared")).is_false()

func test_oceanus_douses_fire_only_when_facing_it() -> void:
	var oceanus := await _spawn("Oceanus")
	oceanus.get_node("Sprite2D").flip_h = true   # facing left, fire is to the right
	var fire := _gate(0, oceanus.global_position + Vector2(300, 40))
	oceanus.call("trigger_signature_ability")
	assert_bool(fire.get("cleared")).is_false()
	var facing := await _spawn("Oceanus")
	facing.global_position = oceanus.global_position
	facing.get_node("Sprite2D").flip_h = false
	facing.call("trigger_signature_ability")
	assert_bool(fire.get("cleared")).is_true()

func test_phoenicia_pulse_opens_sonic_lock() -> void:
	var aura := await _spawn("Aura Phoenicia")
	var door := _gate(2, aura.global_position + Vector2(-200, 40))
	aura.call("trigger_signature_ability")
	assert_bool(door.get("cleared")).is_true()

func test_other_abilities_do_not_open_sonic_lock() -> void:
	for operative in ["Cyber Shogun", "Oceanus", "Apex Titan", "Mirage Blade", "Surya Prime"]:
		var player := await _spawn(operative)
		var door := _gate(2, player.global_position + Vector2(100, 40))
		player.call("trigger_signature_ability")
		assert_bool(door.get("cleared")).is_false()

func test_mirage_phase_ignores_hazards_but_not_ranged_fire() -> void:
	var mirage := await _spawn("Mirage Blade")
	var source: Node2D = auto_free(Node2D.new())
	mirage.call("trigger_signature_ability")
	assert_bool(mirage.get("is_phased")).is_true()
	var before: float = mirage.get("current_health") + mirage.get("current_shield")
	mirage.call("take_damage", 40.0, Vector2.ZERO)   # hazard: no source
	assert_float(mirage.get("current_health") + mirage.get("current_shield")).is_equal(before)
	mirage.call("take_damage_from", 40.0, Vector2.ZERO, source)   # ranged: still hurts
	assert_float(mirage.get("current_health") + mirage.get("current_shield")).is_less(before)

func test_surya_bulwark_absorbs_hazards_and_ranged_fire() -> void:
	var surya := await _spawn("Surya Prime")
	var source: Node2D = auto_free(Node2D.new())
	surya.call("trigger_signature_ability")
	assert_bool(surya.get("is_bulwarked")).is_true()
	var before: float = surya.get("current_health") + surya.get("current_shield")
	surya.call("take_damage", 60.0, Vector2.ZERO)
	surya.call("take_damage_from", 60.0, Vector2.ZERO, source)
	assert_float(surya.get("current_health") + surya.get("current_shield")).is_equal(before)

func test_without_a_window_hazards_hurt() -> void:
	var surya := await _spawn("Surya Prime")
	var before: float = surya.get("current_health") + surya.get("current_shield")
	surya.call("take_damage", 30.0, Vector2.ZERO)
	assert_float(surya.get("current_health") + surya.get("current_shield")).is_less(before)

func test_shogun_parry_reflects_ranged_attack() -> void:
	var shogun := await _spawn("Cyber Shogun")
	var attacker: Node2D = auto_free(load("res://scripts/gameplay/palace_objective.gd").new())
	attacker.set("kind", "Beacon")
	add_child(attacker)
	var deflected := [0]
	shogun.connect("parry_deflected", func(_source): deflected[0] += 1)
	shogun.call("trigger_signature_ability")
	assert_bool(shogun.get("is_parrying")).is_true()
	var before: float = shogun.get("current_health") + shogun.get("current_shield")
	shogun.call("take_damage_from", 40.0, Vector2.ZERO, attacker)
	assert_float(shogun.get("current_health") + shogun.get("current_shield")).is_equal(before)
	assert_int(deflected[0]).is_equal(1)
	assert_float(attacker.get("current_health")).is_less(210.0)

func test_ability_cooldown_blocks_immediate_reuse() -> void:
	var titan := await _spawn("Apex Titan")
	var uses := [0]
	titan.connect("ability_used", func(_tag): uses[0] += 1)
	titan.call("trigger_signature_ability")
	titan.call("trigger_signature_ability")
	assert_int(uses[0]).is_equal(1)
	assert_float(titan.get("ability_cooldown_timer")).is_greater(0.0)
