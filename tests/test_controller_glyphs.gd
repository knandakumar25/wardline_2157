## GdUnit4 tests for the GDScript input prompt classes (controller_glyph_catalog.gd,
## input_glyph_text.gd, input_prompt_labels.gd, prompt_types.gd). They port
## ControllerGlyphCatalogTests and InputPromptFamilyTests from NUnit.
extends GdUnitTestSuite

const GlyphSet := PromptTypes.GlyphSet


## USB IDs choose the closest set; DualShock 4 shows PS5 and every Nintendo pad shows Switch 2.
func test_vendor_and_product_ids_pick_the_closest_set() -> void:
	var cases := [
		["Xbox 360 Controller", 0x045E, 0x028E, GlyphSet.XBOX_360],
		["Xbox 360 Wireless Receiver", 0x045E, 0x0719, GlyphSet.XBOX_360],
		["Xbox One Controller", 0x045E, 0x02EA, GlyphSet.XBOX_ONE],
		["Xbox Wireless Controller", 0x045E, 0x0B13, GlyphSet.XBOX_SERIES],
		["Xbox Series X Controller", 0x045E, 0x0B12, GlyphSet.XBOX_SERIES],
		["Microsoft Xbox Controller", 0x045E, 0x7777, GlyphSet.XBOX_SERIES],
		["DualSense Wireless Controller", 0x054C, 0x0CE6, GlyphSet.PS5],
		["DualSense Edge", 0x054C, 0x0DF2, GlyphSet.PS5],
		["PS4 Controller", 0x054C, 0x09CC, GlyphSet.PS5],
		["Nintendo Switch Pro Controller", 0x057E, 0x2009, GlyphSet.SWITCH2],
		["Joy-Con 2 (R)", 0x057E, 0x2066, GlyphSet.SWITCH2],
		["Logitech F310", 0x046D, 0xC216, GlyphSet.NONE],
	]
	for row in cases:
		assert_int(ControllerGlyphCatalog.detect(row[0], row[1], row[2])).override_failure_message(row[0]).is_equal(row[3])


## Without USB IDs the reported name decides; unknown pads, and "Series" on other brands, keep text.
func test_name_alone_selects_the_set_when_ids_are_missing() -> void:
	var cases := [
		["Xbox 360 Controller", GlyphSet.XBOX_360],
		["Microsoft X-Box 360 pad", GlyphSet.XBOX_360],
		["Xbox One S Controller", GlyphSet.XBOX_ONE],
		["Xbox Series X Controller", GlyphSet.XBOX_SERIES],
		["XInput Controller", GlyphSet.XBOX_SERIES],
		["Sony DualSense Wireless Controller", GlyphSet.PS5],
		["DualShock 4", GlyphSet.PS5],
		["Nintendo Switch 2 Pro Controller", GlyphSet.SWITCH2],
		["Joy-Con (L)", GlyphSet.SWITCH2],
		["Retro Series Arcade Stick", GlyphSet.NONE],
		["Generic USB Joystick", GlyphSet.NONE],
		["", GlyphSet.NONE],
		["Xbox One Controller", GlyphSet.XBOX_ONE],
		["Microsoft Xbox Phone Pad", GlyphSet.XBOX_SERIES],
		["Xbox Zone Controller", GlyphSet.XBOX_SERIES],
	]
	for row in cases:
		assert_int(ControllerGlyphCatalog.detect(row[0], 0, 0)).override_failure_message(row[0]).is_equal(row[1])


