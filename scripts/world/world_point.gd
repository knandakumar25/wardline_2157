class_name WorldPoint
extends RefCounted
## Stable metre coordinates (double precision X/Y plus a layer: 0 surface, 1+ underground). Treat
## instances as immutable: the [method with_*] helpers return copies. Only chunk-relative values are
## converted to engine floats. The JSON layout is {"X":..,"Y":..,"Layer":..}, matching the saves the
## C# record wrote.

## East-west metres from the map's west edge.
var x: float = 0.0
## North-south metres from the map's north edge.
var y: float = 0.0
## Map layer: 0 is the surface.
var layer: int = 0


## Creates a point.
func _init(p_x: float = 0.0, p_y: float = 0.0, p_layer: int = 0) -> void:
	x = p_x
	y = p_y
	layer = p_layer


## Containing 128-metre chunk (x, y, layer), using floor so negative expansion also works.
func chunk() -> Vector3i:
	return Vector3i(int(floorf(x / 128.0)), int(floorf(y / 128.0)), layer)


## Euclidean distance on one layer; different layers are never adjacent interactables.
func distance(other: WorldPoint) -> float:
	if layer != other.layer:
		return INF
	return sqrt((x - other.x) * (x - other.x) + (y - other.y) * (y - other.y))


## A copy with a different X.
func with_x(value: float) -> WorldPoint:
	return WorldPoint.new(value, y, layer)


## A copy with a different layer.
func with_layer(value: int) -> WorldPoint:
	return WorldPoint.new(x, y, value)


## Value equality on all three fields (the C# record's equality).
func equals(other: WorldPoint) -> bool:
	return other != null and x == other.x and y == other.y and layer == other.layer


## Equality that also treats two nulls as equal; for optional points such as a waypoint.
static func same(a: WorldPoint, b: WorldPoint) -> bool:
	if a == null or b == null:
		return a == b
	return a.equals(b)


## The save-file form of this point.
func to_dict() -> Dictionary:
	return {"X": x, "Y": y, "Layer": layer}


## Reads a point from its save-file form; null when the data is not a point.
static func from_dict(data: Variant) -> WorldPoint:
	if not data is Dictionary or not data.has("X") or not data.has("Y"):
		return null
	return WorldPoint.new(float(data["X"]), float(data["Y"]), int(data.get("Layer", 0)))
