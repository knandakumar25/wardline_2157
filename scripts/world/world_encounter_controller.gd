class_name WorldEncounterController
extends Node2D
## Owns the drones of the current quest encounter: spawning under the shared hostile budget, the
## player's melee arc, kill counting and the local alert level. Only quest objectives start
## encounters, so safe pockets and streets stay free of roaming spawns. Port of WorldEncounterController.cs.

## Raised once when the current wave's kill target is met, with the wave key.
signal wave_cleared(key: String)

## A wave ends this far from its centre, which resets it for the next approach.
const LEASH_METRES := 70.0
# Reach must exceed the distance at which drones hold position (WorldHostile.ATTACK_RANGE - 0.4),
# or a drone could hit the player from a spot the player cannot hit back.
const _ATTACK_REACH_METRES := 3.4
const _ATTACK_HALF_ARC_RADIANS := PI / 4.0

## The objective this wave belongs to, or "" when none is running.
var wave_key: String = ""

var _live: Array[WorldHostile] = []
var _center := WorldPoint.new()
var _required: int = 0
var _kills: int = 0


## Number of living drones.
func live_count() -> int:
	return _live.size()


## Drones destroyed in the current wave.
func kills() -> int:
	return _kills


## The current local alert, taken from what the live drones are doing.
func alert() -> WorldAlert.State:
	if _live.is_empty():
		return WorldAlert.State.NONE
	for h in _live:
		if h.state == WorldHostile.Awareness.ENGAGED:
			return WorldAlert.State.PURSUIT
	for h in _live:
		if h.state == WorldHostile.Awareness.INVESTIGATING:
			return WorldAlert.State.SEARCH
	return WorldAlert.State.SUSPICION


## Starts a wave around a point. Calling again for the running wave does nothing.
func start_wave(key: String, center: WorldPoint, required: int) -> void:
	if wave_key == key:
		return
	clear()
	wave_key = key
	_center = center
	_required = required
	_kills = 0
	for i in required:
		var angle := TAU * i / required
		try_spawn(center.x + cos(angle) * 8.0, center.y + sin(angle) * 8.0)


## Adds one drone only if the shared budget still allows it. Returns false when refused.
func try_spawn(x: float, y: float) -> bool:
	if not WorldPerformanceBudget.is_within_budget(0, _live.size() + 1, 0):
		return false
	var hostile := WorldHostile.new()
	hostile.spawn(x, y)
	add_child(hostile)
	_live.append(hostile)
	return true


## Advances every drone, and ends the wave if the player has left its area.
func tick(delta: float, player: WorldPoint, origin: Vector3i, strike: Callable) -> void:
	if not wave_key.is_empty() and _center.distance(player) > LEASH_METRES:
		clear()
		return
	# A strike can defeat the player, which clears this list, so loop over a copy and stop if that happens.
	for hostile: WorldHostile in _live.duplicate():
		if not _live.has(hostile):
			break
		hostile.tick(delta, player, origin, strike)


## Resolves a melee swing; returns how many drones were hit. The arc is checked in metres, undoing
## the camera squash. Facing index F points along (-sin a, cos a) with a = F * 45 degrees.
func resolve_attack(player: WorldPoint, facing: int, damage: float) -> int:
	var angle := facing * PI / 4.0
	var aim_x := -sin(angle)
	var aim_y := cos(angle)
	var hits := 0
	for hostile: WorldHostile in _live.duplicate():
		var dx := hostile.x_metres - player.x
		var dy := hostile.y_metres - player.y
		var distance := sqrt(dx * dx + dy * dy)
		if distance > _ATTACK_REACH_METRES:
			continue
		# Within a metre the direction flips with tiny movements, so a drone that close is always in the arc.
		if distance > 1.0:
			var dot := clampf((dx * aim_x + dy * aim_y) / distance, -1.0, 1.0)
			if acos(dot) > _ATTACK_HALF_ARC_RADIANS:
				continue
		hits += 1
		if hostile.hit(damage):
			_remove(hostile)
	return hits


## Removes all drones and forgets the wave, as on defeat, escape or a scene move.
func clear() -> void:
	for hostile in _live:
		remove_child(hostile)
		hostile.queue_free()
	_live.clear()
	wave_key = ""
	_kills = 0
	_required = 0


## Removes one destroyed drone and reports the wave when its target is met.
func _remove(hostile: WorldHostile) -> void:
	_live.erase(hostile)
	remove_child(hostile)
	hostile.queue_free()
	_kills += 1
	if not wave_key.is_empty() and _kills >= _required:
		var key := wave_key
		clear()
		wave_cleared.emit(key)
