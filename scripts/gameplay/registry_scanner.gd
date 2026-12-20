class_name RegistryScanner
extends Node2D
## A ceiling scanner in Names Without Numbers. It repeats a 6 second cycle: warning (amber, 1.5 s),
## live beam (1.2 s, damages anyone under it) and safe (3.3 s). Turning in the "signal" ledger id
## switches it off for good. The mission must provide: gameplay_suspended, player, progress.has.

## The owning mission (NamesWithoutNumbersMission).
var mission: Node
## Phase offset in seconds so several scanners can be staggered.
var offset: float = 0.0
var _clock := 0.0
var _cooldown := 0.0
var _last_phase := -1
var _cue: AudioStreamPlayer2D


## Builds the cue player used for the warning and live sounds.
func _ready() -> void:
	_cue = AudioStreamPlayer2D.new()
	_cue.name = "ScannerCue"
	_cue.bus = "SFX"
	_cue.volume_db = -16.0
	_cue.max_distance = 900.0
	add_child(_cue)


## Advances the cycle, plays the cue on phase change and damages the player in the live beam.
func _physics_process(delta: float) -> void:
	if mission.gameplay_suspended or mission.progress.has("signal"):
		return
	_clock += delta
	_cooldown -= delta
	var phase := fmod(_clock + offset, 6.0)
	var state := 0 if phase < 1.5 else (1 if phase < 2.7 else 2)
	if state != _last_phase:
		_last_phase = state
		if state < 2 and is_inside_tree():
			var path := "res://assets/audio/names/scanner_" + ("warning" if state == 0 else "live") + ".ogg"
			if ResourceLoader.exists(path):
				_cue.stream = load(path)
				_cue.pitch_scale = 0.95 if state == 0 else 1.1
				_cue.play()
	var point: Vector2 = mission.player.global_position - global_position
	if phase >= 1.5 and phase < 2.7 and _cooldown <= 0.0 and absf(point.x) < 42.0 and point.y > -430.0 and point.y < 30.0:
		mission.player.take_damage(18.0, Vector2(-mission.player.facing_sign * 140.0, -80.0))
		_cooldown = 0.8
	queue_redraw()


## Draws the emitter and the amber warning, live beam or safe baseline.
func _draw() -> void:
	var phase := fmod(_clock + offset, 6.0)
	var safe: bool = mission.progress.has("signal") or phase >= 2.7
	var base := Color("85dacb") if safe else (Color("e6a650") if phase < 1.5 else Color.WHITE)
	draw_rect(Rect2(-60, -450, 120, 22), Color("141e28"))
	draw_rect(Rect2(-45, -446, 90, 14), base)
	draw_line(Vector2(-65, -428), Vector2(65, -428), base, 2.0)
	if safe:
		draw_line(Vector2(-70, 0), Vector2(70, 0), base, 3.0)
		draw_circle(Vector2(0, -428), 4.0, base)
	elif phase < 1.5:
		var warning := 0.35 + 0.25 * sin(_clock * 12.0)
		draw_rect(Rect2(-4, -428, 8, 428), Color(base, warning))
		for pip in 4:
			var y := -428.0 + fposmod(_clock * 180.0 + pip * 110.0, 428.0)
			draw_line(Vector2(-16, y), Vector2(16, y), Color(base, 0.7), 2.0)
		draw_line(Vector2(-70, 0), Vector2(70, 0), Color(base, warning), 3.0)
		draw_line(Vector2(-70, -10), Vector2(-70, 0), base, 2.0)
		draw_line(Vector2(70, -10), Vector2(70, 0), base, 2.0)
	else:
		draw_rect(Rect2(-24, -428, 48, 428), Color(0, 0.94, 1, 0.25))
		draw_rect(Rect2(-10, -428, 20, 428), Color(1, 1, 1, 0.9))
		draw_rect(Rect2(-3, -428, 6, 428), Color.WHITE)
		draw_line(Vector2(-28, -428), Vector2(-28, 0), Color(0, 0.94, 1, 0.6), 1.5)
		draw_line(Vector2(28, -428), Vector2(28, 0), Color(0, 0.94, 1, 0.6), 1.5)
		var floor_pulse := 0.7 + 0.3 * sin(_clock * 24.0)
		draw_line(Vector2(-80, 0), Vector2(80, 0), Color(1, 1, 1, floor_pulse), 4.0)
		draw_arc(Vector2.ZERO, 22.0, -PI, 0.0, 16, Color(0, 0.94, 1, 0.8), 2.0)
