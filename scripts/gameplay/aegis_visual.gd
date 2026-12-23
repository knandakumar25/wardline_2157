class_name AegisVisual
extends RefCounted
## Scale and pivot adapter for the Shattered Aegis fortress props (SpriteCook pixel art).
## Decoration never supplies collision; a missing image leaves gameplay intact.


## Adds a non-interactive sprite at an explicit world [param size] and [param offset] under
## [param parent]. Nearest filtering keeps the stretched pixel art crisp (each 512x512 prop is drawn
## at a non-square display size). Does nothing when the image is not imported.
static func add(parent: Node2D, asset: String, size: Vector2, offset: Vector2) -> void:
	var path := "res://assets/environment/shattered_aegis/%s.png" % asset
	if not ResourceLoader.exists(path):
		return
	var texture := load(path) as Texture2D
	var sprite := Sprite2D.new()
	sprite.name = "FortressArt"
	sprite.texture = texture
	sprite.position = offset
	sprite.scale = size / texture.get_size()
	sprite.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	parent.add_child(sprite)
