class_name OperativeRegistry
extends RefCounted
## Operative profiles and lookups for deployment. Port of OperativeRegistry in OperativeProfile.cs.

static var _profiles: Dictionary = {}

## Builds one profile from its fields.
static func _make(f: Dictionary) -> OperativeProfile:
	var p := OperativeProfile.new()
	for key in f:
		p.set(key, f[key])
	return p

## Builds the table on first use.
static func _build() -> void:
	_profiles["Cyber Shogun"] = _make({
		"id": "cyber_shogun",
		"display_name": "Cyber Shogun",
		"civilian_name": "Kaito Kurogane",
		"class_tag": "VANGUARD // STRIKER",
		"primary_ability_name": "Shogun's Flash",
		"secondary_ability_name": "Kinetic Parry",
		"dash_ability_name": "Blade Dash",
		"max_health": 100.0,
		"max_shield": 50.0,
		"move_speed": 400.0,
		"jump_velocity": -1000.0,
		"dash_cooldown": 1.0,
		"dash_speed": 800.0,
		"melee_primary_damage": 35.0,
		"melee_secondary_damage": 25.0,
		"shield_regen_rate": 15.0,
		"damage_reduction": 0.0,
		"theme_color": Color(0, 0.94, 1, 1),
		"aura_modulate": Color(1.0, 1.0, 1.0, 1),
	})
	_profiles["Surya Prime"] = _make({
		"id": "surya_prime",
		"display_name": "Surya Prime",
		"civilian_name": "Arjun Varma",
		"class_tag": "SOLAR BULWARK // TANK",
		"primary_ability_name": "Solar Shield Bash",
		"secondary_ability_name": "Aegis of the Sun",
		"dash_ability_name": "Vanguard Dash",
		"max_health": 140.0,
		"max_shield": 80.0,
		"move_speed": 360.0,
		"jump_velocity": -960.0,
		"dash_cooldown": 1.4,
		"dash_speed": 700.0,
		"melee_primary_damage": 45.0,
		"melee_secondary_damage": 30.0,
		"shield_regen_rate": 20.0,
		"damage_reduction": 0.15,
		"theme_color": Color(1.0, 0.84, 0.1, 1),
		"aura_modulate": Color(1.2, 1.05, 0.7, 1),
	})
	_profiles["Oceanus"] = _make({
		"id": "oceanus",
		"display_name": "Oceanus",
		"civilian_name": "Kiana Vaea",
		"class_tag": "HYDRO VANGUARD // TACTICIAN",
		"primary_ability_name": "Tidal Torrent",
		"secondary_ability_name": "Maelstrom Vortex",
		"dash_ability_name": "Aqua Jet",
		"max_health": 90.0,
		"max_shield": 70.0,
		"move_speed": 430.0,
		"jump_velocity": -1020.0,
		"dash_cooldown": 0.8,
		"dash_speed": 860.0,
		"melee_primary_damage": 30.0,
		"melee_secondary_damage": 22.0,
		"shield_regen_rate": 25.0,
		"damage_reduction": 0.05,
		"theme_color": Color(0.0, 0.92, 0.85, 1),
		"aura_modulate": Color(0.8, 1.15, 1.1, 1),
	})
	_profiles["Mirage Blade"] = _make({
		"id": "mirage_blade",
		"display_name": "Mirage Blade",
		"civilian_name": "Zayd Al-Mansoor",
		"class_tag": "PHANTOM INFILTRATOR // ASSASSIN",
		"primary_ability_name": "Phase Blink",
		"secondary_ability_name": "Holographic Decoy",
		"dash_ability_name": "Phase Dash",
		"max_health": 80.0,
		"max_shield": 40.0,
		"move_speed": 460.0,
		"jump_velocity": -1060.0,
		"dash_cooldown": 0.6,
		"dash_speed": 1000.0,
		"melee_primary_damage": 44.0,
		"melee_secondary_damage": 28.0,
		"shield_regen_rate": 12.0,
		"damage_reduction": 0.0,
		"theme_color": Color(0.1, 1.0, 0.5, 1),
		"aura_modulate": Color(0.75, 1.25, 0.85, 1),
	})
	_profiles["Apex Titan"] = _make({
		"id": "apex_titan",
		"display_name": "Apex Titan",
		"civilian_name": "King Tariq Nzinga",
		"class_tag": "ELECTRO-MAGNETIC // JUGGERNAUT",
		"primary_ability_name": "Tectonic Slam",
		"secondary_ability_name": "Magnetic Tether",
		"dash_ability_name": "Titan Surge",
		"max_health": 160.0,
		"max_shield": 60.0,
		"move_speed": 340.0,
		"jump_velocity": -940.0,
		"dash_cooldown": 1.6,
		"dash_speed": 750.0,
		"melee_primary_damage": 52.0,
		"melee_secondary_damage": 35.0,
		"shield_regen_rate": 16.0,
		"damage_reduction": 0.20,
		"theme_color": Color(0.7, 0.2, 1.0, 1),
		"aura_modulate": Color(1.15, 0.85, 1.3, 1),
	})
	_profiles["Aura Phoenicia"] = _make({
		"id": "phoenicia",
		"display_name": "Aura Phoenicia",
		"civilian_name": "Maya Khoury",
		"class_tag": "PRISMATIC RESONANCE // SOUND WEAVER",
		"primary_ability_name": "Harmonic Pulse",
		"secondary_ability_name": "Prism Reverberation",
		"dash_ability_name": "Wave Glide",
		"max_health": 95.0,
		"max_shield": 55.0,
		"move_speed": 420.0,
		"jump_velocity": -1010.0,
		"dash_cooldown": 0.85,
		"dash_speed": 830.0,
		"melee_primary_damage": 34.0,
		"melee_secondary_damage": 24.0,
		"shield_regen_rate": 18.0,
		"damage_reduction": 0.08,
		"theme_color": Color(1.0, 0.2, 0.65, 1),
		"aura_modulate": Color(1.2, 0.85, 1.15, 1),
	})

## All six profiles.
static func all_profiles() -> Array:
	if _profiles.is_empty():
		_build()
	return _profiles.values()

## The profile for an operative name. Blank or unknown names give Cyber Shogun; exact names are matched ignoring case, then aliases such as "kaito" or "titan".
static func get_profile(name: String = "") -> OperativeProfile:
	if _profiles.is_empty():
		_build()
	var trimmed := name.strip_edges()
	if trimmed.is_empty():
		return _profiles["Cyber Shogun"]
	for key: String in _profiles:
		if key.nocasecmp_to(trimmed) == 0:
			return _profiles[key]
	var lower := trimmed.to_lower()
	for word in ["shogun", "kaito"]:
		if lower.contains(word):
			return _profiles["Cyber Shogun"]
	for word in ["surya", "arjun"]:
		if lower.contains(word):
			return _profiles["Surya Prime"]
	for word in ["oceanus", "kiana"]:
		if lower.contains(word):
			return _profiles["Oceanus"]
	for word in ["mirage", "zayd"]:
		if lower.contains(word):
			return _profiles["Mirage Blade"]
	for word in ["titan", "tariq", "apex"]:
		if lower.contains(word):
			return _profiles["Apex Titan"]
	for word in ["phoenicia", "maya", "aura"]:
		if lower.contains(word):
			return _profiles["Aura Phoenicia"]
	return _profiles["Cyber Shogun"]
