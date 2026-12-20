class_name WorldCatalog
extends RefCounted
## The Los Angeles world: version-one authored geography, exposed as [method definition]. IDs and
## seed math remain stable. The static helpers forward to that definition, so code and tests that
## only ever concern Los Angeles keep working unchanged.

const SIZE := 128000
const REGION_SIZE := 32000
const CHUNK_SIZE := 128
const IDENTITY := "neo-los-angeles-v1"
## Earlier name of this same Los Angeles world, still present in existing saves. It does not mean the Kyoto city.
const LEGACY_IDENTITY := "neo-kyoto-v1"
const SCENE := "res://scenes/world/neo_kyoto.tscn"

static var _regions: Array = []
static var _stations: Array = []
static var _entrances: Array = []
static var _landmarks: Array = []
static var _elevators: Array = []
static var _river: Array = []
static var _definition: WorldDefinition = null


## The sixteen authored districts in north-up row-major order.
static func regions() -> Array:
	if _regions.is_empty():
		for row in [[0, "Angeles Crest Highlands", "highland"], [1, "Castaic Aqueduct Reservoir", "reservoir"], [2, "San Gabriel Peaks", "mountain"],
				[3, "Malibu Coast", "coast"], [4, "Topanga Canyon Preserve", "forest"], [5, "Historic Core & Little Tokyo", "palace"],
				[6, "Downtown LA Core", "tower"], [7, "San Pedro Harbor", "harbor"], [8, "Mojave Solar Belt", "solar"],
				[9, "Concrete Wards & LA River", "concrete"], [10, "Century Citadel Ring", "citadel"], [11, "Santa Monica Coast", "coast"],
				[12, "Kurogane Ridge Escarpment", "mountain"], [13, "Alameda Rustrail Belt", "rail"], [14, "Vernon Foundry Basin", "foundry"],
				[15, "Ballona Reclamation Wetlands", "wetland"]]:
			_regions.append(WorldModels.Region.new(row[0], row[1], row[2]))
	return _regions


## 256 free transit endpoints on the arterial grid.
static func stations() -> Array:
	if _stations.is_empty():
		for i in 256:
			_stations.append(WorldModels.Station.new(i, WorldPoint.new(4000 + (i % 16) * 8000, 4000 + (i / 16) * 8000)))
	return _stations


## Story-gated mission terminals: original grid addresses stay fixed; entrances occupy cleared road
## shoulders within 24 m of transit.
static func entrances() -> Array:
	if _entrances.is_empty():
		var ids := [85, 149, 213, 154, 88, 88, 234, 155, 155, 155, 155, 155]
		for i in ids.size():
			var p: WorldPoint = stations()[ids[i]].position
			var layer := 1 if i == 5 else 2 if i == 6 else 0
			_entrances.append(WorldModels.Entrance.new(i + 1, WorldPoint.new(p.x + 20 + ((i - 7) * 6 if i >= 7 else 0), p.y, layer)))
	return _entrances


## Forty-eight authored destinations, each placed on an existing station plaza or local route.
static func landmarks() -> Array:
	if _landmarks.is_empty():
		var names := ["Cedar Gate", "Skywatch Monastery", "Eagle Overlook", "Cloudstep Landing", "Floodgate Cathedral", "Mirrorwater Promenade",
			"Stormbreak Camp", "Thunder Observatory", "Lightning Saddle", "Northlight Quay", "Beacon of Dawn", "Aurora Strand",
			"Cedarwild Lodge", "Rootglass Conservatory", "Firefly Glade", "Lantern Plaza", "Kurogane Palace Walls", "Moonbridge Garden",
			"Meridian Square", "Registry Needle", "Skyline Terrace", "Eastlight Exchange", "Tidal Customs House", "Crane Sunset Pier",
			"Sunwheel Plaza", "Helios Array", "Golden Orchard", "Concrete Junction", "The Suspended Forum", "Rainline Viaduct",
			"Citadel Forecourt", "Spire of Axiom", "Silent Ramparts", "Tideglass Landing", "Sea Prism Lighthouse", "Blueglass Strand",
			"Kurogane Trailhead", "Blackstone Shrine", "Windcut Ridge", "Rustrail Concourse", "Iron Memory Depot", "Ember Railcut",
			"Foundry Exchange", "Vulcan Furnace", "Cinderwater Basin", "Reclamation Landing", "Reedglass Observatory", "Heron Sanctuary"]
		var kinds := ["plaza", "architecture", "scenic"]
		for i in 48:
			var r := i / 3
			var c := r % 4
			var row := r / 4
			var station := (row * 4 + 1) * 16 + c * 4 + 1
			var p: WorldPoint = stations()[station].position
			_landmarks.append(WorldModels.Landmark.new(i, names[i], kinds[i % 3], p.with_x(p.x + (i % 3) * 128)))
	return _landmarks


