class_name CampaignProgressionState
extends RefCounted
## Campaign-owned progression document, stored in the save slot under the key "progression".
## Port of CampaignProgressionState.cs. Holds the shared Hero Sparks bank, City Credits, per-operative
## level/skill/loadout data, owned modules and gadgets, faction reputation and HQ amenities.
## JSON uses the C# property names (PascalCase) so slots written by the C# version still load.
## Difference from C#: operative and item ids are matched case-sensitively here (C# ignored case).

const VERSION := 1
const MAX_LEVEL := 10
const MAX_UPGRADE_RANK := 5
## Strict 20% ceiling on passive bonuses, so operative base stats stay distinct.
const PASSIVE_STAT_CEILING := 0.20
## Slot document key of a campaign's progression.
const DOC_KEY := "progression"

## Stat a module changes (the C# StatModifierType).
enum StatModifierType { MAX_HEALTH, SHIELD_CAPACITY, SLASH_DAMAGE, COUNTER_FORCE, ABILITY_DAMAGE, COOLDOWN_REDUCTION, MOVE_SPEED }


## A tactical module: a bonus and a penalty, bought with City Credits.
class TacticalModule:
	var id: String
	var name: String
	var description: String
	var bonus_type: StatModifierType
	var bonus_value: float
	var penalty_type: StatModifierType
	var penalty_value: float
	var cost_credits: int

	## Creates a module definition.
	func _init(p_id: String, p_name: String, p_description: String, p_bonus_type: StatModifierType, p_bonus_value: float,
			p_penalty_type: StatModifierType, p_penalty_value: float, p_cost: int) -> void:
		id = p_id
		name = p_name
		description = p_description
		bonus_type = p_bonus_type
		bonus_value = p_bonus_value
		penalty_type = p_penalty_type
		penalty_value = p_penalty_value
		cost_credits = p_cost


## A tactical gadget of one of four families, bought with City Credits.
class TacticalGadget:
	var id: String
	var name: String
	var family: String
	var description: String
	var cooldown: float
	var radius: float
	var cost_credits: int

	## Creates a gadget definition.
	func _init(p_id: String, p_name: String, p_family: String, p_description: String, p_cooldown: float, p_radius: float, p_cost: int) -> void:
		id = p_id
		name = p_name
		family = p_family
		description = p_description
		cooldown = p_cooldown
		radius = p_radius
		cost_credits = p_cost


## An operative's two module slots and two gadget slots ("" = empty).
class OperativeLoadout:
	var module_slot_1: String = ""
	var module_slot_2: String = ""
	var gadget_slot_1: String = ""
	var gadget_slot_2: String = ""

	## JSON layout of the C# record (empty slot = null).
	func to_dict() -> Dictionary:
		return {"ModuleSlot1": null if module_slot_1.is_empty() else module_slot_1,
			"ModuleSlot2": null if module_slot_2.is_empty() else module_slot_2,
			"GadgetSlot1": null if gadget_slot_1.is_empty() else gadget_slot_1,
			"GadgetSlot2": null if gadget_slot_2.is_empty() else gadget_slot_2}

	## Reads the JSON layout; anything malformed gives an empty loadout.
	static func from_dict(d: Variant) -> OperativeLoadout:
		var l := OperativeLoadout.new()
		if d is Dictionary:
			l.module_slot_1 = str(d.get("ModuleSlot1", "") if d.get("ModuleSlot1") != null else "")
			l.module_slot_2 = str(d.get("ModuleSlot2", "") if d.get("ModuleSlot2") != null else "")
			l.gadget_slot_1 = str(d.get("GadgetSlot1", "") if d.get("GadgetSlot1") != null else "")
			l.gadget_slot_2 = str(d.get("GadgetSlot2", "") if d.get("GadgetSlot2") != null else "")
		return l


