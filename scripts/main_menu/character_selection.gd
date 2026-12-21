class_name CharacterSelection
extends Control
## The squad roster screen: pick one of six operatives, see their stats, tactical loadout and an
## animated preview, open the upgrade screen, and set the active operative. Port of
## CharacterSelection.cs. Scene nodes and autoloads that are still C# are reached by snake_case or
## PascalCase name until the final switch; the stat bars and upgrade screen are duck-typed for the same reason.

const LoadingScreen := preload("res://scripts/ui/loading_screen.gd")
const CPM := preload("res://scripts/managers/character_progression_manager.gd")
const GRID := "MainLayout/LeftListPanel/VBox/CharacterGrid/"
const SHOWCASE := "MainLayout/RightShowcasePanel/VBox/"

## Roster buttons: node name, operative name.
const ROSTER_BUTTONS: Array = [
	["CyberShogun", "Cyber Shogun"], ["Oceanus", "Oceanus"], ["SuryaPrime", "Surya Prime"],
	["MirageBlade", "Mirage Blade"], ["ApexTitan", "Apex Titan"], ["Phoenicia", "Aura Phoenicia"],
]

## Identity text, class text and base (speed, agility) stats per operative.
const PROFILES := {
	"Oceanus": ["IDENTITY: KIANA VAEA", "// CLASS: HYDROKINETIC PLASMA MANIPULATOR", 96.0, 97.0],
	"Surya Prime": ["IDENTITY: ARJUN VARMA", "// CLASS: COSMIC SOLAR VANGUARD", 97.0, 98.0],
	"Mirage Blade": ["IDENTITY: ZAYD AL-MANSOOR", "// CLASS: CRYSTALLINE PHANTOM", 99.0, 99.0],
	"Apex Titan": ["IDENTITY: KING TARIQ NZINGA", "// CLASS: ELECTRO-MAGNETIC STORM VANGUARD", 93.0, 94.0],
	"Aura Phoenicia": ["IDENTITY: MAYA KHOURY", "// CLASS: ULTRASONIC PRISM WEAVER", 96.0, 98.0],
	"Cyber Shogun": ["IDENTITY: KAITO KUROGANE", "// CLASS: CYBERNETIC SHOGUN WARRIOR", 98.0, 96.0],
}

var _selected_name_label: Label
var _civilian_name_label: Label
var _class_tag_label: Label
var _speed_meter: Control
var _agility_meter: Control
var _abilities_header_label: Label
var _primary_ability_btn: Button
var _secondary_ability_btn: Button
var _dash_ability_btn: Button
var _slam_ability_btn: Button
var _ability_badge_label: Label
var _ability_desc_label: Label
var _ability_status_label: Label
var _operative_card_image: TextureRect
var _card_header_label: Label
var _card_status_label: Label
var _main_layout: Control
var _upgrade_operative_btn: Button
## The upgrade screen node (duck-typed: the scene may still carry the C# script).
var _upgrade_screen: Control
var _art_study: VBoxContainer
var _art_preview: ShogunArtPreview
var _art_status: Label
## Shared action buttons are relabeled per operative.
var _art_buttons: Array[Button] = []
var _current_selected_character := "Cyber Shogun"
var _roster: OperativeRoster = OperativeRoster.for_level_start(1)


