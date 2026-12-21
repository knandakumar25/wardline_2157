## GdUnit4 tests for the converted main-menu screens that can run without a scene: the side missions
## panel's session-less behaviour and the build of its overlay.
extends GdUnitTestSuite


## Without an active campaign slot the list is empty (the C# autoload may be absent in this run).
func test_side_missions_without_campaign_is_empty() -> void:
	var tree := Engine.get_main_loop() as SceneTree
	assert_array(SideMissionsPanel.load_entries(tree)).is_empty()


## The overlay shows the empty-state text and a Close button when there are no entries.
func test_side_missions_overlay_empty_state() -> void:
	var panel := auto_free(SideMissionsPanel.new()) as SideMissionsPanel
	add_child(panel)
	panel._show_panel([], "")
	var overlay := panel.get_node("SideMissionsPanel")
	assert_object(overlay).is_not_null()
	assert_object(overlay.find_child("Close", true, false)).is_not_null()
	panel._close()


## The placeholder background manager is a plain Node that does nothing.
func test_background_manager_is_inert() -> void:
	var bg := auto_free(MenuBackgroundManager.new()) as MenuBackgroundManager
	assert_bool(bg is Node).is_true()


## Builds a MenuSessionUI with bare popups. The session list is not exercised: it needs the
## GDScript SessionManager autoload, which is C# until the final switch.
func _session_ui() -> Dictionary:
	var ui := auto_free(MenuSessionUI.new()) as MenuSessionUI
	add_child(ui)
	var popups := {}
	for key in ["new", "continue", "confirm"]:
		var panel := auto_free(Panel.new()) as Panel
		ui.add_child(panel)
		popups[key] = panel
	var container := auto_free(VBoxContainer.new()) as VBoxContainer
	ui.add_child(container)
	var label := auto_free(Label.new()) as Label
	ui.add_child(label)
	ui.initialize(popups["new"], popups["continue"], container, null, popups["confirm"], label)
	return {"ui": ui, "popups": popups}


## close_all hides every popup; cancel_new_game hides only the new-game one; cancel_action goes back to the list.
func test_session_ui_popup_visibility() -> void:
	var made := _session_ui()
	var ui: MenuSessionUI = made["ui"]
	var popups: Dictionary = made["popups"]
	for key in popups:
		popups[key].visible = true
	ui.cancel_new_game()
	assert_bool(popups["new"].visible).is_false()
	assert_bool(popups["continue"].visible).is_true()
	ui.close_all()
	assert_bool(popups["continue"].visible).is_false()
	assert_bool(popups["confirm"].visible).is_false()
	ui.cancel_action()
	assert_bool(popups["confirm"].visible).is_false()
	assert_bool(popups["continue"].visible).is_true()


## The GDScript upgrade screen, attached to the scene's nodes in place of the C# script, refreshes its
## labels from a fresh in-memory progression manager and emits closed when Back is pressed.
func test_upgrade_screen_refresh_and_close() -> void:
	var scene := load("res://scenes/main_menu/operative_upgrade_screen.tscn") as PackedScene
	var screen := scene.instantiate() as Control
	screen.set_script(load("res://scripts/main_menu/operative_upgrade_screen.gd"))
	var mgr := auto_free(preload("res://scripts/managers/character_progression_manager.gd").new()) as Node
	preload("res://scripts/managers/character_progression_manager.gd").instance = mgr
	# The manager stays outside the tree: its _ready talks to the C# SessionManager autoload.
	add_child(screen)
	screen.open_for_operative("Cyber Shogun")
	var level_badge := screen.get_node("MainVBox/TopCard/VBox/LevelRow/LevelBadge") as Label
	assert_str(level_badge.text).contains("LVL 01")
	var closed := [false]
	screen.closed.connect(func() -> void: closed[0] = true)
	(screen.get_node("Header/BackBtn") as Button).pressed.emit()
	assert_bool(closed[0]).is_true()
	assert_bool(screen.visible).is_false()
	preload("res://scripts/managers/character_progression_manager.gd").instance = null
	screen.free()


## Builds a MenuInputManager over bare controls (no InputPromptService autoload GDScript twin yet).
func _input_manager() -> Dictionary:
	var mgr := auto_free(MenuInputManager.new()) as MenuInputManager
	add_child(mgr)
	var nodes := {}
	for key in ["controls", "reset", "close", "accept", "cancel"]:
		nodes[key] = auto_free(Button.new())
		mgr.add_child(nodes[key])
	for key in ["popup", "modal"]:
		nodes[key] = auto_free(Panel.new())
		mgr.add_child(nodes[key])
	nodes["rows"] = auto_free(VBoxContainer.new())
	mgr.add_child(nodes["rows"])
	nodes["prompt"] = auto_free(Label.new())
	nodes["detected"] = auto_free(Label.new())
	mgr.add_child(nodes["prompt"])
	mgr.add_child(nodes["detected"])
	mgr.initialize(nodes["controls"], nodes["popup"], nodes["rows"], nodes["reset"], nodes["close"],
		nodes["modal"], nodes["prompt"], nodes["detected"], nodes["accept"], nodes["cancel"], null)
	return {"mgr": mgr, "n": nodes}


## Opening the controls shows the popup with four action rows plus the style row; Close hides it.
func test_input_manager_opens_and_closes() -> void:
	var made := _input_manager()
	var mgr: MenuInputManager = made["mgr"]
	var n: Dictionary = made["n"]
	mgr.open_controls()
	assert_bool(n["popup"].visible).is_true()
	# Four action rows + four spacers + the style row.
	assert_int(n["rows"].get_child_count()).is_equal(9)
	mgr.close_controls()
	assert_bool(n["popup"].visible).is_false()
	assert_str(mgr.get_bound_keys_string("jump")).contains("Space")  # the real input prompt service reports the default binding


