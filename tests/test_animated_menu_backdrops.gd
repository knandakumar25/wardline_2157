extends GdUnitTestSuite

var probe = preload("res://tests/support/CsProbe.cs").new()


func test_both_menus_have_original_layered_2d_art_behind_ui() -> void:
	for name in ["main_menu", "character_selection"]:
		var menu = load("res://scenes/main_menu/%s.tscn" % name).instantiate()
		var backdrop = menu.get_node("AnimatedBackdrop")
		assert_bool(backdrop is Control).is_true()
		assert_int(backdrop.get_index()).is_equal(0)
		assert_int(backdrop.mouse_filter).is_equal(Control.MOUSE_FILTER_IGNORE)
		assert_int(backdrop.focus_mode).is_equal(Control.FOCUS_NONE)
		# Layers load by path in _ready (not from the scene) and await SpriteCook regeneration
		# (docs/ART_REGENERATION.md): each must be absent or a 1920x1080 texture.
		backdrop._ready()
		for suffix in ["base", "structure", "lights"]:
			var path := "%s%s_%s.png" % [probe.Read(backdrop, "LayerFolder"), probe.Invoke(backdrop, "LayerPrefix", []), suffix]
			var texture: Texture2D = {"base": backdrop.Foundation, "structure": backdrop.Architecture,
				"lights": backdrop.Illumination}[suffix]
			if ResourceLoader.exists(path):
				assert_vector(texture.get_size()).is_equal(Vector2(1920, 1080))
			else:
				assert_that(texture).is_null()
		assert_int(menu.find_children("*", "Node3D", true, false).size()).is_equal(0)
		menu.free()


func test_animation_advances_and_can_be_disabled() -> void:
	var runner = scene_runner("res://scenes/main_menu/character_selection.tscn")
	var backdrop = runner.scene().get_node("AnimatedBackdrop")
	var start: float = backdrop.Elapsed
	backdrop._process(0.5)
	assert_float(backdrop.Elapsed).is_greater(start)
	backdrop.MotionEnabled = false
	var frozen: float = backdrop.Elapsed
	backdrop._process(0.5)
	assert_float(backdrop.Elapsed).is_equal(frozen)
	assert_bool(backdrop.is_processing()).is_false()
