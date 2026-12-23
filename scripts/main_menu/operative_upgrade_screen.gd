class_name OperativeUpgradeScreen
extends Control
## The operative augmentation screen: level, sparks bar, skill points, effective stat bonuses and the
## three upgrade tracks. It reads and changes progression through CPM.instance
## (the GDScript manager) and tells its host through [signal upgrades_changed] and [signal closed].

# The GDScript manager has no class_name (it is an autoload), so it is preloaded by path.
const CPM := preload("res://scripts/managers/character_progression_manager.gd")

signal closed
signal upgrades_changed(operative_name: String)

var _current_operative := "Cyber Shogun"
var _nodes_initialized := false

var _screen_title_label: Label
var _operative_name_label: Label
var _operative_class_label: Label
var _level_badge_label: Label
var _sparks_progress_label: Label
var _sparks_progress_bar: ProgressBar
var _level_up_btn: Button
var _harvest_sparks_btn: Button
var _skill_points_label: Label
var _bank_sparks_label: Label
var _health_stat_label: Label
var _speed_stat_label: Label
var _damage_stat_label: Label
var _cdr_stat_label: Label
var _track_panels: Array[PanelContainer] = [null, null, null]
var _track_name_labels: Array[Label] = [null, null, null]
var _track_rank_labels: Array[Label] = [null, null, null]
var _track_desc_labels: Array[Label] = [null, null, null]
var _track_next_labels: Array[Label] = [null, null, null]
var _track_upgrade_btns: Array[Button] = [null, null, null]
var _back_btn: Button
var _respec_btn: Button


func _ready() -> void:
	_ensure_node_references()
	refresh_ui()
	var sounds := get_node_or_null("/root/UISoundManager")
	if sounds != null and sounds.has_method("auto_wire_buttons"):
		sounds.call("auto_wire_buttons", self)


func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_node_ready() and visible:
		refresh_ui()


## Escape or ui_cancel closes the screen.
func _unhandled_input(event: InputEvent) -> void:
	if event.is_action_pressed("ui_cancel") or (event is InputEventKey and event.pressed and event.keycode == KEY_ESCAPE):
		_on_back_btn_pressed()
		get_viewport().set_input_as_handled()


## Looks the scene's nodes up once and connects their buttons.
func _ensure_node_references() -> void:
	if _nodes_initialized:
		return
	_nodes_initialized = true
	_screen_title_label = get_node_or_null("Header/Title")
	_operative_name_label = get_node_or_null("MainVBox/TopCard/VBox/OperativeName")
	_operative_class_label = get_node_or_null("MainVBox/TopCard/VBox/OperativeClass")
	_level_badge_label = get_node_or_null("MainVBox/TopCard/VBox/LevelRow/LevelBadge")
	_sparks_progress_label = get_node_or_null("MainVBox/TopCard/VBox/SparksBox/SparksProgressLabel")
	_sparks_progress_bar = get_node_or_null("MainVBox/TopCard/VBox/SparksBox/SparksProgressBar")
	_level_up_btn = get_node_or_null("MainVBox/TopCard/VBox/ActionRow/LevelUpBtn")
	_harvest_sparks_btn = get_node_or_null("MainVBox/TopCard/VBox/ActionRow/HarvestSparksBtn")
	_skill_points_label = get_node_or_null("MainVBox/TopCard/VBox/ActionRow/SkillPointsLabel")
	_bank_sparks_label = get_node_or_null("Header/BankSparksLabel")
	_health_stat_label = get_node_or_null("MainVBox/StatsPanel/HBox/HealthBox/Value")
	_speed_stat_label = get_node_or_null("MainVBox/StatsPanel/HBox/SpeedBox/Value")
	_damage_stat_label = get_node_or_null("MainVBox/StatsPanel/HBox/DamageBox/Value")
	_cdr_stat_label = get_node_or_null("MainVBox/StatsPanel/HBox/CdrBox/Value")
	_back_btn = get_node_or_null("Header/BackBtn")
	_respec_btn = get_node_or_null("MainVBox/TopCard/VBox/ActionRow/RespecBtn")
	for i in 3:
		var base := "MainVBox/TracksContainer/TrackCard_%d" % i
		_track_panels[i] = get_node_or_null(base)
		_track_name_labels[i] = get_node_or_null(base + "/VBox/HeaderRow/Name")
		_track_rank_labels[i] = get_node_or_null(base + "/VBox/HeaderRow/Rank")
		_track_desc_labels[i] = get_node_or_null(base + "/VBox/Desc")
		_track_next_labels[i] = get_node_or_null(base + "/VBox/NextRankPreview")
		_track_upgrade_btns[i] = get_node_or_null(base + "/VBox/UpgradeBtn")
		if _track_upgrade_btns[i] != null:
			var index := i
			_track_upgrade_btns[i].pressed.connect(func() -> void: _on_upgrade_track_pressed(index))
	if _level_up_btn != null:
		_level_up_btn.pressed.connect(_on_level_up_btn_pressed)
	if _harvest_sparks_btn != null:
		_harvest_sparks_btn.pressed.connect(_on_harvest_sparks_btn_pressed)
	if _respec_btn != null:
		_respec_btn.pressed.connect(_on_respec_btn_pressed)
	if _back_btn != null:
		_back_btn.pressed.connect(_on_back_btn_pressed)


