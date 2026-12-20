class_name VoidCommanderBoss2D
extends GlideBoss
## The Void Commander, the Mission 12 (Judgment Day) boss: a dark-matter aura, twin energy blades and
## reflectable plasma slashes.

var _blade_right: Line2D
var _blade_left: Line2D


## Sets health, timing and fan patterns.
func _configure() -> void:
	max_health = 750.0
	patrol_distance = 640.0
	base_speed = 220.0
	point_value = 500
	current_health = 750.0
	_family = "judgment_day"
	_projectile_group = "commander_projectiles"
	_body_size = Vector2(90, 140)
	_floors = [0.70, 0.35]
	_x_freq = 0.85
	_y_freq = 2.2
	_y_amp = 40.0
	_cooldowns = [2.4, 1.7, 1.1]
	_spin_per_phase = 2.2
	_spawn_distance = 50.0
	_shrink_seconds = 0.8
	_fan = [[0.0], [-0.16, 0.16], [0.0, 0.28, -0.28]]


## A violet aura ring and two energy blades.
func _build_visuals(root: Node2D) -> void:
	_spinner = Node2D.new()
	_spinner.name = "DarkAura"
	root.add_child(_spinner)
	for i in 8:
		var a1 := i * PI / 4.0
		var a2 := (i + 1) * PI / 4.0
		var segment := Line2D.new()
		segment.points = PackedVector2Array([Vector2(cos(a1) * 80.0, sin(a1) * 80.0), Vector2(cos(a2) * 80.0, sin(a2) * 80.0)])
		segment.width = 3.5
		segment.default_color = Color(0.6, 0.1, 0.85, 0.65)
		_spinner.add_child(segment)
	_blade_right = Line2D.new()
	_blade_right.points = PackedVector2Array([Vector2(35, -20), Vector2(75, -50)])
	_blade_right.width = 4.5
	_blade_right.default_color = Color(1.0, 0.15, 0.35, 0.95)
	_blade_left = Line2D.new()
	_blade_left.points = PackedVector2Array([Vector2(-35, -20), Vector2(-75, -50)])
	_blade_left.width = 4.5
	_blade_left.default_color = Color(0.8, 0.15, 1.0, 0.95)
	root.add_child(_blade_right)
	root.add_child(_blade_left)


## In phase 3 the blades thicken and brighten.
func _on_phase_shift(new_phase: int) -> void:
	if _blade_right != null and _blade_left != null and new_phase == 3:
		_blade_right.width = 6.5
		_blade_left.width = 6.5
		_blade_right.default_color = Color(1.0, 0.0, 0.4)
		_blade_left.default_color = Color(0.2, 0.9, 1.0)


## Creates a plasma slash.
func _new_projectile() -> BossProjectile:
	return VoidPlasmaSlash2D.new()
