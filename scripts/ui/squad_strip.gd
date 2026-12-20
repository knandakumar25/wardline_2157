class_name SquadStrip
extends HBoxContainer
## A compact HUD row showing the six operatives in roster order: the active one highlighted,
## unlocked ones dimmed and locked ones as "?" placeholders, each labelled with its number key. It
## rebuilds when the active operative changes or a new operative joins.

var _player: Node
var _prompts: Node
var _roster: OperativeRoster = OperativeRoster.current()


## Short on-screen names so six slots fit in a row.
static func _short_name(operative: String) -> String:
	match operative:
		"Cyber Shogun": return "SHOGUN"
		"Apex Titan": return "TITAN"
		"Aura Phoenicia": return "AURA"
		"Mirage Blade": return "MIRAGE"
		"Surya Prime": return "SURYA"
	return operative.to_upper()


## Binds to the player (profile changes; any node with an [code]operative_profile_changed[/code]
## signal and an [code]active_profile[/code] property) and the roster (new unlocks), then draws.
func bind(player: Node) -> void:
	_player = player
	_roster = OperativeRoster.current()
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_theme_constant_override("separation", 6)
	if player.has_signal("operative_profile_changed"):
		player.connect("operative_profile_changed", _on_profile_changed)
	_roster.operative_unlocked.connect(_on_unlocked)
	# Rebuild owns every child slot, so the listener stays on this node rather than a child.
	_prompts = get_node_or_null("/root/InputPromptService")
	if _prompts != null:
		_prompts.connect("prompts_changed", _rebuild)
	_rebuild()


## Refreshes the highlight after a fielded operative changes.
func _on_profile_changed(_profile: Variant = null) -> void:
	_rebuild()


## Refreshes ownership and availability when a story recruit joins.
func _on_unlocked(_name: String) -> void:
	_rebuild()


## Unsubscribes from the long-lived roster/player/prompt signals so a freed strip is never called back.
func _exit_tree() -> void:
	if _prompts != null and is_instance_valid(_prompts) and _prompts.is_connected("prompts_changed", _rebuild):
		_prompts.disconnect("prompts_changed", _rebuild)
	if _roster.operative_unlocked.is_connected(_on_unlocked):
		_roster.operative_unlocked.disconnect(_on_unlocked)
	if _player != null and is_instance_valid(_player) and _player.has_signal("operative_profile_changed") \
			and _player.is_connected("operative_profile_changed", _on_profile_changed):
		_player.disconnect("operative_profile_changed", _on_profile_changed)


## Recreates the slot panels from the roster state.
func _rebuild() -> void:
	if not is_inside_tree() and get_parent() == null:
		return
	# These passive panels own no input callbacks. Free them now so an in-place prompt refresh
	# during scene teardown cannot leave detached queued nodes.
	for child in get_children():
		child.free()
	var active := _roster.active
	if _player != null and _player.get("active_profile") != null:
		active = _player.get("active_profile").display_name
	for i in OperativeRoster.ROSTER_ORDER.size():
		var op_name: String = OperativeRoster.ROSTER_ORDER[i]
		var unlocked := _roster.is_unlocked(op_name)
		var is_active := op_name == active
		var style := StyleBoxFlat.new()
		style.bg_color = Color(.02, .12, .2, .94) if is_active else Color(.015, .025, .06, .78)
		if is_active:
			style.border_color = Color(.47, .94, 1)
		elif unlocked:
			style.border_color = Color(.1, .6, .75, .8)
		else:
			style.border_color = Color(.25, .28, .35, .8)
		style.content_margin_left = 8
		style.content_margin_right = 8
		style.content_margin_top = 4
		style.content_margin_bottom = 4
		style.set_border_width_all(3 if is_active else 1)
		style.set_corner_radius_all(6)
		var panel := PanelContainer.new()
		panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
		panel.add_theme_stylebox_override("panel", style)
		var label := Label.new()
		label.mouse_filter = Control.MOUSE_FILTER_IGNORE
		if not unlocked:
			label.text = "%s???" % _slot_binding(i)
		elif _roster.is_available(op_name):
			label.text = "%s%s" % [_slot_binding(i), _short_name(op_name)]
		else:
			label.text = "SURYA / " + WildfireText.get_text("NAMES_SURYA_QUEUE", "Protecting the queue")
		label.add_theme_font_size_override("font_size", 12)
		label.add_theme_color_override("font_color", Color.WHITE if is_active else (Color(.6, .85, .95) if unlocked else Color(.45, .48, .55)))
		var font := load("res://assets/fonts/Orbitron-VariableFont.ttf") as FontFile
		if font != null:
			label.add_theme_font_override("font", font)
		panel.add_child(label)
		add_child(panel)


## Direct-slot keys show only for keyboard prompts; pads cycle the squad through the HUD's named actions.
func _slot_binding(index: int) -> String:
	if _prompts != null and bool(_prompts.get("is_gamepad")):
		return ""
	return InputPromptBinding.binding_text("squad_slot_%d" % (index + 1)) + " "
