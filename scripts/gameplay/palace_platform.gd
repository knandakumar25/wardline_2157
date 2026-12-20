class_name PalacePlatform
extends StaticBody2D
## A rectangular static platform that draws itself procedurally, so Level 1 needs no tilemap or art
## import. The node's position is the rectangle's top-left corner; collision is on physics layer 1
## (the layer the operative collides with) and the node never moves.
##
## Port note: decoration positions come from a sine hash. C# computed it in 32-bit floats and
## GDScript uses 64-bit, so individual bricks, blades and petals may land differently from the C#
## version (the look is the same; it has not been compared pixel by pixel).

## Visual and collision styles available to the palace geometry.
enum Surface {
	STONE, ## Mossy stone garden masonry used for ground, terraces and cliff faces.
	ROOF, ## Curved ceramic roof tiles used on the rooftop run.
	WOOD, ## Lacquered timber walkway; normally one-way so the operative can jump up through it.
	WALL, ## Tall carved stone wall the operative can wall-slide and wall-jump against.
	GATE, ## Magenta purge-field barrier that seals the dojo core until the beacon is destroyed.
	CONCRETE, ## Poured concrete with rebar seams and a hazard-striped lip, for the city levels.
	STEEL, ## Riveted steel grating for catwalks and gantries; normally one-way.
}

## Width and height in world pixels.
var size: Vector2 = Vector2(200, 40)
## Selects the drawn material and how the surface is textured.
var surface: Surface = Surface.STONE
## When true the platform only blocks from above, letting the player jump up through it.
var one_way: bool = false
## True once [method open] has removed a gate's collision.
var is_open: bool = false
var _shape: CollisionShape2D
var _time := 0.0
var _gate_fade: Tween


## Creates the collision rectangle that matches the drawn rectangle.
func _ready() -> void:
	collision_layer = 1
	collision_mask = 0
	_shape = CollisionShape2D.new()
	var rect := RectangleShape2D.new()
	rect.size = size
	_shape.shape = rect
	_shape.position = size * 0.5
	_shape.one_way_collision = one_way
	_shape.disabled = is_open # a gate opened before entering the tree stays open
	# A generous margin keeps one-way walkways from snagging the player's feet on landing.
	_shape.one_way_collision_margin = 10.0
	add_child(_shape)


## Only gates animate, so every other surface stays cheap and static.
func _process(delta: float) -> void:
	if surface != Surface.GATE or is_open:
		return
	_time += delta
	queue_redraw()


## Removes the gate's collision and fades it out. Safe to call repeatedly and outside the tree
## (unit tests), where the fade is skipped and the gate simply disappears.
func open() -> void:
	if is_open:
		return
	is_open = true
	if _shape != null: # the collision shape exists only once the platform has entered the tree
		_shape.set_deferred("disabled", true)
	if is_inside_tree():
		_gate_fade = create_tween()
		_gate_fade.tween_property(self, "modulate:a", 0.0, 0.6)
	else:
		visible = false


## Rearms a previously opened arena gate for a fresh boss attempt; cancels any unfinished fade.
func close() -> void:
	if _gate_fade != null:
		_gate_fade.kill()
	is_open = false
	visible = true
	modulate = Color(modulate, 1.0)
	if _shape != null:
		_shape.set_deferred("disabled", false)


## Draws the platform in its material style.
func _draw() -> void:
	draw_surface(self, size, surface, one_way, _time)


## Shared painter used by static and moving platforms. [param canvas] is the item whose draw
## callback is running, [param area] the rectangle size (origin top-left), [param style] the
## material, [param is_one_way] adds a thin lip showing the platform can be jumped through, and
## [param time] (seconds) animates gate energy only.
static func draw_surface(canvas: CanvasItem, area: Vector2, style: Surface, is_one_way: bool, time: float) -> void:
	match style:
		Surface.ROOF: _draw_roof(canvas, area)
		Surface.WOOD: _draw_wood(canvas, area)
		Surface.WALL: _draw_wall(canvas, area)
		Surface.GATE: _draw_gate(canvas, area, time)
		Surface.CONCRETE: _draw_concrete(canvas, area)
		Surface.STEEL: _draw_steel(canvas, area)
		_: _draw_stone(canvas, area)
	if is_one_way and style != Surface.WOOD and style != Surface.STEEL:
		canvas.draw_line(Vector2(0, 2), Vector2(area.x, 2), Color("#f5d9a3"), 3.0)


## Deterministic 0..1 value for a pixel coordinate so decoration never flickers.
static func _hash(x: float, y: float) -> float:
	var v := sin(x * 12.9898 + y * 78.233) * 43758.5453
	return v - floorf(v)


