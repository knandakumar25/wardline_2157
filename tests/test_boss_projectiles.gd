## GdUnit4 tests for the boss projectile base: defaults per type, reflection toward the boss, and
## cancel. Headless; flight and collision against a real player are not covered.
extends GdUnitTestSuite

const NexusOverseerCs = preload("res://scripts/actors/NexusOverseerBoss2D.cs")
const IgnisColossusCs = preload("res://scripts/actors/IgnisColossusBoss2D.cs")
var probe = preload("res://tests/support/CsProbe.cs").new()

const AeroMissile2DCs = preload("res://scripts/actors/AeroMissile2D.cs")
const VoidPlasmaSlash2DCs = preload("res://scripts/actors/VoidPlasmaSlash2D.cs")
const NexusPulseBolt2DCs = preload("res://scripts/actors/NexusPulseBolt2D.cs")
const FoundrySlagBall2DCs = preload("res://scripts/actors/FoundrySlagBall2D.cs")


## A stand-in boss with take_damage and is_dying.
class FakeBoss extends Node2D:
	var IsDying := false
	var taken := 0.0
	func TakeDamage(amount: float) -> void:
		taken += amount


## Each projectile keeps its own defaults, and a boss can override them after new().
func test_defaults_and_override() -> void:
	var a := AeroMissile2DCs.new()
	auto_free(a)
	assert_float(a.Speed).is_equal(480.0)
	var v := VoidPlasmaSlash2DCs.new()
	auto_free(v)
	assert_float(v.Damage).is_equal(32.0)
	a.Speed = 550.0
	add_child(a)
	assert_float(a.Speed).is_equal(550.0)
	assert_bool(a.is_in_group("aero_projectiles")).is_true()


## Reflect turns the projectile toward its boss, speeds up where the C# did and recolours it.
func test_reflect_points_at_boss() -> void:
	var boss := NexusOverseerCs.new()
	auto_free(boss)
	add_child(boss)
	boss.set_physics_process(false)
	boss.global_position = Vector2(300, 0)
	var n := NexusPulseBolt2DCs.new()
	auto_free(n)
	n.OwningBoss = boss
	n.Direction = Vector2.LEFT
	add_child(n)
	n.global_position = Vector2.ZERO
	n.Reflect()
	assert_bool(n.Reflected).is_true()
	assert_vector(n.Direction).is_equal_approx(Vector2.RIGHT, Vector2(0.01, 0.01))
	assert_float(n.Speed).is_equal(680.0)


## With a dying boss, reflect cancels instead of redirecting.
func test_reflect_cancels_when_boss_dying() -> void:
	var boss := IgnisColossusCs.new()
	probe.Write(boss, "IsDying", true)
	auto_free(boss)
	add_child(boss)
	var p := FoundrySlagBall2DCs.new()
	auto_free(p)
	p.OwningBoss = boss
	add_child(p)
	p.Reflect()
	assert_bool(p.Reflected).is_false()
	assert_bool(p._cancelled).is_true()