func _ready() -> void:
	# Stop the main menu music to allow character-specific audio or silence.
	var global := get_node_or_null("/root/Global")
	if global != null:
		global.call("stop_menu_music")
	_ensure_ui_references()
	_build_art_study()
	_enable_button_mouse_input(self)
	var prompts := get_node_or_null("/root/InputPromptService")
	var using_controller: Variant = null
	if prompts != null:
		MenuSettingsManager._call(prompts, "set_context", ["menu", ["ui_up", "ui_down", "ui_accept", "ui_cancel"]])
		using_controller = prompts.get("using_controller")
		if using_controller == null:
			using_controller = prompts.get("using_controller")
	Input.mouse_mode = Input.MOUSE_MODE_HIDDEN if using_controller == true else Input.MOUSE_MODE_VISIBLE
	var reached := int(global.get("unlocked_levels")) if global != null else 1
	_roster = OperativeRoster.for_level_start(reached)
	var active := OperativeRoster.normalize(str(global.get("selected_character")) if global != null else "")
	if not _roster.is_unlocked(active):
		active = OperativeRoster.STARTER
	_translate_ui()
	select_operative(active)
	var sounds := get_node_or_null("/root/UISoundManager")
	if sounds != null:
		MenuSettingsManager._call(sounds, "auto_wire_buttons", [self])
	# Pressed and FocusEntered both select, so keyboard/gamepad navigation previews too.
	for entry: Array in ROSTER_BUTTONS:
		var button := get_node_or_null(GRID + str(entry[0])) as Button
		if button != null:
			var operative: String = entry[1]
			button.pressed.connect(func() -> void: select_operative(operative))
			button.focus_entered.connect(func() -> void: select_operative(operative))
	var shogun := get_node_or_null(GRID + "CyberShogun") as Button
	if shogun != null:
		shogun.call_deferred("grab_focus")


## Lets every button receive mouse clicks.
static func _enable_button_mouse_input(owner_node: Node) -> void:
	for child in owner_node.get_children():
		if child is BaseButton:
			child.mouse_filter = Control.MOUSE_FILTER_STOP
		_enable_button_mouse_input(child)


## Escape / B returns to the main menu without changing the active operative.
func _input(event: InputEvent) -> void:
	var prompts := get_node_or_null("/root/InputPromptService")
	if prompts != null:
		MenuSettingsManager._call(prompts, "observe_input", [event])
	if event.is_action_pressed("ui_cancel") or event.is_action_pressed("escape"):
		_return_to_menu()
		get_viewport().set_input_as_handled()


func _notification(what: int) -> void:
	if what != NOTIFICATION_TRANSLATION_CHANGED or not is_node_ready():
		return
	_translate_ui()
	_update_roster_buttons()
	_update_upgrade_button_text()
	if _speed_meter != null:
		_speed_meter.queue_redraw()
	if _agility_meter != null:
		_agility_meter.queue_redraw()


## Builds the preview stage, its seven action buttons and the hint line under the portrait.
func _build_art_study() -> void:
	var center := get_node_or_null(SHOWCASE.trim_suffix("/")) as VBoxContainer
	if center == null or _art_study != null:
		return
	_art_study = VBoxContainer.new()
	_art_study.name = "ShogunArtStudy"
	_art_study.size_flags_vertical = Control.SIZE_EXPAND_FILL
	center.add_child(_art_study)
	center.move_child(_art_study, center.get_node("AbilitiesBox").get_index())
	_art_preview = ShogunArtPreview.new()
	_art_preview.name = "ArtPreview"
	_art_preview.custom_minimum_size = Vector2(0, 250)
	_art_preview.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_art_study.add_child(_art_preview)
	_art_status = Label.new()
	_art_status.text = "Idle • character preview"
	_art_status.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_art_status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_art_status.add_theme_font_size_override("font_size", 16)
	_art_study.add_child(_art_status)
	var grid := GridContainer.new()
	grid.name = "Actions"
	grid.columns = 7
	_art_study.add_child(grid)
	for action in ["Idle", "Walk", "Run", "Jump", "Double jump", "Katana", "Martial strike"]:
		var button := Button.new()
		button.text = action
		button.custom_minimum_size = Vector2(0, 34)
		button.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		button.mouse_filter = Control.MOUSE_FILTER_IGNORE
		button.add_theme_font_size_override("font_size", 15)
		# Display text may change language; animation dispatch always uses the canonical action.
		WildfireText.set_text(button, "Text", "UI_SCHEMA_TEXT", "{0}", [_movement_display(action)])
		button.pressed.connect(func() -> void: preview_study_action(action))
		grid.add_child(button)
		_art_buttons.append(button)
	var roster := get_node_or_null(GRID.trim_suffix("/")) as Control
	if roster != null:
		for child in roster.get_children():
			if child is Button:
				child.focus_neighbor_right = child.get_path_to(grid.get_child(0))
	var note := Label.new()
	note.text = "Arrows / D-pad: choose • Enter / A: preview"
	note.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	note.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	note.add_theme_font_size_override("font_size", 13)
	_art_study.add_child(note)