## One operative's level, spark meter, skill points, augmentation ranks and loadout.
class HeroProgression:
	var level: int = 1
	var current_sparks: int = 0
	var skill_points: int = 0
	var upgrade_ranks: Array[int] = [0, 0, 0]
	var loadout := OperativeLoadout.new()

	## JSON layout of the C# class.
	func to_dict() -> Dictionary:
		return {"Level": level, "CurrentSparks": current_sparks, "SkillPoints": skill_points,
			"UpgradeRanks": upgrade_ranks.duplicate(), "Loadout": loadout.to_dict()}

	## Reads the JSON layout, clamping to legal values.
	static func from_dict(d: Variant) -> HeroProgression:
		var h := HeroProgression.new()
		if d is Dictionary:
			h.level = clampi(int(d.get("Level", 1)), 1, MAX_LEVEL)
			h.current_sparks = maxi(0, int(d.get("CurrentSparks", 0)))
			h.skill_points = maxi(0, int(d.get("SkillPoints", 0)))
			var ranks: Variant = d.get("UpgradeRanks", [])
			h.upgrade_ranks = [0, 0, 0]
			if ranks is Array:
				for i in mini(3, ranks.size()):
					h.upgrade_ranks[i] = clampi(int(ranks[i]), 0, MAX_UPGRADE_RANK)
			h.loadout = OperativeLoadout.from_dict(d.get("Loadout"))
		return h


## The four passive bonuses after the ceiling is applied.
class EffectiveModifiers:
	var health_bonus_pct: float
	var shield_bonus_pct: float
	var damage_bonus_pct: float
	var cooldown_reduction_pct: float

	## Creates the result.
	func _init(h: float, s: float, d: float, c: float) -> void:
		health_bonus_pct = h
		shield_bonus_pct = s
		damage_bonus_pct = d
		cooldown_reduction_pct = c


static var _modules: Array = []
static var _gadgets: Array = []

var schema_version: int = VERSION
var global_sparks_bank: int = 250
var city_credits: int = 500
## operative name -> HeroProgression
var operatives: Dictionary = {}
## set of module ids (id -> true)
var unlocked_modules: Dictionary = {}
## set of gadget ids (id -> true)
var unlocked_gadgets: Dictionary = {}
## faction id -> reputation points
var faction_reputation: Dictionary = {}
## set of HQ amenity ids (id -> true)
var unlocked_hq_amenities: Dictionary = {}


## The module catalog (balanced bonus/penalty trade-offs).
static func module_catalog() -> Array:
	if _modules.is_empty():
		var T := StatModifierType
		_modules = [
			TacticalModule.new("mod_kinetic_coil", "Kinetic Flux Coil", "Increases melee slash damage by +10% at the cost of -5% max shield capacity.", T.SLASH_DAMAGE, 0.10, T.SHIELD_CAPACITY, -0.05, 200),
			TacticalModule.new("mod_aegis_plating", "Aegis Nano-Plating", "Reinforces shield capacity by +10% while reducing dash cooldown recovery by -5%.", T.SHIELD_CAPACITY, 0.10, T.COOLDOWN_REDUCTION, -0.05, 200),
			TacticalModule.new("mod_thermal_sink", "Thermal Siphon Heatsink", "Accelerates ability cooldowns by +8% with a -5% reduction in melee impact damage.", T.COOLDOWN_REDUCTION, 0.08, T.SLASH_DAMAGE, -0.05, 250),
			TacticalModule.new("mod_hull_reinforce", "Composite Hull Lattice", "Expands operative maximum health by +12% at the cost of -4% movement speed.", T.MAX_HEALTH, 0.12, T.MOVE_SPEED, -0.04, 250),
			TacticalModule.new("mod_courier_booster", "Courier Kinetic Booster", "Independent Couriers specialty: +10% movement agility with -5% max shield capacity.", T.MOVE_SPEED, 0.10, T.SHIELD_CAPACITY, -0.05, 300),
			TacticalModule.new("mod_reclamation_mesh", "Reclamation Reinforced Mesh", "Reclamation Guild specialty: +10% max shield capacity with -5% slash impact damage.", T.SHIELD_CAPACITY, 0.10, T.SLASH_DAMAGE, -0.05, 300),
			TacticalModule.new("mod_free_signal_tuner", "Signal Resonance Tuner", "Free Signal Collective specialty: +10% cooldown recovery with -5% max health.", T.COOLDOWN_REDUCTION, 0.10, T.MAX_HEALTH, -0.05, 300),
			TacticalModule.new("mod_civic_nanobound", "Civic Nano-Restorative", "Civic Recovery Network specialty: +10% max health with -5% cooldown recovery.", T.MAX_HEALTH, 0.10, T.COOLDOWN_REDUCTION, -0.05, 300),
		]
	return _modules


