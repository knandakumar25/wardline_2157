class_name TouchVisibility
extends RefCounted
## Show/hide rule for the on-screen controls (owner decision, 2026-11-17): on iOS/Android they start
## visible; elsewhere hidden. A touch shows them; a deliberate key, controller or real mouse press
## hides them. Mouse events copied from touches count as nothing, otherwise every tap would hide the
## controls it just showed. Port of TouchVisibility in TouchLayout.cs.

## What kind of input just happened.
enum InputKind { NONE, TOUCH, KEY_OR_PAD_OR_MOUSE }


## Initial visibility: true on mobile builds.
static func initial(mobile: bool) -> bool:
	return mobile


## Next visibility after an input of the given kind.
static func next(visible: bool, kind: InputKind) -> bool:
	match kind:
		InputKind.TOUCH: return true
		InputKind.KEY_OR_PAD_OR_MOUSE: return false
	return visible


## Classifies a live input event, using the prompt service's deliberate-input filter (which ignores
## emulated mouse events, resting sticks and small mouse jitter).
static func classify(input: InputEvent) -> InputKind:
	if input is InputEventScreenTouch and (input as InputEventScreenTouch).pressed:
		return InputKind.TOUCH
	if InputPromptBinding.deliberate_non_touch(input):
		return InputKind.KEY_OR_PAD_OR_MOUSE
	return InputKind.NONE


## True on iOS and Android builds.
static func is_mobile_build() -> bool:
	return OS.has_feature("android") or OS.has_feature("ios")
