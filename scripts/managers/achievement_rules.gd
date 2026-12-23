class_name AchievementRules
extends RefCounted
## The rules for the 13 approved achievements and 6 stats (docs/EOS_ACHIEVEMENTS_PROPOSAL.md). Pure
## logic with no engine, save or network access, so tests can prove it. [Achievements] feeds it game
## events, stores its state in a local file and passes what it reports to Epic Online Services.
##
## Every event method returns the achievement ids that this event unlocked for the first time. Stats
## are read with [method stats]; they are running totals and never go down.

const FIRST_BLOOD := "first_blood"
const ACT_1_CLEAR := "act_1_clear"
const ACT_2_CLEAR := "act_2_clear"
const ACT_3_CLEAR := "act_3_clear"
const VANGUARD_X_DOWN := "vanguard_x_down"
const ALL_BOSSES := "all_bosses"
const SQUAD_COMPLETE := "squad_complete"
const OPEN_WORLD := "open_world"
const SKYPORT_OPEN := "skyport_open"
const FAR_CITIES := "far_cities"
const FLAWLESS_MISSION := "flawless_mission"
const PARRY_MASTER := "parry_master"
const MIRAGE_BLADE_DASH := "mirage_blade_dash"

## Every achievement id, in the order the proposal lists them.
const ALL_IDS: Array[String] = [FIRST_BLOOD, ACT_1_CLEAR, ACT_2_CLEAR, ACT_3_CLEAR, VANGUARD_X_DOWN, ALL_BOSSES,
		SQUAD_COMPLETE, OPEN_WORLD, SKYPORT_OPEN, FAR_CITIES, FLAWLESS_MISSION, PARRY_MASTER, MIRAGE_BLADE_DASH]

## Script class names of the seven bosses, which is how a defeated boss is identified.
const BOSSES: Array[String] = ["CyberBossMech2D", "AeroCenturionBoss2D", "BastionPraetorBoss2D", "IgnisColossusBoss2D",
		"NexusOverseerBoss2D", "SpireSentinelBoss2D", "VoidCommanderBoss2D"]

## City ids that open only after the campaign is cleared.
const FAR_CITY_IDS: Array[String] = ["rio", "reykjavik", "sydney", "mothership"]

const PARRIES_NEEDED := 50
const DASHES_NEEDED := 100
const OPERATIVES_TOTAL := 6

## Achievement ids already unlocked: id -> true.
var unlocked := {}
## Distinct bosses defeated: class name -> true.
var bosses := {}
var missions_cleared := 0
var operatives_unlocked := 1
var cities_unlocked := 0
var parries_landed := 0
var mirage_dashes := 0
var playtime_seconds := 0.0


## Unlocks [param id] once; returns it in an array, or an empty array if it was already unlocked.
func _unlock(id: String) -> Array[String]:
	var result: Array[String] = []
	if not unlocked.has(id):
		unlocked[id] = true
		result.append(id)
	return result


## An enemy was defeated. The first one in any mission unlocks first_blood.
func enemy_defeated() -> Array[String]:
	return _unlock(FIRST_BLOOD)


## A boss was defeated, identified by its script class name. Unknown names are ignored.
func boss_defeated(boss_class: String) -> Array[String]:
	var result: Array[String] = []
	if not BOSSES.has(boss_class):
		return result
	bosses[boss_class] = true
	if boss_class == "CyberBossMech2D":
		result.append_array(_unlock(VANGUARD_X_DOWN))
	if bosses.size() >= BOSSES.size():
		result.append_array(_unlock(ALL_BOSSES))
	return result


## A parry deflected an attack (Cyber Shogun).
func parry_landed() -> Array[String]:
	parries_landed += 1
	return _unlock(PARRY_MASTER) if parries_landed >= PARRIES_NEEDED else ([] as Array[String])


## Mirage Blade dashed.
func mirage_dashed() -> Array[String]:
	mirage_dashes += 1
	return _unlock(MIRAGE_BLADE_DASH) if mirage_dashes >= DASHES_NEEDED else ([] as Array[String])


## A campaign mission was settled. [param flawless] is true when the player took no damage in it;
## [param operatives] is how many operatives are unlocked; [param cities] how many cities beyond Los
## Angeles are open; [param far_cities] how many of the four post-campaign cities are open.
func mission_cleared(mission: int, flawless: bool, operatives: int, cities: int, far_cities: int) -> Array[String]:
	var result: Array[String] = []
	missions_cleared = maxi(missions_cleared, mission)
	operatives_unlocked = maxi(operatives_unlocked, operatives)
	cities_unlocked = maxi(cities_unlocked, cities)
	if mission >= 1:
		result.append_array(_unlock(OPEN_WORLD))
	if mission >= 4:
		result.append_array(_unlock(ACT_1_CLEAR))
	if mission >= 8:
		result.append_array(_unlock(ACT_2_CLEAR))
	if mission >= 12:
		result.append_array(_unlock(ACT_3_CLEAR))
	if flawless:
		result.append_array(_unlock(FLAWLESS_MISSION))
	if operatives >= OPERATIVES_TOTAL:
		result.append_array(_unlock(SQUAD_COMPLETE))
	if cities >= 1:
		result.append_array(_unlock(SKYPORT_OPEN))
	if far_cities >= FAR_CITY_IDS.size():
		result.append_array(_unlock(FAR_CITIES))
	return result


## Adds [param seconds] of play time.
func add_playtime(seconds: float) -> void:
	playtime_seconds += maxf(0.0, seconds)


## The six stats as running totals, keyed by the EOS stat names.
func stats() -> Dictionary:
	return {
		"missions_cleared": missions_cleared,
		"bosses_defeated": bosses.size(),
		"operatives_unlocked": operatives_unlocked,
		"cities_unlocked": cities_unlocked,
		"parries_landed": parries_landed,
		"total_playtime_seconds": int(playtime_seconds),
	}


## The state to write to the local file.
func to_dict() -> Dictionary:
	return {"unlocked": unlocked.keys(), "bosses": bosses.keys(), "missions_cleared": missions_cleared,
			"operatives_unlocked": operatives_unlocked, "cities_unlocked": cities_unlocked,
			"parries_landed": parries_landed, "mirage_dashes": mirage_dashes, "playtime_seconds": playtime_seconds}


## Restores state written by [method to_dict]; missing or wrong-typed fields keep their defaults, so a
## damaged file can never crash the game.
static func from_dict(data: Variant) -> AchievementRules:
	var rules := AchievementRules.new()
	if not data is Dictionary:
		return rules
	for id: Variant in data.get("unlocked", []) if data.get("unlocked", []) is Array else []:
		if ALL_IDS.has(id):
			rules.unlocked[id] = true
	for boss: Variant in data.get("bosses", []) if data.get("bosses", []) is Array else []:
		if BOSSES.has(boss):
			rules.bosses[boss] = true
	rules.missions_cleared = clampi(int(data.get("missions_cleared", 0)), 0, 12)
	rules.operatives_unlocked = clampi(int(data.get("operatives_unlocked", 1)), 1, OPERATIVES_TOTAL)
	rules.cities_unlocked = clampi(int(data.get("cities_unlocked", 0)), 0, 16)
	rules.parries_landed = maxi(0, int(data.get("parries_landed", 0)))
	rules.mirage_dashes = maxi(0, int(data.get("mirage_dashes", 0)))
	rules.playtime_seconds = maxf(0.0, float(data.get("playtime_seconds", 0.0)))
	return rules
