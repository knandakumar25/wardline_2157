class_name InputPromptLabels
extends RefCounted
## Static text helpers for input prompts: controller family detection, button and axis labels, and
## label localization. They live outside the [code]InputPromptService[/code] autoload because an
## autoload script cannot have a class_name and so cannot offer static calls to other scripts.


## Maps recognized reported identities, leaving unknown pads with neutral position labels.
static func detect_family(identity: String) -> PromptTypes.ControllerFamily:
	var name := identity.to_lower()
	for word in ["playstation", "dualshock", "dualsense", "sony", "ps4", "ps5"]:
		if word in name:
			return PromptTypes.ControllerFamily.PLAYSTATION
	for word in ["nintendo", "switch", "joy-con"]:
		if word in name:
			return PromptTypes.ControllerFamily.NINTENDO
	for word in ["xbox", "xinput", "microsoft"]:
		if word in name:
			return PromptTypes.ControllerFamily.XBOX
	return PromptTypes.ControllerFamily.UNKNOWN


## Names physical positions without changing the button's gameplay assignment.
static func button_label(code: int, family: PromptTypes.ControllerFamily) -> String:
	if code >= 0 and code < 4:
		match family:
			PromptTypes.ControllerFamily.XBOX: return ["A", "B", "X", "Y"][code]
			PromptTypes.ControllerFamily.PLAYSTATION: return ["Cross", "Circle", "Square", "Triangle"][code]
			PromptTypes.ControllerFamily.NINTENDO: return ["B", "A", "Y", "X"][code]
		return ["South face", "East face", "West face", "North face"][code]
	var ps := family == PromptTypes.ControllerFamily.PLAYSTATION
	var nintendo := family == PromptTypes.ControllerFamily.NINTENDO
	var xbox := family == PromptTypes.ControllerFamily.XBOX
	match code:
		JOY_BUTTON_BACK: return "Create / Share" if ps else "Minus" if nintendo else "Back / View"
		JOY_BUTTON_START: return "Options" if ps else "Plus" if nintendo else "Start / Menu"
		JOY_BUTTON_GUIDE: return "Guide"
		JOY_BUTTON_LEFT_STICK: return "Left stick press"
		JOY_BUTTON_RIGHT_STICK: return "Right stick press"
		JOY_BUTTON_LEFT_SHOULDER: return "L1" if ps else "L" if nintendo else "LB" if xbox else "Left shoulder"
		JOY_BUTTON_RIGHT_SHOULDER: return "R1" if ps else "R" if nintendo else "RB" if xbox else "Right shoulder"
		JOY_BUTTON_DPAD_UP: return "D-pad up"
		JOY_BUTTON_DPAD_DOWN: return "D-pad down"
		JOY_BUTTON_DPAD_LEFT: return "D-pad left"
		JOY_BUTTON_DPAD_RIGHT: return "D-pad right"
	return "Button %d" % code


## Names signed stick directions and controller-family trigger positions.
static func axis_label(axis: JoyAxis, direction: float, family: PromptTypes.ControllerFamily) -> String:
	var ps := family == PromptTypes.ControllerFamily.PLAYSTATION
	var nintendo := family == PromptTypes.ControllerFamily.NINTENDO
	var xbox := family == PromptTypes.ControllerFamily.XBOX
	match axis:
		JOY_AXIS_LEFT_X: return "Left stick left" if direction < 0 else "Left stick right"
		JOY_AXIS_LEFT_Y: return "Left stick up" if direction < 0 else "Left stick down"
		JOY_AXIS_RIGHT_X: return "Right stick left" if direction < 0 else "Right stick right"
		JOY_AXIS_RIGHT_Y: return "Right stick up" if direction < 0 else "Right stick down"
		JOY_AXIS_TRIGGER_LEFT: return "L2" if ps else "ZL" if nintendo else "LT" if xbox else "Left trigger"
		JOY_AXIS_TRIGGER_RIGHT: return "R2" if ps else "ZR" if nintendo else "RT" if xbox else "Right trigger"
	var sign_text := "+%d" % signi(int(direction)) if direction > 0 else "%d" % signi(int(direction))
	return "Axis %d %s" % [axis, sign_text]


## Localizes labels and short direction combinations with English fallback.
static func translate_label(source: String) -> String:
	var translated := TranslationServer.translate(source)
	if translated != source:
		return translated
	# Stick and wheel labels are short combinations of independently localized terms.
	for stem in ["Left stick", "Right stick", "Wheel", "D-pad"]:
		if source.begins_with(stem + " "):
			var suffix := source.substr(stem.length() + 1)
			suffix = suffix.substr(0, 1).to_upper() + suffix.substr(1)
			return TranslationServer.translate(stem) + " " + TranslationServer.translate(suffix)
	return source


## Provides user-facing action titles for the compatibility banner.
static func action_label(action: String) -> String:
	var title := action
	match action:
		"ui_up", "iso_move_up", "world_up": title = "Up"
		"ui_down", "iso_move_down", "world_down": title = "Down"
		"ui_left", "iso_move_left", "world_left", "left": title = "Left"
		"ui_right", "iso_move_right", "world_right", "right": title = "Right"
		"ui_accept", "home_start": title = "Select"
		"ui_cancel": title = "Back"
		"escape", "iso_pause": title = "Pause"
		"jump": title = "Jump"
		"story_advance": title = "Advance"
		"story_skip", "cinematic_skip", "cinematic_skip_back", "deployment_skip": title = "Skip"
		"iso_primary_attack", "world_attack", "attack": title = "Attack"
		"iso_special_ability", "karate": title = "Ability"
		"iso_dash", "dash": title = "Dash"
		"iso_interact", "world_interact": title = "Interact"
		"world_map": title = "Map"
		"squad_next", "world_swap": title = "Switch Operative"
		"squad_previous": title = "Previous operative"
		"world_zoom_in": title = "Zoom in"
		"world_zoom_out": title = "Zoom out"
		"world_run": title = "Run"
		"world_bike": title = "Bike"
		"world_dodge": title = "Dodge"
		"world_defend": title = "Guard"
	return translate_label(title)
