class_name AeroMissile2D
extends BossProjectile
## Swept plasma missile launched by Aero-Centurion in Mission 8 (Stratos Docks). A parry sends it back at the boss.


## Sets this projectile's group, speed, damage and reflection settings.
func _configure() -> void:
	_group = "aero_projectiles"
	speed = 480.0
	damage = 22.0
	_reflect_speed = 0.0
	_reflect_modulate = Color("#00f0ff")
	_return_damage = -1.0


## Builds the projectile's visuals.
func _build_visuals() -> void:
	_add_polygon(PackedVector2Array([Vector2(14, 0), Vector2(-10, -5), Vector2(-6, 0), Vector2(-10, 5)]), Color(1.0, 0.45, 0.1))
	_add_trail(3.0, Color(1, 0.6, 0.2, 0.7), -26.0, -6.0)
