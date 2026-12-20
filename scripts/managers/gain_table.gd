class_name GainTable
extends RefCounted
## A generated table of per-file playback gains: {"files": {"res://path": {"gain_db": g, ...}}}.
##
## Used for voice lines (VoiceGain) and mission music (MusicGain), whose tables are written by
## tools/assets/voice_gain.py and tools/assets/music_gain.py. Files are never re-encoded; players
## add the gain to their volume. A missing table or entry gives 0 dB, so playback never depends
## on the table.

## Upper bound on any gain magnitude; same value as MAX_GAIN_DB in the generators.
const MAX_GAIN_DB: float = 30.0

var _path: String
var _limit: float
## resource path -> gain in dB; null until the first lookup loads the file.
var _gains: Variant = null


## Creates a lazily loaded table for the res:// JSON file at [param path], clamping gains to
## +/- [param limit].
func _init(path: String = "", limit: float = MAX_GAIN_DB) -> void:
	_path = path
	_limit = limit


## Parses table JSON text into resource path -> gain in dB, clamped to +/- [param limit].
## Pure data work with no engine state, so tests can call it directly. Wrong shapes (root not an
## object, "files" or an entry not an object, non-numeric gain) give no gain for that entry.
## Invalid JSON gives an empty table (the C# version threw; [method _load] warns about it).
static func parse(json: String, limit: float = MAX_GAIN_DB) -> Dictionary:
	var result: Dictionary = {}
	# A JSON instance reports bad text as an error code; JSON.parse_string would print an engine error.
	var parser := JSON.new()
	var root: Variant = parser.data if parser.parse(json) == OK else null
	if not root is Dictionary or not root.get("files") is Dictionary:
		return result
	for res_path in root["files"]:
		var entry: Variant = root["files"][res_path]
		if entry is Dictionary and entry.get("gain_db") is float:
			# JSON.parse_string yields floats for every number, including whole ones.
			result[res_path] = clampf(entry["gain_db"], -limit, limit)
	return result


## Gain in dB for a resource path (already clamped to the table's limit); 0 when absent.
func gain_db(res_path: String) -> float:
	if _gains == null:
		_gains = _load()
	return _gains.get(res_path, 0.0)


## Whether the table has an entry for [param res_path].
func contains(res_path: String) -> bool:
	if _gains == null:
		_gains = _load()
	return _gains.has(res_path)


## Loads the table once through Godot's file system. A missing file gives an empty table; a file
## that parses to nothing is reported as a warning so a broken generator output is noticed.
func _load() -> Dictionary:
	if not FileAccess.file_exists(_path):
		return {}
	var text: String = FileAccess.get_file_as_string(_path)
	var table: Dictionary = parse(text, _limit)
	if table.is_empty() and JSON.new().parse(text) != OK:
		push_warning("GainTable: ignoring unreadable %s" % _path)
	return table
