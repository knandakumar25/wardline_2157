class_name SpireProgress
extends LaterMissionProgress
## Mission 9 (Spire Outer Hull): gantry, exhaust, flak, shaft and summit sectors and the Spire
## Sentinel phases.


func _configure() -> void:
	objectives = ["gantry_ingress", "coolant_shaft_douse", "clamp_brace_shatter", "exhaust_conduits_cleared",
		"laser_grid_phase", "flak_barrier_deflect", "battery_deck_cleared", "relay_resonance_disable",
		"elevator_ascent_breach", "spire_sentinel_phase:1", "spire_sentinel_phase:2", "spire_sentinel_phase:3", "extract"]
	formations = ["gantry1", "gantry2", "exhaust1", "exhaust2", "exhaust3", "flak1", "flak2", "flak3",
		"shaft1", "shaft2", "shaft3", "summit1", "summit2", "summit3"]
	slots = 4
	extract_requires = "spire_sentinel_phase:3"
	start_rules = {"gantry1": "", "gantry2": "", "exhaust1": "gantry_ingress", "exhaust2": "gantry_ingress",
		"exhaust3": "clamp_brace_shatter", "flak1": "exhaust_conduits_cleared", "flak2": "exhaust_conduits_cleared",
		"flak3": "flak_barrier_deflect", "shaft1": "battery_deck_cleared", "shaft2": "battery_deck_cleared",
		"shaft3": "relay_resonance_disable", "summit1": "elevator_ascent_breach",
		"summit2": "spire_sentinel_phase:1", "summit3": "spire_sentinel_phase:2"}
	complete_rules = {
		"gantry_ingress": {"cleared": ["gantry1", "gantry2"]},
		"coolant_shaft_douse": {"cleared": ["exhaust1"]},
		"clamp_brace_shatter": {"has": ["coolant_shaft_douse"], "cleared": ["exhaust2"]},
		"exhaust_conduits_cleared": {"has": ["clamp_brace_shatter"], "cleared": ["exhaust3"]},
		"laser_grid_phase": {"cleared": ["flak1"]},
		"flak_barrier_deflect": {"has": ["laser_grid_phase"], "cleared": ["flak2"]},
		"battery_deck_cleared": {"has": ["flak_barrier_deflect"], "cleared": ["flak3"]},
		"relay_resonance_disable": {"cleared": ["shaft1", "shaft2"]},
		"elevator_ascent_breach": {"has": ["relay_resonance_disable"], "cleared": ["shaft3"]},
		"spire_sentinel_phase:1": {"cleared": ["summit1"]},
		"spire_sentinel_phase:2": {"has": ["spire_sentinel_phase:1"], "cleared": ["summit2"]},
		"spire_sentinel_phase:3": {"has": ["spire_sentinel_phase:2"], "cleared": ["summit3"]}}


## Grants [param value] once for a reward id that has not paid out, else 0.
func claim_reward(id: String, value: int) -> int:
	if _rewards.has(id):
		return 0
	_rewards[id] = true
	return value
