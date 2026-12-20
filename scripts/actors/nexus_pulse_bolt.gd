class_name NexusPulseBolt2D
extends BossProjectile
## Quantum pulse bolt launched by the Nexus Overseer in Mission 10. A parry sends it back for heavy damage.


## Sets this projectile's group, speed, damage and reflection settings.
func _configure() -> void:
	_group = "nexus_projectiles"
	speed = 540.0
	damage = 28.0
	_reflect_speed = 680.0
	_reflect_modulate = Color(1.0, 0.85, 0.2)
	_return_damage = -1.0


## Builds the projectile's visuals.
func _build_visuals() -> void:
	_add_polygon(PackedVector2Array([Vector2(18, 0), Vector2(-6, -7), Vector2(-2, 0), Vector2(-6, 7)]), Color(0.1, 0.9, 1.0))
	_add_polygon(PackedVector2Array([Vector2(10, 0), Vector2(-2, -3), Vector2(0, 0), Vector2(-2, 3)]), Color(1.0, 0.95, 0.6))
	_add_trail(5.0, Color(0.1, 0.85, 1, 0.75), -30.0, -4.0)
