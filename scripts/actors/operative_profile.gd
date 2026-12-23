class_name OperativeProfile
extends RefCounted
## Tactical statistics, passives, mobility profile and neon styling of one playable operative.
## Port of OperativeProfile.cs. Use [OperativeRegistry] to look one up.

var id: String = "cyber_shogun"
var display_name: String = "Cyber Shogun"
var civilian_name: String = "Kaito Kurogane"
var class_tag: String = "VANGUARD // STRIKER"
var primary_ability_name: String = "Shogun's Flash"
var secondary_ability_name: String = "Kinetic Parry"
var dash_ability_name: String = "Blade Dash"
var max_health: float = 100.0
var max_shield: float = 50.0
var move_speed: float = 400.0
var jump_velocity: float = -1000.0
var dash_cooldown: float = 1.0
var dash_speed: float = 800.0
var melee_primary_damage: float = 35.0
var melee_secondary_damage: float = 25.0
var shield_regen_rate: float = 15.0
var damage_reduction: float = 0.0
var theme_color: Color = Color(0.0, 0.94, 1.0, 1.0)
var aura_modulate: Color = Color(1.0, 1.0, 1.0, 1.0)

## Looks a profile up by name (see [method OperativeRegistry.get_profile]).
static func get_profile(name: String = "") -> OperativeProfile:
	return OperativeRegistry.get_profile(name)
