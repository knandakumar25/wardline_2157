class_name EnglishSpeechCatalog
extends RefCounted
## The English speech cue catalogue: id, spoken text, subtitle key, audio resource and
## classification, read once from `assets/audio/english/cues.json`. Subtitle keys come from
## `subtitle_bindings.json`, which overrides the older inventory's inferred keys.

## One catalogued line.
class Cue extends RefCounted:
	## Stable cue id.
	var id: String = ""
	## The spoken text.
	var text: String = ""
	## Translation key of the subtitle, or empty to show [member text].
	var subtitle_key: String = ""
	## `res://` path of the recording.
	var audio_path: String = ""
	## "speech" or another class (only speech is queued).
	var classification: String = ""

	## Builds a cue from its parts.
	func _init(p_id: String, p_text: String, p_key: String, p_path: String, p_class: String) -> void:
		id = p_id
		text = p_text
		subtitle_key = p_key
		audio_path = p_path
		classification = p_class


static var _cues: Dictionary = {}
static var _loaded := false


## Loads the catalogue on first use; a missing file leaves it empty.
static func _ensure_loaded() -> void:
	if _loaded:
		return
	_loaded = true
	const PATH := "res://assets/audio/english/cues.json"
	if not FileAccess.file_exists(PATH):
		return
	const BINDINGS_PATH := "res://assets/translations/subtitle_bindings.json"
	var bindings: Dictionary = {}
	if FileAccess.file_exists(BINDINGS_PATH):
		var parsed: Variant = JSON.parse_string(FileAccess.get_file_as_string(BINDINGS_PATH))
		if parsed is Dictionary:
			bindings = parsed
	var rows: Variant = JSON.parse_string(FileAccess.get_file_as_string(PATH))
	if not (rows is Array):
		return
	for row in rows:
		var id: String = row["id"]
		var key: String = bindings.get(id, row.get("subtitle_key", "") if row.get("subtitle_key") != null else "")
		_cues[id] = Cue.new(id, row["display_text"], key, SpeechPaths.cue_resource(row["audio_path"]), row["classification"])


## The cue with this id, or null.
static func get_cue(id: String) -> Cue:
	_ensure_loaded()
	return _cues.get(id, null)


## The speech cue whose text or subtitle equals [param text], or null.
static func find(text: String) -> Cue:
	_ensure_loaded()
	for cue: Cue in _cues.values():
		if cue.classification == "speech" and (text == cue.text or text == subtitle(cue)):
			return cue
	return null


## The subtitle to show: the translated key when there is one, otherwise the spoken text.
static func subtitle(cue: Cue) -> String:
	return cue.text if cue.subtitle_key.is_empty() else WildfireText.get_text(cue.subtitle_key, cue.text)
