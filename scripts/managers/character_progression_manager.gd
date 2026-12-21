extends Node
## Autoload (no class_name). Per-operative progression: levels 1-10, Hero Sparks, skill points and
## three upgrade tracks (ranks 0-5). Persisted as the account document "operative_progression" with
## the same PascalCase JSON as the C# version, so existing saves load. Port of
## CharacterProgressionManager.cs; the upgrade text lives in [CharacterUpgradeDefs].

const MAX_LEVEL := 10
const MAX_UPGRADE_RANK := 5
## Account document key of the shared operative progression.
const STORAGE_KEY := "operative_progression"

## The running instance, for code that wants the singleton.
static var instance: Node

var _bank: int = 250 # starter reserve
var _operatives: Dictionary = {} # name -> {"level","sparks","points","ranks": Array[int]}
var _storage_loaded: bool = false


## Registers the singleton, loads progression and reloads whenever the account loads.
func _ready() -> void:
	if instance != null and instance != self:
		queue_free()
		return
	instance = self
	load_progression()
	_connect_account.call_deferred()


## Connects to SessionManager.account_loaded once the autoloads exist.
func _connect_account() -> void:
	var sessions := get_node_or_null("/root/SessionManager")
	if sessions != null and is_instance_valid(self):
		sessions.account_loaded.connect(func(_signed_in: bool) -> void: load_progression())


## Clears the singleton reference.
func _exit_tree() -> void:
	if instance == self:
		instance = null


## Sparks needed to go from [param current_level] to the next, or 0 at the maximum.
## Curve (from the formula; the C# comment listed other numbers): 100, 250, 420, 610, 820, 1050, 1300, 1570, 1860.
static func get_required_sparks_for_level(current_level: int) -> int:
	if current_level >= MAX_LEVEL:
		return 0
	return 100 + (current_level - 1) * 140 + (current_level - 1) * (current_level - 1) * 10


## The three upgrade track definitions of an operative (see [CharacterUpgradeDefs]).
static func get_upgrade_defs(operative_name: String) -> Array:
	return CharacterUpgradeDefs.get_defs(operative_name)


## An operative's progression record, created with defaults when missing. Keys: level, sparks,
## points, ranks (three ints). The returned dictionary is live: edit it, then call [method save_progression].
func get_operative_data(operative_name: String) -> Dictionary:
	if operative_name == "Phoenicia":
		operative_name = "Aura Phoenicia"
	if not _operatives.has(operative_name):
		_operatives[operative_name] = {"level": 1, "sparks": 0, "points": 0, "ranks": [0, 0, 0]}
	return _operatives[operative_name]


## The shared sparks bank.
func get_global_sparks_bank() -> int:
	return _bank


## Sets the shared sparks bank (never below 0) and saves.
func set_global_sparks_bank(value: int) -> void:
	_bank = maxi(0, value)
	save_progression()


## Adds sparks to an operative's level-up meter (and the shared bank).
func add_sparks(operative_name: String, amount: int) -> void:
	if amount <= 0:
		return
	var hero := get_operative_data(operative_name)
	hero["sparks"] += amount
	_bank += amount
	save_progression()


## True when the operative has enough sparks to level up.
func can_level_up(operative_name: String) -> bool:
	var hero := get_operative_data(operative_name)
	if hero["level"] >= MAX_LEVEL:
		return false
	return hero["sparks"] >= get_required_sparks_for_level(hero["level"])


## Levels up, spending the sparks and awarding one skill point. False when not allowed.
func level_up(operative_name: String) -> bool:
	if not can_level_up(operative_name):
		return false
	var hero := get_operative_data(operative_name)
	hero["sparks"] -= get_required_sparks_for_level(hero["level"])
	hero["level"] += 1
	hero["points"] += 1
	save_progression()
	return true


## Buys one rank of track 0, 1 or 2 with a skill point. False when not allowed.
func purchase_upgrade(operative_name: String, track_index: int) -> bool:
	if track_index < 0 or track_index >= 3:
		return false
	var hero := get_operative_data(operative_name)
	if hero["points"] <= 0 or hero["ranks"][track_index] >= MAX_UPGRADE_RANK:
		return false
	hero["points"] -= 1
	hero["ranks"][track_index] += 1
	save_progression()
	return true


