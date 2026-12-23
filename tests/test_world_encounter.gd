## GdUnit4 tests for the GDScript open-world encounter code (world_hostile.gd,
## world_encounter_controller.gd, world_conversation_panel.gd, operative_visuals.gd). New tests:
## there were no C# unit tests for these classes. They run the rules without a scene tree.
extends GdUnitTestSuite


## A controller with no running scene; drones are children of it and freed with it.
func _controller() -> WorldEncounterController:
	return auto_free(WorldEncounterController.new())


## Waves spawn one drone per kill needed, and a second start of the same wave does nothing.
func test_wave_spawns_required_drones_once() -> void:
	var c := _controller()
	c.start_wave("obj_a", WorldPoint.new(1000, 1000), 3)
	assert_int(c.live_count()).is_equal(3)
	assert_str(c.wave_key).is_equal("obj_a")
	c.start_wave("obj_a", WorldPoint.new(1000, 1000), 5)
	assert_int(c.live_count()).is_equal(3)
	assert_int(c.alert()).is_equal(WorldAlert.State.SUSPICION)
	c.clear()
	assert_int(c.alert()).is_equal(WorldAlert.State.NONE)


## The shared hostile budget caps spawns at eight.
func test_spawn_respects_the_hostile_budget() -> void:
	var c := _controller()
	for i in 8:
		assert_bool(c.try_spawn(0, i)).is_true()
	assert_bool(c.try_spawn(0, 99)).is_false()
	assert_int(c.live_count()).is_equal(8)
	c.clear()


## A swing hits drones inside the arc and reach, misses those behind or too far, and finishing the
## wave reports it once.
func test_melee_arc_reach_and_wave_clear() -> void:
	var c := _controller()
	var cleared: Array[String] = []
	c.wave_cleared.connect(func(key: String): cleared.append(key))
	var player := WorldPoint.new(100, 100)
	# Facing 0 points along +y (0, 1).
	c.try_spawn(100.0, 102.5)
	c.try_spawn(100.5, 102.0)
	c.try_spawn(100.0, 97.0)
	c.try_spawn(100.0, 110.0)
	c.wave_key = "w"
	c._required = 2
	assert_int(c.resolve_attack(player, 0, 30.0)).override_failure_message("two drones in front, one behind, one too far").is_equal(2)
	assert_int(c.live_count()).is_equal(4)
	assert_int(cleared.size()).is_equal(0)
	assert_int(c.resolve_attack(player, 0, 30.0)).is_equal(2)
	assert_int(cleared.size()).is_equal(1)
	assert_str(cleared[0]).is_equal("w")
	assert_int(c.live_count()).override_failure_message("a cleared wave removes every drone").is_equal(0)
	c.clear()


## Leaving the wave's leash clears it.
func test_wave_ends_when_the_player_leaves() -> void:
	var c := _controller()
	c.start_wave("w", WorldPoint.new(0, 0), 2)
	c.tick(0.1, WorldPoint.new(500, 0), Vector3i.ZERO, func(_d): pass)
	assert_int(c.live_count()).is_equal(0)
	assert_str(c.wave_key).is_empty()


## A drone winds up before striking, a step away dodges it, and a hit lands once per recovery.
func test_hostile_windup_dodge_and_strike() -> void:
	var h: WorldHostile = auto_free(WorldHostile.new())
	h.spawn(0.0, 0.0)
	var damage: Array[float] = []
	var strike := func(d: float): damage.append(d)
	var player := WorldPoint.new(2.0, 0.0)
	h.tick(0.1, player, Vector3i.ZERO, strike)
	assert_int(h.state).is_equal(WorldHostile.Awareness.ENGAGED)
	assert_int(damage.size()).override_failure_message("no instant hit").is_equal(0)
	h.tick(0.8, player, Vector3i.ZERO, strike)
	assert_int(damage.size()).is_equal(1)
	assert_float(damage[0]).is_equal(12.0)
	h.tick(0.1, player, Vector3i.ZERO, strike)
	assert_int(damage.size()).override_failure_message("recovering").is_equal(1)
	# Dodge: leave range during the next windup.
	var d: WorldHostile = auto_free(WorldHostile.new())
	d.spawn(0.0, 0.0)
	var dodged: Array[float] = []
	d.tick(0.1, player, Vector3i.ZERO, func(v): dodged.append(v))
	d.tick(0.3, WorldPoint.new(20.0, 0.0), Vector3i.ZERO, func(v): dodged.append(v))
	d.tick(0.5, WorldPoint.new(20.0, 0.0), Vector3i.ZERO, func(v): dodged.append(v))
	assert_int(dodged.size()).is_equal(0)


## Awareness grows with distance bands and health runs out.
func test_hostile_awareness_and_death() -> void:
	var h: WorldHostile = auto_free(WorldHostile.new())
	h.spawn(0.0, 0.0)
	h.tick(0.1, WorldPoint.new(40.0, 0.0), Vector3i.ZERO, func(_v): pass)
	assert_int(h.state).is_equal(WorldHostile.Awareness.UNAWARE)
	h.tick(0.1, WorldPoint.new(20.0, 0.0), Vector3i.ZERO, func(_v): pass)
	assert_int(h.state).is_equal(WorldHostile.Awareness.INVESTIGATING)
	assert_bool(h.hit(30.0)).is_false()
	assert_int(h.state).is_equal(WorldHostile.Awareness.ENGAGED)
	assert_bool(h.hit(40.0)).is_true()
	assert_bool(h.hit(5.0)).override_failure_message("a dead drone cannot die twice").is_false()
	assert_int(h.robot_direction(0.0, 1.0)).is_equal(8)
	assert_int(h.robot_direction(1.0, 0.0)).is_equal(6)


## Missing art gives the invisible placeholder with every animation.
func test_operative_visuals_placeholder() -> void:
	var frames := OperativeVisuals.load_frames_at("res://nope.tres")
	for animation_name in OperativeVisuals.ANIMATION_NAMES:
		assert_bool(frames.has_animation(animation_name)).is_true()
	assert_bool(frames.get_animation_loop("hit")).is_false()
	assert_bool(frames.get_animation_loop("idle")).is_true()
	assert_str(OperativeVisuals.resource_path("Aura Phoenicia")).ends_with("phoenicia.tres")


## A conversation steps through lines, offers choices, and reports the chosen id once; leaving reports a cancel.
func test_conversation_lines_choices_and_cancel() -> void:
	var panel: WorldConversationPanel = auto_free(WorldConversationPanel.new())
	add_child(panel)
	var picked: Array = []
	var cancelled := [0]
	var choice := QuestModels.QuestBranchChoice.new("c1", "Title", "Desc", "Result", "")
	panel.open("Speaker", ["one", "two"], [choice], func(id): picked.append(id), func(): cancelled[0] += 1)
	assert_bool(panel.is_open()).is_true()
	panel._actions.get_node("ConversationContinue").pressed.emit()
	await get_tree().process_frame
	panel._actions.get_node("ConversationContinue").pressed.emit()
	await get_tree().process_frame
	panel._actions.get_node("Choice_c1").pressed.emit()
	assert_array(picked).is_equal(["c1"])
	assert_bool(panel.is_open()).is_false()
	panel.open("Speaker", ["only"], [], func(id): picked.append(id), func(): cancelled[0] += 1)
	panel.cancel()
	assert_int(cancelled[0]).is_equal(1)
	panel.cancel()
	assert_int(cancelled[0]).override_failure_message("cancel fires once").is_equal(1)
