class_name WorldGeneration
extends RefCounted
## Pure stable generator; shared geographic sampling prevents road/water discontinuities at chunk
## seams. Chunk addresses are [Vector3i] (x, y, layer). Safe to run on a worker thread once the
## city's lazy content has been built (see [method WorldStream.request]).

const MASK32 := 0xFFFFFFFF


## An immutable generated footprint in local metres. [member kind] identifies the original modular asset.
class WorldProp:
	var x: float
	var y: float
	var width: float
	var depth: float
	var kind: int
	var solid: bool

	## Creates a prop.
	func _init(p_x: float, p_y: float, p_width: float, p_depth: float, p_kind: int, p_solid: bool) -> void:
		x = p_x
		y = p_y
		width = p_width
		depth = p_depth
		kind = p_kind
		solid = p_solid


## Thread-safe chunk payload; terrain cells cover exactly 128 m with eight-metre cells.
class WorldChunkData:
	## Chunk address (x, y, layer).
	var address: Vector3i
	## 256 terrain cells: 0 ground, 1 route, 2 water, 3 out of bounds.
	var terrain: PackedByteArray
	## Array of [WorldGeneration.WorldProp].
	var props: Array

	## Creates a chunk payload.
	func _init(p_address: Vector3i, p_terrain: PackedByteArray, p_props: Array) -> void:
		address = p_address
		terrain = p_terrain
		props = p_props


## Small fixed integer hash that avoids runtime-dependent random numbers and string hashing. It
## reproduces the C# unsigned 32-bit wrap-around by masking after each multiply.
static func hash_cell(x: int, y: int, layer: int) -> int:
	var n := ((x & MASK32) * 374761393 + (y & MASK32) * 668265263 + (layer & MASK32) * 2246822519 + 0x4e4b7631) & MASK32
	n = ((n ^ (n >> 13)) * 1274126177) & MASK32
	return n ^ (n >> 16)


## Builds data only for the given city (Los Angeles when null), safe on a worker thread. Protected
## endpoints and trails cannot receive solid props.
static func generate(address: Vector3i, world: WorldDefinition = null) -> WorldChunkData:
	if world == null:
		world = WorldCatalog.definition()
	var terrain := PackedByteArray()
	terrain.resize(256)
	var props: Array = []
	for y in 16:
		for x in 16:
			var p := WorldPoint.new(address.x * 128 + x * 8 + 4, address.y * 128 + y * 8 + 4, address.z)
			var cell := 3
			if world.in_bounds(p):
				cell = 2 if world.water(p) else 1 if world.route(p) else 0
			terrain[y * 16 + x] = cell
	var clear_areas := world.clear_areas()
	for y in 4:
		for x in 4:
			var h := hash_cell(address.x * 4 + x, address.y * 4 + y, address.z)
			var px := x * 32 + 9 + (h % 5)
			var py := y * 32 + 9 + ((h >> 4) % 5)
			var p := WorldPoint.new(address.x * 128 + px, address.y * 128 + py, address.z)
			var urban := world.urban(p)
			var w := 12.0 if urban else 5.0
			var d := 10.0 if urban else 4.0
			if not world.in_bounds(p) or world.water(p) or world.route(p) or world.arterial(p, 20.0):
				continue
			if _near_any(world.entrances, p, 48.0, true) or _near_any(world.landmarks, p, 24.0, true) or _near_elevator(world, p):
				continue
			# Authored places in newer cities stay open; Los Angeles has none listed, so its chunks are unchanged.
			if _near_any(clear_areas, p, 32.0, false):
				continue
			var region := world.region(p).id
			var kind := 3 if address.z > 0 else int(world.prop_kind.call(region, urban, h))
			props.append(WorldProp.new(px, py, w, d, kind, true))
	return WorldChunkData.new(address, terrain, props)


## True when any item (with a [code]position[/code] when [param has_position], otherwise a point) is
## closer than [param limit] metres.
static func _near_any(items: Array, p: WorldPoint, limit: float, has_position: bool) -> bool:
	for item in items:
		var at: WorldPoint = item.position if has_position else item
		if at.distance(p) < limit:
			return true
	return false


## True when an elevator (compared on the surface layer) is closer than 32 m.
static func _near_elevator(world: WorldDefinition, p: WorldPoint) -> bool:
	var flat := p.with_layer(0)
	for elevator: WorldPoint in world.elevators:
		if elevator.distance(flat) < 32.0:
			return true
	return false