## The gadget catalog (reconnaissance, decoy, smoke, localized disruption).
static func gadget_catalog() -> Array:
	if _gadgets.is_empty():
		_gadgets = [
			TacticalGadget.new("gadget_sonar_pulse", "Echo-Sonar Beacon", "Reconnaissance", "Emits an ultrasonic pulse that tags all hostiles through cover within 25 metres.", 12.0, 25.0, 150),
			TacticalGadget.new("gadget_decoy_emitter", "Prism Decoy Projector", "Decoy", "Projects a holographic double that draws enemy gunfire and sensor locks for 6 seconds.", 18.0, 15.0, 200),
			TacticalGadget.new("gadget_smoke_screen", "Nanite Aerosol Shroud", "Smoke", "Deploys a dense infrared-opaque smoke cloud granting instant evasion and stealth.", 15.0, 12.0, 150),
			TacticalGadget.new("gadget_emp_disruptor", "Static EMP Mine", "Localized Disruption", "Detonates an electromagnetic burst disabling security cameras and robotic shields for 5 seconds.", 20.0, 10.0, 250),
		]
	return _gadgets


## Progression for an operative; creates level 1 defaults when missing.
func get_hero(operative_name: String) -> HeroProgression:
	var key := OperativeRoster.normalize(operative_name)
	if not operatives.has(key):
		operatives[key] = HeroProgression.new()
	return operatives[key]


## Hero Sparks needed to go from [param level] to the next (0 at the cap).
static func get_required_sparks(level: int) -> int:
	if level >= MAX_LEVEL:
		return 0
	return 100 + (level - 1) * 140 + (level - 1) * (level - 1) * 10


## Reputation points with a faction (0 when none).
func get_faction_reputation(faction_id: String) -> int:
	return int(faction_reputation.get(faction_id, 0))


## Relationship tier with a faction.
func get_faction_tier(faction_id: String) -> DistrictState.FactionTier:
	return DistrictState.calculate_tier(get_faction_reputation(faction_id))


## Adds reputation; blank ids and non-positive points are ignored.
func add_faction_reputation(faction_id: String, points: int) -> void:
	if faction_id.strip_edges().is_empty() or points <= 0:
		return
	faction_reputation[faction_id] = get_faction_reputation(faction_id) + points


## Unlocks an HQ amenity for City Credits; false when unknown, owned or too poor.
func unlock_hq_amenity(amenity_id: String, cost_credits: int = 250) -> bool:
	if amenity_id.strip_edges().is_empty() or unlocked_hq_amenities.has(amenity_id) or city_credits < cost_credits:
		return false
	city_credits -= cost_credits
	unlocked_hq_amenities[amenity_id] = true
	return true


## Effective modifiers for an operative with the 20% passive ceiling applied.
func get_effective_modifiers(operative_name: String) -> EffectiveModifiers:
	var hero := get_hero(operative_name)
	var defs := CharacterUpgradeDefs.get_defs(operative_name)
	var bonus_levels := maxi(0, hero.level - 1)
	var health := bonus_levels * 0.015
	var shield := 0.0
	var damage := bonus_levels * 0.010
	var cooldown := 0.0
	for i in mini(3, defs.size()):
		var rank: int = hero.upgrade_ranks[i]
		if rank <= 0:
			continue
		var bonus: float = rank * defs[i].stat_bonus_per_rank * 0.5
		var stat: String = defs[i].stat_label.to_lower()
		if stat.contains("dmg") or stat.contains("damage"):
			damage += bonus
		elif stat.contains("cooldown"):
			cooldown += bonus
		elif stat.contains("hp") or stat.contains("shield"):
			shield += bonus
		elif stat.contains("resistance"):
			health += bonus
		else:
			damage += bonus * 0.5
	for module_id in [hero.loadout.module_slot_1, hero.loadout.module_slot_2]:
		var parts := _apply_module(module_id, health, shield, damage, cooldown)
		health = parts[0]
		shield = parts[1]
		damage = parts[2]
		cooldown = parts[3]
	return EffectiveModifiers.new(clampf(health, -0.20, PASSIVE_STAT_CEILING), clampf(shield, -0.20, PASSIVE_STAT_CEILING),
		clampf(damage, -0.20, PASSIVE_STAT_CEILING), clampf(cooldown, 0.0, PASSIVE_STAT_CEILING))