## Plays [param action] in the preview; ability names also show the ability's details.
func preview_study_action(action: String) -> void:
	if _art_preview == null:
		return
	_art_preview.preview(action)
	var abilities := _get_operative_abilities(_current_selected_character)
	var ability_preview := false
	for i in abilities.size():
		if abilities[i]["name"] != action:
			continue
		_art_preview.preview_ability(action, i)
		_update_ability_display(abilities[i], true)
		ability_preview = true
		break
	if _art_status != null:
		var suffix := " • visual ability preview" if ability_preview else " • character preview"
		WildfireText.set_text(_art_status, "Text", "UI_PREVIEW_STATUS", "{0}{1}", [_movement_display(action), WildfireText.display_value(suffix)])


## Points the preview at an operative, hides Shogun-only buttons for others, and rebuilds focus links.
func _configure_art_study(character_name: String) -> void:
	if _art_preview == null:
		return
	_art_preview.set_operative(character_name)
	var shogun_only := character_name == "Cyber Shogun"
	_art_buttons[5].visible = shogun_only
	_art_buttons[6].visible = shogun_only
	var roster_node := "CyberShogun"
	match OperativeRegistry.get_profile(character_name).id:
		"surya_prime": roster_node = "SuryaPrime"
		"oceanus": roster_node = "Oceanus"
		"mirage_blade": roster_node = "MirageBlade"
		"apex_titan": roster_node = "ApexTitan"
		"phoenicia": roster_node = "Phoenicia"
	var selected := get_node_or_null(GRID + roster_node) as Button
	if selected != null:
		_configure_merged_focus(selected)
	if _art_status != null:
		_bind_schema_text(_art_status, "Idle • character preview")


## Wires keyboard/gamepad focus across the roster, preview actions, ability buttons and footer so
## the grid of controls reads as one screen.
func _configure_merged_focus(selected: Button) -> void:
	var rows: Array = []
	var visible_buttons: Array[Button] = []
	for button in _art_buttons:
		if button.visible:
			visible_buttons.append(button)
	var start := 0
	while start < visible_buttons.size():
		rows.append(visible_buttons.slice(start, mini(start + 7, visible_buttons.size())))
		start += 7
	rows.append([_primary_ability_btn, _secondary_ability_btn, _dash_ability_btn, _slam_ability_btn])
	rows.append([_upgrade_operative_btn, get_node(SHOWCASE + "Footer/DeployButton")])
	var ordered: Array = []
	for row: Array in rows:
		ordered.append_array(row)
	for r in rows.size():
		var row: Array = rows[r]
		for c in row.size():
			var button: Button = row[c]
			var above: Array = rows[maxi(0, r - 1)]
			var below: Array = rows[mini(rows.size() - 1, r + 1)]
			button.focus_neighbor_left = button.get_path_to(selected if c == 0 else row[c - 1])
			button.focus_neighbor_right = button.get_path_to(row[mini(c + 1, row.size() - 1)])
			button.focus_neighbor_top = button.get_path_to(above[mini(c, above.size() - 1)])
			button.focus_neighbor_bottom = button.get_path_to(below[mini(c, below.size() - 1)])
			var index := ordered.find(button)
			button.focus_next = button.get_path_to(ordered[index + 1] if index + 1 < ordered.size() else selected)
			button.focus_previous = button.get_path_to(ordered[index - 1] if index > 0 else selected)
	var roster := get_node(GRID.trim_suffix("/"))
	var count := roster.get_child_count()
	for i in count:
		var button := roster.get_child(i) as Button
		button.focus_neighbor_right = button.get_path_to(ordered[0])
		button.focus_neighbor_top = button.get_path_to(roster.get_child((i + count - 1) % count))
		button.focus_neighbor_bottom = button.get_path_to(roster.get_child((i + 1) % count))