## Resets all upgrades of an operative and refunds every skill point spent.
func respec_upgrades(operative_name: String) -> void:
	var hero := get_operative_data(operative_name)
	var refunded := 0
	for i in 3:
		refunded += hero["ranks"][i]
		hero["ranks"][i] = 0
	hero["points"] += refunded
	save_progression()


## Gameplay modifiers from level and upgrade ranks. Level scaling per level above 1: +3% health,
## +1.5% speed, +2.5% damage. Each track feeds the stat its label names. Returns
## {"health", "speed", "damage", "cooldown_reduction"} (cooldown reduction capped at 50%).
func get_effective_modifiers(operative_name: String) -> Dictionary:
	var hero := get_operative_data(operative_name)
	var bonus_levels := maxi(0, int(hero["level"]) - 1)
	var health := bonus_levels * 0.03
	var speed := bonus_levels * 0.015
	var damage := bonus_levels * 0.025
	var cooldown := 0.0
	var defs := get_upgrade_defs(operative_name)
	for i in mini(3, defs.size()):
		var rank: int = hero["ranks"][i]
		if rank <= 0:
			continue
		var bonus: float = rank * defs[i].stat_bonus_per_rank
		var label: String = defs[i].stat_label
		if label.contains("DMG") or label.contains("Damage"):
			damage += bonus
		elif label.contains("Cooldown"):
			cooldown += bonus
		elif label.contains("Speed"):
			speed += bonus
		elif label.contains("HP") or label.contains("Shield") or label.contains("Resistance"):
			health += bonus
		else:
			damage += bonus * 0.5
	return {"health": health, "speed": speed, "damage": damage, "cooldown_reduction": minf(0.50, cooldown)}


## Writes progression to the account, only after it was loaded from that account, so defaults shown
## before a campaign loads can never overwrite a real save.
func save_progression() -> void:
	if not is_inside_tree() or not _storage_loaded:
		return
	var sessions := get_node_or_null("/root/SessionManager")
	if sessions == null or not sessions.write_state_json(STORAGE_KEY, JSON.stringify(_to_doc())):
		push_error("Progression was not saved: no account is ready.")


## Loads progression from the account documents. Without an account it shows defaults with saving disabled.
func load_progression() -> void:
	if not is_inside_tree():
		return
	var sessions := get_node_or_null("/root/SessionManager")
	# get() returns null on the C# autoload, which has no snake_case property until the final switch.
	if sessions == null or sessions.get("account_ready") != true:
		_reset()
		_storage_loaded = false
		return
	var json := AccountDocs.get_doc(STORAGE_KEY)
	if json.is_empty():
		_reset()
		_storage_loaded = true
		return
	var parser := JSON.new()
	if parser.parse(json) != OK or not (parser.data is Dictionary):
		_storage_loaded = false
		push_error("Account progression could not be read.")
		return
	_from_doc(parser.data)
	_storage_loaded = true


## Back to the starter state.
func _reset() -> void:
	_bank = 250
	_operatives = {}


## The C# JSON shape: {"GlobalSparksBank", "Operatives": {name: {Level, CurrentSparks, SkillPoints, UpgradeRanks}}}.
func _to_doc() -> Dictionary:
	var ops := {}
	for key: String in _operatives:
		var h: Dictionary = _operatives[key]
		ops[key] = {"Level": h["level"], "CurrentSparks": h["sparks"], "SkillPoints": h["points"], "UpgradeRanks": h["ranks"]}
	return {"GlobalSparksBank": _bank, "Operatives": ops}


## Reads the C# JSON shape, tolerating missing fields.
func _from_doc(doc: Dictionary) -> void:
	_bank = int(doc.get("GlobalSparksBank", 250))
	_operatives = {}
	var ops: Dictionary = doc.get("Operatives", {})
	for key: String in ops:
		var h: Dictionary = ops[key]
		var ranks: Array = [0, 0, 0]
		var stored: Array = h.get("UpgradeRanks", [])
		for i in mini(3, stored.size()):
			ranks[i] = int(stored[i])
		_operatives[key] = {"level": int(h.get("Level", 1)), "sparks": int(h.get("CurrentSparks", 0)),
			"points": int(h.get("SkillPoints", 0)), "ranks": ranks}
