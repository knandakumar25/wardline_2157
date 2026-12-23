## GdUnit4 tests for the quest, operation and purchase payments and the mission settlement
## (world_transaction_service.gd, campaign_settlement.gd, campaign_progression_state.gd). Ported from
## WorldExpansionTests, SideMissionsSaveTests, KyotoSaveTests and CampaignSettlementTests. They run
## against InMemorySaveStore, which applies the same commit rules as the real store. The C# test
## that settled the same token from eight concurrent tasks has no equivalent: the GDScript stores
## are synchronous, so the retry case is covered by repeating the call.
extends GdUnitTestSuite

var _store: InMemorySaveStore


## A fresh store per test; no shared state.
func before_test() -> void:
	AccountDocs.clear()
	_store = InMemorySaveStore.new()


## A new random GUID-shaped token.
func _token() -> String:
	var hex := Crypto.new().generate_random_bytes(16).hex_encode()
	return "%s-%s-%s-%s-%s" % [hex.substr(0, 8), hex.substr(8, 4), hex.substr(12, 4), hex.substr(16, 4), hex.substr(20, 12)]


## Creates a slot in Los Angeles with Mission 2 cleared.
func _create_campaign() -> int:
	var id := _store.create_slot("fixture").id
	assert_str(WorldStorage.save_record(id, WorldSave.after_mission(2), _store)).is_empty()
	return id


## The slot's progression document.
func _progress(session: int) -> CampaignProgressionState:
	return CampaignProgressionState.from_snapshot(_store.get_slot(session))


const OK := WorldTransactionService.TransactionStatus.SUCCESS
const ALREADY := WorldTransactionService.TransactionStatus.ALREADY_COMMITTED


## A quest pays once; a retry with the same token adds nothing.
func test_quest_completion_is_atomic_and_idempotent() -> void:
	var session := _create_campaign()
	var token := _token()
	assert_int(WorldTransactionService.complete_quest(session, "quest_ok_01", null, token, _store).status).is_equal(OK)
	var prog := _progress(session)
	assert_int(prog.global_sparks_bank).override_failure_message("Starter 250 + 100 reward").is_equal(350)
	assert_int(prog.city_credits).override_failure_message("Starter 500 + 150 reward").is_equal(650)
	assert_int(WorldTransactionService.complete_quest(session, "quest_ok_01", null, token, _store).status).is_equal(ALREADY)
	prog = _progress(session)
	assert_int(prog.global_sparks_bank).is_equal(350)
	assert_int(prog.city_credits).is_equal(650)


## A second completion with a new token must not pay twice.
func test_quest_rewards_cannot_be_earned_twice_with_new_tokens() -> void:
	var session := _create_campaign()
	assert_int(WorldTransactionService.complete_quest(session, "quest_ok_01", null, _token(), _store).status).is_equal(OK)
	assert_int(WorldTransactionService.complete_quest(session, "quest_ok_01", null, _token(), _store).status).is_equal(ALREADY)
	assert_int(_progress(session).city_credits).is_equal(650)


## The quest chain and branch choices are enforced; bad input is invalid.
func test_quest_completion_enforces_prerequisites_and_branches() -> void:
	var session := _create_campaign()
	assert_int(WorldTransactionService.complete_quest(session, "quest_ok_02", null, _token(), _store).status).is_equal(WorldTransactionService.TransactionStatus.PREREQUISITES_NOT_MET)
	assert_int(WorldTransactionService.complete_quest(session, "quest_ok_01", "not_a_choice", _token(), _store).status).is_equal(WorldTransactionService.TransactionStatus.INVALID_OPERATION)
	assert_int(WorldTransactionService.complete_quest(session, "quest_ok_01", null, "not-a-guid", _store).status).is_equal(WorldTransactionService.TransactionStatus.INVALID_OPERATION)
	assert_int(WorldTransactionService.complete_quest(session, "no_such_quest", null, _token(), _store).status).is_equal(WorldTransactionService.TransactionStatus.INVALID_OPERATION)
	assert_int(WorldTransactionService.complete_quest(0, "quest_ok_01", null, _token(), _store).status).is_equal(WorldTransactionService.TransactionStatus.INVALID_OPERATION)


