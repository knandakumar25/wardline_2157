## GdUnit4 tests for the converted main-menu screens that can run without a scene: the side missions
## panel's session-less behaviour and the build of its overlay.
extends GdUnitTestSuite


## Without an active campaign slot the list is empty (the C# autoload may be absent in this run).
func test_side_missions_without_campaign_is_empty() -> void:
	var tree := Engine.get_main_loop() as SceneTree
	assert_array(SideMissionsPanel.load_entries(tree)).is_empty()


## The overlay shows the empty-state text and a Close button when there are no entries.
func test_side_missions_overlay_empty_state() -> void:
	var panel := auto_free(SideMissionsPanel.new()) as SideMissionsPanel
	add_child(panel)
	panel._show_panel([], "")
	var overlay := panel.get_node("SideMissionsPanel")
	assert_object(overlay).is_not_null()
	assert_object(overlay.find_child("Close", true, false)).is_not_null()
	panel._close()


## The placeholder background manager is a plain Node that does nothing.
func test_background_manager_is_inert() -> void:
	var bg := auto_free(MenuBackgroundManager.new()) as MenuBackgroundManager
	assert_bool(bg is Node).is_true()
