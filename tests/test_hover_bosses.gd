## GdUnit4 tests for the hovering bosses: phase gates, defender blocking, defeat and projectile
## cleanup. Headless; movement and the volley against a live player are not covered.
extends GdUnitTestSuite

const NexusPulseBoltCs = preload("res://scripts/actors/NexusPulseBolt2D.cs")

var probe = preload("res://tests/support/CsProbe.cs").new()

const AeroCenturionBoss2DCs = preload("res://scripts/actors/AeroCenturionBoss2D.cs")
const BastionPraetorBoss2DCs = preload("res://scripts/actors/BastionPraetorBoss2D.cs")
const IgnisColossusBoss2DCs = preload("res://scripts/actors/IgnisColossusBoss2D.cs")
const NexusOverseerBoss2DCs = preload("res://scripts/actors/NexusOverseerBoss2D.cs")
const SpireSentinelBoss2DCs = preload("res://scripts/actors/SpireSentinelBoss2D.cs")
const VoidCommanderBoss2DCs = preload("res://scripts/actors/VoidCommanderBoss2D.cs")
const CampaignArtworkCs = preload("res://scripts/ui/CampaignArtwork.cs")


## An Aero-Centurion in the tree (CampaignArtworkCs may find no art; that is fine headless).
func _boss() -> AeroCenturionBoss2DCs:
	var b := AeroCenturionBoss2DCs.new()
	auto_free(b)
	add_child(b)
	return b


## Damage stops at the 70 % boundary, then the next phase starts when the mission accepts it.
func test_phase_boundaries() -> void:
	var b := _boss()
	b.TakeDamage(10000.0)
	assert_int(b.CurrentPhase).is_equal(2)
	assert_float(b.CurrentHealth).is_equal_approx(b.MaxHealth * 0.70, 0.01)
	b.TakeDamage(10000.0)
	assert_int(b.CurrentPhase).is_equal(3)
	assert_float(b.CurrentHealth).is_equal_approx(b.MaxHealth * 0.35, 0.01)


## A refusing phase_acceptance blocks the advance; accepting later lets it through.
func test_defenders_block_phase() -> void:
	var b := _boss()
	var open := [false]
	probe.Write(b, "PhaseAcceptance", open)
	b.TakeDamage(10000.0)
	assert_bool(b.PhaseBlocked).is_true()
	assert_int(b.CurrentPhase).is_equal(1)
	open[0] = true
	b.TakeDamage(0.0)
	assert_bool(b.PhaseBlocked).is_false()
	assert_int(b.CurrentPhase).is_equal(2)


## Defeat emits once, marks the boss dying and ignores further damage.
func test_defeat_once() -> void:
	var b := _boss()
	var defeated := [0]
	b.BossDefeated.connect(func() -> void: defeated[0] += 1)
	for i in 4:
		b.TakeDamage(10000.0)
	assert_bool(b.IsDying).is_true()
	assert_int(defeated[0]).is_equal(1)
	b.TakeDamage(50.0)
	assert_int(defeated[0]).is_equal(1)


## The scene's own settings per boss survive: Ignis, Aero and Spire keep their health values.
func test_per_boss_numbers() -> void:
	var ignis := IgnisColossusBoss2DCs.new()
	var spire := SpireSentinelBoss2DCs.new()
	auto_free(ignis)
	auto_free(spire)
	assert_float(ignis.MaxHealth).is_equal(450.0)
	assert_float(spire.MaxHealth).is_equal(520.0)


## Glide bosses (Nexus, Praetor, Void) keep their own phase floors and cancel their shots on defeat.
func test_glide_bosses() -> void:
	var nexus := NexusOverseerBoss2DCs.new()
	var praetor := BastionPraetorBoss2DCs.new()
	var void_boss := VoidCommanderBoss2DCs.new()
	for b in [nexus, praetor, void_boss]:
		auto_free(b)
		add_child(b)
	nexus.TakeDamage(100000.0)
	praetor.TakeDamage(100000.0)
	assert_float(nexus.CurrentHealth).is_equal_approx(nexus.MaxHealth * 0.66, 0.01)
	assert_float(praetor.CurrentHealth).is_equal_approx(praetor.MaxHealth * 0.70, 0.01)
	# The Praetor's shield turns on at phase 2; the Void Commander's blades thicken at phase 3.
	assert_bool(praetor.find_child("EnergyShield", true, false).visible).is_true()
	void_boss.TakeDamage(100000.0)
	void_boss.TakeDamage(100000.0)
	assert_float(probe.Read(void_boss, "_bladeRight").width).is_equal(6.5)
	var shot := NexusPulseBoltCs.new()
	shot.OwningBoss = nexus
	add_child(shot)
	for i in 4:
		nexus.TakeDamage(100000.0)
	assert_bool(nexus.IsDying).is_true()
	assert_bool(probe.Read(shot, "_cancelled")).is_true()
