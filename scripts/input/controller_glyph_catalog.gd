class_name ControllerGlyphCatalog
extends RefCounted
## Engine-light lookup from a physical controller input to its button image, and from a reported
## controller identity to an image set. The images are Kenney "Input Prompts" 1.5A (CC0), copied to
## res://assets/ui/input_prompts/<set>/<button>.png at 128x128; see that folder's README for the
## source-file mapping and the owner's 2026-11-17 exception to the SpriteCook-only art rule. Nothing
## here touches the scene tree, so tests can call every method.

## Root folder holding one subfolder per image set.
const ROOT := "res://assets/ui/input_prompts/"

## USB vendor IDs used to pick a set before falling back to the reported name.
const MICROSOFT := 0x045E
const SONY := 0x054C
const NINTENDO := 0x057E


## Folder name for a set, or "" for [constant PromptTypes.GlyphSet.NONE].
static func folder(set: PromptTypes.GlyphSet) -> String:
	match set:
		PromptTypes.GlyphSet.XBOX_360: return "xbox_360"
		PromptTypes.GlyphSet.XBOX_ONE: return "xbox_one"
		PromptTypes.GlyphSet.XBOX_SERIES: return "xbox_series"
		PromptTypes.GlyphSet.PS5: return "ps5"
		PromptTypes.GlyphSet.SWITCH2: return "switch2"
	return ""


## The text-label family that matches a set (used for the accessible text beside an image).
static func family_of(set: PromptTypes.GlyphSet) -> PromptTypes.ControllerFamily:
	match set:
		PromptTypes.GlyphSet.XBOX_360, PromptTypes.GlyphSet.XBOX_ONE, PromptTypes.GlyphSet.XBOX_SERIES:
			return PromptTypes.ControllerFamily.XBOX
		PromptTypes.GlyphSet.PS5:
			return PromptTypes.ControllerFamily.PLAYSTATION
		PromptTypes.GlyphSet.SWITCH2:
			return PromptTypes.ControllerFamily.NINTENDO
	return PromptTypes.ControllerFamily.UNKNOWN


## Returns the image path for one controller binding, or "" when the set has no image for it
## (keyboard/mouse input, no set, an unmapped button such as PS Home, or an unusual axis). Face
## buttons follow Godot's physical positions (south, east, west, north), so a Nintendo pad's south
## button shows "B", matching the text label.
## [param code] is the JoyButton or JoyAxis number; [param direction] is the sign of an axis binding
## (-1 or +1) and is ignored for buttons.
static func path(set: PromptTypes.GlyphSet, kind: PromptTypes.InputKind, code: int, direction: float) -> String:
	var set_folder := folder(set)
	if set_folder.is_empty():
		return ""
	var name := ""
	match kind:
		PromptTypes.InputKind.CONTROLLER_BUTTON: name = _button_name(code as JoyButton, set)
		PromptTypes.InputKind.CONTROLLER_AXIS: name = _axis_name(code as JoyAxis, direction)
	return "" if name.is_empty() else ROOT + set_folder + "/" + name + ".png"


## Every button file name a set provides (PS5 has no Guide image); used by tests to check the files.
static func file_names(set: PromptTypes.GlyphSet) -> PackedStringArray:
	var names := PackedStringArray([
		"face_south", "face_east", "face_west", "face_north", "back", "start",
		"shoulder_left", "shoulder_right", "trigger_left", "trigger_right", "stick_left_press", "stick_right_press"])
	if set != PromptTypes.GlyphSet.PS5:
		names.append("guide")
	for d in ["up", "down", "left", "right"]:
		names.append("dpad_" + d)
		names.append("stick_left_" + d)
		names.append("stick_right_" + d)
	return names


## Maps a Godot button index to its file name; PS5 has no Home image, so Guide stays text there.
static func _button_name(button: JoyButton, set: PromptTypes.GlyphSet) -> String:
	match button:
		JOY_BUTTON_A: return "face_south"
		JOY_BUTTON_B: return "face_east"
		JOY_BUTTON_X: return "face_west"
		JOY_BUTTON_Y: return "face_north"
		JOY_BUTTON_BACK: return "back"
		JOY_BUTTON_START: return "start"
		JOY_BUTTON_GUIDE: return "" if set == PromptTypes.GlyphSet.PS5 else "guide"
		JOY_BUTTON_LEFT_SHOULDER: return "shoulder_left"
		JOY_BUTTON_RIGHT_SHOULDER: return "shoulder_right"
		JOY_BUTTON_LEFT_STICK: return "stick_left_press"
		JOY_BUTTON_RIGHT_STICK: return "stick_right_press"
		JOY_BUTTON_DPAD_UP: return "dpad_up"
		JOY_BUTTON_DPAD_DOWN: return "dpad_down"
		JOY_BUTTON_DPAD_LEFT: return "dpad_left"
		JOY_BUTTON_DPAD_RIGHT: return "dpad_right"
	return ""


## Maps a signed stick direction or a trigger to its file name. Godot's Y axes are negative upward.
static func _axis_name(axis: JoyAxis, direction: float) -> String:
	match axis:
		JOY_AXIS_LEFT_X: return "stick_left_left" if direction < 0 else "stick_left_right"
		JOY_AXIS_LEFT_Y: return "stick_left_up" if direction < 0 else "stick_left_down"
		JOY_AXIS_RIGHT_X: return "stick_right_left" if direction < 0 else "stick_right_right"
		JOY_AXIS_RIGHT_Y: return "stick_right_up" if direction < 0 else "stick_right_down"
		JOY_AXIS_TRIGGER_LEFT: return "trigger_left"
		JOY_AXIS_TRIGGER_RIGHT: return "trigger_right"
	return ""


