class_name WorldContentCatalog
extends RefCounted
## Central registry of all authored content for the Los Angeles open world: pockets, residents,
## safehouses, vehicles, quests, challenges and operations. Built lazily on first use (each list is
## cached in a static variable), which also avoids start-up ordering problems between catalogs.

static var _vehicles: Array = []
static var _interiors: Array = []
static var _residents: Array = []
static var _pockets: Array = []
static var _quests: Array = []
static var _challenges: Array = []
static var _side_operations: Array = []

## The four Los Angeles operations that have a playable level and a terminal in the open world. The
## other twelve are catalog data only (no scene yet) and are never offered. Their scenes live in
## scenes/gameplay. A Dictionary used as a set.
const BUILT_SIDE_OPERATION_IDS := {
	"side_op_floodgate_sluice": true, "side_op_storm_observatory": true,
	"side_op_palace_vault": true, "side_op_solar_station_purge": true}

## The 16 district origins of the natural and coastal regions use these region numbers.
const NATURAL_REGIONS: Array[int] = [0, 1, 2, 3, 4, 8, 11, 12, 15]


## The starter electric bike.
static func starter_bike() -> WorldContentModels.VehicleDefinition:
	return vehicles()[0]


## The utility boat.
static func utility_boat() -> WorldContentModels.VehicleDefinition:
	return vehicles()[1]


## Both vehicles, starter bike first.
static func vehicles() -> Array:
	if _vehicles.is_empty():
		_vehicles = [
			WorldContentModels.VehicleDefinition.new("veh_starter_bike", "Axiom Echo-Rider (Electric Bike)", 20.0, 8.0, 1.2, false, 0),
			WorldContentModels.VehicleDefinition.new("veh_utility_boat", "Nami-Runner Utility Boat", 14.0, 6.0, 1.0, true, 400)]
	return _vehicles


## Interiors and safehouses (16 regional safehouses plus 2 secondary facilities).
static func interiors() -> Array:
	if _interiors.is_empty():
		_interiors = [
			WorldContentModels.InteriorDefinition.new("safehouse_cedarcrest", "Monastery High Refuge (Angeles Crest Safehouse)", "pocket_r0_hub", WorldPoint.new(12020, 12015), "safehouse", ["rest_heal", "mountain_shrine", "meditation_mat"]),
			WorldContentModels.InteriorDefinition.new("safehouse_cloudstep", "Floodgate Lookout Cabin (Castaic Reservoir Safehouse)", "pocket_r1_hub", WorldPoint.new(44025, 12020), "safehouse", ["rest_heal", "boat_dock", "sluice_controls"]),
			WorldContentModels.InteriorDefinition.new("safehouse_stormbreak", "Storm Saddle Shelter (San Gabriel Peaks Safehouse)", "pocket_r2_hub", WorldPoint.new(76020, 12015), "safehouse", ["rest_heal", "lightning_grounding", "high_altitude_triage"]),
			WorldContentModels.InteriorDefinition.new("safehouse_northlight", "Northlight Beacon Hold (Malibu Coast Safehouse)", "pocket_r3_hub", WorldPoint.new(108025, 12020), "safehouse", ["rest_heal", "coastal_radio", "boat_dock"]),
			WorldContentModels.InteriorDefinition.new("safehouse_cedarwild", "Cedarwild Canopy Blind (Topanga Canyon Safehouse)", "pocket_r4_hub", WorldPoint.new(12020, 44015), "safehouse", ["rest_heal", "herbal_apothecary", "canopy_lookout"]),
			WorldContentModels.InteriorDefinition.new("safehouse_old_kyoto", "The Lantern Hearth (Little Tokyo Safehouse)", "ok_pocket_hub", WorldPoint.new(44020, 44015), "safehouse", ["rest_heal", "tactical_loadout", "squad_briefing", "garage_bay"]),
			WorldContentModels.InteriorDefinition.new("safehouse_downtown", "Underground Terminal 01 (Downtown LA Safehouse)", "dt_pocket_hub", WorldPoint.new(76020, 44015, 1), "safehouse", ["rest_heal", "surveillance_tap", "signal_scramble", "transit_terminal"]),
			WorldContentModels.InteriorDefinition.new("safehouse_harbor", "Old Customs Drydock (San Pedro Harbor Safehouse)", "hb_pocket_hub", WorldPoint.new(108025, 44020), "safehouse", ["rest_heal", "boat_dock", "smuggling_cache", "cargo_terminal"]),
			WorldContentModels.InteriorDefinition.new("safehouse_solar_belt", "Solar Array Station 08 (Mojave Solar Safehouse)", "pocket_r8_hub", WorldPoint.new(12020, 76015), "safehouse", ["rest_heal", "solar_cell_charge", "battery_bank"]),
			WorldContentModels.InteriorDefinition.new("safehouse_concrete_wards", "Sub-Viaduct Shelter 04 (LA River Concrete Safehouse)", "cw_pocket_hub", WorldPoint.new(44025, 76015), "safehouse", ["medical_clinic", "generator_workbench", "transit_terminal"]),
			WorldContentModels.InteriorDefinition.new("safehouse_citadel", "Forward Outpost Delta (Century Citadel Safehouse)", "ct_pocket_hub", WorldPoint.new(76020, 76015), "safehouse", ["rest_heal", "aegis_recalibration", "tactical_briefing", "covert_entry"]),
			WorldContentModels.InteriorDefinition.new("safehouse_tideglass", "Tidepool Harbor Shack (Santa Monica Coast Safehouse)", "pocket_r11_hub", WorldPoint.new(108025, 76020), "safehouse", ["rest_heal", "marine_salvage", "boat_dock"]),
			WorldContentModels.InteriorDefinition.new("safehouse_kurogane", "Blackstone Overlook Hermitage (Kurogane Ridge Safehouse)", "pocket_r12_hub", WorldPoint.new(12020, 108015), "safehouse", ["rest_heal", "sword_polishing", "ancestral_altar"]),
			WorldContentModels.InteriorDefinition.new("safehouse_rustrail", "Depot Maintenance Bunker (Alameda Rustrail Safehouse)", "rr_pocket_hub", WorldPoint.new(44020, 108015), "safehouse", ["rest_heal", "rail_car_workshop", "scrap_refinery", "heavy_storage"]),
			WorldContentModels.InteriorDefinition.new("safehouse_foundry", "Sub-Furnace Refuge (Vernon Foundry Safehouse)", "fd_pocket_hub", WorldPoint.new(76025, 108020, 2), "safehouse", ["rest_heal", "thermal_shielding", "forge_workbench", "coolant_terminal"]),
			WorldContentModels.InteriorDefinition.new("safehouse_wetlands", "Wetlands Research Stilt-House (Ballona Wetlands Safehouse)", "pocket_r15_hub", WorldPoint.new(108020, 108015), "safehouse", ["rest_heal", "water_filtration", "botanical_press"]),
			WorldContentModels.InteriorDefinition.new("interior_palace_archives", "Kurogane Ancient Archives", "ok_pocket_palace_investigation", WorldPoint.new(44260, 43910), "archive", ["historical_codex", "relic_study"]),
			WorldContentModels.InteriorDefinition.new("interior_viaduct_clinic", "District 9 Emergency Clinic", "cw_pocket_hub", WorldPoint.new(43990, 76030), "clinic", ["first_aid", "serum_synthesis"]),
		]
	return _interiors


