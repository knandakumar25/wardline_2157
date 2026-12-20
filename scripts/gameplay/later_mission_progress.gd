class_name LaterMissionProgress
extends RefCounted
## Scene-local mission ledger shared by the later campaign missions (Cyber-Grave, Foundry, Stratos,
## Nexus, Spire, Apex Bastion, Judgment Day, Names Without Numbers). In C# each mission had its own
## copy of this class; here each subclass fills in data in [method _configure]: the ordered
## objectives, the finite combat formations, and what each one needs first.
##
## Rules: an event can be recorded once; objectives must be completed in order; a formation can only
## start after its prerequisite objective; and an objective that depends on formations needs those
## formations' designated defenders ("encounter:<formation>") to be done. Rewards are one per enemy
## slot and survive an abandoned arena attempt. There is no save serialisation: loading a scene
## builds a fresh ledger, while checkpoint recovery keeps this instance.

## Ordered milestones, ending with "extract".
var objectives: Array[String] = []
## Finite combat formations.
var formations: Array[String] = []
## Enemy slots per formation (rewards are per slot).
var slots: int = 4
## The objective that unlocks extraction.
var extract_requires: String = ""
## formation -> objective that must be done before it starts ("" = always).
var start_rules: Dictionary = {}
## objective -> {"has": [ids], "cleared": [formations]} beyond ordering. Missing = no extra rule.
var complete_rules: Dictionary = {}
## True when objectives must be completed in list order (all but Judgment Day).
var ordered: bool = true

var _done := {}
var _rewards := {}


## Subclasses fill in the data above.
func _configure() -> void:
	pass


func _init() -> void:
	_configure()


## The next unmet milestone, for HUD guidance ("complete" when all are done).
func current() -> String:
	for id in objectives:
		if not has(id):
			return id
	return "complete"


## Extraction is authorised only after the final milestone before it.
func can_extract() -> bool:
	return has(extract_requires)


## True if the exact event or objective has been recorded.
func has(id: String) -> bool:
	return _done.has(id)


## Whether [param id] (a formation name) may start now.
func can_start_formation(id: String) -> bool:
	if not formations.has(id) or has("encounter:" + id):
		return false
	var need: String = start_rules.get(id, "")
	return need == "" or has(need)


## Whether every formation in [param ids] has its designated defenders done.
func _cleared(ids: Array) -> bool:
	for f: String in ids:
		if not has("encounter:" + f):
			return false
	return true


## Checks a rule dictionary against the ledger.
func _rule_met(rule: Dictionary) -> bool:
	for id: String in rule.get("has", []):
		if not has(id):
			return false
	return _cleared(rule.get("cleared", []))


## Strict ordering plus formation prerequisites before an objective can complete.
func can_complete(id: String) -> bool:
	if id.strip_edges().is_empty() or has(id):
		return false
	if id.begins_with("encounter:"):
		return can_start_formation(id.substr(10))
	var index := objectives.find(id)
	if index < 0:
		return false
	if ordered:
		for i in index:
			if not has(objectives[i]):
				return false
	if complete_rules.has(id):
		return _rule_met(complete_rules[id])
	return true


## Commits an objective or combat event to the ledger.
func complete(id: String) -> bool:
	if not can_complete(id):
		return false
	_done[id] = true
	return true


## Records a formation's completion as its "encounter:" event.
func complete_formation(id: String) -> bool:
	return complete("encounter:" + id)


## True for an authored slot id "<formation>:<slot>" (canonical number, within the slot count).
func is_reward_slot(slot_id: String) -> bool:
	var parts := slot_id.split(":")
	if parts.size() != 2 or not formations.has(parts[0]) or not parts[1].is_valid_int():
		return false
	var n := int(parts[1])
	return str(n) == parts[1] and n >= 0 and n < slots


## Awards one reward per authored enemy slot, once across checkpoint restarts.
func reward(slot_id: String) -> bool:
	if not is_reward_slot(slot_id) or _rewards.has(slot_id):
		return false
	_rewards[slot_id] = true
	return true


## Forgets only unfinished arena phases and support formations, keeping earlier progress and the
## reward receipts. Does nothing once the arena's third phase is done.
func reset_arena(phase_prefix: String, formation_names: Array) -> void:
	if has(phase_prefix + ":3"):
		return
	for id: String in _done.keys():
		var is_phase := id.begins_with(phase_prefix + ":")
		var is_formation := false
		for f: String in formation_names:
			if id == "encounter:" + f:
				is_formation = true
		if is_phase or is_formation:
			_done.erase(id)
