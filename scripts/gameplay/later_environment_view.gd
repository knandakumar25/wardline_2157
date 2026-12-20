class_name LaterEnvironmentView
extends Control
## Aspect-preserving decorative scenery on its own canvas layer. The camera adds modest parallax;
## plates never create or imply collision.

## Reviewed environment family for this mission.
var family: String = "cyber_grave"
## Mission camera sample used to shift architecture independently of the base.
var camera_x: float = 0.0
var _seconds := 0.0


## Animates independent emissive layers without allocating nodes or touching physics.
func _process(delta: float) -> void:
	_seconds += delta
	queue_redraw()


## Scales uniformly to cover wide and tall displays, keeping the central landmark readable.
func _draw() -> void:
	var fit := maxf(size.x / 1920.0, size.y / 1080.0) * 1.1
	var margin := (size - Vector2(1920, 1080) * fit) / 2.0
	margin.x -= sin(camera_x / 28000.0 * PI) * 55.0
	draw_set_transform(margin, 0.0, Vector2.ONE * fit)
	CampaignArtwork.draw_environment(self, family, _seconds)
