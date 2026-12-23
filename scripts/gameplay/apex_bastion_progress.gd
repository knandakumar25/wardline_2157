class_name ApexBastionProgress
extends LaterMissionProgress
## Mission 11 (The Apex Bastion): summit, flak, redoubt and praetorian sectors, the Bastion Praetor
## phases and the citadel blast-door breach.


func _configure() -> void:
	objectives = ["staging_secured", "flak_coolant_doused", "titan_clamp_shattered", "flak_battery_neutralized",
		"laser_curtain_phased", "thermal_vent_absorbed", "lower_redoubt_cleared", "acoustic_lock_resonated",
		"elevator_shaft_scaled", "bastion_praetor_phase:1", "bastion_praetor_phase:2",
		"bastion_praetor_phase:3", "citadel_blast_doors_breached", "extract"]
	formations = ["summit1", "summit2", "flak1", "flak2", "flak3", "redoubt1", "redoubt2", "redoubt3",
		"praetorian1", "praetorian2", "arena1", "arena2", "arena3", "breach1"]
	slots = 4
	extract_requires = "citadel_blast_doors_breached"
	start_rules = {"summit1": "", "summit2": "", "flak1": "staging_secured", "flak2": "staging_secured",
		"flak3": "titan_clamp_shattered", "redoubt1": "flak_battery_neutralized",
		"redoubt2": "flak_battery_neutralized", "redoubt3": "thermal_vent_absorbed",
		"praetorian1": "lower_redoubt_cleared", "praetorian2": "acoustic_lock_resonated",
		"arena1": "elevator_shaft_scaled", "arena2": "bastion_praetor_phase:1",
		"arena3": "bastion_praetor_phase:2", "breach1": "bastion_praetor_phase:3"}
	complete_rules = {
		"staging_secured": {"cleared": ["summit1", "summit2"]},
		"flak_coolant_doused": {"cleared": ["flak1"]},
		"titan_clamp_shattered": {"has": ["flak_coolant_doused"], "cleared": ["flak2"]},
		"flak_battery_neutralized": {"has": ["titan_clamp_shattered"], "cleared": ["flak3"]},
		"laser_curtain_phased": {"cleared": ["redoubt1"]},
		"thermal_vent_absorbed": {"has": ["laser_curtain_phased"], "cleared": ["redoubt2"]},
		"lower_redoubt_cleared": {"has": ["thermal_vent_absorbed"], "cleared": ["redoubt3"]},
		"acoustic_lock_resonated": {"cleared": ["praetorian1"]},
		"elevator_shaft_scaled": {"has": ["acoustic_lock_resonated"], "cleared": ["praetorian2"]},
		"bastion_praetor_phase:1": {"cleared": ["arena1"]},
		"bastion_praetor_phase:2": {"has": ["bastion_praetor_phase:1"], "cleared": ["arena2"]},
		"bastion_praetor_phase:3": {"has": ["bastion_praetor_phase:2"], "cleared": ["arena3"]},
		"citadel_blast_doors_breached": {"has": ["bastion_praetor_phase:3"], "cleared": ["breach1"]}}