## Named residents (48: 3 per region, 16 regions).
static func residents() -> Array:
	if _residents.is_empty():
		_residents = [
			WorldContentModels.NamedResident.new("npc_jin", "Abbot Jin", "Highland Monastery Elder", "Civic Recovery Network", 0, "pocket_r0_hub", WorldPoint.new(12010, 12010), WorldPoint.new(12020, 12015), "May the mountain wind calm your blade, operative.", "dialog_jin"),
			WorldContentModels.NamedResident.new("npc_kira", "Kira", "Highland Lookout Scout", "Free Signal Collective", 0, "pocket_r0_sat1", WorldPoint.new(12150, 11850), WorldPoint.new(12020, 12015), "From up here, we see machine convoys three valleys away.", "dialog_kira"),
			WorldContentModels.NamedResident.new("npc_dan", "Ronin Dan", "Master Trail Guide", "Independent Couriers", 0, "pocket_r0_sat2", WorldPoint.new(11900, 12200), WorldPoint.new(12020, 12015), "These switchbacks will test your balance and your machine.", "dialog_dan"),
			WorldContentModels.NamedResident.new("npc_moria", "Overseer Moria", "Reservoir Gate Master", "Reclamation Guild", 1, "pocket_r1_hub", WorldPoint.new(44010, 12010), WorldPoint.new(44025, 12020), "One wrong pressure valve and half the lower valley floods.", "dialog_moria"),
			WorldContentModels.NamedResident.new("npc_finn", "Finn", "Hydro-Turbine Technician", "Reclamation Guild", 1, "pocket_r1_sat1", WorldPoint.new(44150, 11850), WorldPoint.new(44025, 12020), "Keep the silt off the generator coils or we lose all grid power.", "dialog_finn"),
			WorldContentModels.NamedResident.new("npc_mira", "Mira", "Sunken History Diver", "Free Signal Collective", 1, "pocket_r1_sat2", WorldPoint.new(43900, 12200), WorldPoint.new(44025, 12020), "There are pre-war server vaults sleeping beneath forty fathoms of water.", "dialog_mira"),
			WorldContentModels.NamedResident.new("npc_vance", "Ranger Vance", "Weather Observatory Director", "Civic Recovery Network", 2, "pocket_r2_hub", WorldPoint.new(76010, 12010), WorldPoint.new(76020, 12015), "The thunder here isn't weather; it's machine atmospheric terraforming.", "dialog_vance"),
			WorldContentModels.NamedResident.new("npc_tesla", "Tesla", "High-Voltage Coil Engineer", "Reclamation Guild", 2, "pocket_r2_sat1", WorldPoint.new(76150, 11850), WorldPoint.new(76020, 12015), "Grounding arrays are holding, but only just. Watch the lightning arcs.", "dialog_tesla"),
			WorldContentModels.NamedResident.new("npc_ania", "Ania", "Alpine Climber & Courier", "Independent Couriers", 2, "pocket_r2_sat2", WorldPoint.new(75900, 12200), WorldPoint.new(76020, 12015), "Frostbite and laser sentries — just another day on the peaks.", "dialog_ania"),
			WorldContentModels.NamedResident.new("npc_nils", "Keeper Nils", "Beacon Lightmaster", "Civic Recovery Network", 3, "pocket_r3_hub", WorldPoint.new(108010, 12010), WorldPoint.new(108025, 12020), "This light guided fishing skiffs before the machines ever landed.", "dialog_nils"),
			WorldContentModels.NamedResident.new("npc_isla", "Isla", "Coastal Smuggler", "Independent Couriers", 3, "pocket_r3_sat1", WorldPoint.new(108150, 11850), WorldPoint.new(108025, 12020), "Coast patrol sweeps every twenty minutes. We move in the blind intervals.", "dialog_isla"),
			WorldContentModels.NamedResident.new("npc_soren", "Soren", "Marine Salvage Scavenger", "Reclamation Guild", 3, "pocket_r3_sat2", WorldPoint.new(107900, 12200), WorldPoint.new(108025, 12020), "Found a machine patrol craft grounded on the shoals. Ripe for stripping.", "dialog_soren"),
			WorldContentModels.NamedResident.new("npc_ray", "Warden Ray", "Ancient Forest Ranger", "Civic Recovery Network", 4, "pocket_r4_hub", WorldPoint.new(12010, 44010), WorldPoint.new(12020, 44015), "Nature is reclaiming these ruins faster than the machines can pave them.", "dialog_ray"),
			WorldContentModels.NamedResident.new("npc_tatsu", "Tatsu", "Wildlife Tracker", "Free Signal Collective", 4, "pocket_r4_sat1", WorldPoint.new(12150, 43850), WorldPoint.new(12020, 44015), "Even the wolves know to steer clear of the red sensor eyes.", "dialog_tatsu"),
			WorldContentModels.NamedResident.new("npc_botan", "Botan", "Herbal Bio-Chemist", "Civic Recovery Network", 4, "pocket_r4_sat2", WorldPoint.new(11900, 44200), WorldPoint.new(12020, 44015), "Forest canopy roots filter out the industrial chemical poisons.", "dialog_botan"),
			WorldContentModels.NamedResident.new("npc_sora", "Sora", "Lantern Artisan & Civic Organizer", "Civic Recovery Network", 5, "ok_pocket_lantern_market", WorldPoint.new(43820, 44210), WorldPoint.new(44025, 44018), "Welcome back to Little Tokyo. The lanterns still burn.", "dialog_sora"),
			WorldContentModels.NamedResident.new("npc_gen", "Master Gen", "Historic Archivist & Memory Keeper", "Free Signal Collective", 5, "ok_pocket_palace_investigation", WorldPoint.new(44255, 43905), WorldPoint.new(44155, 44355), "Stone remembers what circuits forget.", "dialog_gen"),
			WorldContentModels.NamedResident.new("npc_ren", "Ren", "Independent Courier & Master Mechanic", "Independent Couriers", 5, "ok_pocket_hub", WorldPoint.new(44010, 44005), WorldPoint.new(43830, 44220), "Need a tune-up on that Echo-Rider?", "dialog_ren"),
			WorldContentModels.NamedResident.new("npc_elena_vance", "Dr. Elena Vance", "Civic Recovery Director", "Civic Recovery Network", 6, "dt_pocket_hub", WorldPoint.new(76010, 44010, 1), WorldPoint.new(76020, 44015, 1), "Half our people survive down in these underworks.", "dialog_elena"),
			WorldContentModels.NamedResident.new("npc_kazuya", "Kazuya", "Cyber-Infiltration Specialist", "Free Signal Collective", 6, "dt_pocket_grid_relay", WorldPoint.new(75850, 43900), WorldPoint.new(76120, 44100), "Every camera here reports to Citadel mainframes.", "dialog_kazuya"),
			WorldContentModels.NamedResident.new("npc_aoi", "Aoi", "Neon District Information Broker", "Independent Couriers", 6, "dt_pocket_market", WorldPoint.new(76200, 44150), WorldPoint.new(76020, 44015, 1), "Keep your head low and your tires warm.", "dialog_aoi"),
			WorldContentModels.NamedResident.new("npc_captain_maro", "Captain Maro", "Waterfront Courier Master", "Independent Couriers", 7, "hb_pocket_hub", WorldPoint.new(108010, 44010), WorldPoint.new(108025, 44020), "Waterways are the only roads machines can't pave over.", "dialog_maro"),
			WorldContentModels.NamedResident.new("npc_nami", "Nami", "Boat Mechanic & Sluice Operator", "Reclamation Guild", 7, "hb_pocket_boatyard", WorldPoint.new(108150, 43850), WorldPoint.new(108025, 44020), "Mind the turbine intake valves when throttling up.", "dialog_nami"),
			WorldContentModels.NamedResident.new("npc_daichi", "Daichi", "Dockworkers Union Steward", "Civic Recovery Network", 7, "hb_pocket_docks", WorldPoint.new(107900, 44200), WorldPoint.new(108025, 44020), "Our cargo loaders are ready to move medical supplies.", "dialog_daichi"),
			WorldContentModels.NamedResident.new("npc_amara", "Elder Amara", "Solar Commune Matriarch", "Civic Recovery Network", 8, "pocket_r8_hub", WorldPoint.new(12010, 76010), WorldPoint.new(12020, 76015), "The sun shines equally on machines and men. We capture its grace.", "dialog_amara"),
			WorldContentModels.NamedResident.new("npc_ravi", "Ravi", "Photovoltaic Array Mechanic", "Reclamation Guild", 8, "pocket_r8_sat1", WorldPoint.new(12150, 75850), WorldPoint.new(12020, 76015), "Dust storms cut array efficiency by half. We clean them by hand.", "dialog_ravi"),
			WorldContentModels.NamedResident.new("npc_zuri", "Zuri", "Desert Speed Trialist", "Independent Couriers", 8, "pocket_r8_sat2", WorldPoint.new(11900, 76200), WorldPoint.new(12020, 76015), "Wide open roads, clear skies, and twenty meters per second.", "dialog_zuri"),
			WorldContentModels.NamedResident.new("npc_maya_chen", "Dr. Maya Chen", "Trauma Surgeon & Shelter Director", "Civic Recovery Network", 9, "cw_pocket_hub", WorldPoint.new(43995, 76035), WorldPoint.new(44020, 76010), "Every day the viaduct stands is another day our patients can sleep safely.", "dialog_maya"),
			WorldContentModels.NamedResident.new("npc_barik", "Barik", "Chief Viaduct Engineer", "Reclamation Guild", 9, "cw_pocket_viaduct_station", WorldPoint.new(43760, 76210), WorldPoint.new(44015, 76020), "Heavy conduit alignment isn't delicate work, operative.", "dialog_barik"),
			WorldContentModels.NamedResident.new("npc_yuki", "Yuki", "Signal Runner & Surveillance Scout", "Free Signal Collective", 9, "cw_pocket_courtyard", WorldPoint.new(44310, 75915), WorldPoint.new(44160, 76360), "Give me a distraction and I'll slice their surveillance feeds.", "dialog_yuki"),
			WorldContentModels.NamedResident.new("npc_commander_locke", "Commander Locke", "Garrison Defector & Strategist", "Civic Recovery Network", 10, "ct_pocket_hub", WorldPoint.new(76010, 76010), WorldPoint.new(76020, 76015), "We know this machine ring's weak points down to the millimeter.", "dialog_locke"),
			WorldContentModels.NamedResident.new("npc_lyra", "Lyra", "Cryptographic Signal Weaver", "Free Signal Collective", 10, "ct_pocket_spire_lookout", WorldPoint.new(76250, 75850), WorldPoint.new(76020, 76015), "Give me time at the radar terminal and I'll blind their outer eyes.", "dialog_lyra"),
			WorldContentModels.NamedResident.new("npc_kaelen", "Kaelen", "Security Pylon Saboteur", "Reclamation Guild", 10, "ct_pocket_perimeter_gate", WorldPoint.new(75800, 76150), WorldPoint.new(76020, 76015), "Short their grounding coils and the laser fence collapses.", "dialog_kaelen"),
			WorldContentModels.NamedResident.new("npc_kai", "Elder Kai", "Coastal Fisher & Tide Master", "Civic Recovery Network", 11, "pocket_r11_hub", WorldPoint.new(108010, 76010), WorldPoint.new(108025, 76020), "The sea gave us food before machines ruled, and it will after they rust.", "dialog_kai"),
			WorldContentModels.NamedResident.new("npc_coral", "Coral", "Marine Biologist & Chemist", "Free Signal Collective", 11, "pocket_r11_sat1", WorldPoint.new(108150, 75850), WorldPoint.new(108025, 76020), "Tidepools here concentrate rare minerals that neutralize machine armor.", "dialog_coral"),
			WorldContentModels.NamedResident.new("npc_jax", "Jax", "Nautical Rigging Specialist", "Independent Couriers", 11, "pocket_r11_sat2", WorldPoint.new(107900, 76200), WorldPoint.new(108025, 76020), "Rigging boats to out-turn automated torpedo drones is an art form.", "dialog_jax"),
			WorldContentModels.NamedResident.new("npc_riku", "Shrinekeeper Riku", "Ancestral Blade Keeper", "Free Signal Collective", 12, "pocket_r12_hub", WorldPoint.new(12010, 108010), WorldPoint.new(12020, 108015), "The spirit of the blade honors only those who respect discipline.", "dialog_riku"),
			WorldContentModels.NamedResident.new("npc_hanzo", "Hanzo", "Master Weaponsmith", "Reclamation Guild", 12, "pocket_r12_sat1", WorldPoint.new(12150, 107850), WorldPoint.new(12020, 108015), "Folded high-carbon steel can cleave titanium chassis if tempered right.", "dialog_hanzo"),
			WorldContentModels.NamedResident.new("npc_kasumi", "Kasumi", "Shadow Path Infiltrator", "Independent Couriers", 12, "pocket_r12_sat2", WorldPoint.new(11900, 108200), WorldPoint.new(12020, 108015), "These razor cliffs have secret footholds known only to our clan.", "dialog_kasumi"),
			WorldContentModels.NamedResident.new("npc_foreman_briggs", "Foreman Briggs", "Reclamation Guild Railmaster", "Reclamation Guild", 13, "rr_pocket_hub", WorldPoint.new(44010, 108010), WorldPoint.new(44020, 108015), "We get these locomotives moving, and the resistance eats tonight.", "dialog_briggs"),
			WorldContentModels.NamedResident.new("npc_spike", "Spike", "High-Velocity Rail Runner", "Independent Couriers", 13, "rr_pocket_switchyard", WorldPoint.new(43850, 108200), WorldPoint.new(44020, 108015), "Riding alongside freight trains at 20 meters a second is my passion.", "dialog_spike"),
			WorldContentModels.NamedResident.new("npc_vex", "Vex", "Heavy Armature Welder", "Civic Recovery Network", 13, "rr_pocket_salvage_depot", WorldPoint.new(44180, 107900), WorldPoint.new(44020, 108015), "Give me ten tons of chassis and I will fortify every bunker.", "dialog_vex"),
			WorldContentModels.NamedResident.new("npc_master_cho", "Master Cho", "Chief Metallurgist & Guild Elder", "Reclamation Guild", 14, "fd_pocket_hub", WorldPoint.new(76010, 108010, 2), WorldPoint.new(76025, 108020, 2), "The heat here melts inferior steel and resolve alike.", "dialog_cho"),
			WorldContentModels.NamedResident.new("npc_talia", "Talia", "Geothermal Coolant Specialist", "Free Signal Collective", 14, "fd_pocket_pump_station", WorldPoint.new(75850, 107900), WorldPoint.new(76025, 108020, 2), "Help me bleed this excess steam before the pressure valves pop.", "dialog_talia"),
			WorldContentModels.NamedResident.new("npc_goro", "Goro", "Heavy Armor Fabricator", "Civic Recovery Network", 14, "fd_pocket_smelting_bay", WorldPoint.new(76200, 108150), WorldPoint.new(76025, 108020, 2), "Our operatives need armor that laughs at plasma fire.", "dialog_goro"),
			WorldContentModels.NamedResident.new("npc_silt", "Dr. Silt", "Ecological Restoration Specialist", "Civic Recovery Network", 15, "pocket_r15_hub", WorldPoint.new(108010, 108010), WorldPoint.new(108020, 108015), "The wetlands filter heavy metals and machine waste out of the river.", "dialog_silt"),
			WorldContentModels.NamedResident.new("npc_reed", "Reed", "Boardwalk Scout & Courier", "Independent Couriers", 15, "pocket_r15_sat1", WorldPoint.new(108150, 107850), WorldPoint.new(108020, 108015), "Stick to the reinforced cedar boardwalks; the marshes swallow bikes whole.", "dialog_reed"),
			WorldContentModels.NamedResident.new("npc_lin", "Dr. Lin", "Water Chemistry Pioneer", "Reclamation Guild", 15, "pocket_r15_sat2", WorldPoint.new(107900, 108200), WorldPoint.new(108020, 108015), "Our bio-filters are restoring drinking water for two million civilians.", "dialog_lin"),
		]
	return _residents


