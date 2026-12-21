class_name InputPromptBinding
extends Node
## Owns a prompt subscription for exactly as long as its control lives. Add one as a child of the
## control with [method track]; freeing the control disconnects its callback.

var _refresh: Callable = Callable()
var _cinematic_action: String = ""
var _previous_context: String = ""
var _has_previous_context: bool = false
var _previous_actions: Array = []


## Creates an owner-scoped listener; freeing the owner disconnects its callback.
static func track(owner_node: Node, refresh: Callable) -> void:
	var binding := InputPromptBinding.new()
	binding._refresh = refresh
	owner_node.add_child(binding)


## Captures cinematic context when needed, subscribes, and fills the initial label.
func _ready() -> void:
	if not _cinematic_action.is_empty():
		var service := _service()
		if service != null:
			_previous_context = str(_service_property(service, "context"))
			_has_previous_context = true
			var actions: Variant = _service_property(service, "context_actions")
			_previous_actions = Array(actions) if actions != null else []
			_set_context(service, "cinematic", [_cinematic_action])
	var changed := _changed_signal()
	if not changed.is_null():
		changed.connect(_do_refresh)
	_do_refresh()


## The input-prompt service node, or null. Looked up by path (not through the autoload identifier) so it also
## works from a SceneTree script; it is still the C# autoload until the final switch.
static func _service() -> Object:
	var tree := Engine.get_main_loop() as SceneTree
	return tree.root.get_node_or_null("InputPromptService") if tree != null else null


## Reads a service property by its GDScript name, or by the C# PascalCase name; null when neither exists.
static func _service_property(service: Object, snake: String) -> Variant:
	var value: Variant = service.get(snake)
	return value if value != null else service.get(snake.to_pascal_case())


## Sets the service's prompt context through whichever method name the live service has.
static func _set_context(service: Object, context: String, actions: Array) -> void:
	for method in ["set_prompt_context", "SetPromptContext", "set_context"]:
		if service.has_method(method):
			service.call(method, context, actions)
			return


## The service's prompts-changed signal, found under its GDScript or C# name (the live autoload is
## still C# until the final switch); null when neither exists.
func _changed_signal() -> Signal:
	var service: Object = _service()
	if service == null:
		return Signal()
	if service.has_signal("prompts_changed"):
		return Signal(service, "prompts_changed")
	if service.has_signal("prompts_changed"):
		return Signal(service, "PromptsChanged")
	return Signal()


## Refreshes retained presentation when translations change in place.
func _notification(what: int) -> void:
	if what == NOTIFICATION_TRANSLATION_CHANGED and is_inside_tree():
		_do_refresh()


## Invokes only the display callback owned by this listener.
func _do_refresh() -> void:
	if _refresh.is_valid():
		_refresh.call()


## Disconnects before restoring a cinematic's previous prompt context.
func _exit_tree() -> void:
	var changed := _changed_signal()
	if not changed.is_null() and changed.is_connected(_do_refresh):
		changed.disconnect(_do_refresh)
	var service := _service()
	if _has_previous_context and service != null and str(_service_property(service, "context")) == "cinematic":
		var current: Variant = _service_property(service, "context_actions")
		if current != null and Array(current).has(_cinematic_action):
			_set_context(service, _previous_context, _previous_actions)
	_refresh = Callable()


## Returns the active presentation's bindings (with the localized "Unbound" text when none).
static func binding_text(action: String) -> String:
	var text := _service_text("binding", action)
	return text if not text.is_empty() else TranslationServer.translate("Unbound")


## Asks the service for a binding string by its GDScript or C# method name (the live autoload is
## still C# until the final switch); "" when the service has neither.
static func _service_text(snake: String, action: String) -> String:
	# Looked up by path (not through the autoload identifier) so it also works from a SceneTree script.
	var tree := Engine.get_main_loop() as SceneTree
	var service: Object = tree.root.get_node_or_null("InputPromptService") if tree != null else null
	if service == null:
		return ""
	if service.has_method(snake):
		return str(service.call(snake, action))
	var pascal := snake.to_pascal_case()
	if service.has_method(pascal):
		return str(service.call(pascal, action))
	return ""


## Pairs a translated action title with current binding alternatives.
static func text(action: String, label: String) -> String:
	return "%s: %s" % [binding_text(action), TranslationServer.translate(label)]


## Like [method binding_text], with button-image markers for [method InputGlyphText.set_label].
static func marked_binding(action: String) -> String:
	var marked := _service_text("marked_binding", action)
	return marked if not marked.is_empty() else TranslationServer.translate("Unbound")


## Like [method text], with button-image markers for [method InputGlyphText.set_label].
static func marked(action: String, label: String) -> String:
	return "%s: %s" % [marked_binding(action), TranslationServer.translate(label)]


## Keeps touch instructions until a deliberate desktop/controller event arrives. Mouse events that
## Godot copies from touches (device [constant InputEvent.DEVICE_ID_EMULATION]) are not deliberate
## mouse use; counting them would switch back to keyboard hints right after every tap.
static func deliberate_non_touch(input: InputEvent) -> bool:
	if input is InputEventMouse and input.device == InputEvent.DEVICE_ID_EMULATION:
		return false
	if input is InputEventKey:
		return input.pressed and not input.echo
	if input is InputEventMouseButton:
		return input.pressed
	if input is InputEventJoypadButton:
		return input.pressed
	if input is InputEventMouseMotion:
		return input.relative.length_squared() >= 16.0
	if input is InputEventJoypadMotion:
		if input.axis == JOY_AXIS_TRIGGER_LEFT or input.axis == JOY_AXIS_TRIGGER_RIGHT:
			return input.axis_value > 0.5
		return absf(input.axis_value) > 0.5
	return false


## Uses each cinematic's existing accepted shortcuts; playback and Skip handling are unchanged.
static func cinematic(button: Button, allow_back: bool) -> void:
	button.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	button.auto_translate_mode = Node.AUTO_TRANSLATE_MODE_DISABLED
	button.set_anchors_and_offsets_preset(Control.PRESET_TOP_RIGHT)
	button.offset_left = -420
	button.offset_right = -24
	button.offset_top = 24
	button.offset_bottom = 104
	var action := "cinematic_skip_back" if allow_back else "cinematic_skip"
	var binding := InputPromptBinding.new()
	binding._cinematic_action = action
	binding._refresh = func() -> void: InputGlyphText.set_button(button, marked(action, "Skip"))
	button.add_child(binding)