## Re-translates the static labels and roster button captions.
func _translate_ui() -> void:
	var header := get_node_or_null("Header") as Label
	if header != null:
		header.text = tr("SQUAD ROSTER")
	var list_title := get_node_or_null("MainLayout/LeftListPanel/VBox/ListTitle") as Label
	if list_title != null:
		list_title.text = "%s  %d/%d %s" % [tr("OPERATIVES"), _roster.unlocked().size(), OperativeRoster.ROSTER_ORDER.size(), tr("UNLOCKED")]
	var captions := {
		"CyberShogun": ["Cyber Shogun", "Kaito Kurogane"], "Oceanus": ["Oceanus", "Kiana Vaea"],
		"SuryaPrime": ["Surya Prime", "Arjun Varma"], "MirageBlade": ["Mirage Blade", "Zayd Al-Mansoor"],
		"ApexTitan": ["Apex Titan", "King Tariq Nzinga"], "Phoenicia": ["Aura Phoenicia", "Maya Khoury"],
	}
	for node_name: String in captions:
		var button := get_node_or_null(GRID + node_name) as Button
		if button != null:
			button.text = "%s [%s]" % [tr(captions[node_name][0]), tr(captions[node_name][1])]
	var deploy := get_node_or_null(SHOWCASE + "Footer/DeployButton") as Button
	if deploy != null:
		deploy.text = tr("SET ACTIVE")
	if _abilities_header_label != null:
		_abilities_header_label.text = tr("OPERATIVE TACTICAL LOADOUT")


## Looks the scene's nodes up once and connects the upgrade screen's signals.
func _ensure_ui_references() -> void:
	if _selected_name_label != null:
		return
	_selected_name_label = get_node_or_null(SHOWCASE + "SelectedName")
	_civilian_name_label = get_node_or_null(SHOWCASE + "CivilianName")
	_class_tag_label = get_node_or_null(SHOWCASE + "ClassTag")
	_speed_meter = get_node_or_null(SHOWCASE + "StatsBox/SpeedMeter")
	_agility_meter = get_node_or_null(SHOWCASE + "StatsBox/AgilityMeter")
	_abilities_header_label = get_node_or_null(SHOWCASE + "AbilitiesBox/AbilitiesHeader")
	var grid := SHOWCASE + "AbilitiesBox/AbilityButtonsGrid/"
	_primary_ability_btn = get_node_or_null(grid + "PrimaryAbilityBtn")
	_secondary_ability_btn = get_node_or_null(grid + "SecondaryAbilityBtn")
	_dash_ability_btn = get_node_or_null(grid + "DashAbilityBtn")
	_slam_ability_btn = get_node_or_null(grid + "SlamAbilityBtn")
	var desc := SHOWCASE + "AbilitiesBox/AbilityDescPanel/DescVBox/"
	_ability_badge_label = get_node_or_null(desc + "AbilityBadgeLabel")
	_ability_desc_label = get_node_or_null(desc + "AbilityDescLabel")
	_ability_status_label = get_node_or_null(desc + "AbilityStatusLabel")
	_operative_card_image = get_node_or_null(SHOWCASE + "CardImage")
	_card_header_label = get_node_or_null(SHOWCASE + "CardHeader")
	_card_status_label = get_node_or_null(SHOWCASE + "StatusFooter")
	_main_layout = get_node_or_null("MainLayout")
	_upgrade_operative_btn = get_node_or_null(SHOWCASE + "Footer/UpgradeOperativeBtn")
	_upgrade_screen = get_node_or_null("OperativeUpgradeScreen")
	if _upgrade_screen != null:
		var closed := "closed" if _upgrade_screen.has_signal("closed") else "Closed"
		var changed := "upgrades_changed" if _upgrade_screen.has_signal("upgrades_changed") else "UpgradesChanged"
		_upgrade_screen.connect(closed, _on_upgrade_screen_closed)
		_upgrade_screen.connect(changed, _on_upgrades_changed)


