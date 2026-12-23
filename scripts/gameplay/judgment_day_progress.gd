class_name JudgmentDayProgress
extends LaterMissionProgress
## Mission 12 (Judgment Day): ingress, siphon, barrier and vault sectors, the Void Commander phases
## and the core containment. Unlike the other missions the objectives are not checked by list order;
## each one names exactly what it needs, and unknown ids are refused.


func _configure() -> void:
	ordered = false
	objectives = ["ingress_secured", "siphon_coolant_doused", "siphon_clamp_shattered",
		"siphon_grid_neutralized", "laser_curtain_phased", "cosmic_vent_absorbed",
		"barrier_corridor_cleared", "harmonic_lock_resonated", "cathedral_vault_scaled",
		"void_commander_phase:1", "void_commander_phase:2", "void_commander_phase:3",
		"core_containment_initiated", "extract"]
	formations = ["ingress1", "ingress2", "siphon1", "siphon2", "siphon3", "barrier1", "barrier2",
		"barrier3", "vault1", "vault2", "boss1", "boss2", "boss3", "citadel_remnant1"]
	slots = 3
	extract_requires = "core_containment_initiated"
	start_rules = {"ingress1": "", "ingress2": "", "siphon1": "ingress_secured", "siphon2": "ingress_secured",
		"siphon3": "siphon_clamp_shattered", "barrier1": "siphon_grid_neutralized",
		"barrier2": "siphon_grid_neutralized", "barrier3": "cosmic_vent_absorbed",
		"vault1": "barrier_corridor_cleared", "vault2": "barrier_corridor_cleared",
		"boss1": "cathedral_vault_scaled", "boss2": "void_commander_phase:1",
		"boss3": "void_commander_phase:2", "citadel_remnant1": "void_commander_phase:3"}
	complete_rules = {
		"ingress_secured": {"cleared": ["ingress1", "ingress2"]},
		"siphon_coolant_doused": {"has": ["ingress_secured"]},
		"siphon_clamp_shattered": {"has": ["siphon_coolant_doused"]},
		"siphon_grid_neutralized": {"has": ["siphon_clamp_shattered"], "cleared": ["siphon1", "siphon2", "siphon3"]},
		"laser_curtain_phased": {"has": ["siphon_grid_neutralized"]},
		"cosmic_vent_absorbed": {"has": ["laser_curtain_phased"]},
		"barrier_corridor_cleared": {"has": ["cosmic_vent_absorbed"], "cleared": ["barrier1", "barrier2", "barrier3"]},
		"harmonic_lock_resonated": {"has": ["barrier_corridor_cleared"]},
		"cathedral_vault_scaled": {"has": ["harmonic_lock_resonated"], "cleared": ["vault1", "vault2"]},
		"void_commander_phase:1": {"has": ["cathedral_vault_scaled"], "cleared": ["boss1"]},
		"void_commander_phase:2": {"has": ["void_commander_phase:1"], "cleared": ["boss2"]},
		"void_commander_phase:3": {"has": ["void_commander_phase:2"], "cleared": ["boss3"]},
		"core_containment_initiated": {"has": ["void_commander_phase:3"], "cleared": ["citadel_remnant1"]}}


## "extract" is allowed exactly when the containment is initiated.
func can_complete(id: String) -> bool:
	if id == "extract":
		return not has(id) and can_extract()
	return super.can_complete(id)