## A damaged world record is refused, not replaced by defaults.
func test_quest_completion_refuses_to_overwrite_a_damaged_world_save() -> void:
	var session := _create_campaign()
	var damaged := WorldSave.after_mission(1)
	damaged.position = WorldPoint.new(-5000, -5000)
	var commit := SaveStore.SlotCommit.new(_store.get_slot(session).slot.revision)
	commit.docs = [SaveStore.SlotDocWrite.new("world", JSON.stringify(damaged.to_json_dict()))]
	assert_int(_store.commit(session, commit).outcome).is_equal(SaveStore.CommitOutcome.COMMITTED)
	var receipt := WorldTransactionService.complete_quest(session, "quest_ok_01", null, _token(), _store)
	assert_int(receipt.status).is_equal(WorldTransactionService.TransactionStatus.DATABASE_ERROR)
	var stored: Dictionary = JSON.parse_string(_store.get_slot(session).json("world"))
	assert_float(stored["Position"]["X"]).is_equal(-5000.0)


## Purchases charge the catalog price, unlock the item and enforce the balance.
func test_purchase_item_deducts_credits_and_enforces_balance() -> void:
	var session := _create_campaign()
	assert_int(WorldTransactionService.item_price("module", "mod_kinetic_coil")).is_equal(200)
	assert_int(WorldTransactionService.item_price("module", "nope")).is_equal(-1)
	var token := _token()
	assert_int(WorldTransactionService.purchase_item(session, "module", "mod_kinetic_coil", token, _store).status).is_equal(OK)
	var prog := _progress(session)
	assert_int(prog.city_credits).is_equal(300)
	assert_bool(prog.unlocked_modules.has("mod_kinetic_coil")).is_true()
	assert_int(WorldTransactionService.purchase_item(session, "module", "mod_kinetic_coil", token, _store).status).is_equal(ALREADY)
	assert_int(_progress(session).city_credits).is_equal(300)
	assert_int(WorldTransactionService.purchase_item(session, "gadget", "gadget_smoke_screen", _token(), _store).status).is_equal(OK)
	assert_int(WorldTransactionService.purchase_item(session, "module", "mod_civic_nanobound", _token(), _store).status).is_equal(WorldTransactionService.TransactionStatus.INSUFFICIENT_FUNDS)
	assert_int(WorldTransactionService.purchase_item(session, "module", "mod_not_in_catalog", _token(), _store).status).is_equal(WorldTransactionService.TransactionStatus.INVALID_OPERATION)


## A Los Angeles level pays Sparks once, then credits on repeats, and saves the clear to Los Angeles.
func test_los_angeles_level_pays_first_clear_then_repeat_credits() -> void:
	var session := _create_campaign()
	var op: WorldContentModels.SideOperationDefinition = null
	for o: WorldContentModels.SideOperationDefinition in WorldCatalog.definition().content().operations:
		if o.id == "side_op_palace_vault":
			op = o
	var before := _progress(session)
	assert_int(WorldTransactionService.complete_operation(session, op.id, _token(), "", _store).status).is_equal(OK)
	var after_first := _progress(session)
	assert_int(after_first.global_sparks_bank).is_equal(before.global_sparks_bank + op.first_clear_sparks)
	assert_int(WorldTransactionService.complete_operation(session, op.id, _token(), "", _store).status).is_equal(OK)
	var after_repeat := _progress(session)
	assert_int(after_repeat.global_sparks_bank).override_failure_message("Repeats pay no Sparks.").is_equal(after_first.global_sparks_bank)
	assert_int(after_repeat.city_credits).is_equal(after_first.city_credits + op.repeat_credits)
	var home := WorldStorage.load_record(session, 3, _store)
	assert_int(home.operation_clears[op.id]).is_equal(2)
	assert_int(home.mission).override_failure_message("A side level must not move campaign progress.").is_equal(2)


