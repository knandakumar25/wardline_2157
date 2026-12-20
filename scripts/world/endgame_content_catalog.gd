class_name EndgameContentCatalog
extends RefCounted
## Phase 4 endgame content: reconstruction projects, remnant incidents, archive simulations and
## operation challenge modifiers, plus the mastery rules. Port of EndgameContentCatalog.cs.

## Mastery rank of a side operation clear.
enum OperationMasteryRank { NONE, BRONZE, SILVER, GOLD, PLATINUM }


## A civic reconstruction project in a liberated district after Mission 12.
class ReconstructionTaskDefinition:
	var id: String
	var name: String
	var region_id: int
	var description: String
	var lead_faction: String
	var sparks_reward: int
	var credits_reward: int
	var unlocked_amenity: String

	## Creates a task.
	func _init(p_id: String, p_name: String, p_region: int, p_description: String, p_faction: String, p_sparks: int, p_credits: int, p_amenity: String) -> void:
		id = p_id
		name = p_name
		region_id = p_region
		description = p_description
		lead_faction = p_faction
		sparks_reward = p_sparks
		credits_reward = p_credits
		unlocked_amenity = p_amenity


## A corporate remnant threat in a liberated sector.
class RemnantIncidentDefinition:
	var id: String
	var name: String
	var region_id: int
	var threat_level: int
	var recommended_operative: String
	var sparks_reward: int
	var credits_reward: int

	## Creates an incident.
	func _init(p_id: String, p_name: String, p_region: int, p_threat: int, p_operative: String, p_sparks: int, p_credits: int) -> void:
		id = p_id
		name = p_name
		region_id = p_region
		threat_level = p_threat
		recommended_operative = p_operative
		sparks_reward = p_sparks
		credits_reward = p_credits


## A labelled tactical simulation of a pivotal historical battle.
class ArchiveSimulationDefinition:
	var id: String
	var name: String
	var operative_id: String
	var description: String
	var mutator_rule: String
	var credits_reward: int

	## Creates a simulation.
	func _init(p_id: String, p_name: String, p_operative: String, p_description: String, p_mutator: String, p_credits: int) -> void:
		id = p_id
		name = p_name
		operative_id = p_operative
		description = p_description
		mutator_rule = p_mutator
		credits_reward = p_credits


## A challenge mutator for replayable operations.
class OperationModifierDefinition:
	var id: String
	var name: String
	var description: String
	var score_multiplier: float

	## Creates a modifier.
	func _init(p_id: String, p_name: String, p_description: String, p_multiplier: float) -> void:
		id = p_id
		name = p_name
		description = p_description
		score_multiplier = p_multiplier


## Result of evaluating an operation clear.
class OperationMasteryResult:
	var operation_id: String
	var rank: OperationMasteryRank
	var base_score: int
	var final_score: int
	var credits_awarded: int
	var faction_reputation_awarded: int
	## "" when no cosmetic is unlocked.
	var unlocked_cosmetic: String

	## Creates a result.
	func _init(p_operation: String, p_rank: OperationMasteryRank, p_base: int, p_final: int, p_credits: int, p_rep: int, p_cosmetic: String) -> void:
		operation_id = p_operation
		rank = p_rank
		base_score = p_base
		final_score = p_final
		credits_awarded = p_credits
		faction_reputation_awarded = p_rep
		unlocked_cosmetic = p_cosmetic


static var _modifiers: Array = []
static var _tasks: Array = []
static var _incidents: Array = []
static var _simulations: Array = []


## The five operation challenge modifiers.
static func modifiers() -> Array:
	if _modifiers.is_empty():
		_modifiers = [
		OperationModifierDefinition.new("op_mod_ironman", "Ironman Protocol", "Single life: defeat immediately terminates the operation without checkpoints.", 1.50),
		OperationModifierDefinition.new("op_mod_overclocked", "Overclocked Mechanoids", "All enemy movement, attack frequency, and projectile speeds increased by 25%.", 1.35),
		OperationModifierDefinition.new("op_mod_glass_vanguard", "Glass Vanguard", "Operative shield capacity reduced by 50%; mobility dash cooldown reduced by 25%.", 1.30),
		OperationModifierDefinition.new("op_mod_emp_atmosphere", "EMP Atmosphere", "Tactical gadgets take double the normal time to recharge.", 1.20),
		OperationModifierDefinition.new("op_mod_axiom_protocol", "Axiom Protocol", "Combines Ironman, Overclocked, and Glass Vanguard for ultimate operational mastery.", 2.00)
		]
	return _modifiers


