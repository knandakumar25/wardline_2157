class_name WorldDefinition
extends RefCounted
## Everything the open-world systems need to know about one city. Instances are read-only after
## setup and safe to read from worker threads. Content is supplied late (a Callable) so catalogs
## cannot deadlock during static start-up, and is built on first use.

## Spacing and offset of the arterial road grid. Every city shares them, so stations always sit on crossings.
const ARTERIAL_SPACING := 8000
const ARTERIAL_OFFSET := 4000

## Stable short key stored in the save, such as "kyoto".
var id: String = ""
## Versioned world identity written into this city's save record.
var identity: String = ""
## English city name, translated at display time.
var display_name: String = ""
## English map heading, translated at display time.
var map_title: String = ""
## Width and height of the square surface, in metres.
var size: int = 0
## Districts per side of the square district grid.
var region_columns: int = 0
## Width of one district in metres.
var region_size: int = 0
## Districts in north-up, row-major order; each id equals its list index.
var regions: Array = []
## Free transit endpoints on the arterial grid.
var stations: Array = []
## Campaign mission terminals. Only Los Angeles has them.
var entrances: Array = []
## Named map destinations.
var landmarks: Array = []
## Elevator positions (WorldPoint); elevator N serves underground layer N+1.
var elevators: Array = []
## English names of the map layers, surface first.
var layer_names: Array = ["Surface"]
## River centreline from north to south (WorldPoint). Empty means no river.
var river: Array = []
## Half the river's width in metres.
var river_half_width: float = 180.0
## Everything east of this X is sea; negative means no coast.
var coast_start_x: float = -1.0
## Open sea along map edges (WorldModels.SeaEdge), for cities whose coast is not on the east.
var sea_edges: Array = []
## Lakes and reservoirs (WorldModels.LakeFootprint).
var lakes: Array = []
## Y of the east-west rail corridor; negative means no railway.
var rail_y: float = -1.0
## Districts built from dense architecture rather than natural scatter (Dictionary used as a set).
var urban_region_ids: Dictionary = {}
## Chooses the art module for a generated prop: Callable(region:int, urban:bool, hash:int) -> int.
var prop_kind: Callable
## Folder holding this city's module_N.png and landmark_N.png, ending in a slash.
var art_folder: String = ""
## Where travellers arrive and the Skyport terminal stands. It must be on an arterial road.
var skyport: WorldPoint
## Operative whose recruitment opens this city; "" means no operative gate.
var unlock_operative: String = ""
## Campaign mission that must be cleared before this city opens; 0 means no mission gate. A value
## of 12 means the campaign is finished.
var unlock_after_mission: int = 0

var _content_factory: Callable
var _content: WorldModels.CityContent = null
var _clear_factory: Callable
var _clear_areas: Array = []
var _clear_built: bool = false


## Creates a definition. [param content] is Callable() -> CityContent; [param clear_areas] is an
## optional Callable(CityContent) -> Array of WorldPoint.
func _init(content: Callable, clear_areas: Callable = Callable()) -> void:
	_content_factory = content
	_clear_factory = clear_areas


## People, places and activities of this city, built on first use.
func content() -> WorldModels.CityContent:
	if _content == null:
		_content = _content_factory.call()
	return _content


## Points where no solid prop may be generated, so authored places stay reachable.
func clear_areas() -> Array:
	if not _clear_built:
		_clear_built = true
		_clear_areas = _clear_factory.call(content()) if _clear_factory.is_valid() else []
	return _clear_areas


## True when this city has a coast to the east.
func has_coast() -> bool:
	return coast_start_x >= 0.0


## Returns the containing district, clamped so the outer edge still has one.
func region(p: WorldPoint) -> WorldModels.Region:
	var row := clampi(int(p.y / region_size), 0, region_columns - 1)
	var col := clampi(int(p.x / region_size), 0, region_columns - 1)
	return regions[row * region_columns + col]


## Nearest surface transit endpoint, also used for safe extraction after underground missions.
func nearest_station(p: WorldPoint) -> WorldModels.Station:
	var flat := p.with_layer(0)
	var best: WorldModels.Station = null
	var best_distance := INF
	for station: WorldModels.Station in stations:
		var d := station.position.distance(flat)
		if d < best_distance:
			best_distance = d
			best = station
	return best


## Chooses the closest terminal within reach, so adjacent terminals cannot select the wrong mission.
## Returns null when none is in reach.
func nearby_entrance(p: WorldPoint, reach: float = 8.0) -> WorldModels.Entrance:
	var best: WorldModels.Entrance = null
	var best_distance := INF
	for entrance: WorldModels.Entrance in entrances:
		var d := entrance.position.distance(p)
		if d < reach and d < best_distance:
			best_distance = d
			best = entrance
	return best


## Shared main road lattice. Every station lies on it.
func arterial(p: WorldPoint, half_width: float = 8.0) -> bool:
	return _grid_distance(p.x, ARTERIAL_SPACING, ARTERIAL_OFFSET) < half_width \
		or _grid_distance(p.y, ARTERIAL_SPACING, ARTERIAL_OFFSET) < half_width


## Local streets join the arterial network.
func route(p: WorldPoint) -> bool:
	return arterial(p) or _grid_distance(p.x, 128, 32) < 5.0 or _grid_distance(p.y, 128, 32) < 5.0


## Finite surface bounds, plus one 2 km square per underground network.
func in_bounds(p: WorldPoint) -> bool:
	if not is_finite(p.x) or not is_finite(p.y):
		return false
	if p.layer == 0:
		return p.x >= 0.0 and p.y >= 0.0 and p.x < size and p.y < size
	if p.layer < 1 or p.layer > elevators.size():
		return false
	var elevator: WorldPoint = elevators[p.layer - 1]
	return absf(p.x - elevator.x) < 1024.0 and absf(p.y - elevator.y) < 1024.0


## Water is physical except where a route crosses it as a bridge.
func water(p: WorldPoint) -> bool:
	if p.layer != 0 or route(p):
		return false
	if not river.is_empty():
		var river_x: float = river[river.size() - 1].x
		for i in range(1, river.size()):
			if p.y > river[i].y:
				continue
			var t: float = (p.y - river[i - 1].y) / (river[i].y - river[i - 1].y)
			river_x = river[i - 1].x + (river[i].x - river[i - 1].x) * t
			break
		if absf(p.x - river_x) < river_half_width:
			return true
	if has_coast() and p.x > coast_start_x:
		return true
	for edge: WorldModels.SeaEdge in sea_edges:
		var in_sea := false
		match edge.side:
			WorldModels.SeaSide.NORTH: in_sea = p.y < edge.depth
			WorldModels.SeaSide.SOUTH: in_sea = p.y > size - edge.depth
			WorldModels.SeaSide.WEST: in_sea = p.x < edge.depth
			_: in_sea = p.x > size - edge.depth
		if in_sea:
			return true
	var region_id := region(p).id
	for lake: WorldModels.LakeFootprint in lakes:
		if lake.region_id == region_id and pow((p.x - lake.center_x) / lake.radius_x, 2.0) + pow((p.y - lake.center_y) / lake.radius_y, 2.0) < 1.0:
			return true
	return false


## Dense architecture families, distinct from natural terrain scatter.
func urban(p: WorldPoint) -> bool:
	return p.layer > 0 or urban_region_ids.has(region(p).id)


## Distance to a periodic line, continuous across chunk seams.
static func _grid_distance(value: float, spacing: float, offset: float) -> float:
	var r := fposmod(value - offset, spacing)
	return minf(r, spacing - r)