func _on_cyber_shogun_pressed() -> void: select_operative("Cyber Shogun")
func _on_oceanus_pressed() -> void: select_operative("Oceanus")
func _on_surya_prime_pressed() -> void: select_operative("Surya Prime")
func _on_mirage_blade_pressed() -> void: select_operative("Mirage Blade")
func _on_apex_titan_pressed() -> void: select_operative("Apex Titan")
func _on_phoenicia_pressed() -> void: select_operative("Aura Phoenicia")
func _on_primary_ability_pressed() -> void: preview_ability(0)
func _on_secondary_ability_pressed() -> void: preview_ability(1)
func _on_dash_ability_pressed() -> void: preview_ability(2)
func _on_slam_ability_pressed() -> void: preview_ability(3)


## Opens the upgrade screen over the roster.
func _on_upgrade_operative_pressed() -> void:
	if _upgrade_screen == null:
		_upgrade_screen = get_node_or_null("OperativeUpgradeScreen")
	if _upgrade_screen == null:
		return
	if _main_layout != null:
		_main_layout.visible = false
	MenuSettingsManager._call(_upgrade_screen, "open_for_operative", [_current_selected_character])


func _on_upgrade_screen_closed() -> void:
	if _main_layout != null:
		_main_layout.visible = true
	select_operative(_current_selected_character)
	if _upgrade_operative_btn != null:
		_upgrade_operative_btn.call_deferred("grab_focus")


func _on_upgrades_changed(_operative_name: String) -> void:
	_update_upgrade_button_text()
	select_operative(_current_selected_character)


## Writes "UPGRADE OPERATIVE [LVL n]" (with "(!)" when a level-up is affordable).
func _update_upgrade_button_text() -> void:
	if _upgrade_operative_btn == null:
		return
	var manager: Node = CPM.instance
	if manager == null:
		WildfireText.set_text(_upgrade_operative_btn, "Text", "UI_CHARACTERSELECTION_UPDATEUPGRADEBUTTONTEXT_EE25105F", "⚡ UPGRADE OPERATIVE [LVL {0}]", [1])
		return
	var level: int = manager.get_operative_data(_current_selected_character)["level"]
	if manager.can_level_up(_current_selected_character):
		_upgrade_operative_btn.text = WildfireText.interpolate("UI_CHARACTERSELECTION_UPDATEUPGRADEBUTTONTEXT_7270D91F", "⚡ UPGRADE OPERATIVE [LVL {0}] (!)", [level])
	else:
		_upgrade_operative_btn.text = WildfireText.interpolate("UI_CHARACTERSELECTION_UPDATEUPGRADEBUTTONTEXT_EE25105F", "⚡ UPGRADE OPERATIVE [LVL {0}]", [level])


## Selects an operative: names, class, stat meters, loadout, portrait and roster lock state.
func select_operative(character_name: String) -> void:
	_ensure_ui_references()
	_current_selected_character = character_name
	var center_panel := get_node_or_null("MainLayout/RightShowcasePanel") as Control
	if center_panel != null:
		center_panel.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	if _art_study != null:
		_art_study.visible = true
	if _operative_card_image != null:
		_operative_card_image.visible = _art_study == null
	_configure_art_study(character_name)
	var key := "Aura Phoenicia" if character_name == "Phoenicia" else character_name
	var shown := key if PROFILES.has(key) else "Cyber Shogun"
	var profile: Array = PROFILES[shown]
	var base_speed: float = profile[2]
	var base_agility: float = profile[3]
	if _selected_name_label != null:
		_bind_schema_text(_selected_name_label, shown, true)
	if _civilian_name_label != null:
		_bind_schema_text(_civilian_name_label, profile[0], true)
	if _class_tag_label != null:
		_bind_schema_text(_class_tag_label, profile[1])
	var manager: Node = CPM.instance
	if manager != null:
		var mods: Dictionary = manager.get_effective_modifiers(character_name)
		base_speed = clampf(base_speed * (1.0 + mods["speed"]), 0.0, 100.0)
		base_agility = clampf(base_agility * (1.0 + mods["speed"] * 0.5), 0.0, 100.0)
	# The custom meters translate during drawing and must retain their source identities.
	if _speed_meter != null:
		MenuSettingsManager._call(_speed_meter, "set_stat", ["SPEED", base_speed])
	if _agility_meter != null:
		MenuSettingsManager._call(_agility_meter, "set_stat", ["AGILITY", base_agility])
	_update_upgrade_button_text()
	_update_roster_buttons()
	var abilities := _get_operative_abilities(character_name)
	_bind_ability_button(_primary_ability_btn, "⚡", abilities, 0)
	_bind_ability_button(_secondary_ability_btn, "🛡️", abilities, 1)
	_bind_ability_button(_dash_ability_btn, "💨", abilities, 2)
	_bind_ability_button(_slam_ability_btn, "💥", abilities, 3)
	if not abilities.is_empty():
		_update_ability_display(abilities[0], false)
	if _operative_card_image != null:
		_operative_card_image.texture = _load_operative_texture(OperativeVisuals.portrait_path(character_name))
	if _card_status_label != null:
		_bind_schema_text(_card_status_label, "● 2D TACTICAL OPERATIVE READY")
		_card_status_label.modulate = Color(0.2, 0.9, 0.5, 0.85)