## Saved style numbers 1-3 keep loading and now mean the newest consoles; 5 and 6 were appended.
func test_saved_styles_force_their_set() -> void:
	assert_int(ControllerGlyphCatalog.forced_set(PromptTypes.GlyphStyle.XBOX)).is_equal(GlyphSet.XBOX_SERIES)
	assert_int(ControllerGlyphCatalog.forced_set(PromptTypes.GlyphStyle.PLAYSTATION)).is_equal(GlyphSet.PS5)
	assert_int(ControllerGlyphCatalog.forced_set(PromptTypes.GlyphStyle.NINTENDO_SWITCH)).is_equal(GlyphSet.SWITCH2)
	assert_int(ControllerGlyphCatalog.forced_set(PromptTypes.GlyphStyle.XBOX_360)).is_equal(GlyphSet.XBOX_360)
	assert_int(ControllerGlyphCatalog.forced_set(PromptTypes.GlyphStyle.XBOX_ONE)).is_equal(GlyphSet.XBOX_ONE)
	# Automatic and Keyboard force nothing, and the saved numbers never change.
	assert_int(ControllerGlyphCatalog.forced_set(PromptTypes.GlyphStyle.AUTO_DETECT)).is_equal(GlyphSet.NONE)
	assert_int(ControllerGlyphCatalog.forced_set(PromptTypes.GlyphStyle.KEYBOARD)).is_equal(GlyphSet.NONE)
	var numbers := [PromptTypes.GlyphStyle.AUTO_DETECT, PromptTypes.GlyphStyle.XBOX, PromptTypes.GlyphStyle.PLAYSTATION,
		PromptTypes.GlyphStyle.NINTENDO_SWITCH, PromptTypes.GlyphStyle.KEYBOARD, PromptTypes.GlyphStyle.XBOX_360,
		PromptTypes.GlyphStyle.XBOX_ONE]
	assert_array(numbers).is_equal([0, 1, 2, 3, 4, 5, 6])


## Console export feature tags pick their set; a desktop build picks none.
func test_console_feature_tags_pick_their_set() -> void:
	assert_int(ControllerGlyphCatalog.platform_set(func(f: String) -> bool: return f == "xbox")).is_equal(GlyphSet.XBOX_SERIES)
	assert_int(ControllerGlyphCatalog.platform_set(func(f: String) -> bool: return f == "ps5")).is_equal(GlyphSet.PS5)
	assert_int(ControllerGlyphCatalog.platform_set(func(f: String) -> bool: return f == "switch2")).is_equal(GlyphSet.SWITCH2)
	assert_int(ControllerGlyphCatalog.platform_set(func(f: String) -> bool: return f == "windows" or f == "pc")).is_equal(GlyphSet.NONE)


## Bindings map to the right files; keyboard input and unknown pads get no image.
func test_bindings_map_to_button_files() -> void:
	var root := ControllerGlyphCatalog.ROOT
	var button := PromptTypes.InputKind.CONTROLLER_BUTTON
	var axis := PromptTypes.InputKind.CONTROLLER_AXIS
	assert_str(ControllerGlyphCatalog.path(GlyphSet.XBOX_SERIES, button, JOY_BUTTON_A, 0)).is_equal(root + "xbox_series/face_south.png")
	assert_str(ControllerGlyphCatalog.path(GlyphSet.XBOX_360, button, JOY_BUTTON_BACK, 0)).is_equal(root + "xbox_360/back.png")
	assert_str(ControllerGlyphCatalog.path(GlyphSet.PS5, axis, JOY_AXIS_TRIGGER_LEFT, 1)).is_equal(root + "ps5/trigger_left.png")
	assert_str(ControllerGlyphCatalog.path(GlyphSet.SWITCH2, axis, JOY_AXIS_LEFT_Y, -1)).is_equal(root + "switch2/stick_left_up.png")
	assert_str(ControllerGlyphCatalog.path(GlyphSet.PS5, button, JOY_BUTTON_GUIDE, 0)).is_empty()
	assert_str(ControllerGlyphCatalog.path(GlyphSet.NONE, button, JOY_BUTTON_A, 0)).is_empty()
	assert_str(ControllerGlyphCatalog.path(GlyphSet.XBOX_SERIES, PromptTypes.InputKind.KEYBOARD, KEY_SPACE, 0)).is_empty()