## The centre of a natural region's 32 km block: [x, y].
static func _region_center(r: int) -> Vector2:
	return Vector2((r % 4) * 32000 + 16000, (r / 4) * 32000 + 16000)


## Activity pockets (64: 4 per region, 16 regions).
static func pockets() -> Array:
	if not _pockets.is_empty():
		return _pockets
	var list: Array = []
	# Phase 1: Little Tokyo (5)
	list.append(WorldContentModels.ActivityPocket.new("ok_pocket_hub", "Little Tokyo Arrival Hub & Lantern Hearth", 5, WorldPoint.new(44000, 44000), 96.0, true, ["npc_ren"], ["safehouse_old_kyoto"], ["chal_ok_race"]))
	list.append(WorldContentModels.ActivityPocket.new("ok_pocket_lantern_market", "Lantern Market & Artisan Quarter", 5, WorldPoint.new(43800, 44200), 80.0, true, ["npc_sora"], [], ["quest_ok_01", "chal_ok_puzzle"]))
	list.append(WorldContentModels.ActivityPocket.new("ok_pocket_palace_investigation", "Palace Walls & Historic Underway", 5, WorldPoint.new(44250, 43900), 90.0, false, ["npc_gen"], ["interior_palace_archives"], ["quest_ok_02", "side_op_palace_vault"]))
	list.append(WorldContentModels.ActivityPocket.new("ok_pocket_moonbridge", "Moonbridge Overlook & Shrine Gardens", 5, WorldPoint.new(44150, 44350), 75.0, true, [], [], ["quest_ok_03", "chal_ok_trail"]))
	# Phase 1: Concrete Wards (9)
	list.append(WorldContentModels.ActivityPocket.new("cw_pocket_hub", "Viaduct Sanctuary & Shelter 04", 9, WorldPoint.new(44000, 76000), 96.0, true, ["npc_maya_chen"], ["safehouse_concrete_wards", "interior_viaduct_clinic"], ["chal_cw_race"]))
	list.append(WorldContentModels.ActivityPocket.new("cw_pocket_courtyard", "Sub-Viaduct Residential Courtyard", 9, WorldPoint.new(44300, 75900), 85.0, false, ["npc_yuki"], [], ["quest_cw_01", "chal_cw_puzzle"]))
	list.append(WorldContentModels.ActivityPocket.new("cw_pocket_viaduct_station", "Viaduct Station & Heavy Transit Line", 9, WorldPoint.new(43750, 76200), 80.0, false, ["npc_barik"], [], ["quest_cw_02", "side_op_viaduct_defense"]))
	list.append(WorldContentModels.ActivityPocket.new("cw_pocket_substructure", "Foundations & Drainage Caverns", 9, WorldPoint.new(44150, 76350), 75.0, true, [], [], ["quest_cw_03", "chal_cw_trail"]))
	# Phase 2: Downtown Core (6)
	list.append(WorldContentModels.ActivityPocket.new("dt_pocket_hub", "Downtown Central Underworks Hub", 6, WorldPoint.new(76000, 44000, 1), 96.0, true, ["npc_elena_vance"], ["safehouse_downtown"], ["chal_dt_race"]))
	list.append(WorldContentModels.ActivityPocket.new("dt_pocket_grid_relay", "Neon Grid Surveillance Relay", 6, WorldPoint.new(75850, 43900), 85.0, false, ["npc_kazuya"], [], ["quest_dt_01", "chal_dt_puzzle"]))
	list.append(WorldContentModels.ActivityPocket.new("dt_pocket_market", "Lower Tier Night Market", 6, WorldPoint.new(76200, 44150), 80.0, true, ["npc_aoi"], [], ["quest_dt_02", "side_op_data_haven"]))
	list.append(WorldContentModels.ActivityPocket.new("dt_pocket_transit", "Overpass Concourse & Data Tap", 6, WorldPoint.new(76100, 43800, 1), 75.0, false, [], [], ["quest_dt_03", "chal_dt_trail"]))
	# Phase 2: Eastlight Harbor (7)
	list.append(WorldContentModels.ActivityPocket.new("hb_pocket_hub", "Customs Pier & Marina Hub", 7, WorldPoint.new(108000, 44000), 96.0, true, ["npc_captain_maro"], ["safehouse_harbor"], ["chal_hb_race"]))
	list.append(WorldContentModels.ActivityPocket.new("hb_pocket_boatyard", "Tidal Drydock & Boat Basin", 7, WorldPoint.new(108150, 43850), 85.0, true, ["npc_nami"], [], ["quest_hb_01", "chal_hb_puzzle"]))
	list.append(WorldContentModels.ActivityPocket.new("hb_pocket_docks", "Container Logistics Gantry", 7, WorldPoint.new(107900, 44200), 85.0, false, ["npc_daichi"], [], ["quest_hb_02", "side_op_harbor_slipway"]))
	list.append(WorldContentModels.ActivityPocket.new("hb_pocket_warehouse", "Sunken Slipway Warehouses", 7, WorldPoint.new(108250, 44100), 75.0, false, [], [], ["quest_hb_03", "chal_hb_trail"]))
	# Phase 2: Citadel Ring (10)
	list.append(WorldContentModels.ActivityPocket.new("ct_pocket_hub", "Forward Outpost Delta & Radar Bunker", 10, WorldPoint.new(76000, 76000), 96.0, true, ["npc_commander_locke"], ["safehouse_citadel"], ["chal_ct_race"]))
	list.append(WorldContentModels.ActivityPocket.new("ct_pocket_spire_lookout", "Spire Surveillance Gantry", 10, WorldPoint.new(76250, 75850), 85.0, false, ["npc_lyra"], [], ["quest_ct_01", "chal_ct_puzzle"]))
	list.append(WorldContentModels.ActivityPocket.new("ct_pocket_perimeter_gate", "Perimeter Breach Point", 10, WorldPoint.new(75800, 76150), 85.0, false, ["npc_kaelen"], [], ["quest_ct_02", "side_op_citadel_perimeter"]))
	list.append(WorldContentModels.ActivityPocket.new("ct_pocket_garrison", "Automated Bastion Approach", 10, WorldPoint.new(76150, 76300), 75.0, false, [], [], ["quest_ct_03", "chal_ct_trail"]))
	# Phase 2: Rustrail Belt (13)
	list.append(WorldContentModels.ActivityPocket.new("rr_pocket_hub", "Rustrail Central Switchyard Concourse", 13, WorldPoint.new(44000, 108000), 96.0, true, ["npc_foreman_briggs"], ["safehouse_rustrail"], ["chal_rr_race"]))
	list.append(WorldContentModels.ActivityPocket.new("rr_pocket_switchyard", "Heavy Locomotive Turntable", 13, WorldPoint.new(43850, 108200), 85.0, false, ["npc_spike"], [], ["quest_rr_01", "chal_rr_puzzle"]))
	list.append(WorldContentModels.ActivityPocket.new("rr_pocket_salvage_depot", "Railcar Salvage Yard", 13, WorldPoint.new(44180, 107900), 85.0, true, ["npc_vex"], [], ["quest_rr_02", "side_op_freight_intercept"]))
	list.append(WorldContentModels.ActivityPocket.new("rr_pocket_freight", "Abandoned Freight Cut", 13, WorldPoint.new(44300, 108150), 75.0, false, [], [], ["quest_rr_03", "chal_rr_trail"]))
	# Phase 2: Foundry Basin (14)
	list.append(WorldContentModels.ActivityPocket.new("fd_pocket_hub", "Foundry Exchange & Thermal Slag Hub", 14, WorldPoint.new(76000, 108000, 2), 96.0, true, ["npc_master_cho"], ["safehouse_foundry"], ["chal_fd_race"]))
	list.append(WorldContentModels.ActivityPocket.new("fd_pocket_pump_station", "Geothermal Coolant Conduit", 14, WorldPoint.new(75850, 107900), 85.0, false, ["npc_talia"], [], ["quest_fd_01", "chal_fd_puzzle"]))
	list.append(WorldContentModels.ActivityPocket.new("fd_pocket_smelting_bay", "Heavy Armor Smelting Bay", 14, WorldPoint.new(76200, 108150), 85.0, true, ["npc_goro"], [], ["quest_fd_02", "side_op_smelting_core"]))
	list.append(WorldContentModels.ActivityPocket.new("fd_pocket_crucible", "Automated Crucible Incline", 14, WorldPoint.new(76100, 107800), 75.0, false, [], [], ["quest_fd_03", "chal_fd_trail"]))
	# Phase 3 Natural & Coastal Regions (0, 1, 2, 3, 4, 8, 11, 12, 15)
	# Natural and coastal regions (0, 1, 2, 3, 4, 8, 11, 12, 15)
	for r in NATURAL_REGIONS:
		var region_name: String = WorldCatalog.regions()[r].name
		var c := _region_center(r)
		var bx := c.x
		var by := c.y
		list.append(WorldContentModels.ActivityPocket.new("pocket_r%d_hub" % r, "%s Sanctuary Hub" % region_name, r, WorldPoint.new(bx, by), 96.0, true, [],
			["safehouse_" + region_name.to_lower().replace(" ", "_")], ["chal_r%d_race" % r]))
		list.append(WorldContentModels.ActivityPocket.new("pocket_r%d_sat1" % r, "%s Outpost Alpha" % region_name, r, WorldPoint.new(bx, by - 6000), 85.0, false, [], [],
			["quest_r%d_01" % r, "chal_r%d_puzzle" % r]))
		list.append(WorldContentModels.ActivityPocket.new("pocket_r%d_sat2" % r, "%s Relay Beta" % region_name, r, WorldPoint.new(bx + 6000, by), 85.0, false, [], [],
			["quest_r%d_02" % r, "side_op_r%d" % r]))
		list.append(WorldContentModels.ActivityPocket.new("pocket_r%d_sat3" % r, "%s Overlook Gamma" % region_name, r, WorldPoint.new(bx, by + 6000), 80.0, true, [], [],
			["quest_r%d_03" % r, "chal_r%d_trail" % r]))
	_pockets = list
	return _pockets


