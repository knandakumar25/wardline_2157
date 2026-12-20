class_name WildfireArtillery
extends Node2D
## Authored shelling lanes only. Impact coordinates lock at warning time, with 2.4 seconds to escape
## a 100 px radius. Shelters, checkpoints, recruits and lessons lie outside these rectangles.
## Recovery cancels rather than fast-forwards.

## Player and recovery state provided by the orchestrator (a ConcreteWildfireMission).
var mission: Node
## World rectangles whose horizontal spans permit shelling; their bottom is the impact surface.
var lanes: Array[Rect2] = []
## True after core destruction; checkpoint recovery cannot reset it.
var stopped: bool = false
## Remaining warning time; zero when no impact is pending.
var warning_remaining: float = 0.0
## Immutable target for the current warning.
var locked_target: Vector2 = Vector2.ZERO
var _cooldown := 3.0
var _flash := 0.0


## Arms one lane-local shell, resolves damage once, and leaves clear space between attacks.
func _physics_process(delta: float) -> void:
	if stopped or mission.gameplay_suspended:
		return
	_flash = maxf(0.0, _flash - delta)
	if warning_remaining > 0.0:
		warning_remaining -= delta
		if warning_remaining <= 0.0:
			_flash = 0.3
			var offset: Vector2 = mission.player.global_position - (locked_target + Vector2(0, -46))
			if absf(offset.x) < 125.0 and absf(offset.y) < 150.0:
				mission.player.take_damage(32.0)
			_cooldown = 3.5
	else:
		_cooldown -= delta
		if _cooldown <= 0.0:
			try_warn(mission.player.global_position)
	queue_redraw()


## Rejects safe areas; targets never track the player after this call succeeds.
func try_warn(position_in_world: Vector2) -> bool:
	if stopped or warning_remaining > 0.0 or mission.gameplay_suspended:
		return false
	for lane in lanes:
		if not lane.has_point(position_in_world):
			continue
		locked_target = Vector2(clampf(position_in_world.x, lane.position.x + 120.0, lane.end.x - 120.0), lane.end.y)
		warning_remaining = 2.4
		return true
	return false


## Cancels all delayed damage and gives a fresh warning interval after recovery.
func cancel_pending() -> void:
	warning_remaining = 0.0
	_flash = 0.0
	_cooldown = 3.0
	queue_redraw()


## Core destruction permanently ends the battery's local shelling.
func stop_forever() -> void:
	stopped = true
	cancel_pending()


## Orange chevrons and a ground ring distinguish unparryable shelling from cyan gunfire.
func _draw() -> void:
	if warning_remaining <= 0.0 and _flash <= 0.0:
		return
	var p := to_local(locked_target)
	var orange := Color("#ff984f")
	draw_rect(Rect2(p + Vector2(-100, -8), Vector2(200, 8)), orange)
	draw_arc(p + Vector2(0, -15), 100.0, PI, TAU, 40, orange, 4.0, true)
	for i in range(-1, 2):
		draw_polyline(PackedVector2Array([p + Vector2(i * 48 - 12, -100), p + Vector2(i * 48, -78), p + Vector2(i * 48 + 12, -100)]), orange, 4.0, true)
	if _flash > 0.0:
		draw_circle(p + Vector2(0, -40), 110.0, Color(1, 0.45, 0.12, _flash * 2.0))
