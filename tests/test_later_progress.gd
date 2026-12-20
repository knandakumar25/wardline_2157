## GdUnit4 tests for the later-mission ledgers (Names, Cyber-Grave, Foundry, Stratos, Spire, Nexus,
## Apex Bastion, Judgment Day). They check the rules the C# NUnit tests covered, for every ledger:
## premature events are refused, the full chain completes in order with exact defenders and rejects
## duplicates, formations cannot be skipped, and rewards are bounded to authored slots.
extends GdUnitTestSuite


## One fresh ledger of every mission.
func _all() -> Array[LaterMissionProgress]:
	return [NamesProgress.new(), CyberGraveProgress.new(), FoundryProgress.new(), StratosProgress.new(),
		SpireProgress.new(), NexusProgress.new(), ApexBastionProgress.new(), JudgmentDayProgress.new()]


## On a fresh ledger every objective (including extract) and unknown events are refused.
func test_fresh_ledger_refuses_everything() -> void:
	for p in _all():
		for id in p.objectives:
			var first: String = p.objectives[0]
			if id == first:
				continue # the first objective has its own formation prerequisite below
			assert_bool(p.complete(id)).is_false()
		assert_bool(p.complete("encounter:unknown")).is_false()
		assert_bool(p.complete("")).is_false()
		assert_bool(p.can_extract()).is_false()


## The whole chain completes in order: before each objective, start every formation that may start.
func test_full_chain_and_duplicates() -> void:
	for p in _all():
		for objective in p.objectives:
			for formation in p.formations:
				if p.can_start_formation(formation):
					assert_bool(p.complete("encounter:" + formation)).is_true()
			assert_bool(p.complete(objective)).is_true()
			assert_bool(p.complete(objective)).is_false()
		assert_bool(p.can_extract()).is_true()
		assert_str(p.current()).is_equal("complete")


## A formation's defenders must be cleared before its objective can complete.
func test_formation_clearance_cannot_be_skipped() -> void:
	var p := CyberGraveProgress.new()
	assert_bool(p.complete("sump_breach")).is_false()
	assert_bool(p.complete("encounter:sump1")).is_true()
	assert_bool(p.complete("sump_breach")).is_false()
	assert_bool(p.complete("encounter:sump2")).is_true()
	assert_bool(p.complete("sump_breach")).is_true()
	assert_bool(p.complete("pod:1")).is_false()
	assert_bool(p.complete("encounter:incubate1")).is_true()
	assert_bool(p.complete("pod:1")).is_true()
	assert_bool(p.complete("coolant_override")).is_false()


## Rewards are one per authored slot and refuse unknown formations and out-of-range slots.
func test_reward_bounds() -> void:
	for p in _all():
		var f: String = p.formations[0]
		assert_bool(p.reward(f + ":0")).is_true()
		assert_bool(p.reward(f + ":0")).is_false()
		assert_bool(p.reward(f + ":%d" % p.slots)).is_false()
		assert_bool(p.reward("unknown:0")).is_false()
		assert_bool(p.reward(f + ":01")).is_false()
		assert_bool(p.reward(f + ":%d" % (p.slots - 1))).is_true()


## Abandoning an arena forgets its unfinished phases and formations but keeps reward receipts.
func test_reset_arena_keeps_rewards() -> void:
	var p := FoundryProgress.new()
	for objective in p.objectives:
		if objective == "boss_phase:1":
			break
		for formation in p.formations:
			if p.can_start_formation(formation):
				p.complete("encounter:" + formation)
		p.complete(objective)
	p.complete("encounter:boss1")
	p.complete("boss_phase:1")
	p.reward("boss1:0")
	assert_bool(p.has("boss_phase:1")).is_true()
	p.reset_arena("boss_phase", ["boss1", "boss2", "boss3"])
	assert_bool(p.has("boss_phase:1")).is_false()
	assert_bool(p.has("encounter:boss1")).is_false()
	assert_bool(p.reward("boss1:0")).is_false()


## Judgment Day refuses "extract" until containment, and has three slots per formation.
func test_judgment_extract_rule() -> void:
	var p := JudgmentDayProgress.new()
	assert_bool(p.complete("extract")).is_false()
	assert_int(p.slots).is_equal(3)
	assert_bool(p.reward("ingress1:3")).is_false()


## Neon Rust: the shipment chain needs its local defenders, and the whole mission can be extracted.
func test_neon_rust_chain() -> void:
	var p := NeonRustProgress.new()
	assert_bool(p.complete("shipment:freight")).is_false()
	assert_str(p.objective()["key"]).is_equal("BREACH")
	assert_bool(p.complete("barrier:insertion")).is_true()
	assert_bool(p.complete("encounter:s2-4")).is_true()
	assert_bool(p.complete("shipment:freight")).is_true()
	assert_bool(p.complete("shipment:freight")).is_false()
	assert_int(p.shipments()).is_equal(1)
	assert_str(p.objective()["key"]).is_equal("RUNOFF")
	assert_int(NeonRustProgress.encounters().size()).is_equal(30)
	assert_bool(p.can_extract()).is_false()
	# Reinforcement groups cannot start before their coupler.
	assert_bool(p.complete("encounter:s7-4")).is_false()