## Previews loadout slot [param ability_index] (0 primary, 1 secondary, 2 dash, 3 slam).
func preview_ability(ability_index: int) -> void:
	var abilities := _get_operative_abilities(_current_selected_character)
	if ability_index < 0 or ability_index >= abilities.size():
		return
	var ability: Dictionary = abilities[ability_index]
	_update_ability_display(ability, true)
	if _art_preview != null:
		preview_study_action(ability["name"])
		return
	# No preview stage: pulse the portrait with a holographic flash.
	if _operative_card_image != null and is_inside_tree():
		var tween := create_tween()
		_operative_card_image.modulate = Color(1.3, 1.3, 1.6, 1)
		tween.tween_property(_operative_card_image, "modulate", Color(1, 1, 1, 1), 0.35)
	if _card_status_label != null:
		WildfireText.set_text(_card_status_label, "Text", "UI_CHARACTERSELECTION_PREVIEWABILITY_89B104C4",
			"▶ EXECUTING 2D TACTICAL: {0}", [WildfireText.display_value(ability["name"], true)])
		_card_status_label.modulate = Color(0, 0.94, 1, 1)


## Shows an ability's category, name, cooldown, damage and description.
func _update_ability_display(ability: Dictionary, is_previewing: bool) -> void:
	if _ability_badge_label != null:
		var damage: Variant
		if float(ability["damage"]) > 0.0:
			damage = WildfireText.template_value("ABILITY_DAMAGE", "DMG: {0:F0}", [ability["damage"]])
		else:
			damage = WildfireText.key_value("ABILITY_TACTICAL", "TACTICAL")
		WildfireText.set_text(_ability_badge_label, "Text", "UI_CHARACTERSELECTION_UPDATEABILITYDISPLAY_F0B3BF3A",
			"[{0}] {1} • CD: {2:F1}s • {3}",
			[_ability_category_text(ability["category"]), WildfireText.display_value(ability["name"], true), ability["cooldown"], damage])
		_ability_badge_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	if _ability_desc_label != null:
		_bind_schema_text(_ability_desc_label, ability["description"])
	if _ability_status_label == null:
		return
	if is_previewing:
		WildfireText.set_text(_ability_status_label, "Text", "UI_CHARACTERSELECTION_UPDATEABILITYDISPLAY_8ADF05DF",
			"▶ PREVIEWING: {0}...", [WildfireText.display_value(ability["name"], true)])
		_ability_status_label.modulate = Color(0, 0.94, 1, 1)
	else:
		_bind_schema_text(_ability_status_label, "✔ READY // SELECT ABILITY TO PREVIEW")
		_ability_status_label.modulate = Color(0.2, 1, 0.5, 0.9)


## Binds [param source] to a label so it re-translates when the language changes.
static func _bind_schema_text(label: Label, source: String, english_uppercase: bool = false) -> void:
	if label != null:
		WildfireText.set_text(label, "Text", "UI_SCHEMA_TEXT", "{0}", [WildfireText.display_value(source, english_uppercase)])


static func _bind_ability_button(button: Button, icon: String, abilities: Array, index: int) -> void:
	if button != null and index < abilities.size():
		WildfireText.set_text(button, "Text", "UI_DISPLAY_PAIR", "{0} {1}", [icon, WildfireText.display_value(abilities[index]["name"], true)])


