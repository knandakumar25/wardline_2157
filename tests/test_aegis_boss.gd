## GdUnit4 tests for the Vanguard-X fortress controller rules: damage only in recovery, phase
## boundaries at 200 and 100 HP, pylon shielding and cancel. Headless; the fight itself is not played.
extends GdUnitTestSuite


## A minimal mission with the members the controller uses.
class FakeMission extends Node:
	var gameplay_suspended := false
	var player: Node2D = Node2D.new()
	var beats: Array = []
	func _ready() -> void:
		add_child(player)
	var devices: Array = []
	func queue_beat(id: String) -> void:
		beats.append(id)
	func add_arena_device(d: Node) -> void:
		devices.append(d)
		add_child(d)
	func add_boss_projectile(_m: Node, _p: Vector2) -> void:
		pass


## A controller with a fake boss and mission.
func _make() -> AegisBossController:
	var mission := FakeMission.new()
	auto_free(mission)
	add_child(mission)
	var boss := CyberBossMech2D.new()
	auto_free(boss)
	var c := AegisBossController.new()
	auto_free(c)
	c.mission = mission
	c.boss = boss
	add_child(c)
	return c


## Hits are ignored unless the core is exposed (recovery) or the hit is reflected counterfire.
func test_damage_only_when_exposed_or_reflected() -> void:
	var c := _make()
	assert_float(c.resolve_damage(300.0, 50.0)).is_equal(300.0)
	assert_float(c.resolve_damage(300.0, 50.0, true)).is_equal(250.0)
	c.stage = "recovery"
	assert_float(c.resolve_damage(300.0, 50.0)).is_equal(250.0)


## Health stops at 200, then phase 2 starts with two shielding pylons.
func test_phase_two_pylons_shield() -> void:
	var c := _make()
	var hp := c.resolve_damage(210.0, 500.0, true)
	assert_float(hp).is_equal(200.0)
	assert_int(c.phase).is_equal(2)
	assert_int(c.mission.devices.size()).is_equal(2)
	assert_bool(c.is_shielded()).is_true()
	assert_str(c.stage).is_equal("lockdown")
	# Shielded: no damage even when reflected.
	assert_float(c.resolve_damage(200.0, 50.0, true)).is_equal(200.0)
	for d: AegisDevice in c.mission.devices:
		d.is_offline = true
	assert_bool(c.is_shielded()).is_false()
	assert_float(c.resolve_damage(200.0, 500.0, true)).is_equal(100.0)
	assert_int(c.phase).is_equal(3)
	assert_array(c.mission.beats).is_equal(["phase2", "phase3"])


## Cancelling the attempt sets the stage offline and frees pylons.
func test_cancel_attempt() -> void:
	var c := _make()
	c.resolve_damage(210.0, 500.0, true)
	c.cancel_attempt()
	assert_str(c.stage).is_equal("offline")
	assert_bool(c.is_shielded()).is_false()
