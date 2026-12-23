## The game-side save layer: the in-memory store's commit rules match the server's, and a slot
## transaction recomputes on a revision conflict instead of losing a write. Ported by hand from the NUnit
## `SaveStoreTests` (its named constructor arguments and `Task.WhenAll` have no direct translation).
extends "res://tests/support/nunit_suite.gd"

const CO := SaveStore.CommitOutcome

var _store: InMemorySaveStore = null
var _slot: int = 0


## A fresh store and slot per test.
func before_test() -> void:
	AccountDocs.clear()
	_store = InMemorySaveStore.new()
	_slot = _store.create_slot("store-test").id


## Builds a commit; stands in for the C# record's named arguments.
func _commit(revision: int, fields: Dictionary = {}) -> SaveStore.SlotCommit:
	var c := SaveStore.SlotCommit.new(revision)
	for key in fields:
		c.set(key, fields[key])
	return c


## Receipts are checked before the revision, a mismatched receipt is refused, and a stale revision conflicts.
func test_commit_rules_match_the_server() -> void:
	var token: String = nu_guid()
	var first = _store.commit(_slot, _commit(0, {"token": token, "receipt_kind": "quest", "receipt_json": "{\"q\":1}", "score_add": 5}))
	nu_equal(first.outcome, CO.COMMITTED)
	nu_equal(first.snapshot.slot.revision, 1)
	var retry = _store.commit(_slot, _commit(0, {"token": token, "receipt_kind": "quest", "receipt_json": "{ \"q\": 1 }", "score_add": 5}))
	nu_equal(retry.outcome, CO.ALREADY_COMMITTED, "same token and same receipt (spacing ignored) is a no-op")
	nu_equal(retry.snapshot.slot.total_score, 5)
	nu_equal(_store.commit(_slot, _commit(1, {"token": token, "receipt_kind": "quest", "receipt_json": "{\"q\":2}"})).outcome, CO.RECEIPT_MISMATCH)
	var stale = _store.commit(_slot, _commit(0, {"score_add": 1}))
	nu_equal(stale.outcome, CO.REVISION_CONFLICT)
	nu_equal(stale.snapshot.slot.revision, 1, "a conflict returns the current slot")
	nu_equal(_store.commit(_slot, _commit(1, {"level_at_least": 4})).snapshot.slot.current_level, 4)
	nu_equal(_store.commit(_slot, _commit(2, {"level_at_least": 2})).snapshot.slot.current_level, 4, "levels never go down")
	nu_equal(_store.commit(9999, _commit(0)).outcome, CO.NOT_FOUND)


## Different saves racing on one slot all land: a plan that read an old revision reloads and recomputes.
func test_conflicting_writes_are_recomputed_not_lost() -> void:
	var la = WorldSave.after_mission(2)
	WorldStorage.save_record(_slot, la, _store)
	# The store is synchronous here, so the race is simulated: the first plan commits between another
	# plan's read and its commit, which forces that plan down the conflict path.
	var interfered := [false]
	var results := [
		SlotTransaction.run(_store, _slot, func(s): return _commit(s.slot.revision, {"score_add": 10})),
		SlotTransaction.run(_store, _slot, func(s):
			if not interfered[0]:
				interfered[0] = true
				_store.commit(_slot, _commit(s.slot.revision, {"score_add": 20}))
			return _commit(s.slot.revision, {"score_add": 0})),
		SlotTransaction.run(_store, _slot, func(s): return _commit(s.slot.revision, {"collectables_add": 1})),
	]
	for r in results:
		nu_equal(r.outcome, CO.COMMITTED)
	var slot = _store.get_slot(_slot).slot
	nu_equal(slot.total_score, 30)
	nu_equal(slot.collectables, 1)
	nu_equal(WorldStorage.load_record(_slot, 3, _store).mission, la.mission, "unrelated documents survive")


## A plan that decides not to write returns without committing anything.
func test_a_plan_can_stop_without_writing() -> void:
	var result := SlotTransaction.run(_store, _slot, func(_s): return null)
	nu_equal(result.outcome, CO.COMMITTED)
	nu_equal(_store.get_slot(_slot).slot.revision, 0)


## A new campaign's progression starts from the account's operative progression, then stays per slot.
func test_new_campaign_progression_starts_from_the_account() -> void:
	AccountDocs.replace_all({"operative_progression": "{\"GlobalSparksBank\":900,\"Operatives\":{}}"})
	var fresh := CampaignProgressionState.from_snapshot(_store.get_slot(_slot))
	nu_equal(fresh.global_sparks_bank, 900)
	var state := CampaignProgressionState.new()
	state.global_sparks_bank = 10
	var commit := _commit(0)
	commit.docs = [state.to_doc()]
	_store.commit(_slot, commit)
	nu_equal(CampaignProgressionState.from_snapshot(_store.get_slot(_slot)).global_sparks_bank, 10)
	AccountDocs.clear()


## An outage fails reads with a player-safe message and commits with a Failed outcome (GDScript has no
## exceptions, so the store returns an empty result and records `last_error`).
func test_outages_are_reported_not_hidden() -> void:
	_store.offline = true
	nu_empty(_store.list_slots())
	nu_not_empty(_store.last_error)
	nu_equal(SlotTransaction.run(_store, _slot, func(s): return _commit(s.slot.revision)).outcome, CO.FAILED)