## The sixteen regional reconstruction tasks (one per region).
static func reconstruction_tasks() -> Array:
	if _tasks.is_empty():
		_tasks = [
		ReconstructionTaskDefinition.new("recon_cedarcrest_monastery", "Angeles Crest Monastery Restoration", 0, "Restore mountain radio relays and pilgrim shelters across the high ridges.", DistrictState.FACTION_CIVIC_RECOVERY, 3, 450, "service_mountain_transit"),
		ReconstructionTaskDefinition.new("recon_cloudstep_sluice", "Castaic Aqueduct Sluice Modernization", 1, "Automate reservoir spillways to supply clean drinking water downstream.", DistrictState.FACTION_RECLAMATION_GUILD, 3, 450, "service_automated_boat_charging"),
		ReconstructionTaskDefinition.new("recon_stormbreak_lightning", "San Gabriel Grid Grounding", 2, "Repair high-altitude lightning grounding pylons to safeguard alpine communities.", DistrictState.FACTION_RECLAMATION_GUILD, 3, 450, "service_weather_radar"),
		ReconstructionTaskDefinition.new("recon_northlight_beacon", "Malibu Coastal Beacon Lighthouse", 3, "Reconstruct maritime lighthouse beacon to guide coastal civilian supply boats.", DistrictState.FACTION_INDEPENDENT_COURIERS, 3, 450, "service_coastal_ferry"),
		ReconstructionTaskDefinition.new("recon_cedarwild_sanctuary", "Topanga Canyon Flora Nursery", 4, "Establish native botanical nursery to heal canyon tracts damaged by machine fires.", DistrictState.FACTION_CIVIC_RECOVERY, 3, 450, "service_herbal_refinery"),
		ReconstructionTaskDefinition.new("recon_old_kyoto_lanterns", "Little Tokyo Lantern Preservation", 5, "Restore the historic street lanterns and rebuild the community artisan pavilion.", DistrictState.FACTION_CIVIC_RECOVERY, 3, 500, "service_lantern_sanctuary"),
		ReconstructionTaskDefinition.new("recon_downtown_transit", "Underworks Subway Reopening", 6, "Reopen the central transit concourse connecting underground safe zones to the street.", DistrictState.FACTION_INDEPENDENT_COURIERS, 3, 500, "service_subway_express"),
		ReconstructionTaskDefinition.new("recon_harbor_slipways", "San Pedro Slipway Renewal", 7, "Refit automated cranes to handle humanitarian food and medical cargo shipments.", DistrictState.FACTION_INDEPENDENT_COURIERS, 3, 500, "service_deepwater_freight"),
		ReconstructionTaskDefinition.new("recon_solar_belt_harvest", "Photovoltaic Array Alignment", 8, "Recalibrate two square kilometers of solar collectors to power rural homes.", DistrictState.FACTION_RECLAMATION_GUILD, 3, 450, "service_solar_rapid_charge"),
		ReconstructionTaskDefinition.new("recon_concrete_wards_clinic", "LA River Viaduct Trauma Center", 9, "Expand Sub-Viaduct Shelter 04 into a full-scale regional surgical hospital.", DistrictState.FACTION_CIVIC_RECOVERY, 3, 500, "service_advanced_prosthetics"),
		ReconstructionTaskDefinition.new("recon_citadel_reclamation", "Century Citadel Academy", 10, "Transform the former corporate military perimeter into a free public university.", DistrictState.FACTION_FREE_SIGNAL_COLLECTIVE, 3, 500, "service_cyber_research_lab"),
		ReconstructionTaskDefinition.new("recon_tideglass_desalination", "Santa Monica Desalination Plant", 11, "Construct passive solar desalination tanks using reclaimed titanium plates.", DistrictState.FACTION_RECLAMATION_GUILD, 3, 450, "service_water_barter_depot"),
		ReconstructionTaskDefinition.new("recon_kurogane_forge", "Ancestral Blade Monument", 12, "Erect a memorial to fallen resistance fighters and reopen traditional sword forges.", DistrictState.FACTION_FREE_SIGNAL_COLLECTIVE, 3, 450, "service_master_sharpening"),
		ReconstructionTaskDefinition.new("recon_rustrail_commuter", "Alameda Passenger Locomotive", 13, "Convert armored corporate cargo trains into high-speed civilian passenger rail.", DistrictState.FACTION_INDEPENDENT_COURIERS, 3, 500, "service_intercity_passenger_rail"),
		ReconstructionTaskDefinition.new("recon_foundry_geothermal", "Vernon Geothermal Turbine", 14, "Convert molten smelting furnaces into closed-loop clean geothermal energy plants.", DistrictState.FACTION_RECLAMATION_GUILD, 3, 500, "service_foundry_heat_shields"),
		ReconstructionTaskDefinition.new("recon_wetlands_filtration", "Ballona Bio-Filtration Marsh", 15, "Expand cedar boardwalks and bio-filtration reeds to cleanse the Ballona wetlands delta.", DistrictState.FACTION_CIVIC_RECOVERY, 3, 450, "service_wetland_nature_reserve")
		]
	return _tasks


