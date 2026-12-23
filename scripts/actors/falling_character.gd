class_name FallingCharacter
extends AnimatedSprite2D
## A decorative sprite used in the main menu background: a character tumbling down the screen.

## Downward movement speed in pixels per second.
@export var fall_speed: float = 200.0
## Angular rotation speed in radians per second.
@export var rotation_speed: float = 2.0
## Which operative's sprite assets to load.
@export var character_name: String = "Cyber Shogun"


## Loads the sprite, starts idle and picks a random spin direction.
func _ready() -> void:
	_load_character_sprite()
	play("idle")
	rotation_speed *= 1.0 if randf() > 0.5 else -1.0


## Loads the same baked animation the playable operative uses.
func _load_character_sprite() -> void:
	sprite_frames = OperativeVisuals.load_frames(character_name)
	scale *= 0.37
	texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR
	var material := CanvasItemMaterial.new()
	material.light_mode = CanvasItemMaterial.LIGHT_MODE_UNSHADED
	self.material = material


## Falls and spins; frees itself once it is below the bottom of the viewport.
func _process(delta: float) -> void:
	position += Vector2(0, fall_speed * delta)
	rotation += rotation_speed * delta
	if position.y > get_viewport_rect().size.y + 50.0:
		queue_free()