## Every file a set names exists as a 128x128 PNG, and every mapped binding resolves to one of them.
func test_every_file_exists_at_128_pixels() -> void:
	for set in [GlyphSet.XBOX_360, GlyphSet.XBOX_ONE, GlyphSet.XBOX_SERIES, GlyphSet.PS5, GlyphSet.SWITCH2]:
		var folder := ControllerGlyphCatalog.ROOT + ControllerGlyphCatalog.folder(set)
		for name in ControllerGlyphCatalog.file_names(set):
			var file := "%s/%s.png" % [folder, name]
			var image := Image.load_from_file(ProjectSettings.globalize_path(file))
			assert_object(image).override_failure_message(file).is_not_null()
			if image != null:
				assert_vector(Vector2(image.get_width(), image.get_height())).override_failure_message(file).is_equal(Vector2(128, 128))
		for button in range(0, JOY_BUTTON_DPAD_RIGHT + 1):
			var path := ControllerGlyphCatalog.path(set, PromptTypes.InputKind.CONTROLLER_BUTTON, button, 0)
			if not path.is_empty():
				assert_bool(FileAccess.file_exists(path)).override_failure_message(path).is_true()


## USB IDs reported as numbers, decimal text or 0x-hex all read the same; junk reads as 0.
func test_usb_ids_parse_from_numbers_or_text() -> void:
	for row in [["1118", 0x045E], ["1118.0", 0x045E], ["0x054c", 0x054C], [" 1356 ", 0x054C], ["", 0], ["abc", 0], ["-5", 0]]:
		assert_int(ControllerGlyphCatalog.parse_id(row[0])).override_failure_message(row[0]).is_equal(row[1])


## Markers become images in BBCode and names in plain text; surrounding brackets are escaped.
func test_markers_become_images_or_names() -> void:
	var marked := "Jump: [ " + InputGlyphText.mark("res://a.png", "A") + " / Space ]"
	assert_bool(InputGlyphText.has_image(marked)).is_true()
	assert_str(InputGlyphText.to_plain(marked)).is_equal("Jump: [ A / Space ]")
	assert_str(InputGlyphText.to_bbcode(marked, 20)).is_equal("Jump: [lb] [img height=20]res://a.png[/img] / Space [rb]")
	assert_str(InputGlyphText.to_plain("plain")).is_equal("plain")
	assert_bool(InputGlyphText.has_image("plain")).is_false()


## Reported identities select only recognized families; generic devices stay neutral.
func test_identity_selects_recognized_family_and_keeps_unknown_neutral() -> void:
	var cases := [
		["Xbox Wireless Controller", PromptTypes.ControllerFamily.XBOX],
		["Microsoft X-Box 360 pad", PromptTypes.ControllerFamily.XBOX],
		["XINPUT Controller", PromptTypes.ControllerFamily.XBOX],
		["Sony DualSense Wireless Controller", PromptTypes.ControllerFamily.PLAYSTATION],
		["DualShock 4", PromptTypes.ControllerFamily.PLAYSTATION],
		["PS5 Controller", PromptTypes.ControllerFamily.PLAYSTATION],
		["Nintendo Switch Pro Controller", PromptTypes.ControllerFamily.NINTENDO],
		["Joy-Con (L)", PromptTypes.ControllerFamily.NINTENDO],
		["Logitech F310", PromptTypes.ControllerFamily.UNKNOWN],
		["Generic USB Joystick", PromptTypes.ControllerFamily.UNKNOWN],
		["", PromptTypes.ControllerFamily.UNKNOWN],
	]
	for row in cases:
		assert_int(InputPromptLabels.detect_family(row[0])).override_failure_message(row[0]).is_equal(row[1])


## Family naming changes never move the four physical face-button functions.
func test_labels_follow_physical_positions_across_families() -> void:
	var families := {
		PromptTypes.ControllerFamily.XBOX: ["A", "B", "X", "Y"],
		PromptTypes.ControllerFamily.PLAYSTATION: ["Cross", "Circle", "Square", "Triangle"],
		PromptTypes.ControllerFamily.NINTENDO: ["B", "A", "Y", "X"],
		PromptTypes.ControllerFamily.UNKNOWN: ["South face", "East face", "West face", "North face"],
	}
	for family in families:
		for position in 4:
			assert_str(InputPromptLabels.button_label(position, family)).is_equal(families[family][position])
