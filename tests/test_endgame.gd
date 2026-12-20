## GdUnit4 port of WorldExpansionPhase4Tests: the endgame catalogs, mastery ranks, accessibility
## scaling, the performance budget and the post-Mission-12 district era.
extends GdUnitTestSuite

const AEC := preload("res://scripts/world/endgame_content_catalog.gd")


## Sixteen reconstruction tasks, one per region, each well formed.
func test_catalog_contains_all_sixteen_regional_reconstruction_tasks() -> void:
	assert_int(AEC.reconstruction_tasks().size()).is_equal(16)
	var covered := {}
	for task: AEC.ReconstructionTaskDefinition in AEC.reconstruction_tasks():
		assert_bool(task.id.begins_with("recon_")).is_true()
		assert_str(task.name).is_not_empty()
		assert_str(task.description).is_not_empty()
		assert_str(task.lead_faction).is_not_empty()
		assert_int(task.sparks_reward).is_greater(0)
		assert_int(task.credits_reward).is_greater(0)
		assert_bool(task.unlocked_amenity.begins_with("service_")).is_true()
		covered[task.region_id] = true
	for r in 16:
		assert_bool(covered.has(r)).override_failure_message("Region %d is missing a reconstruction task." % r).is_true()


## Eight remnant incidents with valid operatives and threat levels.
func test_catalog_contains_eight_corpo_remnant_incidents() -> void:
	assert_int(AEC.remnant_incidents().size()).is_equal(8)
	var valid := ["Cyber Shogun", "Surya Prime", "Oceanus", "Mirage Blade", "Apex Titan", "Aura Phoenicia"]
	for incident: AEC.RemnantIncidentDefinition in AEC.remnant_incidents():
		assert_bool(incident.id.begins_with("remnant_")).is_true()
		assert_str(incident.name).is_not_empty()
		assert_int(incident.threat_level).is_between(1, 5)
		assert_int(incident.sparks_reward).is_greater(0)
		assert_int(incident.credits_reward).is_greater(0)
		assert_bool(valid.has(incident.recommended_operative)).is_true()


## Six archive simulations, one per operative.
func test_catalog_contains_six_archive_simulations_covering_all_operatives() -> void:
	assert_int(AEC.archive_simulations().size()).is_equal(6)
	var covered := {}
	for sim: AEC.ArchiveSimulationDefinition in AEC.archive_simulations():
		assert_bool(sim.id.begins_with("sim_")).is_true()
		assert_str(sim.name).is_not_empty()
		assert_str(sim.description).is_not_empty()
		assert_str(sim.mutator_rule).is_not_empty()
		assert_int(sim.credits_reward).is_greater_equal(500)
		covered[sim.operative_id] = true
	for name in ["Cyber Shogun", "Surya Prime", "Oceanus", "Mirage Blade", "Apex Titan", "Aura Phoenicia"]:
		assert_bool(covered.has(name)).is_true()


## Five modifiers, each raising the score.
func test_catalog_contains_five_operation_challenge_modifiers() -> void:
	assert_int(AEC.modifiers().size()).is_equal(5)
	var ids := {}
	for m: AEC.OperationModifierDefinition in AEC.modifiers():
		ids[m.id] = m
		assert_float(m.score_multiplier).is_greater(1.0)
		assert_str(m.description).is_not_empty()
	for id in ["op_mod_ironman", "op_mod_overclocked", "op_mod_glass_vanguard", "op_mod_emp_atmosphere", "op_mod_axiom_protocol"]:
		assert_bool(ids.has(id)).is_true()
	assert_float(ids["op_mod_axiom_protocol"].score_multiplier).is_equal(2.0)


