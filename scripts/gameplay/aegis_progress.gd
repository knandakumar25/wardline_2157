class_name AegisProgress
extends RefCounted
## Exact scene-local fortress objectives for Shattered Aegis. Recovery keeps this ledger; loading a
## scene creates a fresh one.

## Ordered critical path; the two gun approaches share one accepted controller event.
const OBJECTIVES: Array[String] = ["interlock:approach", "recruit:surya", "lesson:bulwark",
	"crossing:bulwark", "coolant:intake", "guns:western", "lesson:blink", "curtain:inner",
	"boss:voss", "crossing:open"]

var _done := {}
var _rewards := {}


## The fourteen finite formations; only designated objective defenders are mandatory.
static func encounters() -> Array[String]:
	var out: Array[String] = []
	var counts := [3, 2, 3, 3, 3]
	for s in counts.size():
		for g in range(1, counts[s] + 1):
			out.append("encounter:s%d-%d" % [s + 1, g])
	return out


## Extraction needs the full objective chain, never every ordinary kill.
func can_extract() -> bool:
	for id in OBJECTIVES:
		if not has(id):
			return false
	return true


## First unmet objective id, for HUD guidance ("extract" when all are met).
func current_objective() -> String:
	for id in OBJECTIVES:
		if not has(id):
			return id
	return "extract"


## Exact event query: unknown prefixes cannot stand in for authored ids.
func has(id: String) -> bool:
	return _done.has(id)


## Rejects duplicate, unknown and premature triggers without granting rewards.
func complete(id: String) -> bool:
	if not can_complete(id):
		return false
	_done[id] = true
	return true


## Combines the ordered mission chain with the selected local defence formations.
func can_complete(id: String) -> bool:
	if has(id):
		return false
	if encounters().has(id):
		return true
	var index := OBJECTIVES.find(id)
	if index < 0:
		return false
	for i in index:
		if not has(OBJECTIVES[i]):
			return false
	match id:
		"interlock:approach": return has("encounter:s1-3")
		"recruit:surya": return has("encounter:s2-1") and has("encounter:s2-2")
		"coolant:intake": return has("encounter:s3-3")
		"guns:western": return has("encounter:s4-3")
		"curtain:inner": return has("encounter:s5-3")
	return true


## Rewards only authored enemy slots and Voss, once across checkpoint retries.
func reward(id: String) -> bool:
	var known := id == "boss:voss"
	if not known:
		for e in encounters():
			for slot in 3:
				if id == e.substr(10) + ":" + str(slot):
					known = true
	if not known or _rewards.has(id):
		return false
	_rewards[id] = true
	return true
