class_name FoundrySlagBall2D
extends BossProjectile
## Molten mortar ball launched by IGNIS-COLOSSUS in Mission 7. A parry sends it back for 40 damage.


## Sets this projectile's group, speed, damage and reflection settings.
func _configure() -> void:
	_group = "foundry_projectiles"
	speed = 460.0
	damage = 22.0
	_reflect_speed = 0.0
	_reflect_modulate = Color("#00f0ff")
	_return_damage = 40.0


## Builds the projectile's visuals.
func _build_visuals() -> void:
	pass


## Readable molten core and hot trail for the code-built artillery.
func _draw() -> void:
	draw_circle(Vector2.ZERO, 13, Color("ff6622"))
	draw_circle(Vector2.ZERO, 6, Color("fff0ac"))
	draw_line(Vector2(-32, 0), Vector2.ZERO, Color("ff9a3388"), 9)
