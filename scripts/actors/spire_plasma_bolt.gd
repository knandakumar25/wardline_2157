class_name SpirePlasmaBolt2D
extends BossProjectile
## Plasma bolt launched by the Spire Sentinel. A parry sends it back at the boss.


## Sets this projectile's group, speed, damage and reflection settings.
func _configure() -> void:
	_group = "spire_projectiles"
	speed = 520.0
	damage = 25.0
	_reflect_speed = 650.0
	_reflect_modulate = Color("#00f0ff")
	_return_damage = -1.0


## Builds the projectile's visuals.
func _build_visuals() -> void:
	_add_polygon(PackedVector2Array([Vector2(16, 0), Vector2(-8, -6), Vector2(-4, 0), Vector2(-8, 6)]), Color(0.95, 0.2, 0.5))
	_add_trail(4.0, Color(1, 0.3, 0.7, 0.8), -28.0, -4.0)
