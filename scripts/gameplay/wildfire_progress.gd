class_name WildfireProgress
extends RefCounted
## Mission-instance ledger for the Wildfire evacuation. Stable authored ids make repeated physics
## callbacks harmless. It has no save serialisation: a reloaded scene builds a fresh ledger.

var _done := {}
var _rewarded := {}


## Civilian groups that have arrived in their shelters.
func rescued() -> int:
	return _count(["rescue:residential", "rescue:overpass", "rescue:extraction"])


## Individually destroyed biometric spires.
func spires() -> int:
	return _count(["spire:street", "spire:tower", "spire:courtyard"])


func _count(ids: Array) -> int:
	var n := 0
	for id: String in ids:
		if has(id):
			n += 1
	return n


## Whether an objective, encounter, relay or permanent barrier has completed.
func has(id: String) -> bool:
	return _done.has(id)


## Records an authored event once; true tells callers to apply its one-time side effects.
func complete(id: String) -> bool:
	if id.strip_edges().is_empty() or not can_complete(id) or _done.has(id):
		return false
	_done[id] = true
	return true


## Rejects premature objective callbacks (fires and shelter arrival are also checked by the scene).
func can_complete(id: String) -> bool:
	match id:
		"spire:street": return has("encounter:spire-street")
		"spire:tower": return has("encounter:spire-tower")
		"spire:courtyard": return has("encounter:spire-courtyard")
		"route:residential": return has("encounter:residential-route")
		"route:overpass": return has("encounter:overpass-exit")
		"route:extraction": return has("encounter:extraction-guard") and has("barrier:final") and has("battery:core")
		"rescue:residential": return has("route:residential")
		"rescue:overpass": return has("route:overpass")
		"rescue:extraction": return has("route:extraction")
		"battery:core": return has("relay:west") and has("relay:east")
	return true


## Prevents farming score when an incomplete encounter restarts after recovery.
func reward(member_id: String) -> bool:
	if _rewarded.has(member_id):
		return false
	_rewarded[member_id] = true
	return true


## True when every mandatory objective is met; reaching the portal alone never completes the mission.
func can_extract() -> bool:
	for id in ["rescue:residential", "rescue:overpass", "rescue:extraction", "spire:street",
			"spire:tower", "spire:courtyard", "battery:core", "barrier:final"]:
		if not has(id):
			return false
	return true
