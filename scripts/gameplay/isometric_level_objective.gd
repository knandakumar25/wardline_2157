class_name IsometricLevelObjective
extends Node2D
## An objective marker in the isometric levels: a destructible demolition Beacon, a DataBlade, an
## Extraction ring or a Fragment (memory shard).

## Raised once when a beacon's integrity reaches zero.
signal neutralized

## "Beacon", "DataBlade", "Extraction" or anything else for a Fragment.
@export var kind: String = "Fragment"
## Beacon integrity when full.
@export var max_health: float = 260.0
## Current beacon integrity.
var current_health: float = 0.0
var _hit_area: Area2D
var _collected := false
var _pulse := 0.0


## Starts at full health; beacons get a layer-four hit area.
func _ready() -> void:
	current_health = max_health
	if kind == "Beacon":
		_hit_area = Area2D.new()
		_hit_area.name = "BeaconHitArea"
		_hit_area.collision_layer = 4
		_hit_area.collision_mask = 0
		var shape := CollisionShape2D.new()
		var circle := CircleShape2D.new()
		circle.radius = 92.0
		shape.shape = circle
		_hit_area.add_child(shape)
		add_child(_hit_area)
	set_process(true)


## Pulses the markers.
func _process(delta: float) -> void:
	_pulse += delta * 2.3
	queue_redraw()


## Damages a beacon; at zero it is collected and [signal neutralized] fires.
func take_damage(amount: float) -> void:
	if kind != "Beacon" or _collected or amount <= 0.0:
		return
	current_health = maxf(0.0, current_health - amount)
	if current_health <= 0.0:
		_collected = true
		if _hit_area != null:
			_hit_area.collision_layer = 0
		neutralized.emit()
	queue_redraw()


## Marks the objective collected so it stops drawing and being hit.
func set_collected() -> void:
	_collected = true
	if _hit_area != null:
		_hit_area.collision_layer = 0
	queue_redraw()


## Draws the marker for [member kind].
func _draw() -> void:
	if _collected:
		return
	match kind:
		"Beacon": _draw_beacon()
		"DataBlade": _draw_data_blade()
		"Extraction": _draw_extraction()
		_: _draw_memory()


## Demolition beacon with health bar.
func _draw_beacon() -> void:
	var violet := Color("#d16be9")
	_draw_ellipse(Vector2(0, 26), Vector2(78, 30), Color("#090c17"))
	draw_arc(Vector2(0, 14), 63.0 + sin(_pulse) * 7.0, 0.0, TAU, 40, violet, 4.0, true)
	draw_colored_polygon(PackedVector2Array([Vector2(-37, 12), Vector2(-24, -39), Vector2(-10, -61), Vector2(11, -61),
		Vector2(26, -38), Vector2(39, 12), Vector2(25, 22), Vector2(-25, 22)]), Color("#4b2d59"))
	draw_line(Vector2(0, -53), Vector2(0, 12), Color("#ff8d98"), 8.0, true)
	draw_circle(Vector2(0, -5), 11.0 + sin(_pulse) * 2.0, Color("#ffaaa4"))
	draw_line(Vector2(-45, 32), Vector2(-45.0 + 90.0 * current_health / max_health, 32), violet, 5.0, true)
	draw_string(ThemeDB.fallback_font, Vector2(-58, 58), "DEMOLITION BEACON", HORIZONTAL_ALIGNMENT_LEFT, -1, 11, Color.WHITE)


## Data-blade pickup.
func _draw_data_blade() -> void:
	_draw_ellipse(Vector2(0, 16), Vector2(45, 17), Color("#0a0c17"))
	var cyan := Color("#9bfff1")
	draw_line(Vector2(-3, 28), Vector2(-3, -52), cyan, 8.0, true)
	draw_line(Vector2(-3, -52), Vector2(19, -31), Color("#51dfd2"), 4.0, true)
	draw_line(Vector2(-20, 25), Vector2(14, 25), Color("#dbb278"), 7.0, true)
	draw_arc(Vector2.ZERO, 48.0 + sin(_pulse) * 4.0, 0.0, TAU, 32, cyan, 2.0, true)
	draw_string(ThemeDB.fallback_font, Vector2(-45, 54), "DATA-BLADE", HORIZONTAL_ALIGNMENT_LEFT, -1, 11, cyan)


## Extraction ring.
func _draw_extraction() -> void:
	var green := Color("#78ffc6")
	draw_arc(Vector2.ZERO, 53.0 + sin(_pulse) * 5.0, 0.0, TAU, 32, green, 4.0, true)
	draw_arc(Vector2.ZERO, 34.0, 0.0, TAU, 24, Color(green, 0.75), 2.0, true)
	draw_line(Vector2(0, -20), Vector2(0, 22), green, 4.0, true)
	draw_string(ThemeDB.fallback_font, Vector2(-46, 68), "EXTRACTION", HORIZONTAL_ALIGNMENT_LEFT, -1, 11, green)


## Memory fragment diamond.
func _draw_memory() -> void:
	var amber := Color("#ffd28b")
	var radius := 17.0 + sin(_pulse) * 3.0
	draw_arc(Vector2.ZERO, radius + 10.0, 0.0, TAU, 20, Color(amber, 0.7), 2.0, true)
	draw_colored_polygon(PackedVector2Array([Vector2(0, -radius), Vector2(radius * 0.65, 0), Vector2(0, radius), Vector2(-radius * 0.65, 0)]), amber)


## Filled 24-point ellipse.
func _draw_ellipse(center: Vector2, radii: Vector2, color: Color) -> void:
	var points := PackedVector2Array()
	for index in 24:
		var angle := index * TAU / 24.0
		points.append(center + Vector2(cos(angle) * radii.x, sin(angle) * radii.y))
	draw_colored_polygon(points, color)