## The reward table: Sparks once, five paid repeats, then nothing.
func test_operation_reward_curve() -> void:
	var op: WorldContentModels.SideOperationDefinition = WorldCatalog.definition().content().operations[0]
	assert_int(WorldTransactionService.operation_reward(op, 0)["sparks"]).is_equal(op.first_clear_sparks)
	assert_int(WorldTransactionService.operation_reward(op, 0)["credits"]).is_equal(0)
	assert_int(WorldTransactionService.operation_reward(op, 5)["credits"]).is_equal(op.repeat_credits)
	assert_int(WorldTransactionService.operation_reward(op, 6)["credits"]).is_equal(0)
	assert_int(WorldTransactionService.operation_reward(op, 6)["sparks"]).is_equal(0)


## A second city's operation saves into that city's own record only.
func test_second_city_operation_saves_into_its_own_city() -> void:
	var session := _create_campaign()
	var home := WorldStorage.load_record(session, 3, _store)
	assert_str(WorldStorage.travel(session, home, BeirutCity.definition(), _store)["error"]).is_empty()
	assert_int(WorldTransactionService.complete_operation(session, "op_beirut_2", _token(), "", _store).status).is_equal(OK)
	var snapshot := _store.get_slot(session)
	assert_int(WorldStorage.read(snapshot, BeirutCity.definition()).operation_clears["op_beirut_2"]).is_equal(1)
	assert_bool(WorldStorage.read(snapshot).operation_clears.has("op_beirut_2")).override_failure_message("The clear must not be saved into the Los Angeles record.").is_false()


## A city never visited cannot be credited with a clear; the operative given is kept.
func test_operation_needs_a_visited_city_and_keeps_the_operative() -> void:
	var session := _create_campaign()
	assert_int(WorldTransactionService.complete_operation(session, "op_kyoto_kamo_locks", _token(), "", _store).status).is_equal(WorldTransactionService.TransactionStatus.PREREQUISITES_NOT_MET)
	var home := WorldStorage.load_record(session, 3, _store)
	WorldStorage.travel(session, home, KyotoCity.definition(), _store)
	var before := _progress(session).global_sparks_bank
	var token := _token()
	assert_int(WorldTransactionService.complete_operation(session, "op_kyoto_kamo_locks", token, "Oceanus", _store).status).is_equal(OK)
	assert_int(WorldTransactionService.complete_operation(session, "op_kyoto_kamo_locks", token, "Oceanus", _store).status).is_equal(ALREADY)
	assert_int(_progress(session).global_sparks_bank).is_equal(before + 250)
	assert_str(WorldStorage.load_active(session, 3, _store).operative).is_equal("Oceanus")
	assert_int(_store.get_slot(session).slot.current_level).override_failure_message("A city operation must not advance the campaign.").is_equal(1)


## The side-missions list reads each visited city's record and hides unvisited ones.
func test_list_reads_back_saved_records_and_hides_unvisited_places() -> void:
	var session := _create_campaign()
	WorldStorage.travel(session, WorldStorage.load_record(session, 3, _store), BeirutCity.definition(), _store)
	WorldTransactionService.complete_operation(session, "op_beirut_2", _token(), "", _store)
	WorldTransactionService.complete_operation(session, "side_op_solar_station_purge", _token(), "", _store)
	var loaded := WorldStorage.load_all_records(session, _store)
	var records: Dictionary = loaded["records"]
	assert_object(records[BeirutCity.definition()]).is_not_null()
	assert_object(records[KyotoCity.definition()]).override_failure_message("Kyoto was never visited.").is_null()
	var list := SideMissionList.entries(loaded["home"], func(_n): return true, func(c): return records.get(c))
	var clears := {}
	for e: SideMissionList.SideMissionEntry in list:
		clears[e.operation.id] = e.clears
		assert_object(e.city).is_not_same(KyotoCity.definition())
	assert_int(clears["op_beirut_2"]).is_equal(1)
	assert_int(clears["side_op_solar_station_purge"]).is_equal(1)


