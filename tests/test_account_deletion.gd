## Tests for account deletion with a fake EOS backend and temporary files; the player's saves are not touched.
## Nothing here proves that EOS deletes anything.
extends GdUnitTestSuite

const FOLDER := "user://test_account_deletion"


## EOS, in memory.
class FakeBackend:
	extends RefCounted
	var can_delete := true
	var deleted := false
	var signed_out := false

	## The logged-in player.
	func player_id() -> String:
		return "player-1"

	## Deletes the cloud save unless told to fail.
	func delete_cloud_async() -> bool:
		deleted = can_delete
		return can_delete

	## Signs out.
	func sign_out_async() -> bool:
		signed_out = true
		return true


## Removes the temporary files and restores the store.
func after_test() -> void:
	SaveStore.set_current(null)
	var folder := ProjectSettings.globalize_path(FOLDER)
	if not DirAccess.dir_exists_absolute(folder):
		return
	for file in DirAccess.get_files_at(folder):
		DirAccess.remove_absolute(folder.path_join(file))


## A signed-in achievements node on temporary files, with one campaign saved.
func _signed_in(backend: FakeBackend) -> Node:
	var store := LocalSaveStore.new(ProjectSettings.globalize_path(FOLDER.path_join("saves.json")))
	store.create_slot("Cyber Shogun")
	store.create_slot("Oceanus")
	SaveStore.set_current(store)
	var node: Node = auto_free(load("res://scripts/managers/achievements.gd").new())
	node.use_file_for_tests(FOLDER.path_join("achievements.json"))
	node._backend = backend
	node._connected = true
	node._signed_in = true
	FileAccess.open(FOLDER.path_join("cloud.json"), FileAccess.WRITE).store_string("{}")
	return node


## Deleting keeps this computer's saves unless asked to erase them.
func test_delete_keeping_local_saves() -> void:
	var backend := FakeBackend.new()
	var node := _signed_in(backend)
	assert_str(await node.delete_account_async(false)).is_equal("player-1")
	assert_bool(backend.deleted and backend.signed_out).is_true()
	assert_bool(FileAccess.file_exists(FOLDER.path_join("cloud.json"))).is_false()
	assert_int(SaveStore.current().list_slots().size()).is_equal(2)


## Erasing removes the save file and its backup.
func test_delete_erasing_local_saves() -> void:
	var node := _signed_in(FakeBackend.new())
	assert_str(await node.delete_account_async(true)).is_equal("player-1")
	assert_int(SaveStore.current().list_slots().size()).is_equal(0)
	assert_bool(FileAccess.file_exists(FOLDER.path_join("saves.json"))).is_false()
	assert_bool(FileAccess.file_exists(FOLDER.path_join("saves.json.bak"))).is_false()


## When the cloud save cannot be deleted, nothing else happens.
func test_failure_changes_nothing() -> void:
	var backend := FakeBackend.new()
	backend.can_delete = false
	var node := _signed_in(backend)
	assert_str(await node.delete_account_async(true)).is_empty()
	assert_bool(backend.signed_out).is_false()
	assert_int(SaveStore.current().list_slots().size()).is_equal(2)
