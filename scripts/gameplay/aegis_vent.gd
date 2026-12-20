class_name AegisVent
extends Node2D
## Alternating floor heat with a harmless practice variant. Bulwark lessons observe the real
## protection window.

## The owning mission (supplies the player, suspension state and progress ledger).
var mission: Node
## Hot footprint; 140 pixels leaves ample margin within Surya's 1.4 seconds at 300 px/s.
var width: float = 140.0
## Practice vents flash without dealing damage.
var practice: bool = false
## Thermal-section vents go permanently cold with the coolant intake.
var thermal: bool = false
## Per-vent offset makes adjacent heat pulses alternate.
var offset: float = 0.0
var _clock := 0.0
var _hurt := 0.0


## True while the vent is permanently off (crossing open, or thermal vent with the intake done).
func is_offline() -> bool:
	return mission.progress.has("crossing:open") or (thermal and mission.progress.has("coolant:intake"))


## Current visible heat state.
func is_hot() -> bool:
	return not is_offline() and fposmod(_clock + offset, 4.0) < 2.0


## Applies only environmental heat; never during arrival, recovery, pause or results.
func _physics_process(delta: float) -> void:
	if mission.gameplay_suspended:
		return
	_clock += delta
	_hurt -= delta
	var local: Vector2 = mission.player.global_position - global_position
	if not practice and is_hot() and _hurt <= 0.0 and absf(local.x) < width / 2.0 + 18.0 and local.y > -170.0 and local.y < 20.0:
		mission.player.take_damage(30.0)
		_hurt = 0.45
	queue_redraw()


## Cool strips stay visible after shutdown; hot columns show a safe wait window.
func _draw() -> void:
	draw_rect(Rect2(-width / 2.0, -8, width, 8), Color("#77efff") if is_offline() else Color("#ffbc69"))
	if is_hot():
		for i in 5:
			draw_rect(Rect2(-width / 2.0 + i * width / 5.0, -140, width / 8.0, 132), Color(1, 0.4, 0.1, 0.2 if practice else 0.5))
