## City travel on a save slot, against the in-memory store (same commit rules as the real one). Each
## test owns a fresh store and slot. Ported by hand from the NUnit `KyotoSaveTests`.
extends "res://tests/support/nunit_suite.gd"

var _store: InMemorySaveStore = null


## A fresh store per test.
func before_test() -> void:
	AccountDocs.clear()
	_store = InMemorySaveStore.new()


## Creates a slot that starts in Los Angeles after Mission 2.
func _create_campaign() -> int:
	var id: int = _store.create_slot("kyoto-save-fixture").id
	WorldStorage.save_record(id, WorldSave.after_mission(2), _store)
	return id


## The slot's shared reward totals.
func _sparks(session: int) -> int:
	return CampaignProgressionState.from_snapshot(_store.get_slot(session)).global_sparks_bank


## Each city keeps its own record, and leaving then returning keeps Kyoto's progress.
func test_travel_stores_each_city_separately_and_resumes_in_the_right_one() -> void:
	var session := _create_campaign()
	var home = WorldStorage.load_record(session, 3, _store)
	var kyoto = WorldStorage.travel(session, home, KyotoCity.definition(), _store)["arrival"]
	nu_equal(kyoto.world, KyotoCity.definition().identity)
	nu_equal(WorldStorage.load_record(session, 3, _store).current_city, "kyoto")
	nu_equal(WorldStorage.load_active(session, 3, _store).world, KyotoCity.definition().identity)
	nu_true(_store.get_slot(session).docs.has(WorldStorage.doc_key(KyotoCity.definition())))

	var receipt = WorldTransactionService.complete_quest(session, "kq_gion_01", null, nu_guid(), _store)
	nu_equal(receipt.status, WorldTransactionService.TransactionStatus.SUCCESS)
	var active = WorldStorage.load_active(session, 3, _store)
	nu_true(active.completed_quests.has("kq_gion_01"))
	nu_false(WorldStorage.load_record(session, 3, _store).completed_quests.has("kq_gion_01"))

	var back = WorldStorage.travel(session, active, WorldCatalog.definition(), _store)["arrival"]
	nu_equal(back.world, WorldCatalog.IDENTITY)
	var resumed = WorldStorage.load_active(session, 3, _store)
	nu_equal(resumed.world, WorldCatalog.IDENTITY)
	nu_equal(resumed.current_city, "")

	var again = WorldStorage.travel(session, resumed, KyotoCity.definition(), _store)["arrival"]
	nu_true(again.completed_quests.has("kq_gion_01"), "Kyoto progress must survive leaving and returning.")


## Finishing a campaign mission started from a city returns the player to Los Angeles.
func test_finishing_a_campaign_mission_from_a_city_returns_to_los_angeles() -> void:
	var session := _create_campaign()
	WorldStorage.travel(session, WorldStorage.load_record(session, 3, _store), KyotoCity.definition(), _store)
	var settled := CampaignSettlement.save(session, 3, 0, nu_guid(), _store)
	nu_equal(settled.status, CampaignSettlement.CompletionSaveStatus.SAVED)
	var state = WorldStorage.load_active(session, 4, _store)
	nu_equal(state.world, WorldCatalog.IDENTITY)
	nu_equal(state.current_city, "")


## An operation reward is paid once per token and does not move the campaign level.
func test_operation_reward_is_paid_once_per_token_and_leaves_campaign_level_alone() -> void:
	var session := _create_campaign()
	WorldStorage.travel(session, WorldStorage.load_record(session, 3, _store), KyotoCity.definition(), _store)
	var before := _sparks(session)
	var token := nu_guid()
	var first = WorldTransactionService.complete_operation(session, "op_kyoto_kamo_locks", token, "", _store)
	var retry = WorldTransactionService.complete_operation(session, "op_kyoto_kamo_locks", token, "", _store)
	nu_equal(first.status, WorldTransactionService.TransactionStatus.SUCCESS)
	nu_equal(retry.status, WorldTransactionService.TransactionStatus.ALREADY_COMMITTED)
	nu_equal(_sparks(session), before + 250)
	var state = WorldStorage.load_active(session, 3, _store)
	nu_equal(state.operation_clears["op_kyoto_kamo_locks"], 1)
	nu_equal(_store.get_slot(session).slot.current_level, 1, "A city operation must not advance the campaign.")


## An operation cannot be credited to a city the player never visited.
func test_operation_cannot_be_credited_to_a_city_never_visited() -> void:
	var session := _create_campaign()
	var receipt = WorldTransactionService.complete_operation(session, "op_kyoto_kamo_locks", nu_guid(), "", _store)
	nu_equal(receipt.status, WorldTransactionService.TransactionStatus.PREREQUISITES_NOT_MET)
