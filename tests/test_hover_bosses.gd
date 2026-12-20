## GdUnit4 tests for the hovering bosses: phase gates, defender blocking, defeat and projectile
## cleanup. Headless; movement and the volley against a live player are not covered.
extends GdUnitTestSuite


## An Aero-Centurion in the tree (CampaignArtwork may find no art; that is fine headless).
func _boss() -> AeroCenturionBoss2D:
	var b := AeroCenturionBoss2D.new()
	auto_free(b)
	add_child(b)
	return b


## Damage stops at the 70 % boundary, then the next phase starts when the mission accepts it.
func test_phase_boundaries() -> void:
	var b := _boss()
	b.take_damage(10000.0)
	assert_int(b.current_phase).is_equal(2)
	assert_float(b.current_health).is_equal_approx(b.max_health * 0.70, 0.01)
	b.take_damage(10000.0)
	assert_int(b.current_phase).is_equal(3)
	assert_float(b.current_health).is_equal_approx(b.max_health * 0.35, 0.01)


## A refusing phase_acceptance blocks the advance; accepting later lets it through.
func test_defenders_block_phase() -> void:
	var b := _boss()
	var open := [false]
	b.phase_acceptance = func(_phase: int) -> bool: return open[0]
	b.take_damage(10000.0)
	assert_bool(b.phase_blocked).is_true()
	assert_int(b.current_phase).is_equal(1)
	open[0] = true
	b.take_damage(0.0)
	assert_bool(b.phase_blocked).is_false()
	assert_int(b.current_phase).is_equal(2)


## Defeat emits once, marks the boss dying and ignores further damage.
func test_defeat_once() -> void:
	var b := _boss()
	var defeated := [0]
	b.boss_defeated.connect(func() -> void: defeated[0] += 1)
	for i in 4:
		b.take_damage(10000.0)
	assert_bool(b.is_dying).is_true()
	assert_int(defeated[0]).is_equal(1)
	b.take_damage(50.0)
	assert_int(defeated[0]).is_equal(1)


## The scene's own settings per boss survive: Ignis, Aero and Spire keep their health values.
func test_per_boss_numbers() -> void:
	var ignis := IgnisColossusBoss2D.new()
	var spire := SpireSentinelBoss2D.new()
	auto_free(ignis)
	auto_free(spire)
	assert_float(ignis.max_health).is_equal(450.0)
	assert_float(spire.max_health).is_equal(520.0)


## Glide bosses (Nexus, Praetor, Void) keep their own phase floors and cancel their shots on defeat.
func test_glide_bosses() -> void:
	var nexus := NexusOverseerBoss2D.new()
	var praetor := BastionPraetorBoss2D.new()
	var void_boss := VoidCommanderBoss2D.new()
	for b in [nexus, praetor, void_boss]:
		auto_free(b)
		add_child(b)
	nexus.take_damage(100000.0)
	praetor.take_damage(100000.0)
	assert_float(nexus.current_health).is_equal_approx(nexus.max_health * 0.66, 0.01)
	assert_float(praetor.current_health).is_equal_approx(praetor.max_health * 0.70, 0.01)
	# The Praetor's shield turns on at phase 2; the Void Commander's blades thicken at phase 3.
	assert_bool(praetor._spinner.visible).is_true()
	void_boss.take_damage(100000.0)
	void_boss.take_damage(100000.0)
	assert_float(void_boss._blade_right.width).is_equal(6.5)
	var shot := NexusPulseBolt2D.new()
	shot.owning_boss = nexus
	add_child(shot)
	for i in 4:
		nexus.take_damage(100000.0)
	assert_bool(nexus.is_dying).is_true()
	assert_bool(shot._cancelled).is_true()