## Shows the screen for [param operative_name] and focuses Level Up (or the first upgrade button).
func open_for_operative(operative_name: String) -> void:
	_current_operative = operative_name
	_ensure_node_references()
	refresh_ui()
	show()
	# Standalone binding tests have no viewport focus owner; real menus focus after entering the tree.
	if not is_inside_tree():
		return
	if _level_up_btn != null and not _level_up_btn.disabled:
		_level_up_btn.grab_focus()
	elif _track_upgrade_btns[0] != null:
		_track_upgrade_btns[0].grab_focus()


## Rewrites every label, bar and button from the operative's progression record.
func refresh_ui() -> void:
	var mgr: Node = CPM.instance
	if mgr == null:
		return
	var hero: Dictionary = mgr.get_operative_data(_current_operative)
	var defs: Array = CPM.get_upgrade_defs(_current_operative)
	var level: int = hero["level"]
	var sparks: int = hero["sparks"]
	var points: int = hero["points"]
	var ranks: Array = hero["ranks"]
	if _operative_name_label != null:
		WildfireText.set_text(_operative_name_label, "Text", "UI_SCHEMA_TEXT", "{0}", [WildfireText.display_value(_current_operative, true)])
	if _operative_class_label != null:
		WildfireText.set_text(_operative_class_label, "Text", "UI_OPERATIVEUPGRADESCREEN_REFRESHUI_E27F28E5", "// LEVEL {0} AUGMENTATION PROFILE", [level])
	var required: int = CPM.get_required_sparks_for_level(level)
	var is_max_level: bool = level >= CPM.MAX_LEVEL
	if _level_badge_label != null:
		_level_badge_label.text = "LVL 10 [MAX]" if is_max_level else WildfireText.interpolate("UI_OPERATIVEUPGRADESCREEN_REFRESHUI_0D221D8C", "LVL {0:D2}", [level])
	if _sparks_progress_label != null:
		_sparks_progress_label.text = "⚡ MAXIMUM AUGMENTATION ACHIEVED" if is_max_level \
			else WildfireText.interpolate("UI_OPERATIVEUPGRADESCREEN_REFRESHUI_40E755D9", "⚡ {0} / {1} SPARKS", [sparks, required])
	if _sparks_progress_bar != null:
		_sparks_progress_bar.min_value = 0
		_sparks_progress_bar.max_value = 1 if is_max_level else required
		_sparks_progress_bar.value = 1 if is_max_level else mini(sparks, required)
	if _level_up_btn != null:
		var can_level: bool = mgr.can_level_up(_current_operative)
		_level_up_btn.disabled = not can_level
		if is_max_level:
			_level_up_btn.text = "MAX LEVEL"
		elif can_level:
			_level_up_btn.text = WildfireText.interpolate("UI_OPERATIVEUPGRADESCREEN_REFRESHUI_0FB72824", "⚡ LEVEL UP ({0} SPARKS)", [required])
		else:
			_level_up_btn.text = WildfireText.interpolate("UI_OPERATIVEUPGRADESCREEN_REFRESHUI_485E8D77", "LEVEL UP ({0} SPARKS)", [required])
	if _skill_points_label != null:
		WildfireText.set_text(_skill_points_label, "Text", "UI_OPERATIVEUPGRADESCREEN_REFRESHUI_F44E89EA", "SKILL POINTS: {0}", [points])
		_skill_points_label.modulate = Color(1, 0.85, 0.2) if points > 0 else Color(0.6, 0.6, 0.7)
	if _bank_sparks_label != null:
		WildfireText.set_text(_bank_sparks_label, "Text", "UI_OPERATIVEUPGRADESCREEN_REFRESHUI_5F702566", "⚡ BANK: {0} SPARKS", [mgr.get_global_sparks_bank()])
	var mods: Dictionary = mgr.get_effective_modifiers(_current_operative)
	if _health_stat_label != null:
		WildfireText.set_text(_health_stat_label, "Text", "UI_OPERATIVEUPGRADESCREEN_REFRESHUI_0FC5D2EC", "+{0:F0}% HP", [mods["health"] * 100.0])
	if _speed_stat_label != null:
		WildfireText.set_text(_speed_stat_label, "Text", "UI_OPERATIVEUPGRADESCREEN_REFRESHUI_4C34DBE4", "+{0:F1}% SPD", [mods["speed"] * 100.0])
	if _damage_stat_label != null:
		WildfireText.set_text(_damage_stat_label, "Text", "UI_OPERATIVEUPGRADESCREEN_REFRESHUI_477FC9D9", "+{0:F0}% ATK", [mods["damage"] * 100.0])
	if _cdr_stat_label != null:
		WildfireText.set_text(_cdr_stat_label, "Text", "UI_OPERATIVEUPGRADESCREEN_REFRESHUI_EC907676", "-{0:F0}% CDR", [mods["cooldown_reduction"] * 100.0])
	for i in mini(3, defs.size()):
		var def = defs[i]
		var rank: int = ranks[i]
		var is_max_rank: bool = rank >= CPM.MAX_UPGRADE_RANK
		if _track_name_labels[i] != null:
			WildfireText.set_text(_track_name_labels[i], "Text", "UI_DISPLAY_PAIR", "{0} {1}", [def.icon, WildfireText.display_value(def.name)])
		if _track_rank_labels[i] != null:
			var pips := ""
			for p in range(1, CPM.MAX_UPGRADE_RANK + 1):
				pips += "■ " if p <= rank else "□ "
			WildfireText.set_text(_track_rank_labels[i], "Text", "UI_OPERATIVEUPGRADESCREEN_REFRESHUI_0FFA836F",
				"[ {0} ]  RANK {1}/{2}", [pips.strip_edges(), rank, CPM.MAX_UPGRADE_RANK])
			_track_rank_labels[i].modulate = Color(1, 0.84, 0.2) if is_max_rank else Color(0, 0.94, 1)
		if _track_desc_labels[i] != null:
			_track_desc_labels[i].text = def.rank_descriptions[rank] if rank > 0 and rank < def.rank_descriptions.size() else def.tagline
		if _track_next_labels[i] != null:
			if is_max_rank:
				_track_next_labels[i].text = "✔ MAXIMUM AUGMENTATION RANK REACHED"
				_track_next_labels[i].modulate = Color(0.2, 0.9, 0.5)
			else:
				var next_desc: String = def.rank_descriptions[rank + 1] if rank + 1 < def.rank_descriptions.size() \
					else "+%.0f%% %s" % [def.stat_bonus_per_rank * 100.0, def.stat_label]
				WildfireText.set_text(_track_next_labels[i], "Text", "UI_OPERATIVEUPGRADESCREEN_REFRESHUI_847542EC",
					"NEXT: {0}", [WildfireText.display_value(next_desc)])
				_track_next_labels[i].modulate = Color(1, 0.75, 0.2)
		if _track_upgrade_btns[i] != null:
			_track_upgrade_btns[i].disabled = not (points > 0 and not is_max_rank)
			_track_upgrade_btns[i].text = "MAXED" if is_max_rank else "UPGRADE [ 1 SP ]"


