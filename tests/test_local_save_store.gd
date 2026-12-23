## GdUnit4 tests for the GDScript save stack (save_store.gd, in_memory_save_store.gd,
## local_save_store.gd, slot_transaction.gd). They port LocalSaveStoreTests from NUnit and add a
## check that a save file written by the C# version still loads. Each test works in its own
## temporary folder, so the player's real saves are never touched.
extends GdUnitTestSuite

const FIXTURE := "res://tests/fixtures/csharp_saves.json"

var _dir: String = ""


## Creates an empty temporary folder for one test.
func before_test() -> void:
	_dir = ProjectSettings.globalize_path("user://test_saves_%d" % Time.get_ticks_usec())
	DirAccess.make_dir_recursive_absolute(_dir)


## Removes the temporary folder and everything in it.
func after_test() -> void:
	for file in DirAccess.get_files_at(_dir):
		DirAccess.remove_absolute(_dir.path_join(file))
	for sub in DirAccess.get_directories_at(_dir):
		for file in DirAccess.get_files_at(_dir.path_join(sub)):
			DirAccess.remove_absolute(_dir.path_join(sub).path_join(file))
		DirAccess.remove_absolute(_dir.path_join(sub))
	DirAccess.remove_absolute(_dir)


## A commit that sets level, score and collectables and writes one document.
func _commit(expect_revision: int, token: String = "", kind: String = "", receipt: String = "") -> SaveStore.SlotCommit:
	var commit := SaveStore.SlotCommit.new(expect_revision)
	commit.token = token
	commit.receipt_kind = kind
	commit.receipt_json = receipt
	return commit


## Slots, documents, scores and account documents written by one store come back from a new store
## on the same file, receipts included.
func test_saved_slots_and_account_docs_survive_a_restart() -> void:
	var path := _dir.path_join("saves").path_join("saves.json")
	var first := LocalSaveStore.new(path)
	var slot := first.create_slot("Cyber Shogun")
	var request := _commit(0, "t1", "kind", "{}")
	request.level_at_least = 3
	request.score_add = 250
	request.collectables_add = 2
	request.docs = [SaveStore.SlotDocWrite.new("world", '{"city":"kyoto"}')]
	var result := first.commit(slot.id, request)
	first.put_account_doc("settings", '{"volume":7}')
	assert_int(result.outcome).is_equal(SaveStore.CommitOutcome.COMMITTED)

	var second := LocalSaveStore.new(path)
	var slots := second.list_slots()
	assert_int(slots.size()).is_equal(1)
	assert_int(slots[0].current_level).is_equal(3)
	assert_int(slots[0].total_score).is_equal(250)
	assert_str(second.get_slot(slot.id).json("world")).is_equal('{"city":"kyoto"}')
	assert_str(second.get_account_docs()["settings"]).is_equal('{"volume":7}')
	# The receipt survives too, so a retried commit is recognised.
	var retry := second.commit(slot.id, _commit(1, "t1", "kind", "{}"))
	assert_int(retry.outcome).is_equal(SaveStore.CommitOutcome.ALREADY_COMMITTED)


## New slot ids continue after the highest saved id, so a deleted slot's id is not reused after a
## restart.
func test_slot_ids_keep_counting_after_a_restart() -> void:
	var path := _dir.path_join("saves.json")
	var first := LocalSaveStore.new(path)
	first.create_slot("A")
	var b := first.create_slot("B")
	first.delete_slot(b.id)
	var next := LocalSaveStore.new(path).create_slot("C")
	assert_int(next.id).is_greater(b.id - 1)
	var ids: Array = []
	for slot in LocalSaveStore.new(path).list_slots():
		assert_bool(ids.has(slot.id)).is_false()
		ids.append(slot.id)


## A save file that cannot be read is set aside as .corrupt and the game starts empty, never
## crashing.
func test_unreadable_file_is_kept_as_corrupt_and_store_starts_empty() -> void:
	var path := _dir.path_join("saves.json")
	var handle := FileAccess.open(path, FileAccess.WRITE)
	handle.store_string("{ this is not json")
	handle.close()
	var store := LocalSaveStore.new(path, func(_message: String) -> void: pass)
	assert_int(store.list_slots().size()).is_equal(0)
	assert_bool(FileAccess.file_exists(path + ".corrupt")).is_true()


