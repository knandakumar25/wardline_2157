class_name WorldChunkView
extends Node2D
## Main-thread chunk presentation: local terrain, foot-based solid props and fading roofs.
## Port of WorldChunkView.cs.

var _data: WorldGeneration.WorldChunkData
var _roofs: Array[Sprite2D] = []
var _ground := Color()
var _route := Color()
var _world: WorldDefinition = WorldCatalog.definition()


## Applies one immutable worker payload. The owning world budgets chunk creation across frames.
func initialize(data: WorldGeneration.WorldChunkData, world: WorldDefinition) -> void:
	_data = data
	_world = world
	var origin := WorldPoint.new(data.address.x * 128, data.address.y * 128)
	var region := world.region(origin)
	if data.address.z > 0:
		_ground = Color("171d2b")
	else:
		match region.biome:
			"desert": _ground = Color("4f4331")
			"forest": _ground = Color("18392f")
			"highland": _ground = Color("34443b")
			"mountain": _ground = Color("3e4654")
			"wetland": _ground = Color("254c45")
			"coast": _ground = Color("3e585b")
			"solar": _ground = Color("41463d")
			"palace": _ground = Color("273a42")
			"foundry", "rail": _ground = Color("3c3038")
			_: _ground = Color("202d3c")
	_route = Color("465867") if world.urban(WorldPoint.new(origin.x, origin.y, data.address.z)) else Color("657266")
	z_index = -10
	var props := Node2D.new()
	props.y_sort_enabled = true
	props.z_index = 10
	add_child(props)
	for prop: WorldGeneration.WorldProp in data.props:
		var at := ExplorationPlayer.project(prop.x, prop.y)
		var body := StaticBody2D.new()
		body.position = at
		body.collision_layer = 1
		body.collision_mask = 2
		props.add_child(body)
		if prop.solid:
			body.add_child(_box(ExplorationPlayer.project(prop.width, prop.depth)))
		var path := "%smodule_%d.png" % [world.art_folder, prop.kind]
		if ResourceLoader.exists(path):
			var roof := Sprite2D.new()
			roof.texture = load(path)
			body.add_child(roof)
			_roofs.append(roof)
	# Water and outer bounds use the exact same cells drawn below. Routes through water are bridge decks.
	for y in 16:
		for x in 16:
			if data.terrain[y * 16 + x] >= 2:
				var body := StaticBody2D.new()
				body.position = ExplorationPlayer.project(x * 8 + 4, y * 8 + 4)
				body.collision_layer = 1
				body.collision_mask = 2
				body.add_child(_box(ExplorationPlayer.project(8, 8)))
				add_child(body)
	queue_redraw()


## A collision shape holding a rectangle of [param size].
static func _box(size: Vector2) -> CollisionShape2D:
	var shape := CollisionShape2D.new()
	var rect := RectangleShape2D.new()
	rect.size = size
	shape.shape = rect
	return shape


## Draws bounded local cells and path trim; no huge textures or global TileMap coordinates.
func _draw() -> void:
	if _data == null:
		return
	for y in 16:
		for x in 16:
			var cell: int = _data.terrain[y * 16 + x]
			var rect := Rect2(ExplorationPlayer.project(x * 8, y * 8), ExplorationPlayer.project(8, 8))
			var fill := _ground
			match cell:
				1: fill = _route
				2: fill = Color("17384e")
				3: fill = Color("0b1320")
			draw_rect(rect, fill)
			if cell == 1:
				draw_line(rect.position, rect.position + Vector2(rect.size.x, 0), Color(0.4, 0.7, 0.75, 0.2), 1.0)
			elif cell == 0 and WorldGeneration.hash_cell(_data.address.x * 16 + x, _data.address.y * 16 + y, 0) % 3 == 0:
				draw_line(rect.position + Vector2(12, 13), rect.position + Vector2(17, 13), Color(0.5, 0.65, 0.65, 0.12), 1.0)
	# The Rustrail corridor is physical geography shared with the map: sleepers and two continuous
	# rails. Cities without a railway leave rail_y negative, so the corridor is skipped.
	var rail_y := _world.rail_y - _data.address.y * 128 if _world.rail_y >= 0.0 else -INF
	if _data.address.z == 0 and rail_y >= 0.0 and rail_y < 128.0:
		for x in range(0, 128, 4):
			draw_line(ExplorationPlayer.project(x, rail_y - 2), ExplorationPlayer.project(x, rail_y + 2), Color("866d52"), 3.0)
		for offset in [-1.2, 1.2]:
			draw_line(ExplorationPlayer.project(0, rail_y + offset), ExplorationPlayer.project(128, rail_y + offset), Color("b0b8bd"), 2.0)


## Fades occluding upper sprites near the player's feet, keeping the visible collision footprint.
func update_roofs(player: Vector2) -> void:
	for roof in _roofs:
		var relative := player - roof.global_position
		var target := 0.3 if absf(relative.x) < 130.0 and relative.y < 40.0 and relative.y > -170.0 else 1.0
		roof.modulate = Color(1, 1, 1, lerpf(roof.modulate.a, target, 0.18))