## Downtown and Foundry elevators share surface and underground logical X/Y positions.
static func elevators() -> Array:
	if _elevators.is_empty():
		_elevators = [stations()[88].position, stations()[234].position]
	return _elevators


## Authored river spine, reused by terrain sampling and both map views.
static func river() -> Array:
	if _river.is_empty():
		_river = [WorldPoint.new(48000, 0), WorldPoint.new(52000, 24000), WorldPoint.new(60000, 40000), WorldPoint.new(62000, 64000),
			WorldPoint.new(72000, 80000), WorldPoint.new(90000, 104000), WorldPoint.new(116000, 128000)]
	return _river


## This world as data. The prop mapping and water values reproduce the original hand-written rules
## exactly. The Skyport stands on the north-south arterial just south of the Little Tokyo station,
## where props never generate.
static func definition() -> WorldDefinition:
	if _definition == null:
		var d := WorldDefinition.new(_build_content)
		d.id = "los-angeles"
		d.identity = IDENTITY
		d.display_name = "Neo-Los Angeles"
		d.map_title = "Neo-Los Angeles 2157 · 128 × 128 km"
		d.size = SIZE
		d.region_columns = 4
		d.region_size = REGION_SIZE
		d.regions = regions()
		d.stations = stations()
		d.entrances = entrances()
		d.landmarks = landmarks()
		d.elevators = elevators()
		d.layer_names = ["Surface", "Downtown underground", "Foundry underworks"]
		d.river = river()
		d.coast_start_x = 124000.0
		d.lakes = [WorldModels.LakeFootprint.new(1, 48000, 16000, 7000, 9000)]
		d.rail_y = 108000.0
		d.urban_region_ids = {5: true, 6: true, 7: true, 9: true, 10: true, 13: true, 14: true}
		d.prop_kind = _prop_kind
		d.art_folder = "res://assets/world/"
		d.skyport = WorldPoint.new(44000, 44060)
		_definition = d
	return _definition


## Art module for a generated prop in Los Angeles, from its district, urban flag and stable hash.
static func _prop_kind(region: int, urban: bool, _hash: int) -> int:
	if urban:
		if region == 5:
			return 1
		if region == 13 or region == 14:
			return 3
		return 4 if region == 10 else 0
	if region == 0 or region == 2 or region == 12:
		return 6
	return 7 if region == 8 else 5


## Gathers the Los Angeles content: only the slice quests, listed safehouses and the four built side
## operations are in play.
static func _build_content() -> WorldModels.CityContent:
	var operations: Array = []
	for operation: WorldContentModels.SideOperationDefinition in WorldContentCatalog.side_operations():
		if WorldContentCatalog.BUILT_SIDE_OPERATION_IDS.has(operation.id):
			operations.append(operation)
	return WorldModels.CityContent.new(WorldQuestRules.playable_quests(), WorldContentCatalog.residents(),
		WorldContentCatalog.interiors(), {"safehouse_old_kyoto": true, "safehouse_concrete_wards": true}, operations)


## Returns one of sixteen original districts without renumbering at boundaries.
static func region(p: WorldPoint) -> WorldModels.Region:
	return definition().region(p)


## Nearest surface endpoint, also used for safe extraction after underground missions.
static func nearest_station(p: WorldPoint) -> WorldModels.Station:
	return definition().nearest_station(p)


## Chooses the closest terminal within reach, or null.
static func nearby_entrance(p: WorldPoint, reach: float = 8.0) -> WorldModels.Entrance:
	return definition().nearby_entrance(p, reach)


## Shared main road/rail/trail lattice. Every endpoint lies on its connected arterial network.
static func arterial(p: WorldPoint, half_width: float = 8.0) -> bool:
	return definition().arterial(p, half_width)


## Local streets join the arterial network; rural versions are narrower mountain/forest trails.
static func route(p: WorldPoint) -> bool:
	return definition().route(p)


## Surface/underground finite bounds. Underground networks are two distinct 2 km squares.
static func in_bounds(p: WorldPoint) -> bool:
	return definition().in_bounds(p)


## Terrain water is physical except where the same route definition supplies a bridge.
static func water(p: WorldPoint) -> bool:
	return definition().water(p)


## Dense architecture families, distinct from natural terrain scatter.
static func urban(p: WorldPoint) -> bool:
	return definition().urban(p)
