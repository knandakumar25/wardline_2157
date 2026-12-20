class_name BastionPraetorBoss2D
extends GlideBoss
## Bastion Praetor, the Mission 11 (The Apex Bastion) boss: twin-linked plasma bolts and an energy
## shield that appears from phase 2.


## Sets health, timing and fan patterns.
func _configure() -> void:
	max_health = 620.0
	patrol_distance = 580.0
	base_speed = 190.0
	point_value = 300
	current_health = 620.0
	_family = "apex_bastion"
	_projectile_group = "praetor_projectiles"
	_body_size = Vector2(110, 130)
	_floors = [0.70, 0.35]
	_x_freq = 0.75
	_y_freq = 2.0
	_y_amp = 45.0
	_cooldowns = [2.5, 1.8, 1.2]
	_spin_per_phase = 1.8
	_spawn_distance = 45.0
	_shrink_seconds = 0.7
	_fan = [[0.0], [-0.14, 0.14], [0.0, 0.24, -0.24]]


## A hidden six-sided shield, shown from phase 2.
func _build_visuals(root: Node2D) -> void:
	_spinner = Node2D.new()
	_spinner.name = "EnergyShield"
	_spinner.visible = false
	root.add_child(_spinner)
	for i in 6:
		var a1 := i * PI / 3.0
		var a2 := (i + 1) * PI / 3.0
		var segment := Line2D.new()
		segment.points = PackedVector2Array([Vector2(cos(a1) * 75.0, sin(a1) * 75.0), Vector2(cos(a2) * 75.0, sin(a2) * 75.0)])
		segment.width = 4.0
		segment.default_color = Color(1.0, 0.3, 0.1, 0.8)
		_spinner.add_child(segment)


## Shows the shield from phase 2.
func _on_phase_shift(new_phase: int) -> void:
	if _spinner != null:
		_spinner.visible = new_phase >= 2


## Creates a plasma bolt.
func _new_projectile() -> BossProjectile:
	return PraetorPlasmaBolt2D.new()