## The eight corporate remnant incidents.
static func remnant_incidents() -> Array:
	if _incidents.is_empty():
		_incidents = [
		RemnantIncidentDefinition.new("remnant_highlands_convoy", "Highland Mercenary Convoy", 0, 3, "Mirage Blade", 2, 350),
		RemnantIncidentDefinition.new("remnant_peaks_relay", "San Gabriel Jamming Node", 2, 4, "Aura Phoenicia", 2, 400),
		RemnantIncidentDefinition.new("remnant_downtown_blackout", "Underworks Rogue AI Core", 6, 5, "Cyber Shogun", 3, 500),
		RemnantIncidentDefinition.new("remnant_harbor_torpedoes", "Automated Minefield Patrol", 7, 4, "Oceanus", 2, 400),
		RemnantIncidentDefinition.new("remnant_citadel_stragglers", "Citadel Straggler Garrison", 10, 5, "Surya Prime", 3, 550),
		RemnantIncidentDefinition.new("remnant_rustrail_hijackers", "Armored Rail Car Hijack", 13, 4, "Apex Titan", 2, 450),
		RemnantIncidentDefinition.new("remnant_foundry_saboteurs", "Foundry Demolition Automata", 14, 5, "Apex Titan", 3, 500),
		RemnantIncidentDefinition.new("remnant_wetlands_dumping", "Toxic Siphon Droid Unit", 15, 3, "Oceanus", 2, 350)
		]
	return _incidents


## The six archive combat simulations (one per operative).
static func archive_simulations() -> Array:
	if _simulations.is_empty():
		_simulations = [
		ArchiveSimulationDefinition.new("sim_shogun_defense", "Historic Gate Defense", "Cyber Shogun", "Defend the Little Tokyo shrine approach against wave upon wave of security mechs.", "Pure Katana: Blade Dash charges instantly on parry.", 600),
		ArchiveSimulationDefinition.new("sim_surya_solar_siege", "Siege of Array Eight", "Surya Prime", "Hold the solar array central terminal under continuous mortar bombardment.", "Fortified Aegis: Shield absorption converts 20% damage to energy.", 600),
		ArchiveSimulationDefinition.new("sim_oceanus_abyssal_tide", "Operation Abyssal Tide", "Oceanus", "Infiltrate flooded industrial sluice gates against naval torpedo drones.", "Hydro Surge: Waterway torrents continuously restore shields.", 600),
		ArchiveSimulationDefinition.new("sim_mirage_shadow_breach", "Citadel Infiltration Run", "Mirage Blade", "Sprint through corporate laser corridors without triggering central alarm grid.", "Phase Drift: Dagger strikes grant temporary cloaking.", 600),
		ArchiveSimulationDefinition.new("sim_apex_furnace_stand", "The Smelting Core Stand", "Apex Titan", "Duel heavy chassis automata in the molten furnace basin.", "Kinetic Dynamo: Heavy kinetic hammer blows generate shockwaves.", 600),
		ArchiveSimulationDefinition.new("sim_aura_harmonic_resonance", "Prism Harmonic Pulse", "Aura Phoenicia", "Weave sonic resonance waves to disable drone clusters atop the high spires.", "Harmonic Loop: Resonance pulses trigger secondary chain detonations.", 600)
		]
	return _simulations


## Scores an operation clear: score, rank, credits, reputation and cosmetic. [param active_modifier_ids]
## is an Array of modifier ids (matched ignoring case, as in the C#).
static func evaluate_mastery(operation_id: String, clear_time_seconds: float, target_gold_time_seconds: float, active_modifier_ids: Array, took_damage: bool) -> OperationMasteryResult:
	var base_score := 1000
	var time_ratio := target_gold_time_seconds / maxf(1.0, clear_time_seconds)
	var time_bonus := int(maxf(0.0, (time_ratio - 1.0) * 500.0))
	var multiplier := 1.0
	var has_axiom := false
	for mod_id: String in active_modifier_ids:
		for definition: OperationModifierDefinition in modifiers():
			if definition.id.nocasecmp_to(mod_id) == 0:
				multiplier += definition.score_multiplier - 1.0
		if mod_id.nocasecmp_to("op_mod_axiom_protocol") == 0:
			has_axiom = true
	var final_score := int((base_score + time_bonus) * multiplier)
	var rank := OperationMasteryRank.BRONZE
	if clear_time_seconds <= target_gold_time_seconds * 1.5:
		rank = OperationMasteryRank.SILVER
	if clear_time_seconds <= target_gold_time_seconds and active_modifier_ids.size() >= 1:
		rank = OperationMasteryRank.GOLD
	if clear_time_seconds <= target_gold_time_seconds and (active_modifier_ids.size() >= 2 or has_axiom) and not took_damage:
		rank = OperationMasteryRank.PLATINUM
	var credits := 300
	var reputation := 15
	var cosmetic := ""
	match rank:
		OperationMasteryRank.PLATINUM:
			credits = 1200
			reputation = 75
			cosmetic = "skin_platinum_" + operation_id
		OperationMasteryRank.GOLD:
			credits = 800
			reputation = 50
			cosmetic = "livery_gold_" + operation_id
		OperationMasteryRank.SILVER:
			credits = 500
			reputation = 30
	return OperationMasteryResult.new(operation_id, rank, base_score + time_bonus, final_score, credits, reputation, cosmetic)
