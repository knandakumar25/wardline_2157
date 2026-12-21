class_name WildfireText
extends RefCounted
## Gameplay localization keys with English fallback, plus prompts derived from actual InputMap
## bindings.
##
## C# built texts from interpolated strings (FormattableString). GDScript has no equivalent, so a
## text is a format string with numbered placeholders ({0}, {1}, ...) plus an array of arguments;
## "{{" and "}}" produce literal braces. Format specifiers such as {0:N0} are not supported:
## format numbers before passing them.

## A schema-owned display name that is retranslated on locale change, optionally in upper case for
## English only. Arbitrary user data never receives this marker.
class DisplayArgument:
	var source: String
	var english_uppercase: bool

	## Creates the marker.
	func _init(p_source: String, p_english_uppercase: bool) -> void:
		source = p_source
		english_uppercase = p_english_uppercase

## A semantic text key looked up again on every refresh, instead of capturing its current value.
class KeyArgument:
	var key: String
	var fallback: String

	## Creates the marker.
	func _init(p_key: String, p_fallback: String) -> void:
		key = p_key
		fallback = p_fallback

## A nested formatted fragment so numbers stay literal during later locale changes.
class TemplateArgument:
	var key: String
	var format: String
	var args: Array

	## Creates the marker.
	func _init(p_key: String, p_format: String, p_args: Array) -> void:
		key = p_key
		format = p_format
		args = p_args

## One tracked display property: weak target, property, template key, canonical format and args.
class BindingRecord:
	var target: WeakRef
	var property: String
	var key: String
	var format: String
	var args: Array

	## Creates the record.
	func _init(p_target: Object, p_property: String, p_key: String, p_format: String, p_args: Array) -> void:
		target = weakref(p_target)
		property = p_property
		key = p_key
		format = p_format
		args = p_args

## "instance_id:property" -> [BindingRecord].
static var _bindings: Dictionary = {}


## Marks a schema-owned display name for retranslation.
static func display_value(source: String, english_uppercase: bool = false) -> DisplayArgument:
	return DisplayArgument.new(source, english_uppercase)


## Marks a known interface key for lookup whenever its parent binding is refreshed.
static func key_value(key: String, fallback: String) -> KeyArgument:
	return KeyArgument.new(key, fallback)


## Marks a nested display template; ordinary external arguments remain untranslated.
static func template_value(key: String, format: String, args: Array = []) -> TemplateArgument:
	return TemplateArgument.new(key, format, args)


## Restores the English tactical display style while preserving every other locale's authored
## letter case.
static func english_uppercase(text: String) -> String:
	return text.to_upper() if LocaleCatalog.resolve(TranslationServer.get_locale()).key == "english" else text


## Assigns and tracks a translated display property so locale changes can refresh it without
## rerunning gameplay. [param property] is a Godot property name ("text", "tooltip_text",
## "placeholder_text"); the old C# names ("Text", ...) are mapped. Returns the text set.
static func set_text(target: Object, property: String, key: String, format: String, args: Array = []) -> String:
	var native := {"Text": "text", "TooltipText": "tooltip_text", "PlaceholderText": "placeholder_text"}.get(property, property) as String
	var text := interpolate(key, format, args)
	target.set(native, text)
	_bindings["%d:%s" % [target.get_instance_id(), native]] = BindingRecord.new(target, native, key, format, args)
	return text


## Binds an initializer-created control; returns the control so it can be used inline.
static func bind(control: Control, property: String, key: String, format: String, args: Array = []) -> Control:
	set_text(control, property, key, format, args)
	return control


## Refreshes only explicitly bound controls and removes freed targets; never touches audio or
## external text.
static func refresh_bindings() -> void:
	var dead: Array = []
	for id in _bindings:
		var record: BindingRecord = _bindings[id]
		var target: Object = record.target.get_ref()
		if target == null or not is_instance_valid(target):
			dead.append(id)
		else:
			target.set(record.property, interpolate(record.key, record.format, record.args))
	for id in dead:
		_bindings.erase(id)


## Translates the static template of a display interpolation; values, including usernames, remain
## literal data. Markers ([DisplayArgument], [KeyArgument], [TemplateArgument]) are resolved
## against the current locale; the retained array is never modified.
static func interpolate(key: String, format: String, args: Array = []) -> String:
	var template := get_text(key, format)
	var localized: Array = []
	for value in args:
		if value is DisplayArgument:
			var name := _translate_display_name(value.source)
			localized.append(english_uppercase(name) if value.english_uppercase else name)
		elif value is KeyArgument:
			localized.append(get_text(value.key, value.fallback))
		elif value is TemplateArgument:
			localized.append(interpolate(value.key, value.format, value.args))
		else:
			localized.append(value)
	return _format(template, localized)


## Replaces {n} with the n-th argument and unescapes {{ and }}. A placeholder with no matching
## argument is left as written.
static func _format(template: String, args: Array) -> String:
	var result := ""
	var i := 0
	while i < template.length():
		var c := template[i]
		if c == "{" and i + 1 < template.length() and template[i + 1] == "{":
			result += "{"
			i += 2
		elif c == "}" and i + 1 < template.length() and template[i + 1] == "}":
			result += "}"
			i += 2
		elif c == "{":
			var close := template.find("}", i)
			var body := template.substr(i + 1, close - i - 1) if close > i else ""
			# {n} or {n:Dk}/{n:Fk} (.NET zero-padded integer / fixed decimals).
			var parts := body.split(":", true, 1)
			var digits := parts[0]
			if close > i and digits.is_valid_int() and int(digits) < args.size():
				result += _apply_spec(args[int(digits)], parts[1] if parts.size() > 1 else "")
				i = close + 1
			else:
				result += c
				i += 1
		else:
			result += c
			i += 1
	return result


## Applies a .NET-style format spec: "Dk" zero-pads an integer to k digits, "Fk" prints k decimals;
## anything else prints the value as is.
static func _apply_spec(value: Variant, spec: String) -> String:
	if spec.length() >= 2 and spec[0].to_upper() == "D" and spec.substr(1).is_valid_int():
		return ("%d" % int(value)).pad_zeros(int(spec.substr(1)))
	if spec.length() >= 2 and spec[0].to_upper() == "F" and spec.substr(1).is_valid_int():
		return ("%." + spec.substr(1) + "f") % float(value)
	return str(value)


## Translates schema-owned text first as a whole, then falls back to composite operative identity
## components.
static func _translate_display_name(source: String) -> String:
	var whole := TranslationServer.translate(source)
	if whole != source:
		return whole
	var translated: PackedStringArray = []
	for component in source.split(" // "):
		translated.append(TranslationServer.translate(component))
	return " // ".join(translated)


## Formats a translated sentence after lookup, inserting values literally rather than translating
## external data. [param values] maps field name to value; fields are written {name}.
static func format_named(key: String, fallback: String, values: Dictionary = {}) -> String:
	return LocalizedTemplate.fill(get_text(key, fallback), values)


## Returns the registered translation or the supplied English text when the key is not translated.
static func get_text(key: String, fallback: String) -> String:
	var translated := TranslationServer.translate(key)
	if translated == key or translated.strip_edges().is_empty():
		return TranslationServer.translate(fallback)
	return translated


## Returns the current keyboard or controller binding for a gameplay action.
static func binding(action: String, pad: bool) -> String:
	var text: String = InputPromptService.binding(action, pad)
	return text if not text.is_empty() else TranslationServer.translate("Unbound")
