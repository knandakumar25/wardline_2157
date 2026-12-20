class_name NeonRustProgress
extends RefCounted
## Engine-independent, scene-local sabotage ledger for Neon Rust. Reloading builds a clean run;
## checkpoint recovery keeps this instance.

## Finite group counts in the eight authored sectors.
const SECTOR_GROUPS: Array[int] = [3, 4, 3, 2, 4, 5, 5, 4]
## The nine local objective defenses; the other twenty-one formations keep optional score rewards.
const REQUIRED_ENCOUNTERS: Array[String] = ["encounter:s2-4", "encounter:s3-3", "encounter:s5-4",
	"encounter:s6-5", "encounter:s7-1", "encounter:s7-2", "encounter:s7-3", "encounter:s7-4", "encounter:s7-5"]

var _done := {}
var _rewards := {}


## All exact encounter ids, including the two relay reinforcement groups.
static func encounters() -> Array[String]:
	var out: Array[String] = []
	for sector in SECTOR_GROUPS.size():
		for group in range(1, SECTOR_GROUPS[sector] + 1):
			out.append("encounter:s%d-%d" % [sector + 1, group])
	return out


## Exact local defenders for a target, shared by acceptance and visible guidance.
static func defenders(id: String) -> Array[String]:
	match id:
		"shipment:freight": return ["encounter:s2-4"]
		"shipment:runoff": return ["encounter:s3-3"]
		"shipment:harmonic", "uplink:west": return ["encounter:s5-4"]
		"uplink:east": return ["encounter:s6-5"]
		"coupler:west": return ["encounter:s7-1", "encounter:s7-2"]
		"coupler:east": return ["encounter:s7-3"]
		"relay:central": return ["encounter:s7-4", "encounter:s7-5"]
	return []


func _all_have(ids: Array) -> bool:
	for id: String in ids:
		if not has(id):
			return false
	return true


## Distinct hijacked shipments.
func shipments() -> int:
	return ["shipment:freight", "shipment:runoff", "shipment:harmonic"].filter(has).size()


## Distinct disabled uplinks.
func uplinks() -> int:
	return ["uplink:west", "uplink:east"].filter(has).size()


## Derived solely from the accepted central relay event.
func comms_blacked_out() -> bool:
	return has("relay:central")


## Central relay shielding needs all shipments, both uplinks, two couplers and the reinforcements.
func relay_ready() -> bool:
	return _all_have(["shipment:freight", "shipment:runoff", "shipment:harmonic", "uplink:west",
		"uplink:east", "coupler:west", "coupler:east", "encounter:s7-4", "encounter:s7-5"])


## Every prerequisite must still be present; a cached relay flag alone cannot enable extraction.
func can_extract() -> bool:
	return has("barrier:insertion") and has("recruit:aura") and has("lesson:aura") and relay_ready() \
		and comms_blacked_out() and has("recruit:mirage") and has("lesson:mirage") and _all_have(REQUIRED_ENCOUNTERS)


## Exact event query, independent of world position.
func has(id: String) -> bool:
	return _done.has(id)


## Accepts known events only after their dependencies; repeats and premature signals do nothing.
func complete(id: String) -> bool:
	if _done.has(id) or not can_complete(id):
		return false
	_done[id] = true
	return true


## One score reward per member slot even when its incomplete group restarts.
func reward(id: String) -> bool:
	if id.strip_edges().is_empty() or _rewards.has(id):
		return false
	_rewards[id] = true
	return true


## Dependency contract shared by gate acceptance and the objective tests.
func can_complete(id: String) -> bool:
	match id:
		"barrier:insertion": return true
		"shipment:freight": return _all_have(defenders(id))
		"shipment:runoff": return _all_have(defenders(id)) and has("shipment:freight")
		"recruit:aura": return has("shipment:runoff")
		"lesson:aura": return has("recruit:aura")
		"shipment:harmonic": return _all_have(defenders(id)) and has("lesson:aura")
		"uplink:west": return has("shipment:harmonic")
		"uplink:east": return _all_have(defenders(id)) and has("uplink:west")
		"coupler:west": return has("uplink:east") and _all_have(defenders(id))
		"coupler:east": return has("coupler:west") and has("encounter:s7-3")
		"relay:central": return relay_ready()
		"recruit:mirage": return comms_blacked_out()
		"lesson:mirage": return has("recruit:mirage")
		"encounter:s7-4": return has("coupler:east")
		"encounter:s7-5": return has("encounter:s7-4")
	return encounters().has(id)


## First unmet instruction as {"key": ..., "text": ...} (English fallback); never depends on position.
func objective() -> Dictionary:
	if not has("barrier:insertion"):
		return {"key": "BREACH", "text": "TITAN: Slam the collapsed wall; secure the scrapyard."}
	if not has("shipment:freight"):
		return {"key": "FREIGHT", "text": "AXIOM-7: Defeat shipment defenders s2-4; Apex Titan releases freight with Slam."}
	if not has("shipment:runoff"):
		return {"key": "RUNOFF", "text": "OCEANUS: Defeat shipment defenders s3-3; douse the runoff vent."}
	if not has("recruit:aura"):
		return {"key": "AURA", "text": "AXIOM-7: Meet Aura in harmonic access."}
	if not has("lesson:aura"):
		return {"key": "PRACTICE", "text": "AURA: Open the practice sonic lock with Harmonic Pulse."}
	if not has("shipment:harmonic"):
		return {"key": "CARGO", "text": "AURA PHOENICIA: Defeat s5-4; pulse the harmonic shipment restraint."}
	if not has("uplink:west"):
		return {"key": "WEST", "text": "AURA PHOENICIA: Pulse the exposed west uplink."}
	if not has("uplink:east"):
		return {"key": "EAST", "text": "AURA PHOENICIA: Defeat s6-5; pulse the east uplink."}
	if not has("coupler:west"):
		return {"key": "COUPLER_W", "text": "AURA: Clear the approach and west coupler defenders; pulse the coupler."}
	if not has("coupler:east"):
		return {"key": "COUPLER_E", "text": "AURA: Clear east coupler defenders; pulse the second coupler."}
	if not relay_ready():
		return {"key": "REINFORCE", "text": "AXIOM-7: Defeat both relay reinforcement groups."}
	if not comms_blacked_out():
		return {"key": "RELAY", "text": "AURA: Pulse the exposed central relay. Black out the grid."}
	if not has("recruit:mirage"):
		return {"key": "MIRAGE", "text": "AXIOM-7: Meet Mirage beyond the relay."}
	if not has("lesson:mirage"):
		return {"key": "PHASE", "text": "MIRAGE: Face right beside the blue practice beam and use Phase Blink."}
	return {"key": "ESCAPE", "text": "MIRAGE: Phase through the separated curtains to extraction. Patrol combat is optional."}
