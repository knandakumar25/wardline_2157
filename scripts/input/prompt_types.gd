class_name PromptTypes
extends RefCounted
## Shared enums and the binding token for the input prompt system. C# declared these beside the
## classes that use them; GDScript keeps them in one global class so the autoload (which cannot have
## a class_name) and the helper classes can share them.

## What kind of physical input a binding is.
enum InputKind { KEYBOARD, MOUSE_BUTTON, CONTROLLER_BUTTON, CONTROLLER_AXIS }

## The text-label family of a controller (used for the accessible text beside an image).
enum ControllerFamily { UNKNOWN, XBOX, PLAYSTATION, NINTENDO }

## The controller button-image sets the game can show. NONE means "no images": keyboard prompts and
## unrecognized controllers keep their text labels.
enum GlyphSet { NONE, XBOX_360, XBOX_ONE, XBOX_SERIES, PS5, SWITCH2 }

## Controller and input glyph style for on-screen prompt displays. The numbers are saved in
## input_prompt_settings.glyph_style, so existing values never change and new ones are appended.
## Since 2026-11-17 the three original console styles force the newest controller's button images:
## XBOX = Xbox Series X|S, PLAYSTATION = PS5, NINTENDO_SWITCH = Switch 2.
enum GlyphStyle { AUTO_DETECT = 0, XBOX = 1, PLAYSTATION = 2, NINTENDO_SWITCH = 3, KEYBOARD = 4, XBOX_360 = 5, XBOX_ONE = 6 }


## A binding's physical identity, current localized text and, for controller bindings when an image
## set is active, the button image path ([member glyph_path]; "" means draw [member label]).
class BindingToken:
	var kind: InputKind
	var physical_code: int
	var axis_direction: float
	var shift: bool
	var ctrl: bool
	var alt: bool
	var meta: bool
	var label: String
	var glyph_path: String

	## Creates a token.
	func _init(p_kind: InputKind, p_physical_code: int, p_axis_direction: float, p_shift: bool, p_ctrl: bool,
			p_alt: bool, p_meta: bool, p_label: String, p_glyph_path: String = "") -> void:
		kind = p_kind
		physical_code = p_physical_code
		axis_direction = p_axis_direction
		shift = p_shift
		ctrl = p_ctrl
		alt = p_alt
		meta = p_meta
		label = p_label
		glyph_path = p_glyph_path

	## Value equality (every field), used to drop duplicate tokens.
	func same_as(other: BindingToken) -> bool:
		return kind == other.kind and physical_code == other.physical_code and axis_direction == other.axis_direction \
			and shift == other.shift and ctrl == other.ctrl and alt == other.alt and meta == other.meta \
			and label == other.label and glyph_path == other.glyph_path