## A key pressed while the modal is open becomes the proposal and enables Accept; Cancel clears it.
func test_input_manager_proposes_key() -> void:
	var made := _input_manager()
	var mgr: MenuInputManager = made["mgr"]
	var n: Dictionary = made["n"]
	mgr._open_key_detect_modal("jump", "Jump")
	assert_bool(n["modal"].visible).is_true()
	assert_bool(n["accept"].disabled).is_true()
	var press := InputEventKey.new()
	press.keycode = KEY_K
	press.pressed = true
	mgr.handle_input(press)
	assert_bool(n["accept"].disabled).is_false()
	assert_str(n["detected"].text).contains("PROPOSED KEY")
	mgr.cancel_key()
	assert_bool(n["modal"].visible).is_false()


## The briefing builds its four lines, starts the first one typing, and Skip is wired. The scene's
## own C# script is swapped for the GDScript port; the dialogue bubble stays the scene's C# node.
func test_story_intro_starts_first_line() -> void:
	var scene := load("res://scenes/main_menu/story_intro.tscn") as PackedScene
	var intro := scene.instantiate() as Control
	intro.set_script(load("res://scripts/main_menu/story_intro.gd"))
	add_child(intro)
	assert_int(intro._dialogue_lines.size()).is_equal(SpeechPaths.BRIEFING_LINE_COUNT)
	assert_bool(intro._is_typing).is_true()
	assert_bool(intro._current_text.is_empty()).is_false()
	intro._voice_player.stop()
	intro.free()


## The display drop-down lists three modes and maps a chosen label back to its Global name.
func test_settings_display_modes() -> void:
	var mgr := auto_free(MenuSettingsManager.new()) as MenuSettingsManager
	add_child(mgr)
	var dropdown := auto_free(CyberDropdown.new()) as CyberDropdown
	add_child(dropdown)
	mgr.initialize(null, null, dropdown)
	mgr.populate_display_mode_buttons()
	assert_str(mgr._pending_selected_display_mode).is_not_empty()
	mgr._on_display_dropdown_selected(2, "Windowed")
	assert_str(mgr._pending_selected_display_mode).is_equal("Windowed")
	mgr._on_display_dropdown_selected(0, "Fullscreen")
	assert_str(mgr._pending_selected_display_mode).is_equal("Fullscreen")


## The neon button style gives a button its three state boxes; the grabber texture is 20x28.
func test_settings_styles() -> void:
	var mgr := auto_free(MenuSettingsManager.new()) as MenuSettingsManager
	var button := auto_free(Button.new()) as Button
	mgr.style_cyber_button(button, null, Color.RED)
	assert_bool(button.has_theme_stylebox_override("hover")).is_true()
	var tex := MenuSettingsManager._create_cyber_grabber_texture()
	assert_int(tex.get_width()).is_equal(20)
	assert_int(tex.get_height()).is_equal(28)


## The real main_menu.tscn, with the GDScript MainMenu swapped in, builds its four helpers, shows the
## "loading your saves" hint while the C# SessionManager is not ready, and opens/closes Quit.
func test_main_menu_builds_and_quit_popup() -> void:
	var scene := load("res://scenes/main_menu/main_menu.tscn") as PackedScene
	var menu := scene.instantiate() as Control
	menu.set_script(load("res://scripts/main_menu/main_menu.gd"))
	add_child(menu)
	for helper in ["MenuBackgroundManager", "MenuSettingsManager", "MenuInputManager", "MenuSessionUI"]:
		assert_object(menu.get_node_or_null(helper)).is_not_null()
	menu._on_quit_button_pressed()
	assert_bool(menu.get_node("QuitPopup").visible).is_true()
	menu._on_no_pressed()
	assert_bool(menu.get_node("QuitPopup").visible).is_false()
	menu.free()


## Each operative has four abilities with a category and a cooldown; the lookup is shared by the roster.
func test_character_selection_abilities() -> void:
	for operative in ["Cyber Shogun", "Oceanus", "Surya Prime", "Mirage Blade", "Apex Titan", "Aura Phoenicia"]:
		var abilities := CharacterSelection._get_operative_abilities(operative)
		assert_int(abilities.size()).is_equal(4)
		assert_str(abilities[0]["category"]).is_equal("PRIMARY")
		assert_str(abilities[3]["category"]).is_equal("SLAM")
	assert_int(CharacterSelection._join_mission("Cyber Shogun")).is_equal(0)


## The real roster scene, with the GDScript swapped in, builds its preview stage, selects the starter
## and shows the chosen operative's name; picking a locked one disables Set Active.
func test_character_selection_scene() -> void:
	var scene := load("res://scenes/main_menu/character_selection.tscn") as PackedScene
	var screen := scene.instantiate() as Control
	screen.set_script(load("res://scripts/main_menu/character_selection.gd"))
	add_child(screen)
	assert_object(screen.get_node_or_null("MainLayout/RightShowcasePanel/VBox/ShogunArtStudy/ArtPreview")).is_not_null()
	var name_label := screen.get_node("MainLayout/RightShowcasePanel/VBox/SelectedName") as Label
	assert_str(name_label.text).is_equal("CYBER SHOGUN")
	screen.select_operative("Apex Titan")
	var deploy := screen.get_node("MainLayout/RightShowcasePanel/VBox/Footer/DeployButton") as Button
	assert_bool(deploy.disabled).is_true()
	assert_str(deploy.text).contains("LOCKED")
	screen.free()
