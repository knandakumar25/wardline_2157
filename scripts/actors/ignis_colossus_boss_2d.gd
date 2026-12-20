class_name IgnisColossusBoss2D
extends HoverBoss
## IGNIS-COLOSSUS, the Mission 7 (Foundry Forge) boss: mortar slag volleys from the geothermal core.
## Unlike its siblings it uses the scene's AnimatedSprite2D (flipped to face travel) and a core light
## that changes colour with the phase.

var _sprite: AnimatedSprite2D
var _core_light: PointLight2D


## Sets this boss's health, timing and projectile numbers.
func _configure() -> void:
	max_health = 450.0
	patrol_distance = 480.0
	base_speed = 140.0
	point_value = 150
	current_health = 450.0
	_family = "foundry_forge"
	_projectile_group = "foundry_projectiles"
	_body_size = Vector2(160, 156)
	_speed_mult = [1.0, 1.7, 2.2]
	_attack_interval = [2.0, 1.4, 0.95]
	_x_freq = 0.7
	_y_freq = 2.2
	_y_amp = 28.0
	_x_gain = 2.2
	_y_gain = 2.5
	_spread = 0.22
	_muzzle = Vector2(50, -10)
	_proj_speed = [460.0, 460.0, 540.0]
	_proj_damage = [20.0, 20.0, 26.0]
	_use_visual_root = false


## Creates this boss's projectile type.
func _new_projectile() -> BossProjectile:
	return FoundrySlagBall2D.new()


## Finds the scene's sprite and core light.
func _ready_extra() -> void:
	_sprite = get_node_or_null("Sprite2D")
	_core_light = get_node_or_null("CoreLight")


## Flips the scene sprite toward the travel direction.
func _face(velocity_x: float) -> void:
	if _sprite != null:
		_sprite.flip_h = velocity_x < 0.0


## The core light turns amber in phase 2 and red in phase 3.
func _on_phase_advanced() -> void:
	if _core_light != null:
		_core_light.color = Color("ff9900") if current_phase == 2 else Color("ff2255")
