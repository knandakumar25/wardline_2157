class_name StratosProgress
extends LaterMissionProgress
## Mission 8 (Stratos Docks): perimeter ingress, cryo fuel, scanner grid, flak gantry, hangar
## overlook and the Aero-Centurion phases.


func _configure() -> void:
	objectives = ["perimeter_ingress", "cryo_fuel_douse", "titan_clamp_shatter", "fuel_conduits_secured",
		"scanner_grid_phase", "radar_resonance_disable", "scanner_array_cleared", "flak_bulwark_breach",
		"hangar_overlook_breach", "aero_guardian_phase:1", "aero_guardian_phase:2", "aero_guardian_phase:3", "extract"]
	formations = ["catwalk1", "catwalk2", "fuel1", "fuel2", "fuel3", "scanner1", "scanner2", "scanner3",
		"gantry1", "gantry2", "gantry3", "hangar1", "hangar2", "hangar3"]
	slots = 4
	extract_requires = "aero_guardian_phase:3"
	start_rules = {"catwalk1": "", "catwalk2": "", "fuel1": "perimeter_ingress", "fuel2": "perimeter_ingress",
		"fuel3": "titan_clamp_shatter", "scanner1": "fuel_conduits_secured", "scanner2": "fuel_conduits_secured",
		"scanner3": "radar_resonance_disable", "gantry1": "scanner_array_cleared",
		"gantry2": "scanner_array_cleared", "gantry3": "flak_bulwark_breach",
		"hangar1": "hangar_overlook_breach", "hangar2": "aero_guardian_phase:1", "hangar3": "aero_guardian_phase:2"}
	complete_rules = {
		"perimeter_ingress": {"cleared": ["catwalk1", "catwalk2"]},
		"cryo_fuel_douse": {"cleared": ["fuel1"]},
		"titan_clamp_shatter": {"has": ["cryo_fuel_douse"], "cleared": ["fuel2"]},
		"fuel_conduits_secured": {"has": ["titan_clamp_shatter"], "cleared": ["fuel3"]},
		"scanner_grid_phase": {"cleared": ["scanner1"]},
		"radar_resonance_disable": {"has": ["scanner_grid_phase"], "cleared": ["scanner2"]},
		"scanner_array_cleared": {"has": ["radar_resonance_disable"], "cleared": ["scanner3"]},
		"flak_bulwark_breach": {"cleared": ["gantry1", "gantry2"]},
		"hangar_overlook_breach": {"has": ["flak_bulwark_breach"], "cleared": ["gantry3"]},
		"aero_guardian_phase:1": {"cleared": ["hangar1"]},
		"aero_guardian_phase:2": {"has": ["aero_guardian_phase:1"], "cleared": ["hangar2"]},
		"aero_guardian_phase:3": {"has": ["aero_guardian_phase:2"], "cleared": ["hangar3"]}}
