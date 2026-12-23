## Controller button images: which set a controller gets, which file a binding draws, that every file
## exists at 128x128, and how image markers become BBCode or plain text. Ported by hand from the NUnit
## `ControllerGlyphCatalogTests` (its tuple and file-header helpers have no direct translation).
extends "res://tests/support/nunit_suite.gd"

const GS := PromptTypes.GlyphSet
const ROOT := "res://assets/ui/input_prompts/"


## USB IDs choose the closest set; DualShock 4 shows PS5 and every Nintendo pad shows Switch 2.
func test_vendor_and_product_ids_pick_the_closest_set(name: String, vendor: int, product: int, expected: int,
		test_parameters := [
			["Xbox 360 Controller", 0x045E, 0x028E, GS.XBOX_360],
			["Xbox 360 Wireless Receiver", 0x045E, 0x0719, GS.XBOX_360],
			["Xbox One Controller", 0x045E, 0x02EA, GS.XBOX_ONE],
			["Xbox Wireless Controller", 0x045E, 0x0B13, GS.XBOX_SERIES],
			["Xbox Series X Controller", 0x045E, 0x0B12, GS.XBOX_SERIES],
			["Microsoft Xbox Controller", 0x045E, 0x7777, GS.XBOX_SERIES],
			["DualSense Wireless Controller", 0x054C, 0x0CE6, GS.PS5],
			["DualSense Edge", 0x054C, 0x0DF2, GS.PS5],
			["PS4 Controller", 0x054C, 0x09CC, GS.PS5],
			["Nintendo Switch Pro Controller", 0x057E, 0x2009, GS.SWITCH2],
			["Joy-Con 2 (R)", 0x057E, 0x2066, GS.SWITCH2],
			["Logitech F310", 0x046D, 0xC216, GS.NONE]]) -> void:
	nu_equal(ControllerGlyphCatalog.detect(name, vendor, product), expected)


## Without USB IDs the reported name decides; unknown pads, and "Series" on other brands, keep text.
func test_name_alone_selects_the_set_when_ids_are_missing(name: String, expected: int,
		test_parameters := [
			["Xbox 360 Controller", GS.XBOX_360], ["Microsoft X-Box 360 pad", GS.XBOX_360],
			["Xbox One S Controller", GS.XBOX_ONE], ["Xbox Series X Controller", GS.XBOX_SERIES],
			["XInput Controller", GS.XBOX_SERIES], ["Sony DualSense Wireless Controller", GS.PS5],
			["DualShock 4", GS.PS5], ["Nintendo Switch 2 Pro Controller", GS.SWITCH2],
			["Joy-Con (L)", GS.SWITCH2], ["Retro Series Arcade Stick", GS.NONE],
			["Generic USB Joystick", GS.NONE], ["", GS.NONE]]) -> void:
	nu_equal(ControllerGlyphCatalog.detect(name, 0, 0), expected)


## Saved style numbers 1-3 keep loading and now mean the newest consoles; 5 and 6 were appended.
func test_saved_styles_force_their_set(style: int, expected: int,
		test_parameters := [
			[PromptTypes.GlyphStyle.XBOX, GS.XBOX_SERIES], [PromptTypes.GlyphStyle.PLAYSTATION, GS.PS5],
			[PromptTypes.GlyphStyle.NINTENDO_SWITCH, GS.SWITCH2], [PromptTypes.GlyphStyle.XBOX_360, GS.XBOX_360],
			[PromptTypes.GlyphStyle.XBOX_ONE, GS.XBOX_ONE]]) -> void:
	nu_equal(ControllerGlyphCatalog.forced_set(style), expected)


## Automatic and Keyboard force nothing, and the saved numbers of the original five styles never change.
func test_automatic_and_keyboard_force_no_set_and_old_numbers_are_stable() -> void:
	nu_equal(ControllerGlyphCatalog.forced_set(PromptTypes.GlyphStyle.AUTO_DETECT), GS.NONE)
	nu_equal(ControllerGlyphCatalog.forced_set(PromptTypes.GlyphStyle.KEYBOARD), GS.NONE)
	var numbers := [PromptTypes.GlyphStyle.AUTO_DETECT, PromptTypes.GlyphStyle.XBOX, PromptTypes.GlyphStyle.PLAYSTATION,
		PromptTypes.GlyphStyle.NINTENDO_SWITCH, PromptTypes.GlyphStyle.KEYBOARD, PromptTypes.GlyphStyle.XBOX_360,
		PromptTypes.GlyphStyle.XBOX_ONE]
	nu_equal(numbers, [0, 1, 2, 3, 4, 5, 6])


