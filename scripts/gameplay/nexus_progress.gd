class_name NexusProgress
extends LaterMissionProgress
## Mission 10 (The Cyber-Nexus): coolant, data and neural sectors, the Nexus Overseer phases and the
## quantum node override.


func _configure() -> void:
	objectives = ["ingress_confirmed", "helium_manifold_doused", "server_bracket_shattered",
		"cooling_vaults_secured", "laser_firewall_phased", "biometric_firewall_absorbed",
		"optical_conduits_secured", "cipher_resonance_bypassed", "neural_substation_breached",
		"nexus_overseer_phase:1", "nexus_overseer_phase:2", "nexus_overseer_phase:3",
		"quantum_nodes_overridden", "extract"]
	formations = ["ingress1", "ingress2", "coolant1", "coolant2", "coolant3", "data1", "data2", "data3",
		"neural1", "neural2", "neural3", "core1", "core2", "core3"]
	slots = 4
	extract_requires = "quantum_nodes_overridden"
	start_rules = {"ingress1": "", "ingress2": "", "coolant1": "ingress_confirmed", "coolant2": "ingress_confirmed",
		"coolant3": "server_bracket_shattered", "data1": "cooling_vaults_secured", "data2": "cooling_vaults_secured",
		"data3": "biometric_firewall_absorbed", "neural1": "optical_conduits_secured",
		"neural2": "optical_conduits_secured", "neural3": "cipher_resonance_bypassed",
		"core1": "neural_substation_breached", "core2": "nexus_overseer_phase:1", "core3": "nexus_overseer_phase:2"}
	complete_rules = {
		"ingress_confirmed": {"cleared": ["ingress1", "ingress2"]},
		"helium_manifold_doused": {"cleared": ["coolant1"]},
		"server_bracket_shattered": {"has": ["helium_manifold_doused"], "cleared": ["coolant2"]},
		"cooling_vaults_secured": {"has": ["server_bracket_shattered"], "cleared": ["coolant3"]},
		"laser_firewall_phased": {"cleared": ["data1"]},
		"biometric_firewall_absorbed": {"has": ["laser_firewall_phased"], "cleared": ["data2"]},
		"optical_conduits_secured": {"has": ["biometric_firewall_absorbed"], "cleared": ["data3"]},
		"cipher_resonance_bypassed": {"cleared": ["neural1", "neural2"]},
		"neural_substation_breached": {"has": ["cipher_resonance_bypassed"], "cleared": ["neural3"]},
		"nexus_overseer_phase:1": {"cleared": ["core1"]},
		"nexus_overseer_phase:2": {"has": ["nexus_overseer_phase:1"], "cleared": ["core2"]},
		"nexus_overseer_phase:3": {"has": ["nexus_overseer_phase:2"], "cleared": ["core3"]},
		"quantum_nodes_overridden": {"has": ["nexus_overseer_phase:3"]}}
