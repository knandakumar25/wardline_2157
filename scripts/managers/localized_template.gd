class_name LocalizedTemplate
extends RefCounted
## Single-pass named interpolation. User data is inserted literally and can never expand another
## placeholder.

static var _field: RegEx = null


## Substitutes known named fields ({name}); unknown fields stay visible so the structural
## validator can report them. Values are converted with [method String.num] style formatting
## through str(), which is culture-invariant.
static func fill(template: String, values: Dictionary) -> String:
	if _field == null:
		_field = RegEx.new()
		_field.compile("\\{(?<name>[A-Za-z_][A-Za-z_0-9]*)\\}")
	var result := ""
	var cursor := 0
	# Walk the matches left to right and copy the text between them unchanged, so inserted values
	# are never scanned again.
	for found in _field.search_all(template):
		result += template.substr(cursor, found.get_start() - cursor)
		var key: String = found.get_string("name")
		result += str(values[key]) if values.has(key) else found.get_string()
		cursor = found.get_end()
	return result + template.substr(cursor)
