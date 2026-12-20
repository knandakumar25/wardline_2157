class_name WorldMap
extends Control
## Vector map drawn from the playable geography. The local minimap and the full-screen map share
## one projection and marker source. Port of WorldMap.cs.
##
## [member world] is the open-world scene (the NeoKyotoWorld node). It must provide: definition
## (WorldDefinition), position_metres (WorldPoint), progress (int), state (WorldSave) and
## set_waypoint(WorldPoint).

var world: Node
var mini: bool = false
var layer: int = 0
var zoom: float = 1.0
var center := WorldPoint.new(64000, 64000)
var _drag: bool = false


## The city being drawn.
func _city() -> WorldDefinition:
	return world.definition if world != null else WorldCatalog.definition()


## Middle of the current city's surface.
func _middle() -> WorldPoint:
	return WorldPoint.new(_city().size / 2.0, _city().size / 2.0)


## Metres per map pixel; underground layers initially frame their finite two-kilometre network.
func _map_scale() -> float:
	if mini:
		return 0.25
	return minf(size.x, size.y) / (float(_city().size) if layer == 0 else 2400.0) * zoom


## The elevator point of an underground layer, on that layer.
func _elevator_point(for_layer: int) -> WorldPoint:
	return _city().elevators[for_layer - 1].with_layer(for_layer)


## Centres on a marker without changing player state.
func focus_point(p: WorldPoint) -> void:
	var changed := layer != p.layer
	layer = p.layer
	if changed:
		zoom = 1.0
	# At regional zoom keep all geography framed; closer views follow the selected destination.
	center = (_middle() if layer == 0 else _elevator_point(layer)) if zoom <= 1.0 else p
	queue_redraw()


## Clamps zoom to keep marker rendering bounded and map controls predictable.
func change_zoom(factor: float) -> void:
	zoom = clampf(zoom * factor, 0.75, 128.0)
	queue_redraw()


## Switches the visible layer without moving the player or granting mission access.
func select_layer(new_layer: int) -> void:
	layer = new_layer
	zoom = 1.0
	center = _middle() if new_layer == 0 else _elevator_point(new_layer)
	queue_redraw()


## Frames the whole surface of the current city after arriving there.
func reset_view() -> void:
	layer = 0
	zoom = 1.0
	center = _middle()
	queue_redraw()


## Transforms logical metres to control-local map pixels.
func _map_point(p: WorldPoint) -> Vector2:
	var scale := _map_scale()
	return size / 2.0 + Vector2((p.x - center.x) * scale, (p.y - center.y) * scale)


## Converts a pointer or crosshair position back into logical world coordinates.
func _logical(p: Vector2) -> WorldPoint:
	var scale := _map_scale()
	return WorldPoint.new(center.x + (p.x - size.x / 2.0) / scale, center.y + (p.y - size.y / 2.0) / scale, layer)


## Redraws the minimap as the player moves; map panning uses mapped movement actions.
func _process(delta: float) -> void:
	if world == null or not is_visible_in_tree():
		return
	if mini:
		center = world.position_metres
		layer = center.layer
	else:
		var direction := Input.get_vector("world_left", "world_right", "world_up", "world_down")
		var scale := _map_scale()
		center = WorldPoint.new(center.x + direction.x * delta * 400.0 / scale, center.y + direction.y * delta * 400.0 / scale, center.layer)
	queue_redraw()


