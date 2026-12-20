## GdUnit4 tests for the Wildfire pieces: encounter activation and completion through a fake combat
## host, artillery lane locking, and the shielded objective. Headless; no real combat is played.
extends GdUnitTestSuite


## A combat host with the members WildfireEncounter needs.
class FakeHost extends Node2D:
	var gameplay_suspended := false
	var combat_player: CyberShogun = CyberShogun.new()
	var encounter_retirement_distance := 0.0
	var events := {}
	var rewards: Array = []
	var budget := 10
	var player: Node2D = null
	func _ready() -> void:
		# CyberShogun needs these children in its _ready.
		var sprite := AnimatedSprite2D.new()
		sprite.name = "Sprite2D"
		combat_player.add_child(sprite)
		var jump := AudioStreamPlayer.new()
		jump.name = "JumpSound"
		combat_player.add_child(jump)
		add_child(combat_player)
		player = combat_player
	func has_combat_event(id: String) -> bool:
		return events.has(id)
	func try_complete_combat_event(id: String) -> bool:
		events[id] = true
		return true
	func can_activate_encounter(count: int) -> bool:
		return count <= budget
	func reward_member(id: String) -> void:
		rewards.append(id)
	func launch_round(_o: Vector2, _h: Vector2, _g: Node) -> void:
		pass


func _host() -> FakeHost:
	var h := FakeHost.new()
	auto_free(h)
	add_child(h)
	return h


## Activating spawns the authored members once; defeating all completes the event and rewards each.
func test_encounter_activates_once_and_completes() -> void:
	var host := _host()
	var enc := WildfireEncounter.new()
	enc.id = "g1"
	enc.mission = host
	enc.members = [{"position": Vector2(0, 0), "gunner": true}, {"position": Vector2(50, 0), "gunner": false}]
	auto_free(enc)
	host.add_child(enc)
	enc.activate()
	enc.activate()
	assert_int(enc.get_child_count()).is_equal(2)
	assert_int(enc.living_members()).is_equal(2)
	enc._member_defeated(0, enc._generation)
	enc._member_defeated(0, enc._generation) # duplicates ignored
	assert_int(enc.remaining_members()).is_equal(1)
	enc._member_defeated(1, enc._generation)
	assert_bool(enc.completed()).is_true()
	assert_array(host.rewards).is_equal(["g1:0", "g1:1"])
	assert_bool(enc.active).is_false()


## A stale generation (after reset) is ignored; reset clears the actors.
func test_reset_ignores_stale_callbacks() -> void:
	var host := _host()
	var enc := WildfireEncounter.new()
	enc.id = "g2"
	enc.mission = host
	enc.members = [{"position": Vector2.ZERO, "gunner": true}]
	auto_free(enc)
	host.add_child(enc)
	enc.activate()
	var old := enc._generation
	enc.reset_incomplete()
	enc._member_defeated(0, old)
	assert_bool(enc.completed()).is_false()
	assert_int(host.rewards.size()).is_equal(0)


## The simultaneous-enemy budget can refuse activation.
func test_budget_refuses() -> void:
	var host := _host()
	host.budget = 0
	var enc := WildfireEncounter.new()
	enc.id = "g3"
	enc.mission = host
	enc.members = [{"position": Vector2.ZERO, "gunner": true}]
	auto_free(enc)
	host.add_child(enc)
	enc.activate()
	assert_bool(enc.active).is_false()


## Artillery locks a clamped impact point inside a lane and refuses safe areas.
func test_artillery_lanes() -> void:
	var host := _host()
	var art := WildfireArtillery.new()
	art.mission = host
	art.lanes = [Rect2(0, 0, 1000, 500)]
	auto_free(art)
	host.add_child(art)
	assert_bool(art.try_warn(Vector2(2000, 100))).is_false()
	assert_bool(art.try_warn(Vector2(50, 100))).is_true()
	assert_vector(art.locked_target).is_equal(Vector2(120, 500))
	assert_bool(art.try_warn(Vector2(500, 100))).is_false() # one warning at a time
	art.stop_forever()
	assert_float(art.warning_remaining).is_equal(0.0)
	assert_bool(art.try_warn(Vector2(500, 100))).is_false()


## A shielded beacon ignores damage until its charges are overloaded, then emits once.
func test_shielded_objective() -> void:
	var o := PalaceObjective.new()
	o.kind = "Beacon"
	o.shield_charges = 1
	auto_free(o)
	add_child(o)
	var fired := [0]
	o.neutralized.connect(func() -> void: fired[0] += 1)
	o.take_damage(500.0)
	assert_float(o.current_health).is_equal(210.0)
	assert_bool(o.hit_shield()).is_true()
	o.take_damage(500.0)
	o.take_damage(500.0)
	assert_int(fired[0]).is_equal(1)
	assert_bool(o.collected).is_true()
