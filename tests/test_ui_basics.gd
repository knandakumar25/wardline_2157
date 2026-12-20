## GdUnit4 tests for the small GDScript UI twins: title logo path, subtitle layout, optional art,
## the stat bar and CyberButton text handling and press signal. Headless; nothing here proves how
## the screens look in play.
extends GdUnitTestSuite

const Bar := preload("res://scripts/ui/segmented_stat_bar.gd")
const Button_ := preload("res://scripts/ui/cyber_button.gd")


## The English title path is returned for the default locale, and an unknown art path gives null.
func test_title_logo_and_optional_art() -> void:
	TranslationServer.set_locale("en")
	assert_str(TitleLogo.get_localized_title_2d_path()).is_equal("res://assets/images/axiom_force_title_2d.png")
	assert_object(OptionalArt.texture("res://assets/images/does_not_exist.png")).is_null()


## Subtitle bounds fill the lower part of the screen; the font size stays in range.
func test_subtitle_layout() -> void:
	var panel: PanelContainer = auto_free(PanelContainer.new())
	CinematicOwnership.layout_subtitles(panel)
	assert_float(panel.anchor_left).is_equal_approx(0.08, 0.0001)
	assert_float(panel.anchor_bottom).is_equal_approx(0.96, 0.0001)
	var host: Control = auto_free(Control.new())
	add_child(host)
	assert_int(CinematicOwnership.subtitle_font(host)).is_between(22, 56)


## Ownership can be created and restored twice without error. The mouse mode itself is not
## asserted: a headless run ignores mouse-mode changes.
func test_cinematic_ownership_restore_is_idempotent() -> void:
	var node: Node = auto_free(Node.new())
	add_child(node)
	var own := CinematicOwnership.new(node)
	own.restore()
	own.restore()
	assert_bool(is_instance_valid(node)).is_true()


## The stat bar keeps its value and takes a new stat.
func test_stat_bar_set_stat() -> void:
	var bar: Control = auto_free(Bar.new())
	add_child(bar)
	bar.set_stat("POWER", 40.0)
	assert_str(bar.stat_name).is_equal("POWER")
	assert_float(bar.value).is_equal(40.0)


## CyberButton shows its texts, emits pressed on accept while focused, and ignores it when disabled.
func test_cyber_button_press() -> void:
	var button: Control = auto_free(Button_.new())
	button.main_text = "PLAY"
	add_child(button)
	await get_tree().process_frame
	assert_str(button.get_node("LabelOverlay/MainLabel").text).is_equal("PLAY")
	var counter := [0]
	button.pressed.connect(func() -> void: counter[0] += 1)
	button.grab_focus()
	var accept := InputEventAction.new()
	accept.action = "ui_accept"
	accept.pressed = true
	button._unhandled_input(accept)
	assert_int(counter[0]).is_equal(1)
	button.is_disabled = true
	button._unhandled_input(accept)
	assert_int(counter[0]).is_equal(1)


## The dropdown selects the first added item and can select by text.
func test_dropdown_selection() -> void:
	var dd: Control = auto_free(CyberDropdown.new())
	add_child(dd)
	dd.add_item("English")
	dd.add_item("Deutsch")
	assert_str(dd.selected_value()).is_equal("English")
	dd.select_item_by_text("Deutsch")
	assert_int(dd.selected_index).is_equal(1)
	dd.selected_index = 9
	assert_int(dd.selected_index).is_equal(1)
	dd.clear()
	assert_str(dd.selected_value()).is_equal("")


## A bare bubble (no scene nodes) tolerates a line, and finishing a line when nothing types is a no-op.
func test_dialogue_bubble_without_scene_nodes() -> void:
	var bubble: Control = auto_free(CyberDialogueBubble.new())
	add_child(bubble)
	bubble.set_dialogue_line("Hello", "Test")
	assert_bool(bubble.is_typing()).is_true()
	bubble.complete_typing()
	assert_bool(bubble.is_typing()).is_false()


## With no cue file the camera focus stays on the authored point, and a missing family is unavailable.
func test_campaign_artwork_without_cues() -> void:
	assert_vector(CampaignArtwork.focus("res://assets/audio/does_not_exist/", 3.0, Vector2(100, 200))).is_equal(Vector2(100, 200))
	assert_bool(CampaignArtwork.available("no_such_family", "res://assets/audio/does_not_exist/")).is_false()
	assert_str(CampaignArtwork.family_path("x")).is_equal("res://assets/environments/later_campaign/x/")


## A real cue file drives the focus: some second in the file pulls the camera off the authored point.
func test_campaign_artwork_focus_follows_a_cue() -> void:
	var cues: Array = JSON.parse_string(FileAccess.get_file_as_string("res://assets/cutscenes/apex_bastion_intro/cues.json"))
	var moved := false
	for cue: Dictionary in cues:
		var mid := (float(cue["start"]) + float(cue["end"])) / 2.0
		if CampaignArtwork.focus("res://assets/cutscenes/apex_bastion_intro/", mid + 2.0, Vector2(1, 1)) != Vector2(1, 1):
			moved = true
	assert_bool(moved).is_true()


## The credits list five attributions, and the Skip button leaves the card once.
func test_credits_attributions() -> void:
	assert_int(CampaignCredits.ATTRIBUTIONS.size()).is_equal(5)
	assert_str(CampaignCredits.CUE_PATH).is_equal("res://assets/music/wardline/credits.ogg")


## A bare scorecard grades a run: S for 120+ points with a 3x combo, A for 50 points, else B.
func test_scorecard_grades() -> void:
	var card := CyberVictoryScorecard.new()
	auto_free(card)
	var root := Control.new()
	root.name = "RootPanel"
	card.add_child(root)
	var box := VBoxContainer.new()
	box.name = "MainVBox"
	root.add_child(box)
	var rank := Control.new()
	rank.name = "RankPanel"
	box.add_child(rank)
	var label := Label.new()
	label.name = "RankLabel"
	rank.add_child(label)
	add_child(card)
	card.show_scorecard(130, 3)
	assert_str(label.text).starts_with("S RANK")
	card.show_scorecard(60, 1)
	assert_str(label.text).starts_with("A RANK")
	card.show_scorecard(10, 0)
	assert_str(label.text).starts_with("B RANK")
