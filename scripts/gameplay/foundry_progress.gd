class_name FoundryProgress
extends LaterMissionProgress
## Mission 7 (The Foundry Forge): rift ingress, coolant turbines, magnetic arcs, radiation
## containment and the IGNIS-COLOSSUS boss phases.


func _configure() -> void:
	objectives = ["ingress_breach", "coolant_douse", "valve_shatter", "turbines_overloaded", "arc_phase",
		"resonance_disable", "conduits_severed", "radiation_bulwark", "core_overlook_breach",
		"boss_phase:1", "boss_phase:2", "boss_phase:3", "extract"]
	formations = ["ingress1", "ingress2", "coolant1", "coolant2", "coolant3", "induction1", "induction2",
		"induction3", "containment1", "containment2", "containment3", "boss1", "boss2", "boss3"]
	slots = 4
	extract_requires = "boss_phase:3"
	start_rules = {"ingress1": "", "ingress2": "", "coolant1": "ingress_breach", "coolant2": "ingress_breach",
		"coolant3": "valve_shatter", "induction1": "turbines_overloaded", "induction2": "turbines_overloaded",
		"induction3": "resonance_disable", "containment1": "conduits_severed",
		"containment2": "conduits_severed", "containment3": "radiation_bulwark",
		"boss1": "core_overlook_breach", "boss2": "boss_phase:1", "boss3": "boss_phase:2"}
	complete_rules = {
		"ingress_breach": {"cleared": ["ingress1", "ingress2"]},
		"coolant_douse": {"cleared": ["coolant1"]},
		"valve_shatter": {"has": ["coolant_douse"], "cleared": ["coolant2"]},
		"turbines_overloaded": {"has": ["valve_shatter"], "cleared": ["coolant3"]},
		"arc_phase": {"cleared": ["induction1"]},
		"resonance_disable": {"has": ["arc_phase"], "cleared": ["induction2"]},
		"conduits_severed": {"has": ["resonance_disable"], "cleared": ["induction3"]},
		"radiation_bulwark": {"cleared": ["containment1", "containment2"]},
		"core_overlook_breach": {"has": ["radiation_bulwark"], "cleared": ["containment3"]},
		"boss_phase:1": {"cleared": ["boss1"]},
		"boss_phase:2": {"has": ["boss_phase:1"], "cleared": ["boss2"]},
		"boss_phase:3": {"has": ["boss_phase:2"], "cleared": ["boss3"]}}
