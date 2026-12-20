## GdUnit4 tests for the GDScript CyberShogun twin: damage, shield, parry, swap, combo, heal and
## defeat. Builds the player without the scene (a bare CharacterBody2D with the three nodes the
## class needs). Headless: movement and combat feel are not covered.
extends GdUnitTestSuite


## A CyberShogun with Sprite2D, JumpSound and AttackArea children, added to the tree.
func _make() -> CyberShogun:
	var p := CyberShogun.new()
	p.external_respawn = true
	var sprite := AnimatedSprite2D.new()
	sprite.name = "Sprite2D"
	p.add_child(sprite)
	var jump := AudioStreamPlayer.new()
	jump.name = "JumpSound"
	p.add_child(jump)
	var area := Area2D.new()
	area.name = "AttackArea"
	var shape := CollisionShape2D.new()
	shape.name = "CollisionShape2D"
	shape.shape = RectangleShape2D.new()
	area.add_child(shape)
	p.add_child(area)
	auto_free(p)
	add_child(p)
	return p


## Starts as Cyber Shogun with full health and shield from his profile.
func test_starts_with_profile_stats() -> void:
	var p := _make()
	assert_str(p.active_profile.display_name).is_equal("Cyber Shogun")
	assert_float(p.current_health).is_equal(p.active_profile.max_health)
	assert_float(p.current_shield).is_equal(p.active_profile.max_shield)


## Damage drains the shield first, then health; defeat emits once and stops movement.
func test_damage_order_and_defeat() -> void:
	var p := _make()
	var defeated := [0]
	p.player_defeated.connect(func() -> void: defeated[0] += 1)
	var shield := p.current_shield
	p.take_damage(shield * 0.5)
	assert_float(p.current_shield).is_equal_approx(shield * 0.5, 0.01)
	assert_float(p.current_health).is_equal(p.max_health)
	p._invulnerability_timer = 0.0
	p.take_damage(10000.0)
	assert_float(p.current_health).is_equal(0.0)
	assert_int(defeated[0]).is_equal(1)
	assert_bool(p.is_moving).is_false()


## Invulnerability after a hit blocks the next one.
func test_invulnerability_window() -> void:
	var p := _make()
	p.take_damage(5.0)
	var after_first := p.current_shield
	p.take_damage(5.0)
	assert_float(p.current_shield).is_equal(after_first)


## Heal never exceeds the maximums.
func test_heal_clamps() -> void:
	var p := _make()
	p.take_damage(20.0)
	p.heal(1000.0, 1000.0)
	assert_float(p.current_health).is_equal(p.max_health)
	assert_float(p.current_shield).is_equal(p.max_shield)


## Combo counts hits, and signals each one.
func test_combo() -> void:
	var p := _make()
	var seen: Array = []
	p.combo_changed.connect(func(n: int) -> void: seen.append(n))
	p.register_hit()
	p.register_hit()
	assert_array(seen).is_equal([1, 2])
	assert_float(p.combo_timer).is_equal(CyberShogun.COMBO_WINDOW)


## A parrying player deflects a ranged hit that has a reflect method, takes no damage and emits the signal.
func test_parry_reflects_ranged() -> void:
	var p := _make()
	p._parry_remaining = 1.0
	var bolt := CampaignProjectile.new()
	auto_free(bolt)
	add_child(bolt)
	var got := []
	p.parry_deflected.connect(func(s: Node2D) -> void: got.append(s))
	var health := p.current_health
	var shield := p.current_shield
	p.take_damage_from(30.0, Vector2.ZERO, bolt)
	assert_array(got).has_size(1)
	assert_float(p.current_health).is_equal(health)
	assert_float(p.current_shield).is_equal(shield)


## Bulwark ignores damage; phase ignores sourceless hazards but not ranged hits.
func test_bulwark_and_phase() -> void:
	var p := _make()
	p._bulwark_remaining = 1.0
	var shield := p.current_shield
	p.take_damage(30.0)
	assert_float(p.current_shield).is_equal(shield)
	p._bulwark_remaining = 0.0
	p._phase_remaining = 1.0
	p.take_damage(30.0)
	assert_float(p.current_shield).is_equal(shield)
	var src := Node2D.new()
	auto_free(src)
	add_child(src)
	p.take_damage_from(30.0, Vector2.ZERO, src)
	assert_float(p.current_shield).is_less(shield)


## Swapping to a locked operative is refused; reset at a checkpoint clears the combat state.
func test_swap_refused_and_checkpoint_reset() -> void:
	var p := _make()
	assert_bool(p.swap_operative("Not An Operative")).is_false()
	p.register_hit()
	p._invulnerability_timer = 3.0
	p.reset_at_checkpoint(Vector2(10, 20))
	assert_int(p.combo_count).is_equal(0)
	assert_vector(p.position).is_equal(Vector2(10, 20))
	assert_float(p.current_health).is_equal(p.max_health)
