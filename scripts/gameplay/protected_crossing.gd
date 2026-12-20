class_name ProtectedCrossing
extends RefCounted
## Records a left-to-right traversal of a whole authored footprint while protection stays active.
## Samples outside the footprint arm a new attempt; expiry, retreat, vertical bypass and teleports
## abandon it.

var _left: float
var _right: float
var _top: float
var _bottom: float
var _maximum_step: float
var _initialized := false
var _traversing := false
var _previous_x := 0.0
var _previous_y := 0.0


## Defines body-centre entry/exit bounds, valid height and the largest legitimate per-tick motion.
func _init(left: float, right: float, top: float, bottom: float, maximum_step: float) -> void:
	_left = left
	_right = right
	_top = top
	_bottom = bottom
	_maximum_step = maximum_step


## Forgets an abandoned traversal without awarding action evidence.
func reset() -> void:
	_initialized = false
	_traversing = false


## True only on the sample that finishes a protected crossing; stationary ability use never counts.
func sample(x: float, y: float, protected_now: bool) -> bool:
	if not _initialized:
		_previous_x = x
		_previous_y = y
		_initialized = true
		return false
	var valid := protected_now and y >= _top and y <= _bottom \
		and _previous_y >= _top and _previous_y <= _bottom and absf(x - _previous_x) <= _maximum_step
	if not valid or x < _previous_x:
		_traversing = false
	if valid and _previous_x <= _left and x > _left:
		_traversing = true
	var completed := valid and _traversing and x >= _right
	if completed:
		_traversing = false
	_previous_x = x
	_previous_y = y
	return completed
