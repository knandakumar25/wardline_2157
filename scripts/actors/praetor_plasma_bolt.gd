class_name PraetorPlasmaBolt2D
extends BossProjectile
## Plasma bolt launched by the Bastion Praetor. A parry sends it back at the boss.


## Sets this projectile's group, speed, damage and reflection settings.
func _configure() -> void:
	_group = "praetor_projectiles"
	speed = 560.0
	damage = 30.0
	_reflect_speed = 750.0
	_reflect_modulate = Color(0.1, 0.9, 1.0)
	_return_damage = -1.0


## Builds the projectile's visuals.
func _build_visuals() -> void:
	_add_polygon(PackedVector2Array([Vector2(22, 0), Vector2(-8, -8), Vector2(-3, 0), Vector2(-8, 8)]), Color(1.0, 0.25, 0.15))
	_add_polygon(PackedVector2Array([Vector2(12, 0), Vector2(-3, -3), Vector2(0, 0), Vector2(-3, 3)]), Color(1.0, 0.95, 0.4))
	_add_trail(6.0, Color(1.0, 0.35, 0.15, 0.75), -32.0, -4.0)