## Draws region fills, roads, rail, river, destinations, clustered stations, mission locks and the waypoint.
func _draw() -> void:
	if world == null:
		return
	var city := _city()
	var scale := _map_scale()
	var water := Color("24657c")
	var grid := Color("3d5262")
	draw_rect(Rect2(Vector2.ZERO, size), Color("0b1523"))
	clip_contents = true
	if layer == 0:
		for region: WorldModels.Region in city.regions:
			var origin := WorldPoint.new(region.id % city.region_columns * city.region_size, region.id / city.region_columns * city.region_size)
			var rect := Rect2(_map_point(origin), Vector2.ONE * (city.region_size * scale))
			var color := Color("213349")
			if region.biome in ["highland", "forest", "solar", "wetland"]:
				color = Color("1c403b")
			elif region.biome == "mountain":
				color = Color("354151")
			draw_rect(rect, color)
			draw_rect(rect, Color("53717b"), false, 1.0)
		for i in city.size / WorldDefinition.ARTERIAL_SPACING:
			var at: float = WorldDefinition.ARTERIAL_OFFSET + i * WorldDefinition.ARTERIAL_SPACING
			draw_line(_map_point(WorldPoint.new(at, 0)), _map_point(WorldPoint.new(at, city.size)), Color("426678"), 2.0 if mini else 1.0)
			draw_line(_map_point(WorldPoint.new(0, at)), _map_point(WorldPoint.new(city.size, at)), Color("426678"), 2.0 if mini else 1.0)
		for i in range(1, city.river.size()):
			draw_line(_map_point(city.river[i - 1]), _map_point(city.river[i]), water, maxf(2.0, city.river_half_width * 2.0 * scale))
		# Reservoir and coast footprints match WorldCatalog.water; arterial bridge decks stay visible above them.
		if not mini:
			for lake: WorldModels.LakeFootprint in city.lakes:
				_draw_ellipse(_map_point(WorldPoint.new(lake.center_x, lake.center_y)), Vector2(lake.radius_x * scale, lake.radius_y * scale), water)
		for edge: WorldModels.SeaEdge in city.sea_edges:
			var depth: float = edge.depth * scale
			var full: float = city.size * scale
			var start := WorldPoint.new(0, 0)
			if edge.side == WorldModels.SeaSide.SOUTH:
				start = WorldPoint.new(0, city.size - edge.depth)
			elif edge.side == WorldModels.SeaSide.EAST:
				start = WorldPoint.new(city.size - edge.depth, 0)
			var horizontal := edge.side == WorldModels.SeaSide.NORTH or edge.side == WorldModels.SeaSide.SOUTH
			draw_rect(Rect2(_map_point(start), Vector2(full, depth) if horizontal else Vector2(depth, full)), water)
		if city.has_coast():
			draw_rect(Rect2(_map_point(WorldPoint.new(city.coast_start_x, 0)), Vector2((city.size - city.coast_start_x) * scale, city.size * scale)), water)
		if mini or zoom >= 16.0:
			var span_x := size.x / scale / 2.0
			var span_y := size.y / scale / 2.0
			var start_x := int(floorf((center.x - span_x - 32.0) / 128.0))
			var end_x := int(ceilf((center.x + span_x - 32.0) / 128.0))
			var start_y := int(floorf((center.y - span_y - 32.0) / 128.0))
			var end_y := int(ceilf((center.y + span_y - 32.0) / 128.0))
			for x in range(start_x, end_x + 1):
				draw_line(_map_point(WorldPoint.new(x * 128 + 32, center.y - span_y)), _map_point(WorldPoint.new(x * 128 + 32, center.y + span_y)), grid, 1.0)
			for y in range(start_y, end_y + 1):
				draw_line(_map_point(WorldPoint.new(center.x - span_x, y * 128 + 32)), _map_point(WorldPoint.new(center.x + span_x, y * 128 + 32)), grid, 1.0)
		# A parallel rail corridor stays identifiable without an enormous texture.
		if city.rail_y >= 0.0:
			draw_line(_map_point(WorldPoint.new(4000, city.rail_y)), _map_point(WorldPoint.new(city.size - 4000, city.rail_y)), Color("b99060"), 2.0)
		# Names go last and step inside any sea strip, so coastal water cannot hide them.
		if not mini:
			for region: WorldModels.Region in city.regions:
				var west: float = region.id % city.region_columns * city.region_size
				var north: float = region.id / city.region_columns * city.region_size
				for edge: WorldModels.SeaEdge in city.sea_edges:
					if edge.side == WorldModels.SeaSide.WEST and west == 0.0:
						west = edge.depth
					if edge.side == WorldModels.SeaSide.NORTH and north == 0.0:
						north = edge.depth
				var label_at := _map_point(WorldPoint.new(west, north))
				if city.region_size * scale > 100.0:
					draw_string(ThemeDB.fallback_font, label_at + Vector2(8, 24), WorldText.get_text(region.name), HORIZONTAL_ALIGNMENT_LEFT, -1, 14, Color("c8e6eb"))
	else:
		var elevator := _elevator_point(layer)
		var line := Color("466275")
		draw_rect(Rect2(_map_point(WorldPoint.new(elevator.x - 1024, elevator.y - 1024, layer)), Vector2.ONE * (2048.0 * scale)), Color("253349"))
		for i in range(-8, 9):
			var d := i * 128.0
			draw_line(_map_point(WorldPoint.new(elevator.x + d, elevator.y - 1024, layer)), _map_point(WorldPoint.new(elevator.x + d, elevator.y + 1024, layer)), line, 1.0)
			draw_line(_map_point(WorldPoint.new(elevator.x - 1024, elevator.y + d, layer)), _map_point(WorldPoint.new(elevator.x + 1024, elevator.y + d, layer)), line, 1.0)
		draw_circle(_map_point(elevator), 6.0, Color("8edc9b"))
	if layer == 0:
		if not mini and zoom < 2.0:
			var per_region := (city.region_size / WorldDefinition.ARTERIAL_SPACING) * (city.region_size / WorldDefinition.ARTERIAL_SPACING)
			for region: WorldModels.Region in city.regions:
				var cluster := WorldPoint.new(region.id % city.region_columns * city.region_size + city.region_size / 2.0, region.id / city.region_columns * city.region_size + city.region_size / 2.0)
				draw_circle(_map_point(cluster), 9.0, Color("287b87"))
				draw_string(ThemeDB.fallback_font, _map_point(cluster) + Vector2(-7, 5), str(per_region), HORIZONTAL_ALIGNMENT_LEFT, -1, 12)
		else:
			for station: WorldModels.Station in city.stations:
				_marker(station.position, Color("58dfe5"), 4.0)
		for landmark: WorldModels.Landmark in city.landmarks:
			_marker(landmark.position, Color("e9be78"), 3.0)
			if not mini and zoom >= 8.0:
				draw_string(ThemeDB.fallback_font, _map_point(landmark.position) + Vector2(8, -8), WorldText.get_text(landmark.name), HORIZONTAL_ALIGNMENT_LEFT, -1, 13)
	_marker(city.skyport, Color("9ad0ff"), 5.0)
	for entrance: WorldModels.Entrance in city.entrances:
		if entrance.position.layer != layer:
			continue
		var color := Color("f3b672") if entrance.mission <= world.progress else Color("6b7482")
		_marker(entrance.position, color, 6.0)
		if not mini and zoom >= 4.0:
			draw_string(ThemeDB.fallback_font, _map_point(entrance.position) + Vector2(8, 18), str(entrance.mission), HORIZONTAL_ALIGNMENT_LEFT, -1, 14, color)
	var waypoint: WorldPoint = world.state.waypoint
	if waypoint != null and waypoint.layer == layer:
		var p := _map_point(waypoint)
		draw_line(p - Vector2(7, 0), p + Vector2(7, 0), Color.GOLD, 2.0)
		draw_line(p - Vector2(0, 7), p + Vector2(0, 7), Color.GOLD, 2.0)
	if world.position_metres.layer == layer:
		_marker(world.position_metres, Color.WHITE, 5.0)
	if not mini:
		draw_line(size / 2.0 - Vector2(10, 0), size / 2.0 + Vector2(10, 0), Color.WHITE)
		draw_line(size / 2.0 - Vector2(0, 10), size / 2.0 + Vector2(0, 10), Color.WHITE)
	draw_rect(Rect2(Vector2.ONE, size - Vector2.ONE * 2.0), Color("458995"), false, 2.0)


