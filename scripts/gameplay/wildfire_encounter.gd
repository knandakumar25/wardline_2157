class_name WildfireEncounter
extends Node2D
## One finite authored group. Crossing its local activation rectangle starts it once; a completed
## group stays dead. Recovery rebuilds only incomplete groups, and the mission ledger prevents
## duplicate kill rewards.
##
## The combat host (mission) must provide: gameplay_suspended, combat_player,
## encounter_retirement_distance, has_combat_event(id), try_complete_combat_event(id),
## can_activate_encounter(count), reward_member(id), launch_round(origin, heading, gunner).

## Stable encounter identifier, independent of generated node names.
var id: String = ""
## World-space activation rectangle, including the route's available jump height.
var activation: Rect2 = Rect2()
## Authored members: an Array of {"position": Vector2, "gunner": bool}. A gunner is a grounded
## burst gunner, otherwise a hovering sentry.
var members: Array = []
## The combat host.
var mission: Node
## Reinforcements are started by the battery rather than by proximity.
var manual_activation: bool = false
## Aim warning for this group's gunners.
var gunner_warning_duration: float = 1.1
## Lull after a gunner's three-shot burst.
var gunner_recovery_duration: float = 2.1
## Locked-beam warning for this group's sentries.
var sentry_warning_duration: float = 0.8
## True while at least one member of this attempt is alive.
var active: bool = false
## Optional prerequisite Callable returning bool, for sequential reinforcements.
var acceptance: Callable = Callable()
var _dead := {}
var _generation := 0


## True once the group is complete; completed groups never respawn in this scene instance.
func completed() -> bool:
	return mission.has_combat_event("encounter:" + id)


## Live slots count toward the host's simultaneous-enemy budget.
func living_members() -> int:
	return members.size() - _dead.size() if active else 0


## Defenders still required in the current attempt, or the full group if not yet activated.
func remaining_members() -> int:
	return 0 if completed() else members.size() - _dead.size()


## Activates only on the local route, after arrival and outside recovery.
func _physics_process(_delta: float) -> void:
	if mission.gameplay_suspended:
		return
	retire_if_remote()
	if not manual_activation and not active and not completed() and activation.has_point(mission.combat_player.global_position):
		activate()


## Releases remote actors without completion or rewards, using the recovery safeguards. Explicit
## sequential defence waves belong to the whole arena (only recovery may abandon them), so they
## never retire by proximity.
func retire_if_remote() -> void:
	if not manual_activation and not mission.gameplay_suspended and active and mission.encounter_retirement_distance > 0.0 \
			and absf(mission.combat_player.global_position.x - activation.get_center().x) > mission.encounter_retirement_distance:
		reset_incomplete()


## Creates the finite group. Repeated triggers cannot add extra members.
func activate() -> void:
	if active or completed() or mission.gameplay_suspended:
		return
	if acceptance.is_valid() and acceptance.call() == false:
		return
	if not mission.can_activate_encounter(members.size()):
		return
	active = true
	_generation += 1
	var generation := _generation
	for i in members.size():
		var spec: Dictionary = members[i]
		if spec["gunner"]:
			var gunner := WildfireGunner.new()
			gunner.name = "Gunner%d" % i
			gunner.position = spec["position"]
			gunner.target = mission.combat_player
			gunner.mission = mission
			gunner.warning_duration = gunner_warning_duration
			gunner.recovery_duration = gunner_recovery_duration
			gunner.defeated.connect(_member_defeated.bind(i, generation))
			add_child(gunner)
		else:
			var sentry := PalaceSentry.new()
			sentry.name = "Sentry%d" % i
			sentry.position = spec["position"]
			sentry.target = mission.combat_player
			sentry.max_health = 70.0
			sentry.warning_duration = sentry_warning_duration
			sentry.defeated.connect(_member_defeated.bind(i, generation))
			add_child(sentry)


## Accepts each member once and rejects callbacks from an abandoned recovery attempt.
func _member_defeated(index: int, generation: int) -> void:
	if generation != _generation or not active or _dead.has(index):
		return
	_dead[index] = true
	GameAchievements.enemy_defeated()
	mission.reward_member("%s:%d" % [id, index])
	if _dead.size() != members.size():
		return
	if mission.try_complete_combat_event("encounter:" + id):
		active = false
	else:
		reset_incomplete() # A rejected event abandons these dead slots; the next activation starts cleanly.


## Disables abandoned actors immediately; deferred deletion keeps physics callbacks safe.
func reset_incomplete() -> void:
	if completed():
		return
	_generation += 1
	active = false
	_dead.clear()
	for child in get_children():
		child.process_mode = Node.PROCESS_MODE_DISABLED
		if child is CollisionObject2D:
			child.set_deferred("collision_layer", 0)
		child.queue_free()