## Mossy masonry: vertical shading, brick joints, a grass cap and fallen blossom petals.
static func _draw_stone(c: CanvasItem, s: Vector2) -> void:
	c.draw_rect(Rect2(Vector2.ZERO, s), Color("#2a2e3c"))
	# Darken toward the bottom so tall ground masses sink into the background.
	c.draw_rect(Rect2(0, s.y * 0.45, s.x, s.y * 0.55), Color(0, 0, 0.04, 0.28))
	var joint := Color("#1a1d29")
	var brick_h := 34.0
	var brick_w := 78.0
	var row := 0
	var y := 18.0
	while y < s.y:
		c.draw_line(Vector2(0, y), Vector2(s.x, y), joint, 2.0)
		var x := (row % 2) * brick_w * 0.5
		while x < s.x:
			c.draw_line(Vector2(x, y), Vector2(x, minf(y + brick_h, s.y)), joint, 2.0)
			x += brick_w
		y += brick_h
		row += 1
	# Lit patches: a few lighter bricks give the surface hand-laid variation.
	y = 18.0
	var r := 0.0
	while y < s.y:
		var bx := fposmod(r, 2.0) * brick_w * 0.5
		while bx < s.x:
			if _hash(bx, y) > 0.8:
				c.draw_rect(Rect2(bx + 2, y + 2, brick_w - 3, brick_h - 3), Color(0.62, 0.68, 0.86, 0.09))
			bx += brick_w
		y += brick_h
		r += 1.0
	var cap_h := minf(16.0, s.y)
	c.draw_rect(Rect2(0, 0, s.x, cap_h), Color("#35523f"))
	c.draw_rect(Rect2(0, 0, s.x, 4.0), Color("#6da36b"))
	var gx := 6.0
	while gx < s.x:
		var h := 5.0 + _hash(gx, 1.0) * 9.0
		c.draw_line(Vector2(gx, 2), Vector2(gx + (_hash(gx, 2.0) - 0.5) * 8.0, -h), Color("#6da36b"), 2.0)
		gx += 22.0
	var px := 14.0
	while px < s.x:
		if _hash(px, 7.0) > 0.35:
			c.draw_circle(Vector2(px + _hash(px, 3.0) * 20.0, 2.0 + _hash(px, 4.0) * 8.0), 2.6, Color("#f2a7c3"))
		px += 46.0
	c.draw_line(Vector2(0, 1), Vector2(s.x, 1), Color(Color("#a8eae6"), 0.55), 1.5)


## Overlapping curved tile rows under a gold ridge capping the top edge.
static func _draw_roof(c: CanvasItem, s: Vector2) -> void:
	c.draw_rect(Rect2(Vector2.ZERO, s), Color("#4b2a36"))
	var tile := Color("#6c3a45")
	var tile_light := Color("#8e5560")
	var shade := Color("#2e1822")
	var tile_w := 40.0
	var tile_h := 20.0
	var row := 0
	var y := 10.0
	while y < s.y:
		var x := (row % 2) * tile_w * 0.5 - tile_w * 0.5
		while x < s.x:
			var center := Vector2(x + tile_w * 0.5, y)
			c.draw_arc(center, tile_w * 0.5 - 1.0, 0.0, PI, 12, tile if row % 2 == 0 else tile_light, 6.0, true)
			c.draw_arc(center, tile_w * 0.5 - 1.0, 0.0, PI, 12, shade, 1.5, true)
			x += tile_w
		y += tile_h
		row += 1
	c.draw_rect(Rect2(0, 0, s.x, 8.0), Color("#cf9f58"))
	c.draw_rect(Rect2(0, 0, s.x, 3.0), Color("#f2d79b"))
	# Gable end caps keep the rectangular collision readable as a roof edge.
	c.draw_rect(Rect2(0, 0, 8.0, s.y), Color("#2e1822"))
	c.draw_rect(Rect2(s.x - 8.0, 0, 8.0, s.y), Color("#2e1822"))


## Lacquered timber planks with a red rail and warm lantern-lit highlights.
static func _draw_wood(c: CanvasItem, s: Vector2) -> void:
	c.draw_rect(Rect2(Vector2.ZERO, s), Color("#5d352f"))
	var x := 0.0
	while x < s.x:
		c.draw_line(Vector2(x, 0), Vector2(x, s.y), Color("#33191b"), 2.0)
		x += 46.0
	c.draw_rect(Rect2(0, 0, s.x, 8.0), Color("#a8433f"))
	c.draw_rect(Rect2(0, 0, s.x, 3.0), Color("#ec9378"))
	c.draw_line(Vector2(0, s.y - 1), Vector2(s.x, s.y - 1), Color("#241012"), 3.0)
	x = 20.0
	while x < s.x:
		c.draw_rect(Rect2(x - 2, 10, 4, s.y - 12), Color(Color("#eebd77"), 0.35))
		x += 92.0


