class_name VoidPlasmaSlash2D
extends BossProjectile
## Crescent plasma blade launched by the Void Commander in Mission 12. A parry sends it back for 55 damage.


## Sets this projectile's group, speed, damage and reflection settings.
func _configure() -> void:
	_group = "commander_projectiles"
	speed = 580.0
	damage = 32.0
	_reflect_speed = 800.0
	_reflect_modulate = Color(0.1, 0.95, 1.0)
	_return_damage = 55.0


## Builds the projectile's visuals.
func _build_visuals() -> void:
	_add_polygon(PackedVector2Array([Vector2(24, 0), Vector2(10, -14), Vector2(-6, -24), Vector2(-2, -12), Vector2(6, 0), Vector2(-2, 12), Vector2(-6, 24), Vector2(10, 14)]), Color(0.9, 0.1, 0.35))
	_add_polygon(PackedVector2Array([Vector2(16, 0), Vector2(6, -8), Vector2(-2, -14), Vector2(2, 0), Vector2(-2, 14), Vector2(6, 8)]), Color(1.0, 0.85, 0.95))
	_add_trail(8.0, Color(0.7, 0.1, 0.9, 0.75), -36.0, -4.0)
