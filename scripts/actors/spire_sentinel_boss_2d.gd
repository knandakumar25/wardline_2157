class_name SpireSentinelBoss2D
extends HoverBoss
## Spire Sentinel V-9, the Mission 9 (Spire Outer Hull) boss: hover thrusters and plasma bolt
## barrages over the Summit Catwalk Arena.


## Sets this boss's health, timing and projectile numbers.
func _configure() -> void:
	max_health = 520.0
	patrol_distance = 520.0
	base_speed = 170.0
	point_value = 200
	current_health = 520.0
	_family = "spire_outer_hull"
	_projectile_group = "spire_projectiles"
	_body_size = Vector2(90, 110)
	_speed_mult = [1.0, 1.7, 2.3]
	_attack_interval = [2.0, 1.4, 0.95]
	_x_freq = 0.8
	_y_freq = 2.6
	_y_amp = 36.0
	_x_gain = 2.5
	_y_gain = 2.8
	_spread = 0.28
	_muzzle = Vector2(48, 0)
	_proj_speed = [460.0, 520.0, 580.0]
	_proj_damage = [25.0, 25.0, 30.0]


## Creates this boss's projectile type.
func _new_projectile() -> BossProjectile:
	return SpirePlasmaBolt2D.new()