## Console export feature tags pick their set; a desktop build picks none.
func test_console_feature_tags_pick_their_set() -> void:
	nu_equal(ControllerGlyphCatalog.platform_set(func(f): return f == "xbox"), GS.XBOX_SERIES)
	nu_equal(ControllerGlyphCatalog.platform_set(func(f): return f == "ps5"), GS.PS5)
	nu_equal(ControllerGlyphCatalog.platform_set(func(f): return f == "switch2"), GS.SWITCH2)
	nu_equal(ControllerGlyphCatalog.platform_set(func(f): return f == "windows" or f == "pc"), GS.NONE)


## Bindings map to the right files; keyboard input and unknown pads get no image.
func test_bindings_map_to_button_files() -> void:
	var kind := PromptTypes.InputKind
	nu_equal(ControllerGlyphCatalog.path(GS.XBOX_SERIES, kind.CONTROLLER_BUTTON, JOY_BUTTON_A, 0), ROOT + "xbox_series/face_south.png")
	nu_equal(ControllerGlyphCatalog.path(GS.XBOX_360, kind.CONTROLLER_BUTTON, JOY_BUTTON_BACK, 0), ROOT + "xbox_360/back.png")
	nu_equal(ControllerGlyphCatalog.path(GS.PS5, kind.CONTROLLER_AXIS, JOY_AXIS_TRIGGER_LEFT, 1), ROOT + "ps5/trigger_left.png")
	nu_equal(ControllerGlyphCatalog.path(GS.SWITCH2, kind.CONTROLLER_AXIS, JOY_AXIS_LEFT_Y, -1), ROOT + "switch2/stick_left_up.png")
	nu_equal(ControllerGlyphCatalog.path(GS.PS5, kind.CONTROLLER_BUTTON, JOY_BUTTON_GUIDE, 0), "")
	nu_equal(ControllerGlyphCatalog.path(GS.NONE, kind.CONTROLLER_BUTTON, JOY_BUTTON_A, 0), "")
	nu_equal(ControllerGlyphCatalog.path(GS.XBOX_SERIES, kind.KEYBOARD, KEY_SPACE, 0), "")


## Every file a set names exists as a 128x128 PNG, and every mapped binding resolves to one of them.
func test_every_file_exists_at_128_pixels(glyph_set: int,
		test_parameters := [[GS.XBOX_360], [GS.XBOX_ONE], [GS.XBOX_SERIES], [GS.PS5], [GS.SWITCH2]]) -> void:
	var folder := ROOT + ControllerGlyphCatalog.folder(glyph_set)
	for file_name in ControllerGlyphCatalog.file_names(glyph_set):
		var file := "%s/%s.png" % [folder, file_name]
		nu_true(FileAccess.file_exists(file), file)
		# Read the PNG header (IHDR width and height, big-endian at bytes 16-23) without importing the image.
		var bytes := FileAccess.get_file_as_bytes(file)
		var width := (bytes[16] << 24) | (bytes[17] << 16) | (bytes[18] << 8) | bytes[19]
		var height := (bytes[20] << 24) | (bytes[21] << 16) | (bytes[22] << 8) | bytes[23]
		nu_equal([width, height], [128, 128], file)
	for button in range(JOY_BUTTON_DPAD_RIGHT + 1):
		var path := ControllerGlyphCatalog.path(glyph_set, PromptTypes.InputKind.CONTROLLER_BUTTON, button, 0)
		if not path.is_empty():
			nu_true(FileAccess.file_exists(path), path)


## USB IDs reported as decimal text or 0x-hex all read the same; junk reads as 0.
func test_usb_ids_parse_from_numbers_or_text(text: String, expected: int,
		test_parameters := [["1118", 0x045E], ["1118.0", 0x045E], ["0x054c", 0x054C], [" 1356 ", 0x054C],
			["", 0], ["abc", 0], ["-5", 0]]) -> void:
	nu_equal(ControllerGlyphCatalog.parse_id(text), expected)


## "One" only counts as a whole word, so "phone" or "zone" in a name is not an Xbox One.
func test_xbox_one_needs_the_whole_word(name: String, expected: int,
		test_parameters := [["Xbox One Controller", GS.XBOX_ONE], ["Microsoft Xbox Phone Pad", GS.XBOX_SERIES],
			["Xbox Zone Controller", GS.XBOX_SERIES]]) -> void:
	nu_equal(ControllerGlyphCatalog.detect(name, 0, 0), expected)


## Markers become images in BBCode and names in plain text; surrounding brackets are escaped.
func test_markers_become_images_or_names() -> void:
	var marked := "Jump: [ " + InputGlyphText.mark("res://a.png", "A") + " / Space ]"
	nu_true(InputGlyphText.has_image(marked))
	nu_equal(InputGlyphText.to_plain(marked), "Jump: [ A / Space ]")
	nu_equal(InputGlyphText.to_bbcode(marked, 20), "Jump: [lb] [img height=20]res://a.png[/img] / Space [rb]")
	nu_equal(InputGlyphText.to_plain("plain"), "plain")
	nu_false(InputGlyphText.has_image("plain"))