## Draws a marker only when it is on screen, so offscreen markers enqueue no draw commands.
func _marker(p: WorldPoint, color: Color, radius: float) -> void:
	var at := _map_point(p)
	if Rect2(Vector2.ZERO, size).has_point(at):
		draw_circle(at, radius, color)


## Builds a small vector ellipse for the reservoir without a map-sized texture.
func _draw_ellipse(ellipse_center: Vector2, radius: Vector2, color: Color) -> void:
	var points := PackedVector2Array()
	for i in 48:
		var angle := i * TAU / 48.0
		points.append(ellipse_center + Vector2(cos(angle) * radius.x, sin(angle) * radius.y))
	draw_colored_polygon(points, color)


## Mouse wheel zoom, drag pan and one left-click waypoint use the same inverse projection.
func _gui_input(input: InputEvent) -> void:
	if mini:
		return
	if input is InputEventMouseButton:
		var mouse := input as InputEventMouseButton
		if mouse.button_index == MOUSE_BUTTON_WHEEL_UP and mouse.pressed:
			change_zoom(1.3)
		if mouse.button_index == MOUSE_BUTTON_WHEEL_DOWN and mouse.pressed:
			change_zoom(1.0 / 1.3)
		if mouse.button_index == MOUSE_BUTTON_RIGHT:
			_drag = mouse.pressed
		if mouse.button_index == MOUSE_BUTTON_LEFT and mouse.pressed:
			world.set_waypoint(_logical(mouse.position))
		accept_event()
	if input is InputEventMouseMotion and _drag:
		var move := input as InputEventMouseMotion
		var scale := _map_scale()
		center = WorldPoint.new(center.x - move.relative.x / scale, center.y - move.relative.y / scale, center.layer)
		accept_event()


## Sets the crosshair destination for keyboard and controller navigation.
func set_crosshair_waypoint() -> void:
	world.set_waypoint(_logical(size / 2.0))
