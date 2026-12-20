class_name CyberCombatHud
extends CanvasLayer
## Tactical combat HUD: shield/health bars, dash cooldown, primary-ability badge, combo
## notifications and the boss health bar with its phase badge. Port of CyberCombatHud.cs.
##
## The player and boss are untyped nodes: the HUD reads their members by snake_case name and, until
## the final switch (when the C# actors still exist), falls back to the C# PascalCase names. The
## signals it listens to are health_changed(current, max, shield, max_shield), dash_cooldown_updated,
## combo_changed, player_defeated, operative_profile_changed, boss_health_changed and boss_defeated.

var _health_bar: ProgressBar
var _shield_bar: ProgressBar
var _status_label: Label
var _points_label: Label
var _dash_badge: Label
var _katana_badge: Label
var _combo_container: Control
var _combo_label: Label
var _boss_status_container: Control
var _boss_health_bar: ProgressBar
var _boss_phase_badge: Label
var _player: Node
var _boss: Node


## Reads a member by snake_case name, or its C# PascalCase name while the C# actors still exist.
static func _field(obj: Object, snake: String) -> Variant:
	if obj == null:
		return null
	var value: Variant = obj.get(snake)
	return value if value != null else obj.get(snake.to_pascal_case())


## Connects a signal by snake_case name, or its C# PascalCase name.
static func _hook(obj: Object, snake: String, target: Callable) -> void:
	if obj.has_signal(snake):
		obj.connect(snake, target)
	elif obj.has_signal(snake.to_pascal_case()):
		obj.connect(snake.to_pascal_case(), target)


## Finds the HUD nodes (all optional) and binds the player and boss found in the scene.
func _ready() -> void:
	_health_bar = get_node_or_null("RootControl/PlayerStatusContainer/VBox/HealthBar")
	_shield_bar = get_node_or_null("RootControl/PlayerStatusContainer/VBox/ShieldBar")
	_status_label = get_node_or_null("RootControl/PlayerStatusContainer/VBox/StatusLabel")
	_points_label = get_node_or_null("%PointsLabel")
	_dash_badge = get_node_or_null("RootControl/PlayerStatusContainer/VBox/AbilitiesHBox/DashBadge")
	_katana_badge = get_node_or_null("RootControl/PlayerStatusContainer/VBox/AbilitiesHBox/KatanaBadge")
	_combo_container = get_node_or_null("RootControl/ComboContainer")
	_combo_label = get_node_or_null("RootControl/ComboContainer/ComboLabel")
	_boss_status_container = get_node_or_null("RootControl/BossStatusContainer")
	_boss_health_bar = get_node_or_null("RootControl/BossStatusContainer/VBox/BossHealthBar")
	_boss_phase_badge = get_node_or_null("RootControl/BossStatusContainer/VBox/PhaseBadge")
	if _combo_container != null:
		_combo_container.modulate = Color(1, 1, 1, 0)
	bind_player()
	bind_boss()


## Finds (or is given) the player and binds its combat signals, then shows its current values.
func bind_player(player: Node = null) -> void:
	if player != null:
		_player = player
	elif is_inside_tree():
		_player = get_tree().root.find_child("CyberShogun", true, false)
	if _player == null:
		return
	_hook(_player, "health_changed", _on_health_changed)
	_hook(_player, "dash_cooldown_updated", _on_dash_cooldown_updated)
	_hook(_player, "combo_changed", _on_combo_changed)
	_hook(_player, "player_defeated", _on_player_defeated)
	_hook(_player, "operative_profile_changed", _on_operative_profile_changed)
	var profile: Variant = _field(_player, "active_profile")
	if profile != null:
		_on_operative_profile_changed(profile)
	_on_health_changed(_field(_player, "current_health"), _field(_player, "max_health"), _field(_player, "current_shield"), _field(_player, "max_shield"))
	_on_dash_cooldown_updated(_field(_player, "dash_cooldown_timer"), _field(_player, "dash_cooldown"))