## Plays a UI sound through the autoload (C# or GDScript) when present.
func _play(sound: String) -> void:
	var sounds := get_node_or_null("/root/UISoundManager")
	if sounds != null:
		CyberShogun._call_either(sounds, sound)


func _on_level_up_btn_pressed() -> void:
	var mgr: Node = CPM.instance
	if mgr != null and mgr.level_up(_current_operative):
		_play("play_transition_sound")
		refresh_ui()
		upgrades_changed.emit(_current_operative)


## Debug/test helper kept from the C# screen: adds 100 sparks.
func _on_harvest_sparks_btn_pressed() -> void:
	var mgr: Node = CPM.instance
	if mgr == null:
		return
	mgr.add_sparks(_current_operative, 100)
	_play("play_click_sound")
	refresh_ui()
	upgrades_changed.emit(_current_operative)


func _on_upgrade_track_pressed(track_index: int) -> void:
	var mgr: Node = CPM.instance
	if mgr != null and mgr.purchase_upgrade(_current_operative, track_index):
		_play("play_click_sound")
		refresh_ui()
		upgrades_changed.emit(_current_operative)


func _on_respec_btn_pressed() -> void:
	var mgr: Node = CPM.instance
	if mgr == null:
		return
	mgr.respec_upgrades(_current_operative)
	_play("play_transition_sound")
	refresh_ui()
	upgrades_changed.emit(_current_operative)


func _on_back_btn_pressed() -> void:
	_play("play_click_sound")
	hide()
	closed.emit()