## Bronze, silver, gold and platinum ranks, credits, cosmetics and score growth.
func test_operation_mastery_evaluates_ranks_and_multipliers() -> void:
	var op := "side_op_harbor_slipway"
	var bronze := AEC.evaluate_mastery(op, 300.0, 120.0, [], true)
	assert_int(bronze.rank).is_equal(AEC.OperationMasteryRank.BRONZE)
	assert_int(bronze.credits_awarded).is_equal(300)
	assert_str(bronze.unlocked_cosmetic).is_empty()
	var silver := AEC.evaluate_mastery(op, 150.0, 120.0, [], true)
	assert_int(silver.rank).is_equal(AEC.OperationMasteryRank.SILVER)
	assert_int(silver.credits_awarded).is_equal(500)
	var gold := AEC.evaluate_mastery(op, 110.0, 120.0, ["op_mod_overclocked"], true)
	assert_int(gold.rank).is_equal(AEC.OperationMasteryRank.GOLD)
	assert_int(gold.credits_awarded).is_equal(800)
	assert_bool(gold.unlocked_cosmetic.begins_with("livery_gold_")).is_true()
	assert_int(gold.final_score).is_greater(gold.base_score)
	var platinum := AEC.evaluate_mastery(op, 100.0, 120.0, ["op_mod_ironman", "op_mod_glass_vanguard"], false)
	assert_int(platinum.rank).is_equal(AEC.OperationMasteryRank.PLATINUM)
	assert_int(platinum.credits_awarded).is_equal(1200)
	assert_int(platinum.faction_reputation_awarded).is_equal(75)
	assert_bool(platinum.unlocked_cosmetic.begins_with("skin_platinum_")).is_true()
	assert_int(platinum.final_score).is_greater(gold.final_score)
	# Exact C# arithmetic: time bonus (120/100-1)*500 = 100 (floating-point rounds to 99 or 100).
	assert_int(platinum.base_score).is_between(1099, 1100)


## Accessibility settings clamp and scale.
func test_accessibility_profile_clamps_and_calculates_scaling() -> void:
	var profile := AccessibilityProfile.new()
	assert_bool(profile.high_contrast_telegraphs).is_false()
	assert_float(profile.parry_timing_window_scale).is_equal(1.0)
	assert_float(profile.screen_shake_scale).is_equal(1.0)
	assert_int(profile.puzzle_assist).is_equal(AccessibilityProfile.PuzzleAssistance.STANDARD)
	assert_int(profile.glyph_style).is_equal(PromptTypes.GlyphStyle.AUTO_DETECT)
	profile.parry_timing_window_scale = 0.5
	assert_float(profile.parry_timing_window_scale).is_equal(1.0)
	profile.parry_timing_window_scale = 3.0
	assert_float(profile.parry_timing_window_scale).is_equal(2.5)
	assert_float(profile.calculate_parry_window(0.2)).is_equal_approx(0.5, 0.001)
	profile.screen_shake_scale = -0.5
	assert_float(profile.screen_shake_scale).is_equal(0.0)
	profile.screen_shake_scale = 1.5
	assert_float(profile.screen_shake_scale).is_equal(1.0)
	profile.screen_shake_scale = 0.0
	assert_float(profile.calculate_screen_shake(10.0)).is_equal(0.0)


## The entity and frame-time limits.
func test_world_performance_budget_thresholds() -> void:
	assert_bool(WorldPerformanceBudget.is_within_budget(16, 8, 4)).is_true()
	assert_bool(WorldPerformanceBudget.is_within_budget(10, 5, 2)).is_true()
	assert_bool(WorldPerformanceBudget.is_within_budget(17, 8, 4)).is_false()
	assert_bool(WorldPerformanceBudget.is_within_budget(16, 9, 4)).is_false()
	assert_bool(WorldPerformanceBudget.is_within_budget(16, 8, 5)).is_false()
	assert_bool(WorldPerformanceBudget.is_acceptable_frame_interval(16.6)).is_true()
	assert_bool(WorldPerformanceBudget.is_acceptable_frame_interval(33.0)).is_true()
	assert_bool(WorldPerformanceBudget.is_acceptable_frame_interval(35.0)).is_false()


## Every region is liberated after Mission 12.
func test_all_sixteen_regions_are_liberated_after_mission_twelve() -> void:
	for r in 16:
		assert_int(DistrictState.determine_era(r, 13)).is_equal(DistrictState.DistrictEra.LIBERATED)