## Carved wall faces with vertical seams and glowing glyph inlays that suggest climbable stonework.
static func _draw_wall(c: CanvasItem, s: Vector2) -> void:
	c.draw_rect(Rect2(Vector2.ZERO, s), Color("#303445"))
	c.draw_rect(Rect2(0, 0, 6.0, s.y), Color("#161a26"))
	c.draw_rect(Rect2(s.x - 6.0, 0, 6.0, s.y), Color("#161a26"))
	var y := 30.0
	while y < s.y:
		c.draw_line(Vector2(0, y), Vector2(s.x, y), Color("#1a1d29"), 2.0)
		if _hash(1.0, y) > 0.55:
			c.draw_rect(Rect2(s.x * 0.5 - 4.0, y + 12.0, 8.0, 24.0), Color(Color("#77efff"), 0.3))
		y += 56.0
	c.draw_line(Vector2(s.x * 0.5, 0), Vector2(s.x * 0.5, s.y), Color("#1a1d29"), 2.0)
	c.draw_line(Vector2(1, 0), Vector2(1, s.y), Color(Color("#a8eae6"), 0.4), 2.0)
	c.draw_line(Vector2(s.x - 1.0, 0), Vector2(s.x - 1.0, s.y), Color(Color("#a8eae6"), 0.4), 2.0)


## Poured concrete: panel seams, stains, a hazard-striped lip and a cyan edge light.
static func _draw_concrete(c: CanvasItem, s: Vector2) -> void:
	c.draw_rect(Rect2(Vector2.ZERO, s), Color("#3a3d47"))
	c.draw_rect(Rect2(0, s.y * 0.5, s.x, s.y * 0.5), Color(0, 0, 0.04, 0.3))
	var seam := Color("#23252d")
	var x := 0.0
	while x < s.x:
		c.draw_line(Vector2(x, 0), Vector2(x, s.y), seam, 3.0)
		x += 140.0
	var y := 70.0
	while y < s.y:
		c.draw_line(Vector2(0, y), Vector2(s.x, y), seam, 2.0)
		y += 110.0
	x = 24.0
	while x < s.x:
		y = 30.0
		while y < s.y:
			if _hash(x, y) > 0.55:
				c.draw_rect(Rect2(x, y, 38.0 + _hash(y, x) * 40.0, 5.0), Color(Color("#1d1f26"), 0.5))
			y += 110.0
		x += 140.0
	c.draw_rect(Rect2(0, 0, s.x, 14.0), Color("#555a66"))
	x = 0.0
	while x < s.x:
		c.draw_colored_polygon(PackedVector2Array([Vector2(x, 0), Vector2(x + 28.0, 0), Vector2(x + 14.0, 14.0), Vector2(x - 14.0, 14.0)]), Color(Color("#d9b53c"), 0.85))
		x += 56.0
	c.draw_line(Vector2(0, 1), Vector2(s.x, 1), Color(Color("#a8eae6"), 0.5), 1.5)


## Steel grating: dark mesh under a bright rail, with rivets and a faint cyan underglow.
static func _draw_steel(c: CanvasItem, s: Vector2) -> void:
	c.draw_rect(Rect2(Vector2.ZERO, s), Color("#2a3038"))
	var x := 0.0
	while x < s.x:
		c.draw_line(Vector2(x, 6), Vector2(x, s.y), Color("#161a20"), 2.0)
		x += 14.0
	c.draw_rect(Rect2(0, 0, s.x, 6.0), Color("#8a97a3"))
	c.draw_rect(Rect2(0, 0, s.x, 2.0), Color("#d6e1ea"))
	x = 10.0
	while x < s.x:
		c.draw_circle(Vector2(x, 3.0), 1.6, Color("#3b4550"))
		x += 60.0
	c.draw_rect(Rect2(0, s.y - 2.0, s.x, 2.0), Color(Color("#6ff3ff"), 0.35))


## Humming magenta energy curtain so players read the barrier as an objective-locked door.
static func _draw_gate(c: CanvasItem, s: Vector2, time: float) -> void:
	c.draw_rect(Rect2(Vector2.ZERO, s), Color(0.72, 0.15, 0.5, 0.22))
	c.draw_rect(Rect2(0, 0, 6.0, s.y), Color("#b5659c"))
	c.draw_rect(Rect2(s.x - 6.0, 0, 6.0, s.y), Color("#b5659c"))
	var y := 0.0
	while y < s.y:
		var wobble := sin(time * 4.0 + y * 0.08) * s.x * 0.22
		c.draw_line(Vector2(s.x * 0.5 - 10.0 + wobble, y), Vector2(s.x * 0.5 + 10.0 - wobble, y + 13.0), Color(Color("#f2adc7"), 0.85), 2.5)
		y += 26.0
