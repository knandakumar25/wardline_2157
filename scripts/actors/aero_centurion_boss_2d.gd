class_name AeroCenturionBoss2D
extends HoverBoss
## Aero-Centurion, the Mission 8 (Stratos Docks) boss: twin jet thrusters and plasma missile barrages
## over Flight Deck Bay 4.


## Sets this boss's health, timing and projectile numbers.
func _configure() -> void:
	max_health = 480.0
	patrol_distance = 480.0
	base_speed = 150.0
	point_value = 175
	current_health = 480.0
	_family = "stratos_docks"
	_projectile_group = "aero_projectiles"
	_body_size = Vector2(80, 100)
	_speed_mult = [1.0, 1.6, 2.2]
	_attack_interval = [2.2, 1.5, 1.0]
	_x_freq = 0.75
	_y_freq = 2.4
	_y_amp = 32.0
	_x_gain = 2.4
	_y_gain = 2.6
	_spread = 0.25
	_muzzle = Vector2(45, 0)
	_proj_speed = [450.0, 500.0, 550.0]
	_proj_damage = [22.0, 22.0, 28.0]


## Creates this boss's projectile type.
func _new_projectile() -> BossProjectile:
	return AeroMissile2D.new()
