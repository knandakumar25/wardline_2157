class_name NexusOverseerBoss2D
extends GlideBoss
## Nexus Overseer V-10, the Mission 10 (The Cyber-Nexus) boss: magnetic levitation, quantum pulse
## bolts and four orbiting gold prisms.


## Sets health, timing and fan patterns.
func _configure() -> void:
	max_health = 560.0
	patrol_distance = 560.0
	base_speed = 180.0
	point_value = 250
	current_health = 560.0
	_family = "cyber_nexus"
	_projectile_group = "nexus_projectiles"
	_body_size = Vector2(96, 120)
	_floors = [0.66, 0.33]
	_x_freq = 0.8
	_y_freq = 2.2
	_y_amp = 50.0
	_cooldowns = [2.4, 1.8, 1.2]
	_spin_per_phase = 1.5
	_spawn_distance = 40.0
	_shrink_seconds = 0.65
	_fan = [[0.0], [0.0, 0.18], [0.0, 0.22, -0.22]]


## Four gold prisms on a rotating ring.
func _build_visuals(root: Node2D) -> void:
	_spinner = Node2D.new()
	_spinner.name = "OrbitalRing"
	root.add_child(_spinner)
	for i in 4:
		var angle := i * PI * 0.5
		var prism := Polygon2D.new()
		prism.position = Vector2(cos(angle) * 55.0, sin(angle) * 55.0)
		prism.polygon = PackedVector2Array([Vector2(0, -8), Vector2(6, 0), Vector2(0, 8), Vector2(-6, 0)])
		prism.color = Color(1.0, 0.85, 0.2)
		_spinner.add_child(prism)


## Creates a pulse bolt.
func _new_projectile() -> BossProjectile:
	return NexusPulseBolt2D.new()
