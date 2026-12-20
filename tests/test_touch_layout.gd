## GdUnit4 port of TouchLayoutTests: the on-screen touch layouts press only registered actions, the
## joystick splits into the right strengths, and the show/hide rule follows the owner's 2026-11-17
## decision. Uses the GDScript layout classes (touch_layout.gd, touch_visibility.gd).
extends GdUnitTestSuite


## The three layouts.
func _layouts() -> Array:
	return [TouchLayout.platformer(), TouchLayout.isometric(), TouchLayout.world()]


## The action names of a layout's buttons.
func _button_actions(layout: TouchLayout) -> Array:
	return layout.buttons.map(func(b): return b.action)


## Every action a layout presses is registered in project.godot or the input defaults.
func test_every_touch_action_is_a_registered_input_action() -> void:
	var sources := FileAccess.get_file_as_string("res://project.godot") + FileAccess.get_file_as_string("res://scripts/input/input_action_defaults.gd")
	for layout: TouchLayout in _layouts():
		for action in layout.actions():
			assert_bool(sources.contains('"%s"' % action) or sources.contains("\n%s=" % action)).override_failure_message("%s: %s" % [layout.name, action]).is_true()


## Each layout has its main buttons and no duplicate actions.
func test_layouts_have_their_main_buttons() -> void:
	assert_array(_button_actions(TouchLayout.platformer())).contains(["jump", "attack", "karate", "dash", "escape", "squad_next"])
	assert_array(_button_actions(TouchLayout.isometric())).contains(["iso_primary_attack", "iso_special_ability", "iso_dash", "iso_interact", "iso_pause"])
	assert_array(_button_actions(TouchLayout.world())).contains(["world_attack", "world_dodge", "world_defend", "world_interact", "world_run", "world_bike", "world_map", "world_swap"])
	for layout: TouchLayout in _layouts():
		var seen := {}
		for action in layout.actions():
			assert_bool(seen.has(action)).override_failure_message("%s repeats %s" % [layout.name, action]).is_false()
			seen[action] = true


## The platformer stick never presses up, so a drifting thumb cannot jump.
func test_platformer_stick_only_moves_sideways() -> void:
	var s := TouchLayout.platformer().stick_strengths(Vector2(-0.6, -0.8))
	assert_array(s.keys()).contains_exactly_in_any_order(["left", "right"])
	assert_float(s["left"]).is_equal_approx(0.6, 0.0001)
	assert_float(s["right"]).is_equal(0.0)


## A diagonal mixes two directions; Godot's Y axis grows downward.
func test_diagonal_stick_mixes_two_directions() -> void:
	var s := TouchLayout.world().stick_strengths(Vector2(0.6, -0.8))
	assert_float(s["world_right"]).is_equal_approx(0.6, 0.0001)
	assert_float(s["world_up"]).is_equal_approx(0.8, 0.0001)
	assert_float(s["world_left"]).is_equal(0.0)
	assert_float(s["world_down"]).is_equal(0.0)


## Inside the dead zone, and on release, every direction is zero.
func test_dead_zone_and_release_clear_every_direction() -> void:
	for stick in [Vector2(0.05, 0.05), Vector2.ZERO]:
		for value in TouchLayout.isometric().stick_strengths(stick).values():
			assert_float(value).is_equal(0.0)


## Mobile starts shown, desktop hidden; a touch shows; a key, pad or mouse press hides.
func test_visibility_follows_the_last_deliberate_input() -> void:
	var K := TouchVisibility.InputKind
	assert_bool(TouchVisibility.initial(true)).is_true()
	assert_bool(TouchVisibility.initial(false)).is_false()
	assert_bool(TouchVisibility.next(false, K.TOUCH)).is_true()
	assert_bool(TouchVisibility.next(true, K.KEY_OR_PAD_OR_MOUSE)).is_false()
	assert_bool(TouchVisibility.next(true, K.NONE)).is_true()
	assert_bool(TouchVisibility.next(false, K.NONE)).is_false()
	var touch := InputEventScreenTouch.new()
	touch.pressed = true
	assert_int(TouchVisibility.classify(touch)).is_equal(K.TOUCH)


## A world touch layer creates its buttons, suppresses and releases held actions.
func test_touch_controls_build_and_suppress() -> void:
	var controls: TouchControls = auto_free(TouchControls.create(TouchLayout.world()))
	add_child(controls)
	await get_tree().process_frame
	assert_bool(controls.is_shown()).override_failure_message("hidden on desktop until a touch").is_false()
	assert_object(controls.button_for("world_attack")).is_not_null()
	controls.set_wanted(true)
	assert_bool(controls.is_shown()).is_true()
	controls.set_suppressed(true)
	assert_bool(controls.is_shown()).is_false()
	controls.set_suppressed(false)
	controls.set_button_visible("world_swap", false)
	assert_bool(controls.button_for("world_swap").visible).is_false()