## Choosing a level from the list sets the city the world resumes in and changes nothing else.
func test_choosing_a_level_sets_the_city_the_world_resumes_in() -> void:
	var session := _create_campaign()
	WorldStorage.travel(session, WorldStorage.load_record(session, 3, _store), BeirutCity.definition(), _store)
	assert_str(WorldStorage.select_city_for_operation(session, WorldCatalog.definition(), _store)).is_empty()
	var home := WorldStorage.load_record(session, 3, _store)
	assert_str(home.current_city).is_empty()
	assert_str(WorldStorage.select_city_for_operation(session, BeirutCity.definition(), _store)).is_empty()
	var chosen := WorldStorage.load_record(session, 3, _store)
	assert_str(chosen.current_city).is_equal("beirut")
	assert_int(chosen.mission).is_equal(home.mission)
	assert_str(chosen.operative).is_equal(home.operative)
	assert_str(WorldStorage.load_active(session, 3, _store).world).is_equal(BeirutCity.definition().identity)
	WorldStorage.select_city_for_operation(session, WorldCatalog.definition(), _store)
	assert_str(WorldStorage.load_active(session, 3, _store).world).is_equal(WorldCatalog.IDENTITY)


## Finishing a mission from a city returns to Los Angeles; a mission keeps quests, choices and the clock.
func test_mission_settlement_returns_to_la_and_keeps_quest_progress() -> void:
	var session := _create_campaign()
	WorldStorage.travel(session, WorldStorage.load_record(session, 3, _store), KyotoCity.definition(), _store)
	var settled := CampaignSettlement.save(session, 3, 0, _token(), _store)
	assert_int(settled.status).is_equal(CampaignSettlement.CompletionSaveStatus.SAVED)
	var state := WorldStorage.load_active(session, 4, _store)
	assert_str(state.world).is_equal(WorldCatalog.IDENTITY)
	assert_str(state.current_city).is_empty()

	var before := WorldSave.after_mission(1)
	before.active_quests = {"quest_ok_02": 1}
	before.district_choices = {5: "choice_artisan_guild"}
	before.world_time_minutes = 12.0
	assert_str(WorldStorage.save_record(session, before.with_quest_completed("quest_ok_01", null), _store)).is_empty()
	CampaignSettlement.save(session, 2, 10, _token(), _store, "Cyber Shogun")
	var after := WorldStorage.load_record(session, 3, _store)
	assert_bool(after.completed_quests.has("quest_ok_01")).is_true()
	assert_int(after.active_quests["quest_ok_02"]).is_equal(1)
	assert_str(after.district_choices[5]).is_equal("choice_artisan_guild")
	assert_float(after.world_time_minutes).is_equal(12.0)
	assert_bool(after.position.equals(WorldSave.after_mission(2).position)).is_true()


## Replays never lower progress, the finale caps at 12, and scores add up.
func test_replay_preserves_highest_mission_and_finale_caps_at_twelve() -> void:
	var session := _store.create_slot("settlement-test").id
	var later := CampaignSettlement.save(session, 11, 20, _token(), _store)
	var replay := CampaignSettlement.save(session, 2, 5, _token(), _store)
	var finale := CampaignSettlement.save(session, 12, 30, _token(), _store)
	assert_int(later.status).is_equal(CampaignSettlement.CompletionSaveStatus.SAVED)
	assert_int(replay.current_level).is_equal(12)
	assert_int(finale.current_level).is_equal(12)
	assert_int(finale.total_score).is_equal(55)


## Retrying a settled token awards once; a token reused for another result is refused.
func test_retries_award_exactly_once() -> void:
	var session := _store.create_slot("settlement-test").id
	var token := _token()
	CampaignSettlement.save(session, 6, 37, token, _store)
	for i in 8:
		var again := CampaignSettlement.save(session, 6, 37, token, _store)
		assert_int(again.status).is_equal(CampaignSettlement.CompletionSaveStatus.SAVED)
		assert_int(again.total_score).is_equal(37)
		assert_int(again.current_level).is_equal(7)
	assert_int(CampaignSettlement.save(session, 6, 99, token, _store).status).override_failure_message("a token reused for a different result is refused").is_equal(CampaignSettlement.CompletionSaveStatus.FAILED)


## Different runs each count.
func test_different_runs_all_count() -> void:
	var session := _store.create_slot("settlement-test").id
	for i in range(1, 4):
		assert_int(CampaignSettlement.save(session, i, 10, _token(), _store).status).is_equal(CampaignSettlement.CompletionSaveStatus.SAVED)
	assert_int(_store.get_slot(session).slot.total_score).is_equal(30)