## True when the bound player is the top-down operative (its ability key differs).
func _player_is_isometric() -> bool:
	if _player == null or _player.get_script() == null:
		return false
	return String(_player.get_script().resource_path).get_file().to_lower().replace("_", "").begins_with("isometricoperative")


## Refreshes the ability badges' localized names and theme colour.
func _on_operative_profile_changed(profile: Variant) -> void:
	if profile == null:
		return
	var color: Color = _field(profile, "theme_color")
	if _katana_badge != null:
		var key := "[Q / RT]" if _player_is_isometric() else "[F]"
		WildfireText.set_text(_katana_badge, "text", "HUD_PRIMARY_ABILITY", key + " {0}",
			[WildfireText.display_value(_field(profile, "primary_ability_name"), true)])
		_katana_badge.modulate = color
	if _dash_badge != null:
		WildfireText.set_text(_dash_badge, "text", "UI_CYBERCOMBATHUD_ONOPERATIVEPROFILECHANGED_6315AA8C", "[SHIFT] {0} // READY",
			[WildfireText.display_value(_field(profile, "dash_ability_name"), true)])
		_dash_badge.modulate = color


## Tweens a bar to a value; a node outside the tree (tests) is set directly.
func _set_bar(bar: ProgressBar, maximum: float, value: float) -> void:
	bar.max_value = maximum
	if is_inside_tree():
		create_tween().tween_property(bar, "value", value, 0.2)
	else:
		bar.value = value


## Updates the health and shield bars and the status line.
func _on_health_changed(current_health: float, max_health: float, current_shield: float, max_shield: float) -> void:
	if _health_bar != null:
		_set_bar(_health_bar, max_health, current_health)
	if _shield_bar != null:
		_set_bar(_shield_bar, max_shield, current_shield)
	if _status_label != null:
		var op_tag := ""
		var profile: Variant = _field(_player, "active_profile")
		if profile != null:
			op_tag = "%s // " % _field(profile, "display_name")
		WildfireText.set_text(_status_label, "text", "UI_CYBERCOMBATHUD_ONHEALTHCHANGED_CFD797B5", "{0}SHIELD: {1}/{2} | HP: {3}/{4}",
			[WildfireText.display_value(op_tag, true), int(current_shield), int(max_shield), int(current_health), int(max_health)])


## Shows the dash cooldown, or READY when it is over.
func _on_dash_cooldown_updated(remaining: float, _max_duration: float) -> void:
	if _dash_badge == null:
		return
	var profile: Variant = _field(_player, "active_profile")
	var dash_name: String = _field(profile, "dash_ability_name") if profile != null else "BLADE DASH"
	var theme: Color = _field(profile, "theme_color") if profile != null else Color(0, 0.94, 1, 1)
	if remaining > 0.05:
		WildfireText.set_text(_dash_badge, "text", "UI_CYBERCOMBATHUD_ONDASHCOOLDOWNUPDATED_A683045F", "[SHIFT] {0} ({1}s)",
			[WildfireText.display_value(dash_name, true), "%.1f" % remaining])
		_dash_badge.modulate = Color(0.6, 0.6, 0.6, 0.8)
	else:
		WildfireText.set_text(_dash_badge, "text", "UI_CYBERCOMBATHUD_ONDASHCOOLDOWNUPDATED_6315AA8C", "[SHIFT] {0} // READY",
			[WildfireText.display_value(dash_name, true)])
		_dash_badge.modulate = theme