## Adds an equipped module's bonus and penalty to the running totals; returns [health, shield, damage, cooldown].
static func _apply_module(module_id: String, health: float, shield: float, damage: float, cooldown: float) -> Array:
	var totals := [health, shield, damage, cooldown]
	if module_id.is_empty():
		return totals
	for mod: TacticalModule in module_catalog():
		if mod.id == module_id:
			_apply_stat(totals, mod.bonus_type, mod.bonus_value)
			_apply_stat(totals, mod.penalty_type, mod.penalty_value)
			break
	return totals


## Adds one stat change to [param totals] (health, shield, damage, cooldown); other stats are not passive bonuses.
static func _apply_stat(totals: Array, type: StatModifierType, value: float) -> void:
	match type:
		StatModifierType.MAX_HEALTH: totals[0] += value
		StatModifierType.SHIELD_CAPACITY: totals[1] += value
		StatModifierType.SLASH_DAMAGE, StatModifierType.ABILITY_DAMAGE: totals[2] += value
		StatModifierType.COOLDOWN_REDUCTION: totals[3] += value


## Reads a campaign's progression from its slot snapshot. A slot without one starts from the account's
## shared operative progression, or clean defaults.
static func from_snapshot(snapshot: SaveStore.SlotSnapshot) -> CampaignProgressionState:
	var text := snapshot.json(DOC_KEY)
	if not text.strip_edges().is_empty():
		var parser := JSON.new()
		if parser.parse(text) == OK and parser.data is Dictionary:
			return from_dict(parser.data)
	return from_account_progression(AccountDocs.get_doc("operative_progression"))


## The document write for this progression.
func to_doc() -> SaveStore.SlotDocWrite:
	return SaveStore.SlotDocWrite.new(DOC_KEY, JSON.stringify(to_dict()), VERSION)


## JSON layout of the C# class (sets become arrays).
func to_dict() -> Dictionary:
	var ops := {}
	for name in operatives:
		ops[name] = operatives[name].to_dict()
	return {"SchemaVersion": schema_version, "GlobalSparksBank": global_sparks_bank, "CityCredits": city_credits,
		"Operatives": ops, "UnlockedModules": unlocked_modules.keys(), "UnlockedGadgets": unlocked_gadgets.keys(),
		"FactionReputation": faction_reputation.duplicate(), "UnlockedHqAmenities": unlocked_hq_amenities.keys()}


## Builds from the JSON layout; missing fields keep their defaults.
static func from_dict(d: Dictionary) -> CampaignProgressionState:
	var s := CampaignProgressionState.new()
	s.schema_version = int(d.get("SchemaVersion", VERSION))
	s.global_sparks_bank = int(d.get("GlobalSparksBank", 250))
	s.city_credits = int(d.get("CityCredits", 500))
	var ops: Variant = d.get("Operatives", {})
	if ops is Dictionary:
		for name in ops:
			s.operatives[name] = HeroProgression.from_dict(ops[name])
	for pair in [["UnlockedModules", s.unlocked_modules], ["UnlockedGadgets", s.unlocked_gadgets], ["UnlockedHqAmenities", s.unlocked_hq_amenities]]:
		var arr: Variant = d.get(pair[0], [])
		if arr is Array:
			for id in arr:
				pair[1][str(id)] = true
	var rep: Variant = d.get("FactionReputation", {})
	if rep is Dictionary:
		for f in rep:
			s.faction_reputation[f] = int(rep[f])
	return s


## Copies the account's shared operative progression as a campaign's starting point. A damaged or
## missing document gives clean defaults.
static func from_account_progression(json: String) -> CampaignProgressionState:
	var s := CampaignProgressionState.new()
	if json.strip_edges().is_empty():
		return s
	var parser := JSON.new()
	if parser.parse(json) != OK or not (parser.data is Dictionary):
		return s
	var legacy: Dictionary = parser.data
	s.global_sparks_bank = maxi(250, int(legacy.get("GlobalSparksBank", 250)))
	var ops: Variant = legacy.get("Operatives", {})
	if ops is Dictionary:
		for hero_name in ops:
			s.operatives[OperativeRoster.normalize(hero_name)] = HeroProgression.from_dict(ops[hero_name])
	return s
