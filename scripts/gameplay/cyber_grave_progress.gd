class_name CyberGraveProgress
extends LaterMissionProgress
## Mission 6 (Cyber-Grave Labs): sector progression, stasis pod liberations, coolant overrides,
## barrier bypasses and core security encounters.


func _configure() -> void:
	objectives = ["sump_breach", "pod:1", "pod:2", "incubation_cleared", "coolant_override",
		"resonance_bypass", "grid_phase", "siphon_contain", "core_defense:1", "core_defense:2",
		"core_defense:3", "vault_override", "extract"]
	formations = ["sump1", "sump2", "incubate1", "incubate2", "incubate3", "coolant1", "coolant2",
		"resonance1", "resonance2", "laser1", "siphon1", "siphon2", "core1", "core2", "core3"]
	slots = 4
	extract_requires = "vault_override"
	start_rules = {"sump1": "", "sump2": "", "incubate1": "sump_breach", "incubate2": "sump_breach",
		"incubate3": "sump_breach", "coolant1": "incubation_cleared", "coolant2": "incubation_cleared",
		"resonance1": "coolant_override", "resonance2": "coolant_override", "laser1": "resonance_bypass",
		"siphon1": "grid_phase", "siphon2": "grid_phase", "core1": "siphon_contain",
		"core2": "core_defense:1", "core3": "core_defense:2"}
	complete_rules = {
		"sump_breach": {"cleared": ["sump1", "sump2"]},
		"pod:1": {"cleared": ["incubate1"]},
		"pod:2": {"cleared": ["incubate2"]},
		"incubation_cleared": {"has": ["pod:1", "pod:2"], "cleared": ["incubate3"]},
		"coolant_override": {"cleared": ["coolant1", "coolant2"]},
		"resonance_bypass": {"cleared": ["resonance1", "resonance2"]},
		"grid_phase": {"cleared": ["laser1"]},
		"siphon_contain": {"cleared": ["siphon1", "siphon2"]},
		"core_defense:1": {"cleared": ["core1"]},
		"core_defense:2": {"cleared": ["core2"]},
		"core_defense:3": {"cleared": ["core3"]}}