## No campaign, an outage and an unknown slot each give an explicit result.
func test_no_campaign_and_outage_have_explicit_results() -> void:
	var session := _store.create_slot("settlement-test").id
	assert_int(CampaignSettlement.save(-1, 6, 1, _token(), _store).status).is_equal(CampaignSettlement.CompletionSaveStatus.NO_ACTIVE_CAMPAIGN)
	_store.offline = true
	assert_int(CampaignSettlement.save(session, 6, 1, _token(), _store).status).is_equal(CampaignSettlement.CompletionSaveStatus.FAILED)
	_store.offline = false
	assert_int(CampaignSettlement.save(9999, 6, 1, _token(), _store).status).override_failure_message("an unknown slot is a failure, not a new save").is_equal(CampaignSettlement.CompletionSaveStatus.FAILED)


## Modifiers never exceed the 20% passive ceiling, even with everything maxed.
func test_progression_enforces_twenty_percent_passive_ceiling() -> void:
	var progression := CampaignProgressionState.new()
	var hero := progression.get_hero("Cyber Shogun")
	hero.level = 10
	hero.upgrade_ranks = [5, 5, 5]
	hero.loadout.module_slot_1 = "mod_kinetic_coil"
	hero.loadout.module_slot_2 = "mod_thermal_sink"
	var m := progression.get_effective_modifiers("Cyber Shogun")
	for value in [m.health_bonus_pct, m.shield_bonus_pct, m.damage_bonus_pct, m.cooldown_reduction_pct]:
		assert_float(value).is_less_equal(CampaignProgressionState.PASSIVE_STAT_CEILING + 0.0001)


## Progression survives a JSON round trip, including sets, loadouts and reputation.
func test_progression_round_trips_through_json() -> void:
	var p := CampaignProgressionState.new()
	p.global_sparks_bank = 10
	p.unlocked_modules["mod_kinetic_coil"] = true
	p.add_faction_reputation("civic_recovery", 120)
	p.get_hero("Oceanus").loadout.gadget_slot_1 = "gadget_smoke_screen"
	assert_bool(p.unlock_hq_amenity("hq_squad_quarters")).is_true()
	assert_bool(p.unlock_hq_amenity("hq_squad_quarters")).is_false()
	var back := CampaignProgressionState.from_dict(JSON.parse_string(JSON.stringify(p.to_dict())))
	assert_int(back.global_sparks_bank).is_equal(10)
	assert_int(back.city_credits).is_equal(250)
	assert_bool(back.unlocked_modules.has("mod_kinetic_coil")).is_true()
	assert_int(back.get_faction_reputation("civic_recovery")).is_equal(120)
	assert_int(back.get_faction_tier("civic_recovery")).is_equal(DistrictState.FactionTier.TRUSTED)
	assert_str(back.get_hero("Oceanus").loadout.gadget_slot_1).is_equal("gadget_smoke_screen")
	assert_int(CampaignProgressionState.get_required_sparks(1)).is_equal(100)
	assert_int(CampaignProgressionState.get_required_sparks(9)).is_equal(1860)
	assert_int(CampaignProgressionState.get_required_sparks(10)).is_equal(0)


## A new campaign copies the account's shared progression and survives a damaged document.
func test_progression_starts_from_account_document_or_defaults() -> void:
	var legacy := '{"GlobalSparksBank": 900, "Operatives": {"Phoenicia": {"Level": 4, "CurrentSparks": 7, "SkillPoints": 2, "UpgradeRanks": [1, 9, 0]}}}'
	var p := CampaignProgressionState.from_account_progression(legacy)
	assert_int(p.global_sparks_bank).is_equal(900)
	var hero := p.get_hero("Aura Phoenicia")
	assert_int(hero.level).is_equal(4)
	assert_int(hero.upgrade_ranks[1]).is_equal(5)
	assert_int(CampaignProgressionState.from_account_progression("{broken").global_sparks_bank).is_equal(250)
	assert_int(CampaignProgressionState.from_account_progression("").city_credits).is_equal(500)