static func _ability_category_text(category: String) -> Variant:
	match category:
		"PRIMARY", "SECONDARY", "MOBILITY", "SLAM":
			return WildfireText.key_value("ABILITY_CATEGORY_" + category, category)
	return WildfireText.display_value(category)


static func _movement_display(action: String) -> Variant:
	match action:
		"Idle", "Walk", "Run", "Katana":
			return WildfireText.key_value("PREVIEW_" + action.to_upper(), action)
	return WildfireText.display_value(action)


## One ability record: name, animation, category, type, cooldown (s), damage, description.
static func _ability(ability_name: String, anim: String, category: String, type_name: String,
		cooldown: float, damage: float, description: String) -> Dictionary:
	return {"name": ability_name, "anim_name": anim, "category": category, "type_name": type_name,
		"cooldown": cooldown, "damage": damage, "description": description}


## The four loadout abilities (primary, secondary, mobility, slam) of an operative.
static func _get_operative_abilities(character_name: String) -> Array:
	match character_name:
		"Oceanus":
			return [
				_ability("Tidal Torrent", "Torrent_Blast", "PRIMARY", "Hydro Blast", 4.0, 28, "High-pressure hydrokinetic plasma surge propelling hostiles backward."),
				_ability("Maelstrom Vortex", "Vortex_Cast", "SECONDARY", "Gravity Vortex", 6.0, 20, "Swirling aquatic gravity well pulling enemies toward the center."),
				_ability("Aqua Jet", "Dash", "MOBILITY", "Hydro Slide", 2.5, 0, "Frictionless hydro-propulsion slide granting rapid evasion."),
				_ability("Tidal Crash", "Ground_Slam", "SLAM", "Hydrostatic Crash", 5.0, 30, "Crashing downward drop releasing an expanding shockwave of water pressure."),
			]
		"Surya Prime":
			return [
				_ability("Solar Shield Bash", "Shield_Bash", "PRIMARY", "Vanguard Rush", 4.5, 35, "Heavy armored charge ramming enemies with reinforced solar bulwark."),
				_ability("Aegis of the Sun", "Shield_Guard", "SECONDARY", "Hardlight Barrier", 5.5, 15, "Cosmic barrier absorbing incoming fire and shielding the operative."),
				_ability("Vanguard Dash", "Dash", "MOBILITY", "Powered Sprint", 2.5, 0, "Exoskeleton-assisted burst breaking through enemy formations."),
				_ability("Cosmic Slam", "Ground_Slam", "SLAM", "Bulwark Stomp", 5.0, 35, "Fortress-class seismic stomp destabilizing the ground beneath foes."),
			]
		"Mirage Blade":
			return [
				_ability("Phase Blink", "Phase_Dash", "PRIMARY", "Teleport Slash", 3.5, 25, "Dimensional phase shift instantly blinking behind the target."),
				_ability("Holographic Decoy", "Decoy_Deploy", "SECONDARY", "Decoy Illusion", 6.0, 15, "Deploys a crystalline holographic clone attracting enemy fire before bursting."),
				_ability("Phase Dash", "Dash", "MOBILITY", "Phase Slip", 2.5, 0, "Semi-material phase slide slipping through hostile fire unharmed."),
				_ability("Mirage Drop", "Ground_Slam", "SLAM", "Crystalline Dive", 5.0, 28, "Acrobatic plunge creating a resonating crystalline shockwave."),
			]
		"Apex Titan":
			return [
				_ability("Tectonic Slam", "Tectonic_Slam", "PRIMARY", "Seismic Crater", 4.5, 45, "Shatters the ground with devastating seismic force, launching targets."),
				_ability("Magnetic Tether", "Magnetic_Pull", "SECONDARY", "Magnetic Pull", 5.5, 25, "Electromagnetic pulse dragging distant enemies into crushing range."),
				_ability("Titan Surge", "Dash", "MOBILITY", "Rocket Charge", 2.5, 0, "Heavy rocket-boosted charge plowing past obstacles."),
				_ability("Seismic Drop", "Ground_Slam", "SLAM", "Gravitational Drop", 5.0, 40, "Gravitational drop generating destructive radial shockwaves."),
			]
		"Aura Phoenicia", "Phoenicia":
			return [
				_ability("Harmonic Pulse", "Harmonic_Pulse", "PRIMARY", "Acoustic Shockwave", 4.0, 32, "Emits a high-frequency ultrasonic shockwave that staggers targets and deflects incoming energy."),
				_ability("Prism Reverberation", "Prism_Reverberation", "SECONDARY", "Resonant Field", 5.5, 22, "Deploys a shimmering prismatic acoustic field dealing resonant periodic damage."),
				_ability("Wave Glide", "Dash", "MOBILITY", "Harmonic Glide", 2.5, 0, "Surges forward on a wave of sound and light for evasive repositioning."),
				_ability("Cedars' Echo", "Ground_Slam", "SLAM", "Resonant Impact", 5.0, 32, "Acoustic downward strike sending concentric sonic rings reverberating outward."),
			]
	return [
		_ability("Shogun's Flash", "Blade_Dash", "PRIMARY", "Dash / Melee", 4.0, 35, "High-speed katana dash cutting through enemies with nanite plasma edge."),
		_ability("Kinetic Parry", "Parry_Stance", "SECONDARY", "Deflect / Stance", 5.5, 20, "Raises dual blade matrix absorbing attacks and counter-blasting shockwaves."),
		_ability("Cyber Dash", "Dash", "MOBILITY", "Thruster Burst", 2.5, 0, "Directional thruster burst for rapid evasive repositioning."),
		_ability("Ground Slam", "Ground_Slam", "SLAM", "Kinetic Impact", 5.0, 30, "Downward kinetic drop creating an area shockwave on impact."),
	]


