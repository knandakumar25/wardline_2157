class_name MissionSpeechQueue
extends Node
## Plays a mission's English speech cues one at a time on the Voice bus, with subtitles and score
## ducking. Each cue plays once unless forgotten. The mission (CodeLevel) must provide
## speech_suspended and show_speech_subtitle(text, seconds).

## Fixed base level of the speech player; per-line gain is added on top.
const BASE_VOLUME_DB := -2.0

## The owning mission.
var mission: Node
## Test hook: replaces the directory of every cue's audio file.
var audio_directory_override: String = ""
var _pending: Array[EnglishSpeechCatalog.Cue] = []
var _seen := {}
var _player: AudioStreamPlayer
var _current: EnglishSpeechCatalog.Cue
var _fallback_remaining := 0.0


## True while a line is playing or waiting.
func busy() -> bool:
	return _current != null or not _pending.is_empty()


## Id of the playing cue, or "".
func current_cue_id() -> String:
	return _current.id if _current != null else ""


## Number of waiting cues.
func pending_count() -> int:
	return _pending.size()


## Creates the player on the limited Voice bus; the queue keeps running while the tree is paused.
func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	_player = AudioStreamPlayer.new()
	_player.name = "EnglishSpeech"
	_player.bus = VoiceGain.bus()
	_player.volume_db = BASE_VOLUME_DB
	add_child(_player)
	_player.finished.connect(_on_finished)


## Queues a speech cue once; unknown ids, non-speech cues and repeats are ignored.
func enqueue(id: String) -> void:
	var cue := EnglishSpeechCatalog.get_cue(id)
	if cue == null or cue.classification != "speech" or _seen.has(id):
		return
	_seen[id] = true
	_pending.append(cue)


## Lets a cue be queued again.
func forget(id: String) -> void:
	_seen.erase(id)


## Starts the next cue when idle and keeps the subtitle on screen while one plays.
func _process(delta: float) -> void:
	if _player == null or not is_inside_tree():
		return
	_player.stream_paused = mission.speech_suspended
	if mission.speech_suspended:
		return
	if _current != null:
		if _player.stream == null:
			_fallback_remaining -= delta
			if _fallback_remaining <= 0.0:
				_current = null
		if _current != null:
			var remaining := _fallback_remaining if _player.stream == null else maxf(0.1, _player.stream.get_length() - _player.get_playback_position())
			mission.show_speech_subtitle(EnglishSpeechCatalog.subtitle(_current), remaining + 0.2)
			return
	if _pending.is_empty():
		return
	_current = _pending.pop_front()
	var path := _current.audio_path
	if not audio_directory_override.is_empty():
		path = audio_directory_override.rstrip("/") + "/" + path.get_file()
	_player.stream = load(path) if ResourceLoader.exists(path) else null
	# Recordings differ by up to 10 LU; the per-line gain evens them out (0 dB if unlisted).
	_player.volume_db = BASE_VOLUME_DB + VoiceGain.gain_db(path)
	_fallback_remaining = maxf(4.0, _current.text.length() / 14.0)
	mission.show_speech_subtitle(EnglishSpeechCatalog.subtitle(_current), _fallback_remaining if _player.stream == null else _player.stream.get_length() + 0.2)
	if _player.stream != null:
		_player.play()
		# The score sits 7 dB lower while a line is spoken; _on_finished lifts it again.
		var global_node := get_node_or_null("/root/Global")
		if global_node != null:
			global_node.call("set_score_duck", "voice", -7.0)


## Ends the current line; the duck stays while another line is about to start.
func _on_finished() -> void:
	_current = null
	if _pending.is_empty():
		var global_node := get_node_or_null("/root/Global")
		if global_node != null:
			global_node.call("clear_score_duck", "voice")


## Drops everything and stops playback; dropped cues may be queued again.
func cancel() -> void:
	for cue in _pending:
		_seen.erase(cue.id)
	_pending.clear()
	_current = null
	_fallback_remaining = 0.0
	if _player != null:
		_player.stop()


## Never leaves the voice duck behind when the queue leaves the tree mid-line.
func _exit_tree() -> void:
	var global_node := get_node_or_null("/root/Global")
	if global_node != null:
		global_node.call("clear_score_duck", "voice")
	cancel()