## Authored quests (72: 48 district, 12 operative, 12 faction).
static func quests() -> Array:
	if not _quests.is_empty():
		return _quests
	var list: Array = []
	# ── Phase 1 District Quests ───────────────────────────────────────────
	# Little Tokyo (5)
	list.append(QuestModels.QuestDefinition.new(
	"quest_ok_01", "Lanterns in the Shadow",
	"Restore ancient surveillance scramblers in the Lantern Market to shield resistance couriers from corporate scans.",
	5, QuestModels.QuestCategory.DISTRICT, 1, "", "",
	[
	QuestModels.QuestObjective.new("obj_ok01_1", "Speak with Sora at the Lantern Market.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(43820, 44210), 14, "npc_sora"),
	QuestModels.QuestObjective.new("obj_ok01_2", "Repair the damaged market power conduit.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(43860, 44240), 12),
	QuestModels.QuestObjective.new("obj_ok01_3", "Neutralize the surveillance probes at the palace wall.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(44200, 43950), 20)
	],
	[], QuestModels.QuestReward.new(100, 150)
	))
	list.append(QuestModels.QuestDefinition.new(
	"quest_ok_02", "Ancestral Echoes",
	"Investigate corporate excavation probes along the historic palace perimeter.",
	5, QuestModels.QuestCategory.DISTRICT, 1, "quest_ok_01", "",
	[
	QuestModels.QuestObjective.new("obj_ok02_1", "Consult Master Gen near the Palace Archives.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(44255, 43905), 14, "npc_gen"),
	QuestModels.QuestObjective.new("obj_ok02_2", "Investigate excavated cipher shrine.", QuestModels.ObjectiveType.INVESTIGATE, WorldPoint.new(44280, 43870), 12),
	QuestModels.QuestObjective.new("obj_ok02_3", "Defend Master Gen from extraction drones.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(44250, 43900), 22)
	],
	[], QuestModels.QuestReward.new(150, 200, "mod_kinetic_coil")
	))
	list.append(QuestModels.QuestDefinition.new(
	"quest_ok_03", "The Crossroads of Little Tokyo",
	"Help the residents decide whether to fortify the historic wall bastions or support the artisan guild.",
	5, QuestModels.QuestCategory.DISTRICT, 1, "quest_ok_02", "",
	[
	QuestModels.QuestObjective.new("obj_ok03_1", "Convene the district council at Moonbridge.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(44150, 44350), 16),
	QuestModels.QuestObjective.new("obj_ok03_2", "Make the consequential district reconstruction choice.", QuestModels.ObjectiveType.MAKE_CONSEQUENTIAL_CHOICE, WorldPoint.new(44150, 44350), 16),
	QuestModels.QuestObjective.new("obj_ok03_3", "Affirm the choice with district elders.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(44150, 44350), 16)
	], [
	QuestModels.QuestBranchChoice.new("choice_artisan_guild", "Support the Artisan Guild & Market Expansion", "Funds stalls and workshops so the street artisans can grow the market.", "Sora and the Lantern Artisans get this season's materials. The wall repairs wait.", "service_artisan_guild"),
	QuestModels.QuestBranchChoice.new("choice_wall_defenses", "Fortify Historic Wall Bastions", "Repairs the old wall bastions and posts lookouts over the palace grounds.", "The wall crews get this season's materials. The market expansion waits.", "service_wall_defenses")
	], QuestModels.QuestReward.new(200, 300)
	))
	# Concrete Wards (9)
	list.append(QuestModels.QuestDefinition.new(
	"quest_cw_01", "Lifeblood of District 9",
	"Protect the civilian medical supply lines running beneath the rainline viaduct.",
	9, QuestModels.QuestCategory.DISTRICT, 2, "", "",
	[
	QuestModels.QuestObjective.new("obj_cw01_1", "Check in with Dr. Maya Chen at Shelter 04.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(43995, 76035), 14, "npc_maya_chen"),
	QuestModels.QuestObjective.new("obj_cw01_2", "Deliver trauma kits to the residential courtyard.", QuestModels.ObjectiveType.DELIVER_PAYLOAD, WorldPoint.new(44310, 75915), 16),
	QuestModels.QuestObjective.new("obj_cw01_3", "Repel Cronos security enforcers.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(44300, 75900), 22)
	],
	[], QuestModels.QuestReward.new(100, 150)
	))
	list.append(QuestModels.QuestDefinition.new(
	"quest_cw_02", "Under the Iron Canopy",
	"Assist chief engineer Barik in stabilizing the vibrating viaduct transit pillars.",
	9, QuestModels.QuestCategory.DISTRICT, 2, "quest_cw_01", "",
	[
	QuestModels.QuestObjective.new("obj_cw02_1", "Meet Barik at Viaduct Station.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(43760, 76210), 14, "npc_barik"),
	QuestModels.QuestObjective.new("obj_cw02_2", "Realign seismic dampener #1.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(43730, 76240), 12),
	QuestModels.QuestObjective.new("obj_cw02_3", "Realign seismic dampener #2.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(43790, 76180), 12)
	],
	[], QuestModels.QuestReward.new(150, 200, null, "gadget_sonar_pulse")
	))
	list.append(QuestModels.QuestDefinition.new(
	"quest_cw_03", "A City That Bleeds",
	"Determine the reconstruction path of Concrete Wards: rebuild emergency medical hubs or power heavy defense generators.",
	9, QuestModels.QuestCategory.DISTRICT, 2, "quest_cw_02", "",
	[
	QuestModels.QuestObjective.new("obj_cw03_1", "Assemble the ward wardens at the drainage cavern overlook.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(44150, 76350), 16),
	QuestModels.QuestObjective.new("obj_cw03_2", "Choose the reconstruction directive.", QuestModels.ObjectiveType.MAKE_CONSEQUENTIAL_CHOICE, WorldPoint.new(44150, 76350), 16),
	QuestModels.QuestObjective.new("obj_cw03_3", "Ratify the reconstruction project.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(44150, 76350), 16)
	], [
	QuestModels.QuestBranchChoice.new("choice_medical_clinic", "Establish Emergency Trauma Clinic", "Turns the back rooms of Shelter 04 into a trauma clinic.", "Dr. Chen gets the ward's crews and supplies. The workshop expansion waits.", "service_trauma_clinic"),
	QuestModels.QuestBranchChoice.new("choice_workshop_expansion", "Expand Reclamation Heavy Workshop", "Expands the salvage workshop with metal presses and recycling lines.", "Barik gets the ward's crews and supplies. The clinic waits.", "service_salvage_press")
	], QuestModels.QuestReward.new(200, 300)
	))
	# ── Phase 2 Urban District Quests ─────────────────────────────────────
	# Downtown Core (6)
	list.append(QuestModels.QuestDefinition.new("quest_dt_01", "Neon Heartbeat", "Tap into the high-voltage commercial power spine to re-energize the Underworks.", 6, QuestModels.QuestCategory.DISTRICT, 5, "", "", [ QuestModels.QuestObjective.new("obj_dt01_1", "Speak with Dr. Elena Vance in the Underworks.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(76010, 44010, 1), 14), QuestModels.QuestObjective.new("obj_dt01_2", "Splice commercial conduit.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(76080, 44040, 1), 12), QuestModels.QuestObjective.new("obj_dt01_3", "Defend the splice team from Cronos patrol drones.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(76050, 44020, 1), 22) ],
	[], QuestModels.QuestReward.new(120, 180)))
	list.append(QuestModels.QuestDefinition.new("quest_dt_02", "Shadows on the Glass", "Track corporate data runners through the neon-lit commercial skyways.", 6, QuestModels.QuestCategory.DISTRICT, 5, "quest_dt_01", "", [ QuestModels.QuestObjective.new("obj_dt02_1", "Intercept courier route at Neon Market.", QuestModels.ObjectiveType.INVESTIGATE, WorldPoint.new(76200, 44150), 14), QuestModels.QuestObjective.new("obj_dt02_2", "Extract encrypted flight ledger.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(76180, 44120), 12), QuestModels.QuestObjective.new("obj_dt02_3", "Evade corporate enforcers.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(76220, 44180), 20) ],
	[], QuestModels.QuestReward.new(160, 240, null, "gadget_emp_disruptor")))
	list.append(QuestModels.QuestDefinition.new("quest_dt_03", "The High-Rise Pact", "Broker an alliance between civilian shelters and rooftop black market syndicates.", 6, QuestModels.QuestCategory.DISTRICT, 5, "quest_dt_02", "", [ QuestModels.QuestObjective.new("obj_dt03_1", "Convene summit on Skyline Terrace.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(76100, 43800, 1), 16), QuestModels.QuestObjective.new("obj_dt03_2", "Decide the civic resource priority.", QuestModels.ObjectiveType.MAKE_CONSEQUENTIAL_CHOICE, WorldPoint.new(76100, 43800, 1), 16), QuestModels.QuestObjective.new("obj_dt03_3", "Seal the charter.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(76100, 43800, 1), 16) ], [ QuestModels.QuestBranchChoice.new("choice_dt_shelters", "Fund Civilian Underworks Shelters", "Rebuilds drainage refuges into reinforced civilian habitats.", "Underworks shelters gain automated medical terminals.", "service_underworks_habs"), QuestModels.QuestBranchChoice.new("choice_dt_blackmarket", "Empower Skyline Black Market", "Permits syndicates to run black-market trade across the upper catwalks.", "Skyline merchants stock rare operative upgrade matrices.", "service_skyline_bazaar") ], QuestModels.QuestReward.new(220, 320)))
	# Eastlight Harbor (7)
	list.append(QuestModels.QuestDefinition.new("quest_hb_01", "Salt and Silt", "Clear naval mines blocking civilian fishing trawlers in the outer harbor.", 7, QuestModels.QuestCategory.DISTRICT, 7, "", "", [ QuestModels.QuestObjective.new("obj_hb01_1", "Consult Captain Maro at the customs pier.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(108010, 44010), 14), QuestModels.QuestObjective.new("obj_hb01_2", "Disarm floating magnetic mine.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(108150, 43850), 16), QuestModels.QuestObjective.new("obj_hb01_3", "Destroy torpedo drones.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(108180, 43880), 24) ],
	[], QuestModels.QuestReward.new(120, 180)))
	list.append(QuestModels.QuestDefinition.new("quest_hb_02", "Gantry Infiltration", "Reprogram cargo cranes to move containerized medical supplies.", 7, QuestModels.QuestCategory.DISTRICT, 7, "quest_hb_01", "", [ QuestModels.QuestObjective.new("obj_hb02_1", "Ascend cargo gantry controls.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(107900, 44200), 14), QuestModels.QuestObjective.new("obj_hb02_2", "Override container sorting logic.", QuestModels.ObjectiveType.INVESTIGATE, WorldPoint.new(107920, 44230), 12), QuestModels.QuestObjective.new("obj_hb02_3", "Repel wharf security guards.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(107880, 44180), 20) ],
	[], QuestModels.QuestReward.new(160, 240, "mod_courier_booster")))
	list.append(QuestModels.QuestDefinition.new("quest_hb_03", "Tide of Change", "Determine harbor reconstruction: restore the public ferry network or construct fortified sea bastions.", 7, QuestModels.QuestCategory.DISTRICT, 7, "quest_hb_02", "", [ QuestModels.QuestObjective.new("obj_hb03_1", "Meet dockworker delegation at crane pier.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(108250, 44100), 16), QuestModels.QuestObjective.new("obj_hb03_2", "Choose the harbor development plan.", QuestModels.ObjectiveType.MAKE_CONSEQUENTIAL_CHOICE, WorldPoint.new(108250, 44100), 16), QuestModels.QuestObjective.new("obj_hb03_3", "Ratify maritime agreement.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(108250, 44100), 16) ], [ QuestModels.QuestBranchChoice.new("choice_hb_ferry", "Restore Civilian Ferry Network", "Deploys high-speed civilian ferries connecting coastal districts.", "Water transit speed increased by 25%.", "service_public_ferry"), QuestModels.QuestBranchChoice.new("choice_hb_bastion", "Build Naval Gun Bastions", "Mounts automated coastal artillery to deny corporate gunboats.", "Coastal artillery shells hostile gunboats automatically.", "service_naval_bastion") ], QuestModels.QuestReward.new(220, 320)))
	# Citadel Ring (10)
	list.append(QuestModels.QuestDefinition.new("quest_ct_01", "Breaching the Aegis", "Disable automated scanner pylons protecting the outer perimeter of the Citadel.", 10, QuestModels.QuestCategory.DISTRICT, 4, "", "", [ QuestModels.QuestObjective.new("obj_ct01_1", "Report to Commander Locke at Outpost Delta.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(76010, 76010), 14), QuestModels.QuestObjective.new("obj_ct01_2", "Sever sensor feed to radar pylon.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(76250, 75850), 12), QuestModels.QuestObjective.new("obj_ct01_3", "Neutralize automated sentry turrets.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(76220, 75820), 22) ],
	[], QuestModels.QuestReward.new(120, 180)))
	list.append(QuestModels.QuestDefinition.new("quest_ct_02", "Signal in the Static", "Transmit decrypted rebel propaganda from the high broadcast array.", 10, QuestModels.QuestCategory.DISTRICT, 4, "quest_ct_01", "", [ QuestModels.QuestObjective.new("obj_ct02_1", "Meet Lyra at the spire lookout.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(76250, 75850), 14), QuestModels.QuestObjective.new("obj_ct02_2", "Align broadcast transmitter dish.", QuestModels.ObjectiveType.INVESTIGATE, WorldPoint.new(76270, 75870), 12), QuestModels.QuestObjective.new("obj_ct02_3", "Defend broadcast until uplink completes.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(76240, 75840), 24) ],
	[], QuestModels.QuestReward.new(160, 240, null, "gadget_decoy_emitter")))
	list.append(QuestModels.QuestDefinition.new("quest_ct_03", "Fallen Crown", "Decide the fate of the captured military garrison: convert to hospital or repurpose as weapons testing bunker.", 10, QuestModels.QuestCategory.DISTRICT, 4, "quest_ct_02", "", [ QuestModels.QuestObjective.new("obj_ct03_1", "Inspect garrison grounds with Locke.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(76150, 76300), 16), QuestModels.QuestObjective.new("obj_ct03_2", "Determine garrison charter.", QuestModels.ObjectiveType.MAKE_CONSEQUENTIAL_CHOICE, WorldPoint.new(76150, 76300), 16), QuestModels.QuestObjective.new("obj_ct03_3", "Execute directive.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(76150, 76300), 16) ], [ QuestModels.QuestBranchChoice.new("choice_ct_hospital", "Convert to Resistance Trauma Center", "Creates a massive medical staging hospital.", "Hero spark generation rate increased by 10%.", "service_garrison_hospital"), QuestModels.QuestBranchChoice.new("choice_ct_armory", "Repurpose as Ordnance Foundry", "Converts heavy armor bays into custom weapon modification stations.", "Unlocks military prototype weapon attachments.", "service_ordnance_foundry") ], QuestModels.QuestReward.new(220, 320)))
	# Rustrail Belt (13)
	list.append(QuestModels.QuestDefinition.new("quest_rr_01", "Sparks on the Track", "Clear rusted locomotives blocking vital supply transit through the Rustrail concourse.", 13, QuestModels.QuestCategory.DISTRICT, 3, "", "", [ QuestModels.QuestObjective.new("obj_rr01_1", "Confer with Foreman Briggs at the switchyard.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(44010, 108010), 14), QuestModels.QuestObjective.new("obj_rr01_2", "Release manual track brakes.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(43850, 108200), 14), QuestModels.QuestObjective.new("obj_rr01_3", "Eliminate scrap scavenger ambush.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(43880, 108220), 20) ],
	[], QuestModels.QuestReward.new(120, 180)))
	list.append(QuestModels.QuestDefinition.new("quest_rr_02", "Heavy Freight", "Escort an armored reclamation train carrying vital reactor shielding.", 13, QuestModels.QuestCategory.DISTRICT, 3, "quest_rr_01", "", [ QuestModels.QuestObjective.new("obj_rr02_1", "Mount the freight engine platform.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(44180, 107900), 14), QuestModels.QuestObjective.new("obj_rr02_2", "Deliver shielding core to maintenance bay.", QuestModels.ObjectiveType.DELIVER_PAYLOAD, WorldPoint.new(44220, 107940), 16), QuestModels.QuestObjective.new("obj_rr02_3", "Repel corporate rail-raiders.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(44190, 107910), 22) ],
	[], QuestModels.QuestReward.new(160, 240, "mod_hull_reinforce")))
	list.append(QuestModels.QuestDefinition.new("quest_rr_03", "Iron Arteries", "Decide Rustrail reconstruction: prioritize high-speed armored transit or expand civilian trade trains.", 13, QuestModels.QuestCategory.DISTRICT, 3, "quest_rr_02", "", [ QuestModels.QuestObjective.new("obj_rr03_1", "Gather rail union heads at the roundhouse.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(44300, 108150), 16), QuestModels.QuestObjective.new("obj_rr03_2", "Select the transit expansion policy.", QuestModels.ObjectiveType.MAKE_CONSEQUENTIAL_CHOICE, WorldPoint.new(44300, 108150), 16), QuestModels.QuestObjective.new("obj_rr03_3", "Sign the union agreement.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(44300, 108150), 16) ], [ QuestModels.QuestBranchChoice.new("choice_rr_armored", "Armored Rapid Strike Trains", "Deploys high-speed trains that suppress enemy road patrols.", "Road patrols along rail lines are disabled.", "service_armored_express"), QuestModels.QuestBranchChoice.new("choice_rr_freight", "Civilian Cargo Caravans", "Opens trade cars for inter-district merchants.", "Increases city credits earned from all regional challenges by 20%.", "service_merchant_freight") ], QuestModels.QuestReward.new(220, 320)))
	# Foundry Basin (14)
	list.append(QuestModels.QuestDefinition.new("quest_fd_01", "Molten Metal", "Reopen the geothermal coolant bypass valves to prevent a critical slag explosion.", 14, QuestModels.QuestCategory.DISTRICT, 7, "", "", [ QuestModels.QuestObjective.new("obj_fd01_1", "Meet Master Cho at the Foundry Hub.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(76010, 108010, 2), 14), QuestModels.QuestObjective.new("obj_fd01_2", "Vent primary steam exhaust stack.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(75850, 107900), 14), QuestModels.QuestObjective.new("obj_fd01_3", "Destroy automated coolant drones.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(75870, 107930), 20) ],
	[], QuestModels.QuestReward.new(120, 180)))
	list.append(QuestModels.QuestDefinition.new("quest_fd_02", "Tempered Will", "Forge high-tensile armor plates for resistance field operatives.", 14, QuestModels.QuestCategory.DISTRICT, 7, "quest_fd_01", "", [ QuestModels.QuestObjective.new("obj_fd02_1", "Deliver rare alloy ingots to crucible.", QuestModels.ObjectiveType.DELIVER_PAYLOAD, WorldPoint.new(76200, 108150), 14), QuestModels.QuestObjective.new("obj_fd02_2", "Operate hydraulic forging press.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(76220, 108170), 12), QuestModels.QuestObjective.new("obj_fd02_3", "Defend crucible from saboteurs.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(76130, 107830), 24) ],
	[], QuestModels.QuestReward.new(160, 240, "mod_thermal_sink")))
	list.append(QuestModels.QuestDefinition.new("quest_fd_03", "Fire and Slag", "Decide Foundry reconstruction: dedicate furnaces to armor fabrication or convert thermal vents to clean geothermal power.", 14, QuestModels.QuestCategory.DISTRICT, 7, "quest_fd_02", "", [ QuestModels.QuestObjective.new("obj_fd03_1", "Convene with smelter guildmasters.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(76100, 107800), 16), QuestModels.QuestObjective.new("obj_fd03_2", "Decide the thermal production directive.", QuestModels.ObjectiveType.MAKE_CONSEQUENTIAL_CHOICE, WorldPoint.new(76100, 107800), 16), QuestModels.QuestObjective.new("obj_fd03_3", "Authorize furnace conversion.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(76100, 107800), 16) ], [ QuestModels.QuestBranchChoice.new("choice_fd_armor", "Dedicated Heavy Armor Plant", "Maximizes military armor synthesis.", "Operative shield maximum capacity increased by 10%.", "service_heavy_armor_works"), QuestModels.QuestBranchChoice.new("choice_fd_power", "Geothermal Clean Energy Grid", "Supplies free geothermal power to residential districts.", "Reduces fast travel recharge cost to 0 credits.", "service_clean_power_grid") ], QuestModels.QuestReward.new(220, 320)))
	# Phase 3 natural and coastal district quests (27 quests: 9 regions x 3)
	for r in NATURAL_REGIONS:
		var region_name: String = WorldCatalog.regions()[r].name
		var c := _region_center(r)
		var bx := c.x
		var by := c.y
		var min_mission := clampi(r, 1, 11)
		list.append(QuestModels.QuestDefinition.new("quest_r%d_01" % r, "%s: First Awakening" % region_name,
			"Reactivate vital resistance infrastructure and clear sentinel relays across %s." % region_name,
			r, QuestModels.QuestCategory.DISTRICT, min_mission, "", "",
			[
				QuestModels.QuestObjective.new("obj_r%d01_1" % r, "Inspect relay node in %s." % region_name, QuestModels.ObjectiveType.INTERACT, WorldPoint.new(bx, by - 6000), 14),
				QuestModels.QuestObjective.new("obj_r%d01_2" % r, "Repair damaged power conduit.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(bx + 50, by - 5950), 12),
				QuestModels.QuestObjective.new("obj_r%d01_3" % r, "Neutralize sentinel security drones.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(bx, by - 6000), 20)
			],
			[], QuestModels.QuestReward.new(120, 180)))
		list.append(QuestModels.QuestDefinition.new("quest_r%d_02" % r, "%s: Deep Discovery" % region_name,
			"Uncover hidden civilian archival telemetry and defend extraction points in %s." % region_name,
			r, QuestModels.QuestCategory.DISTRICT, min_mission, "quest_r%d_01" % r, "",
			[
				QuestModels.QuestObjective.new("obj_r%d02_1" % r, "Meet local resistance contact.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(bx + 6000, by), 14),
				QuestModels.QuestObjective.new("obj_r%d02_2" % r, "Recover encrypted data drive.", QuestModels.ObjectiveType.INVESTIGATE, WorldPoint.new(bx + 6050, by + 50), 12),
				QuestModels.QuestObjective.new("obj_r%d02_3" % r, "Repel machine reinforcement skiff.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(bx + 6000, by), 22)
			],
			[], QuestModels.QuestReward.new(160, 240, "mod_kinetic_coil")))
		list.append(QuestModels.QuestDefinition.new("quest_r%d_03" % r, "%s: Consequential Path" % region_name,
			"Gather local community elders to decide the lasting reconstruction charter of %s." % region_name,
			r, QuestModels.QuestCategory.DISTRICT, min_mission, "quest_r%d_02" % r, "",
			[
				QuestModels.QuestObjective.new("obj_r%d03_1" % r, "Assemble local leaders at South Promontory.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(bx, by + 6000), 16),
				QuestModels.QuestObjective.new("obj_r%d03_2" % r, "Choose district reconstruction priority.", QuestModels.ObjectiveType.MAKE_CONSEQUENTIAL_CHOICE, WorldPoint.new(bx, by + 6000), 16),
				QuestModels.QuestObjective.new("obj_r%d03_3" % r, "Confirm the regional reconstruction directive.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(bx, by + 6000), 16)
			],
			[
				QuestModels.QuestBranchChoice.new("choice_r%d_civic" % r, "Civilian Care & Infrastructure in %s" % region_name, "Restores clinics and living shelters; grants regional service discounts.", "Civilian infrastructure is restored, lowering vendor costs.", "service_r%d_civic" % r),
				QuestModels.QuestBranchChoice.new("choice_r%d_military" % r, "Fortified Defense Perimeter in %s" % region_name, "Deploys automated barrier turrets and shock sentries to repel incursions.", "Fortified defenses repel hostile patrols across the district.", "service_r%d_defense" % r)
			],
			QuestModels.QuestReward.new(220, 320)))

	# 12 operative personal episodes (6 operatives x 2 episodes)
	var operative_ids := ["Cyber Shogun", "Surya Prime", "Oceanus", "Mirage Blade", "Apex Titan", "Aura Phoenicia"]
	var op_short_tags := ["shogun", "surya", "oceanus", "mirage", "apex", "aura"]
	var ep1_titles := ["Blade of Kurogane", "Solar Bulwark", "Tides of Vaea", "Phantom Daggers", "Kinetic Breaker", "Prismatic Resonance"]
	var ep2_titles := ["Honor Among Cinders", "Dawn's Radiance", "Tides of Memory", "Veil of Sand", "Iron Sovereign", "Harmonic Chorus"]
	var ep_regions := [5, 8, 5, 6, 13, 0]
	for i in 6:
		var hero: String = operative_ids[i]
		var tag: String = op_short_tags[i]
		var region: int = ep_regions[i]
		var c := _region_center(region)
		var bx := c.x
		var by := c.y
		var region_name: String = WorldCatalog.regions()[region].name
		# Slice episodes sit inside the hostile palace pocket; the generic anchor is outside every pocket.
		var anchor := WorldPoint.new(44300, 43850) if i == 0 else WorldPoint.new(44210, 43840) if i == 2 else WorldPoint.new(bx + 200, by - 200)
		list.append(QuestModels.QuestDefinition.new("quest_op_%s" % tag, "%s: %s" % [hero, ep1_titles[i]],
			"%s undertakes a personal mission to recover lost operative battle telemetry in %s." % [hero, region_name],
			region, QuestModels.QuestCategory.OPERATIVE, 1 + (i % 3), "", hero,
			[
				QuestModels.QuestObjective.new("obj_op_%d_1" % i, "Visit the operative memorial shrine.", QuestModels.ObjectiveType.INTERACT, anchor, 14),
				QuestModels.QuestObjective.new("obj_op_%d_2" % i, "Defeat hostile scavengers targeting the site.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, anchor, 20),
				QuestModels.QuestObjective.new("obj_op_%d_3" % i, "Synchronize with personal legacy datacore.", QuestModels.ObjectiveType.INVESTIGATE, anchor, 12)
			],
			[], QuestModels.QuestReward.new(150, 250, "mod_thermal_sink")))
		list.append(QuestModels.QuestDefinition.new("quest_op_%s_2" % tag, "%s: %s" % [hero, ep2_titles[i]],
			"%s masters their signature technique and defends civilian survivors in Region %d." % [hero, region],
			region, QuestModels.QuestCategory.OPERATIVE, 3 + (i % 3), "quest_op_%s" % tag, hero,
			[
				QuestModels.QuestObjective.new("obj_op2_%d_1" % i, "Locate the embattled survivor camp.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(bx - 300, by + 300), 14),
				QuestModels.QuestObjective.new("obj_op2_%d_2" % i, "Overcome elite machine purge hunters.", QuestModels.ObjectiveType.DEFEAT_HOSTILES, WorldPoint.new(bx - 300, by + 300), 24),
				QuestModels.QuestObjective.new("obj_op2_%d_3" % i, "Seal the defensive gateway.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(bx - 300, by + 300), 12)
			],
			[], QuestModels.QuestReward.new(200, 300, "mod_aegis_plating")))

	# 12 faction quests (4 organizations x 3 quests)
	# Civic Recovery Network
	list.append(QuestModels.QuestDefinition.new("quest_crn_01", "Field Dressing", "Supply field triage kits to civilian shelters.", 9, QuestModels.QuestCategory.FACTION, 2, "", "", [ QuestModels.QuestObjective.new("obj_crn1", "Deliver medical supplies.", QuestModels.ObjectiveType.DELIVER_PAYLOAD, WorldPoint.new(44000, 76000), 14) ],
	[], QuestModels.QuestReward.new(120, 180, "", "", DistrictState.FACTION_CIVIC_RECOVERY, 60)))
	list.append(QuestModels.QuestDefinition.new("quest_crn_02", "Structural Integrity", "Reinforce residential foundation pillars in Underworks.", 6, QuestModels.QuestCategory.FACTION, 5, "quest_crn_01", "", [ QuestModels.QuestObjective.new("obj_crn2", "Weld support jacks.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(76000, 44000, 1), 14) ],
	[], QuestModels.QuestReward.new(150, 250, "", "", DistrictState.FACTION_CIVIC_RECOVERY, 80)))
	list.append(QuestModels.QuestDefinition.new("quest_crn_03", "Sanctuary Charter", "Unify all regional safehouses into a protective sanctuary network.", 5, QuestModels.QuestCategory.FACTION, 5, "quest_crn_02", "", [ QuestModels.QuestObjective.new("obj_crn3", "Ratify sanctuary charter.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(44020, 44015), 14) ],
	[], QuestModels.QuestReward.new(200, 350, "mod_civic_nanobound", "", DistrictState.FACTION_CIVIC_RECOVERY, 120)))
	# Independent Couriers
	list.append(QuestModels.QuestDefinition.new("quest_cou_01", "Express Run", "Complete high-speed courier delivery across the industrial arterial corridor.", 13, QuestModels.QuestCategory.FACTION, 3, "", "", [ QuestModels.QuestObjective.new("obj_cou1", "Deliver parcel in under 90s.", QuestModels.ObjectiveType.DELIVER_PAYLOAD, WorldPoint.new(44000, 108000), 14) ],
	[], QuestModels.QuestReward.new(120, 180, "", "", DistrictState.FACTION_INDEPENDENT_COURIERS, 60)))
	list.append(QuestModels.QuestDefinition.new("quest_cou_02", "Signal Beacons", "Deploy waypoint beacons along the harbor waterways.", 7, QuestModels.QuestCategory.FACTION, 7, "quest_cou_01", "", [ QuestModels.QuestObjective.new("obj_cou2", "Plant navigation beacons.", QuestModels.ObjectiveType.INVESTIGATE, WorldPoint.new(108000, 44000), 14) ],
	[], QuestModels.QuestReward.new(150, 250, "", "", DistrictState.FACTION_INDEPENDENT_COURIERS, 80)))
	list.append(QuestModels.QuestDefinition.new("quest_cou_03", "The Open Road", "Dismantle automated security tollgate on the coastal expressway.", 7, QuestModels.QuestCategory.FACTION, 7, "quest_cou_02", "", [ QuestModels.QuestObjective.new("obj_cou3", "Destroy barrier capacitor.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(108250, 44100), 14) ],
	[], QuestModels.QuestReward.new(200, 350, "mod_courier_booster", "", DistrictState.FACTION_INDEPENDENT_COURIERS, 120)))
	# Reclamation Guild
	list.append(QuestModels.QuestDefinition.new("quest_rec_01", "Scrap Tithe", "Recover intact servo-actuators from the Foundry slag channels.", 14, QuestModels.QuestCategory.FACTION, 7, "", "", [ QuestModels.QuestObjective.new("obj_rec1", "Recover servo components.", QuestModels.ObjectiveType.INVESTIGATE, WorldPoint.new(76000, 108000, 2), 14) ],
	[], QuestModels.QuestReward.new(120, 180, "", "", DistrictState.FACTION_RECLAMATION_GUILD, 60)))
	list.append(QuestModels.QuestDefinition.new("quest_rec_02", "Reverse Engineered", "Calibrate modular component workbench at Rustrail depot.", 13, QuestModels.QuestCategory.FACTION, 3, "quest_rec_01", "", [ QuestModels.QuestObjective.new("obj_rec2", "Calibrate laser workbench.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(44180, 107900), 14) ],
	[], QuestModels.QuestReward.new(150, 250, "", "", DistrictState.FACTION_RECLAMATION_GUILD, 80)))
	list.append(QuestModels.QuestDefinition.new("quest_rec_03", "Heavy Reclamation", "Reclaim corporate smelting core blueprints and install them in the Foundry.", 14, QuestModels.QuestCategory.FACTION, 7, "quest_rec_02", "", [ QuestModels.QuestObjective.new("obj_rec3", "Secure smelting schematics.", QuestModels.ObjectiveType.INVESTIGATE, WorldPoint.new(76220, 108170), 14) ],
	[], QuestModels.QuestReward.new(200, 350, "mod_reclamation_mesh", "", DistrictState.FACTION_RECLAMATION_GUILD, 120)))
	# Free Signal Collective
	list.append(QuestModels.QuestDefinition.new("quest_fsc_01", "Ghost Frequency", "Broadcast cryptographic counter-signals through the Citadel outer array.", 10, QuestModels.QuestCategory.FACTION, 4, "", "", [ QuestModels.QuestObjective.new("obj_fsc1", "Deploy relay transmitter.", QuestModels.ObjectiveType.REPAIR_CONDUIT, WorldPoint.new(76000, 76000), 14) ],
	[], QuestModels.QuestReward.new(120, 180, "", "", DistrictState.FACTION_FREE_SIGNAL_COLLECTIVE, 60)))
	list.append(QuestModels.QuestDefinition.new("quest_fsc_02", "Memory Leak", "Recover erased history data drives from Little Tokyo archives.", 5, QuestModels.QuestCategory.FACTION, 2, "quest_fsc_01", "", [ QuestModels.QuestObjective.new("obj_fsc2", "Extract erased memory block.", QuestModels.ObjectiveType.INVESTIGATE, WorldPoint.new(44260, 43910), 14) ],
	[], QuestModels.QuestReward.new(150, 250, "", "", DistrictState.FACTION_FREE_SIGNAL_COLLECTIVE, 80)))
	list.append(QuestModels.QuestDefinition.new("quest_fsc_03", "Axiom Breaker", "Transmit master liberation sequence across the central Downtown uplink.", 6, QuestModels.QuestCategory.FACTION, 6, "quest_fsc_02", "", [ QuestModels.QuestObjective.new("obj_fsc3", "Broadcast liberation code.", QuestModels.ObjectiveType.INTERACT, WorldPoint.new(76100, 43800, 1), 14) ],
	[], QuestModels.QuestReward.new(200, 350, "mod_free_signal_tuner", "", DistrictState.FACTION_FREE_SIGNAL_COLLECTIVE, 120)))
	_quests = list
	return _quests


## Regional challenges (48: 3 per region, 16 regions).
static func challenges() -> Array:
	if not _challenges.is_empty():
		return _challenges
	var list: Array = []
	# Little Tokyo (5)
	list.append(WorldContentModels.RegionalChallenge.new("chal_ok_race", "Lantern Mile Sprint", 5, WorldContentModels.ChallengeType.RACE, WorldPoint.new(44020, 44030), 45.0, 60.0, 100, 150))
	list.append(WorldContentModels.RegionalChallenge.new("chal_ok_puzzle", "Palace Wall Ascension", 5, WorldContentModels.ChallengeType.OPERATIVE_PUZZLE, WorldPoint.new(44260, 43920), 40.0, 55.0, 100, 150))
	list.append(WorldContentModels.RegionalChallenge.new("chal_ok_trail", "Shrine Garden Circuit", 5, WorldContentModels.ChallengeType.DISCOVERY_TRAIL, WorldPoint.new(44160, 44360), 90.0, 120.0, 100, 150))
	# Concrete Wards (9)
	list.append(WorldContentModels.RegionalChallenge.new("chal_cw_race", "Rainline Viaduct Sprint", 9, WorldContentModels.ChallengeType.RACE, WorldPoint.new(43760, 76220), 35.0, 50.0, 100, 150))
	list.append(WorldContentModels.RegionalChallenge.new("chal_cw_puzzle", "Magnetic Conduit Coupling", 9, WorldContentModels.ChallengeType.OPERATIVE_PUZZLE, WorldPoint.new(44290, 75920), 45.0, 65.0, 100, 150))
	list.append(WorldContentModels.RegionalChallenge.new("chal_cw_trail", "Echoes of the Wards Trail", 9, WorldContentModels.ChallengeType.DISCOVERY_TRAIL, WorldPoint.new(44140, 76340), 90.0, 120.0, 100, 150))
	# Downtown Core (6)
	list.append(WorldContentModels.RegionalChallenge.new("chal_dt_race", "Skyline Highway Sprint", 6, WorldContentModels.ChallengeType.RACE, WorldPoint.new(76020, 44030), 40.0, 55.0, 100, 150))
	list.append(WorldContentModels.RegionalChallenge.new("chal_dt_puzzle", "Underworks Circuit Alignment", 6, WorldContentModels.ChallengeType.OPERATIVE_PUZZLE, WorldPoint.new(75860, 43920), 45.0, 60.0, 100, 150))
	list.append(WorldContentModels.RegionalChallenge.new("chal_dt_trail", "Neon Ghost Trail", 6, WorldContentModels.ChallengeType.DISCOVERY_TRAIL, WorldPoint.new(76120, 43820), 90.0, 120.0, 100, 150))
	# Eastlight Harbor (7)
	list.append(WorldContentModels.RegionalChallenge.new("chal_hb_race", "Harbor Canal Boat Slalom", 7, WorldContentModels.ChallengeType.RACE, WorldPoint.new(108160, 43860), 45.0, 60.0, 100, 150))
	list.append(WorldContentModels.RegionalChallenge.new("chal_hb_puzzle", "Tidal Crane Girders", 7, WorldContentModels.ChallengeType.OPERATIVE_PUZZLE, WorldPoint.new(108260, 44120), 40.0, 55.0, 100, 150))
	list.append(WorldContentModels.RegionalChallenge.new("chal_hb_trail", "Sunken Cargo Log", 7, WorldContentModels.ChallengeType.DISCOVERY_TRAIL, WorldPoint.new(107920, 44220), 90.0, 120.0, 100, 150))
	# Citadel Ring (10)
	list.append(WorldContentModels.RegionalChallenge.new("chal_ct_race", "Perimeter Barricade Run", 10, WorldContentModels.ChallengeType.RACE, WorldPoint.new(76020, 76030), 40.0, 55.0, 100, 150))
	list.append(WorldContentModels.RegionalChallenge.new("chal_ct_puzzle", "Aegis Sensor Override", 10, WorldContentModels.ChallengeType.OPERATIVE_PUZZLE, WorldPoint.new(75820, 76170), 50.0, 70.0, 100, 150))
	list.append(WorldContentModels.RegionalChallenge.new("chal_ct_trail", "Silent Ramparts Observation", 10, WorldContentModels.ChallengeType.DISCOVERY_TRAIL, WorldPoint.new(76160, 76320), 90.0, 120.0, 100, 150))
	# Rustrail Belt (13)
	list.append(WorldContentModels.RegionalChallenge.new("chal_rr_race", "Locomotive Siding Time Trial", 13, WorldContentModels.ChallengeType.RACE, WorldPoint.new(44020, 108030), 42.0, 58.0, 100, 150))
	list.append(WorldContentModels.RegionalChallenge.new("chal_rr_puzzle", "Switchyard Turntable Puzzle", 13, WorldContentModels.ChallengeType.OPERATIVE_PUZZLE, WorldPoint.new(43860, 108220), 45.0, 65.0, 100, 150))
	list.append(WorldContentModels.RegionalChallenge.new("chal_rr_trail", "Iron Memory Archive Trail", 13, WorldContentModels.ChallengeType.DISCOVERY_TRAIL, WorldPoint.new(44310, 108170), 90.0, 120.0, 100, 150))
	# Foundry Basin (14)
	list.append(WorldContentModels.RegionalChallenge.new("chal_fd_race", "Thermal Vent Scramble", 14, WorldContentModels.ChallengeType.RACE, WorldPoint.new(76020, 108030), 38.0, 52.0, 100, 150))
	list.append(WorldContentModels.RegionalChallenge.new("chal_fd_puzzle", "Molten Siphon Alignment", 14, WorldContentModels.ChallengeType.OPERATIVE_PUZZLE, WorldPoint.new(75860, 107920), 45.0, 60.0, 100, 150))
	list.append(WorldContentModels.RegionalChallenge.new("chal_fd_trail", "Crucible Inscription Trail", 14, WorldContentModels.ChallengeType.DISCOVERY_TRAIL, WorldPoint.new(76120, 107820), 90.0, 120.0, 100, 150))
	# Natural & Coastal Regions (0, 1, 2, 3, 4, 8, 11, 12, 15)
	# Natural and coastal regions (0, 1, 2, 3, 4, 8, 11, 12, 15)
	for r in NATURAL_REGIONS:
		var region_name: String = WorldCatalog.regions()[r].name
		var c := _region_center(r)
		var bx := c.x
		var by := c.y
		list.append(WorldContentModels.RegionalChallenge.new("chal_r%d_race" % r, "%s Speed Trial" % region_name, r, WorldContentModels.ChallengeType.RACE, WorldPoint.new(bx, by), 40.0, 55.0, 100, 150))
		list.append(WorldContentModels.RegionalChallenge.new("chal_r%d_puzzle" % r, "%s Traversal Puzzle" % region_name, r, WorldContentModels.ChallengeType.OPERATIVE_PUZZLE, WorldPoint.new(bx, by - 6000), 45.0, 65.0, 100, 150))
		list.append(WorldContentModels.RegionalChallenge.new("chal_r%d_trail" % r, "%s Discovery Trail" % region_name, r, WorldContentModels.ChallengeType.DISCOVERY_TRAIL, WorldPoint.new(bx, by + 6000), 90.0, 120.0, 100, 150))
	_challenges = list
	return _challenges


## Replayable side operations (16: 1 per region).
static func side_operations() -> Array:
	if _side_operations.is_empty():
		_side_operations = [
			WorldContentModels.SideOperationDefinition.new("side_op_highland_monastery", "Highland Monastery Breach", "Infiltration & Defense", 0, WorldPoint.new(12020, 12015), "res://scenes/world/side_ops/highland_monastery_op.tscn", 150, 200),
			WorldContentModels.SideOperationDefinition.new("side_op_floodgate_sluice", "Reservoir Sluice Defense", "Sabotage & Defense", 1, WorldPoint.new(44025, 12020), "res://scenes/gameplay/floodgate_sluice_op.tscn", 150, 200),
			WorldContentModels.SideOperationDefinition.new("side_op_storm_observatory", "Storm Observatory Raid", "High-Altitude Assault", 2, WorldPoint.new(76020, 12015), "res://scenes/gameplay/storm_observatory_op.tscn", 150, 200),
			WorldContentModels.SideOperationDefinition.new("side_op_beacon_shoals", "Beacon Shoals Intercept", "Coastal Amphibious Assault", 3, WorldPoint.new(108025, 12020), "res://scenes/world/side_ops/beacon_shoals_op.tscn", 150, 200),
			WorldContentModels.SideOperationDefinition.new("side_op_canopy_ambush", "Preserve Canopy Ambush", "Wilderness Guerrilla Strike", 4, WorldPoint.new(12020, 44015), "res://scenes/world/side_ops/canopy_ambush_op.tscn", 150, 200),
			WorldContentModels.SideOperationDefinition.new("side_op_palace_vault", "Palace Vault Reclamation", "Infiltration & Recovery", 5, WorldPoint.new(44270, 43930), "res://scenes/gameplay/palace_vault_op.tscn", 150, 200),
			WorldContentModels.SideOperationDefinition.new("side_op_data_haven", "Data Haven Infiltration", "Cyber-Infiltration & Data Extraction", 6, WorldPoint.new(75870, 43910), "res://scenes/world/side_ops/data_haven_op.tscn", 175, 250),
			WorldContentModels.SideOperationDefinition.new("side_op_harbor_slipway", "Harbor Slipway Sabotage", "Amphibious Assault & Demolition", 7, WorldPoint.new(107920, 44220), "res://scenes/world/side_ops/harbor_slipway_op.tscn", 175, 250),
			WorldContentModels.SideOperationDefinition.new("side_op_solar_station_purge", "Solar Substation Purge", "Automated Drone Defense", 8, WorldPoint.new(12020, 76015), "res://scenes/gameplay/solar_station_purge_op.tscn", 150, 200),
			WorldContentModels.SideOperationDefinition.new("side_op_viaduct_defense", "Viaduct Grid Defense", "Sabotage & Defense", 9, WorldPoint.new(43780, 76240), "res://scenes/world/side_ops/viaduct_defense_op.tscn", 150, 200),
			WorldContentModels.SideOperationDefinition.new("side_op_citadel_perimeter", "Citadel Perimeter Breach", "Heavy Assault & Radar Sabotage", 10, WorldPoint.new(76170, 76320), "res://scenes/world/side_ops/citadel_perimeter_op.tscn", 175, 250),
			WorldContentModels.SideOperationDefinition.new("side_op_tideglass_salvage", "Tideglass Salvage Extraction", "Marine Wreckage Scramble", 11, WorldPoint.new(108025, 76020), "res://scenes/world/side_ops/tideglass_salvage_op.tscn", 150, 200),
			WorldContentModels.SideOperationDefinition.new("side_op_escarpment_blade_test", "Escarpment Trial of Steel", "Martial Duel & Trial", 12, WorldPoint.new(12020, 108015), "res://scenes/world/side_ops/escarpment_blade_test_op.tscn", 150, 200),
			WorldContentModels.SideOperationDefinition.new("side_op_freight_intercept", "Freight Line Interception", "Moving Locomotive Battle & Recovery", 13, WorldPoint.new(44200, 107920), "res://scenes/world/side_ops/freight_intercept_op.tscn", 175, 250),
			WorldContentModels.SideOperationDefinition.new("side_op_smelting_core", "Smelting Core Shutdown", "Hazard Navigation & Drone Factory Sabotage", 14, WorldPoint.new(76220, 108170), "res://scenes/world/side_ops/smelting_core_op.tscn", 175, 250),
			WorldContentModels.SideOperationDefinition.new("side_op_marsh_filtration_defense", "Wetlands Filter Station Defense", "Ecological Defense & Swarm Repulsion", 15, WorldPoint.new(108020, 108015), "res://scenes/world/side_ops/marsh_filtration_defense_op.tscn", 150, 200),
		]
	return _side_operations