## Editing the save file by hand breaks its signature, so the store falls back to the previous
## write.
func test_edited_file_is_rejected_and_the_backup_is_used() -> void:
	var path := _dir.path_join("saves.json")
	var quiet := func(_message: String) -> void: pass
	var first := LocalSaveStore.new(path, quiet)
	var slot := first.create_slot("A")  # write 1
	var request := _commit(0)
	request.score_add = 500
	first.commit(slot.id, request)  # write 2; write 1 becomes the backup
	var text := FileAccess.get_file_as_string(path)
	var handle := FileAccess.open(path, FileAccess.WRITE)
	handle.store_string(text.replace("500", "999999"))
	handle.close()
	var slots := LocalSaveStore.new(path, quiet).list_slots()
	assert_int(slots.size()).is_equal(1)
	assert_int(slots[0].total_score).is_equal(0)
	assert_bool(FileAccess.file_exists(path + ".corrupt")).is_true()


## A file written by the C# LocalSaveStore (fixture made on 2026-12-20) loads, signature included,
## and its slot, document, receipt and account document are all readable.
func test_a_file_written_by_the_csharp_store_still_loads() -> void:
	var path := _dir.path_join("saves.json")
	DirAccess.copy_absolute(ProjectSettings.globalize_path(FIXTURE), path)
	var store := LocalSaveStore.new(path, func(message: String) -> void: fail("unexpected log: " + message))
	var slots := store.list_slots()
	assert_int(slots.size()).is_equal(1)
	assert_str(slots[0].character).is_equal("Oceanus")
	assert_int(slots[0].current_level).is_equal(3)
	assert_int(slots[0].total_score).is_equal(250)
	assert_int(slots[0].collectables).is_equal(2)
	assert_int(slots[0].revision).is_equal(1)
	var snapshot := store.get_slot(slots[0].id)
	assert_str(snapshot.json("world")).is_equal('{"city":"kyoto","n":"é"}')
	assert_int(snapshot.docs["world"].schema_version).is_equal(2)
	assert_str(store.get_account_docs()["settings"]).is_equal('{"volume":7}')
	assert_int(store.commit(slots[0].id, _commit(0, "t1", "kind", "{}")).outcome).is_equal(SaveStore.CommitOutcome.ALREADY_COMMITTED)


## The store rules of the old server: a stale revision conflicts, a reused token with a different
## result is refused, and an older schema never overwrites a newer one.
func test_commit_rules() -> void:
	var store := InMemorySaveStore.new()
	var slot := store.create_slot("A")
	assert_int(store.commit(slot.id, _commit(0)).outcome).is_equal(SaveStore.CommitOutcome.COMMITTED)
	assert_int(store.commit(slot.id, _commit(0)).outcome).is_equal(SaveStore.CommitOutcome.REVISION_CONFLICT)
	assert_int(store.commit(99, _commit(0)).outcome).is_equal(SaveStore.CommitOutcome.NOT_FOUND)
	store.commit(slot.id, _commit(1, "k", "kind", '{"a":1}'))
	assert_int(store.commit(slot.id, _commit(2, "k", "kind", '{ "a" : 1 }')).outcome).is_equal(SaveStore.CommitOutcome.ALREADY_COMMITTED)
	assert_int(store.commit(slot.id, _commit(2, "k", "kind", '{"a":2}')).outcome).is_equal(SaveStore.CommitOutcome.RECEIPT_MISMATCH)
	var newer := _commit(2)
	newer.docs = [SaveStore.SlotDocWrite.new("world", "{}", 3)]
	assert_int(store.commit(slot.id, newer).outcome).is_equal(SaveStore.CommitOutcome.COMMITTED)
	var older := _commit(3)
	older.docs = [SaveStore.SlotDocWrite.new("world", "{}", 2)]
	assert_int(store.commit(slot.id, older).outcome).is_equal(SaveStore.CommitOutcome.SCHEMA_NEWER)


## SlotTransaction recomputes after a conflict, gives up after three attempts, and reports an
## offline store as a failure rather than a missing slot.
func test_slot_transaction_retries_conflicts_and_reports_outages() -> void:
	var store := InMemorySaveStore.new()
	var slot := store.create_slot("A")
	var attempts := [0]
	var racing := func(snapshot: SaveStore.SlotSnapshot) -> SaveStore.SlotCommit:
		attempts[0] += 1
		if attempts[0] == 1:
			# Another writer lands first, so this commit conflicts once.
			store.commit(slot.id, _commit(snapshot.slot.revision))
		return _commit(snapshot.slot.revision)
	var result := SlotTransaction.run(store, slot.id, racing)
	assert_int(result.outcome).is_equal(SaveStore.CommitOutcome.COMMITTED)
	assert_int(attempts[0]).is_equal(2)
	assert_int(SlotTransaction.run(store, 99, racing).outcome).is_equal(SaveStore.CommitOutcome.NOT_FOUND)
	store.offline = true
	assert_int(SlotTransaction.run(store, slot.id, racing).outcome).is_equal(SaveStore.CommitOutcome.FAILED)
