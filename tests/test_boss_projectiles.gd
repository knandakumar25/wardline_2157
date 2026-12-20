## GdUnit4 tests for the boss projectile base: defaults per type, reflection toward the boss, and
## cancel. Headless; flight and collision against a real player are not covered.
extends GdUnitTestSuite


## A stand-in boss with take_damage and is_dying.
class FakeBoss extends Node2D:
	var is_dying := false
	var taken := 0.0
	func take_damage(amount: float) -> void:
		taken += amount


## Each projectile keeps its own defaults, and a boss can override them after new().
func test_defaults_and_override() -> void:
	var a := AeroMissile2D.new()
	auto_free(a)
	assert_float(a.speed).is_equal(480.0)
	var v := VoidPlasmaSlash2D.new()
	auto_free(v)
	assert_float(v.damage).is_equal(32.0)
	a.speed = 550.0
	add_child(a)
	assert_float(a.speed).is_equal(550.0)
	assert_bool(a.is_in_group("aero_projectiles")).is_true()


## Reflect turns the projectile toward its boss, speeds up where the C# did and recolours it.
func test_reflect_points_at_boss() -> void:
	var boss := FakeBoss.new()
	auto_free(boss)
	add_child(boss)
	boss.global_position = Vector2(300, 0)
	var n := NexusPulseBolt2D.new()
	auto_free(n)
	n.owning_boss = boss
	n.direction = Vector2.LEFT
	add_child(n)
	n.global_position = Vector2.ZERO
	n.reflect()
	assert_bool(n.reflected).is_true()
	assert_vector(n.direction).is_equal_approx(Vector2.RIGHT, Vector2(0.01, 0.01))
	assert_float(n.speed).is_equal(680.0)


## With a dying boss, reflect cancels instead of redirecting.
func test_reflect_cancels_when_boss_dying() -> void:
	var boss := FakeBoss.new()
	boss.is_dying = true
	auto_free(boss)
	add_child(boss)
	var p := FoundrySlagBall2D.new()
	auto_free(p)
	p.owning_boss = boss
	add_child(p)
	p.reflect()
	assert_bool(p.reflected).is_false()
	assert_bool(p._cancelled).is_true()
