## Tests for CloudSync with a fake cloud and temporary save files; the player's own saves are not touched.
## Nothing here proves that EOS stores or returns a file.
extends GdUnitTestSuite

const FOLDER := "user://test_cloud_sync"


## The cloud, in memory.
class FakeCloud:
	var text := ""
	var player := "p1"
	var reachable := true

	## The logged-in player.
	func player_id() -> String:
		return player

	## The stored text, or not ok when unreachable.
	func load_cloud_async() -> Dictionary:
		return {"ok": reachable, "text": text if reachable else ""}

	## Stores the text when reachable.
	func save_cloud_async(value: String) -> bool:
		if reachable:
			text = value
		return reachable


## Removes the temporary files.
func after_test() -> void:
	var folder := ProjectSettings.globalize_path(FOLDER)
	if not DirAccess.dir_exists_absolute(folder):
		return
	for file in DirAccess.get_files_at(folder):
		DirAccess.remove_absolute(folder.path_join(file))


## A local store named [param name] with one campaign per name in [param campaigns].
func _store(name: String, campaigns: Array = []) -> LocalSaveStore:
	var store := LocalSaveStore.new(ProjectSettings.globalize_path(FOLDER.path_join(name)))
	for character: String in campaigns:
		store.create_slot(character)
	return store


## A sync for [param store] with its own record of the last agreement.
func _sync(store: LocalSaveStore, cloud: FakeCloud, state := "state.json") -> CloudSync:
	return CloudSync.new(store, cloud, FOLDER.path_join(state))


## The decision table.
func test_decide() -> void:
	assert_int(CloudSync.decide("a", "", "", false)).is_equal(CloudSync.Action.UPLOAD)
	assert_int(CloudSync.decide("a", "", "", true)).is_equal(CloudSync.Action.NOTHING)
	assert_int(CloudSync.decide("a", "a", "", false)).is_equal(CloudSync.Action.NOTHING)
	assert_int(CloudSync.decide("b", "a", "a", false)).is_equal(CloudSync.Action.UPLOAD)
	assert_int(CloudSync.decide("a", "b", "a", false)).is_equal(CloudSync.Action.DOWNLOAD)
	assert_int(CloudSync.decide("b", "c", "a", false)).is_equal(CloudSync.Action.ASK)
	assert_int(CloudSync.decide("a", "b", "", false)).is_equal(CloudSync.Action.ASK)
	assert_int(CloudSync.decide("e", "b", "", true)).is_equal(CloudSync.Action.DOWNLOAD)
	assert_int(CloudSync.decide("e", "b", "b", true)).is_equal(CloudSync.Action.ASK)


## One computer uploads; an empty second computer downloads; a later change travels back.
func test_round_trip_between_two_computers() -> void:
	var cloud := FakeCloud.new()
	var first := _store("first.json", ["Cyber Shogun"])
	var second := _store("second.json")
	var from_first := _sync(first, cloud, "first_state.json")
	var from_second := _sync(second, cloud, "second_state.json")
	assert_int(await from_first.sync_async("p1", true)).is_equal(CloudSync.Result.UPLOADED)
	assert_int(await from_second.sync_async("p1", true)).is_equal(CloudSync.Result.DOWNLOADED)
	assert_int(second.list_slots().size()).is_equal(1)
	second.create_slot("Oceanus")
	assert_bool(from_second.local_changed("p1")).is_true()
	assert_int(await from_second.sync_async("p1", true)).is_equal(CloudSync.Result.UPLOADED)
	assert_int(await from_first.sync_async("p1", false)).is_equal(CloudSync.Result.WAITING)
	assert_int(first.list_slots().size()).is_equal(1)
	assert_int(await from_first.sync_async("p1", true)).is_equal(CloudSync.Result.DOWNLOADED)
	assert_int(first.list_slots().size()).is_equal(2)


## Changes on both sides are not merged or overwritten until the player chooses; the loser is kept.
func test_conflict_waits_for_the_player() -> void:
	var cloud := FakeCloud.new()
	var other := _store("other.json", ["Oceanus", "Apex Titan"])
	cloud.text = other.export_data()
	var store := _store("mine.json", ["Cyber Shogun"])
	var sync := _sync(store, cloud)
	assert_int(await sync.sync_async("p1", true)).is_equal(CloudSync.Result.CONFLICT)
	assert_int(sync.conflict["cloud"]["campaigns"]).is_equal(2)
	assert_int(store.list_slots().size()).is_equal(1)
	assert_int(await sync.resolve_async("p1", false)).is_equal(CloudSync.Result.UPLOADED)
	assert_dict(sync.conflict).is_empty()
	assert_int(CloudSync.summary(cloud.text)["campaigns"]).is_equal(1)
	var kept := FileAccess.get_file_as_string(FOLDER.path_join("cloud-replaced.json"))
	assert_int(CloudSync.summary(kept)["campaigns"]).is_equal(2)


## Choosing the cloud replaces this computer's saves and keeps the old file.
func test_choosing_the_cloud_keeps_the_old_file() -> void:
	var cloud := FakeCloud.new()
	cloud.text = _store("other.json", ["Oceanus", "Apex Titan"]).export_data()
	var store := _store("mine.json", ["Cyber Shogun"])
	var sync := _sync(store, cloud)
	await sync.sync_async("p1", true)
	assert_int(await sync.resolve_async("p1", true)).is_equal(CloudSync.Result.DOWNLOADED)
	assert_int(store.list_slots().size()).is_equal(2)
	assert_bool(FileAccess.file_exists(FOLDER.path_join("mine.json.before-cloud"))).is_true()


## Nothing is written when the cloud cannot be read, holds something else, or the player changed.
func test_nothing_is_written_when_in_doubt() -> void:
	var cloud := FakeCloud.new()
	var sync := _sync(_store("mine.json", ["Cyber Shogun"]), cloud)
	cloud.reachable = false
	assert_int(await sync.sync_async("p1", true)).is_equal(CloudSync.Result.FAILED)
	cloud.reachable = true
	cloud.text = "not a save"
	assert_int(await sync.sync_async("p1", true)).is_equal(CloudSync.Result.FAILED)
	assert_str(cloud.text).is_equal("not a save")
	cloud.text = ""
	cloud.player = "p2"
	assert_int(await sync.sync_async("p1", true)).is_equal(CloudSync.Result.FAILED)
	assert_str(cloud.text).is_empty()