## Makes the selected operative the active one and returns to the main menu.
func _on_deploy_pressed() -> void:
	if not _roster.set_active(_current_selected_character):
		return
	var global := get_node_or_null("/root/Global")
	if global != null:
		global.set("selected_character", _roster.active)
	_return_to_menu()


func _return_to_menu() -> void:
	LoadingScreen.load_scene(get_tree(), "res://scenes/main_menu/main_menu.tscn")


## The mission in which [param operative] joins the squad (0 when none grants them).
static func _join_mission(operative: String) -> int:
	var normalized := OperativeRoster.normalize(operative)
	for level in LevelCatalog.all():
		for granted: String in level["grants"]:
			if OperativeRoster.normalize(granted) == normalized:
				return level["number"]
	return 0


## Greys out and tags locked operatives and sets the deploy button's text and state.
func _update_roster_buttons() -> void:
	for entry: Array in ROSTER_BUTTONS:
		var button := get_node_or_null(GRID + str(entry[0])) as Button
		if button == null:
			continue
		var unlocked := _roster.is_unlocked(entry[1])
		var base_text := button.text.replace("  " + tr("LOCKED"), "")
		button.text = base_text if unlocked else "%s  %s" % [base_text, tr("LOCKED")]
		button.modulate = Color.WHITE if unlocked else Color(0.6, 0.6, 0.7, 0.85)
	var deploy := get_node_or_null(SHOWCASE + "Footer/DeployButton") as Button
	if deploy == null:
		return
	var selected_unlocked := _roster.is_unlocked(_current_selected_character)
	deploy.disabled = not selected_unlocked
	deploy.text = tr("SET ACTIVE") if selected_unlocked \
		else "%s - %s %d" % [tr("LOCKED"), tr("JOINS IN MISSION"), _join_mission(_current_selected_character)]


## Loads a portrait through the importer, or from the raw file when it is not imported yet.
static func _load_operative_texture(res_path: String) -> Texture2D:
	if ResourceLoader.exists(res_path):
		var texture := load(res_path) as Texture2D
		if texture != null:
			return texture
	var global_path := ProjectSettings.globalize_path(res_path)
	if FileAccess.file_exists(global_path):
		var image := Image.load_from_file(global_path)
		if image != null:
			return ImageTexture.create_from_image(image)
	return null