## Picks the closest image set for a connected controller (owner decision, 2026-11-17): Xbox 360,
## Xbox One and Xbox Series pads get their own set and any other Microsoft or XInput pad gets
## Series; every Sony pad (DualShock 4 included) gets PS5; every Nintendo pad gets Switch 2; anything
## else gets NONE and keeps text. USB vendor/product IDs win when the platform reports them; the
## reported name is the fallback. [param name] comes from Input.get_joy_name and may be empty;
## [param vendor] and [param product] are 0 when unknown.
static func detect(name: String, vendor: int, product: int) -> PromptTypes.GlyphSet:
	match vendor:
		MICROSOFT:
			match product:
				# Wired, wireless-receiver and Play & Charge Xbox 360 pads.
				0x028E, 0x028F, 0x0291, 0x02A1, 0x0719:
					return PromptTypes.GlyphSet.XBOX_360
				# Xbox One, One S and Elite pads (USB and Bluetooth).
				0x02D1, 0x02DD, 0x02E0, 0x02E3, 0x02EA, 0x02FD, 0x0B00, 0x0B05, 0x0B20, 0x0B22:
					return PromptTypes.GlyphSet.XBOX_ONE
				# Xbox Series X|S pads; other Microsoft pads fall through to the name check.
				0x0B12, 0x0B13:
					return PromptTypes.GlyphSet.XBOX_SERIES
			return _from_name(name, PromptTypes.GlyphSet.XBOX_SERIES)
		SONY:
			return PromptTypes.GlyphSet.PS5
		NINTENDO:
			return PromptTypes.GlyphSet.SWITCH2
	return _from_name(name, PromptTypes.GlyphSet.NONE)


## Reads a USB vendor or product ID that Godot reported either as a number or as decimal text (for
## example "1118"); "0x"-prefixed hexadecimal is accepted too. Returns 0 when unreadable.
static func parse_id(text: String) -> int:
	var value := text.strip_edges()
	if value.to_lower().begins_with("0x"):
		return value.substr(2).hex_to_int() if value.substr(2).is_valid_hex_number() else 0
	# A float-typed Variant prints as "1118" or "1118.0"; drop the fraction.
	var dot := value.find(".")
	if dot >= 0:
		value = value.substr(0, dot)
	return int(value) if value.is_valid_int() and int(value) > 0 else 0


## Name-only detection; [param fallback] is used when no family word matches.
static func _from_name(name: String, fallback: PromptTypes.GlyphSet) -> PromptTypes.GlyphSet:
	var lower := name.to_lower()
	# Generation words only count next to an Xbox word, so "Series" on another brand is not an Xbox pad.
	var xbox: bool = "xbox" in lower or "x-box" in lower or "microsoft" in lower
	if xbox and "360" in lower:
		return PromptTypes.GlyphSet.XBOX_360
	if xbox and _has_word(lower, "one"):
		return PromptTypes.GlyphSet.XBOX_ONE
	if xbox and "series" in lower:
		return PromptTypes.GlyphSet.XBOX_SERIES
	match InputPromptLabels.detect_family(lower):
		PromptTypes.ControllerFamily.XBOX: return PromptTypes.GlyphSet.XBOX_SERIES
		PromptTypes.ControllerFamily.PLAYSTATION: return PromptTypes.GlyphSet.PS5
		PromptTypes.ControllerFamily.NINTENDO: return PromptTypes.GlyphSet.SWITCH2
	return fallback


## True when [param word] appears in [param text] delimited by non-word characters (regex \bword\b).
static func _has_word(text: String, word: String) -> bool:
	var pattern := RegEx.create_from_string("\\b" + word + "\\b")
	return pattern.search(text) != null


## Maps the saved prompt-style number to a forced set. Old saves keep working: Xbox (1) now means
## Xbox Series X|S, PlayStation (2) means PS5 and Nintendo (3) means Switch 2. Automatic and
## Keyboard return NONE (no forced set).
static func forced_set(style: PromptTypes.GlyphStyle) -> PromptTypes.GlyphSet:
	match style:
		PromptTypes.GlyphStyle.XBOX: return PromptTypes.GlyphSet.XBOX_SERIES
		PromptTypes.GlyphStyle.PLAYSTATION: return PromptTypes.GlyphSet.PS5
		PromptTypes.GlyphStyle.NINTENDO_SWITCH: return PromptTypes.GlyphSet.SWITCH2
		PromptTypes.GlyphStyle.XBOX_360: return PromptTypes.GlyphSet.XBOX_360
		PromptTypes.GlyphStyle.XBOX_ONE: return PromptTypes.GlyphSet.XBOX_ONE
	return PromptTypes.GlyphSet.NONE


## The set a console build always uses, from its export feature tags; NONE on PC, macOS and Linux.
## [param has_feature] is a Callable taking a feature name and returning bool. The "Xbox / Windows
## GDK" preset sets "xbox". The "ps5" and "switch2" tags are for future licensed console presets and
## do nothing until such a preset exists.
static func platform_set(has_feature: Callable) -> PromptTypes.GlyphSet:
	if has_feature.call("xbox"):
		return PromptTypes.GlyphSet.XBOX_SERIES
	if has_feature.call("ps5"):
		return PromptTypes.GlyphSet.PS5
	if has_feature.call("switch2"):
		return PromptTypes.GlyphSet.SWITCH2
	return PromptTypes.GlyphSet.NONE
