class_name AegisCivilian
extends Node2D
## Invulnerable, non-blocking crossing presentation: no collision, escort logic or timed rescue.


## Walks the fixed safe road at a frame-independent speed and waits inside the open border.
func _physics_process(delta: float) -> void:
	position = Vector2(minf(position.x + 78.0 * delta, 27300.0), 600.0)