## Pops the combo banner for 2+ hits and fades it for fewer.
func _on_combo_changed(combo_count: int) -> void:
	if _combo_container == null or _combo_label == null:
		return
	if combo_count > 1:
		var title := "HYPER OVERDRIVE!"
		match combo_count:
			2: title = "DOUBLE STRIKE!"
			3: title = "TRIPLE COMBO!"
			4: title = "QUAD BLADE!"
			5: title = "TACTICAL OVERDRIVE!"
		WildfireText.set_text(_combo_label, "text", "UI_CYBERCOMBATHUD_ONCOMBOCHANGED_BF63C51E", "{0}x COMBO // {1}",
			[combo_count, WildfireText.display_value(title)])
		if is_inside_tree():
			var tween := create_tween()
			tween.tween_property(_combo_container, "modulate:a", 1.0, 0.12)
			tween.parallel().tween_property(_combo_container, "scale", Vector2(1.15, 1.15), 0.1)
			tween.tween_property(_combo_container, "scale", Vector2.ONE, 0.15)
		else:
			_combo_container.modulate = Color(1, 1, 1, 1)
			_combo_container.scale = Vector2.ONE
	elif is_inside_tree():
		create_tween().tween_property(_combo_container, "modulate:a", 0.0, 0.35)
	else:
		_combo_container.modulate = Color(1, 1, 1, 0)


## Shows the defeat message in red.
func _on_player_defeated() -> void:
	if _status_label != null:
		_status_label.text = "OPERATIVE CRITICAL // SYSTEM REBOOTING..."
		_status_label.modulate = Color(1, 0.2, 0.2, 1)


## Finds (or is given) the level boss and binds it; hides the boss panel when there is none.
func bind_boss(boss: Node = null) -> void:
	if boss != null:
		_boss = boss
	elif is_inside_tree():
		_boss = get_tree().root.find_child("CyberBossMech2D", true, false)
	if _boss != null:
		if _boss_status_container != null:
			_boss_status_container.visible = true
		_hook(_boss, "boss_health_changed", _on_boss_health_changed)
		_hook(_boss, "boss_defeated", _on_boss_defeated)
		_on_boss_health_changed(_field(_boss, "current_health"), _field(_boss, "max_health"), _field(_boss, "current_phase"))
	elif _boss_status_container != null:
		_boss_status_container.visible = false


## Connects a later mission's spawned boss and restores visible telemetry after an arena retry.
func bind_campaign_boss(boss: Node) -> void:
	if _boss_status_container != null:
		_boss_status_container.visible = true
		_boss_status_container.modulate = Color.WHITE
	_hook(boss, "boss_health_changed", func(current: float, maximum: float, phase: int) -> void:
		_on_boss_health_changed(current, maximum, phase)
		if _boss_phase_badge != null and bool(_field(boss, "phase_blocked")):
			_boss_phase_badge.text = "CLEAR SUPPORTING DEFENDERS // PHASE HELD")
	_hook(boss, "boss_defeated", _on_boss_defeated)
	_on_boss_health_changed(_field(boss, "current_health"), _field(boss, "max_health"), _field(boss, "current_phase"))


## Hides abandoned boss telemetry until the replacement attempt spawns.
func hide_campaign_boss() -> void:
	if _boss_status_container != null:
		_boss_status_container.visible = false


## Shows boss health and the numbered phase.
func _on_boss_health_changed(current: float, maximum: float, phase: int) -> void:
	if _boss_health_bar != null:
		_set_bar(_boss_health_bar, maximum, current)
	if _boss_phase_badge != null:
		if phase >= 2:
			WildfireText.set_text(_boss_phase_badge, "text", "UI_CYBERCOMBATHUD_ONBOSSHEALTHCHANGED_DF587709", "PHASE {0} // OVERDRIVE", [phase])
			_boss_phase_badge.modulate = Color(1, 0.25, 0.25, 1)
		else:
			_boss_phase_badge.text = "PHASE 1 // TACTICAL HOVER"
			_boss_phase_badge.modulate = Color(1, 0.85, 0.2, 0.95)


## Shows the neutralised message and fades the boss panel out.
func _on_boss_defeated() -> void:
	if _boss_phase_badge != null:
		_boss_phase_badge.text = "MECH NEUTRALIZED // EXTRACTION GATE OPEN"
		_boss_phase_badge.modulate = Color(0, 0.94, 1, 1)
	if _boss_status_container != null and is_inside_tree():
		var tween := create_tween()
		tween.tween_interval(1.5)
		tween.tween_property(_boss_status_container, "modulate:a", 0.0, 0.8)
