class_name CloudSync
extends RefCounted
## Keeps one signed-in player's saves (campaigns, settings and progression) the same on this computer and in
## EOS Player Data Storage. The local file stays the working copy and the offline copy.
##
## It remembers what both sides last agreed on (its hash and whose account it was, in a small file beside the
## saves). Only one side changed since then: that side is copied over the other. Both changed, or there is no
## agreement to compare with and both hold something: the player is asked. Whatever is replaced is kept as a
## file on this computer.

## What [method decide] says to do.
enum Action { NOTHING, UPLOAD, DOWNLOAD, ASK }
## What a sync did. WAITING: the cloud copy is newer but the saves cannot be swapped now, or a sync is running.
enum Result { IN_SYNC, UPLOADED, DOWNLOADED, CONFLICT, WAITING, FAILED }

## True while a sync or a choice is running.
var busy := false
## Empty, or what the player has to choose between: {"local": summary, "cloud": summary}, each summary being
## {"campaigns": int, "last_played": String}.
var conflict := {}

var _store: LocalSaveStore
## Has player_id(), load_cloud_async() -> {"ok", "text"} and save_cloud_async(text) -> bool.
var _remote: Object
var _state_path: String


## [param remote] is the EOS backend, or a fake in tests.
func _init(store: LocalSaveStore, remote: Object, state_path: String) -> void:
	_store = store
	_remote = remote
	_state_path = state_path


## Removes the record of the last agreement and the kept cloud copy (account deletion).
static func forget(state_path: String) -> void:
	for path: String in [state_path, state_path.get_base_dir().path_join("cloud-replaced.json")]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)


## The rule, from hashes of the three versions ("" means none). [param local_empty] means this computer has no
## campaign. An empty computer never overwrites the cloud without asking: it may have lost its file.
static func decide(local: String, cloud: String, base: String, local_empty: bool) -> Action:
	if cloud.is_empty():
		return Action.NOTHING if local_empty else Action.UPLOAD
	if local == cloud:
		return Action.NOTHING
	if local_empty:
		return Action.ASK if cloud == base else Action.DOWNLOAD
	if cloud == base:
		return Action.UPLOAD
	if local == base:
		return Action.DOWNLOAD
	return Action.ASK


## [param text] as this game version writes it, so that equal saves compare equal; "" when it is not a save.
static func canonical(text: String) -> String:
	var store := InMemorySaveStore.new()
	return store.export_json() if store.import_json(text) else ""


## Campaign count and latest play time of a save text.
static func summary(text: String) -> Dictionary:
	var store := InMemorySaveStore.new()
	store.import_json(text)
	var slots := store.list_slots()
	return {"campaigns": slots.size(), "last_played": "" if slots.is_empty() else slots[0].last_played}


## True when this computer changed since it last agreed with [param account]'s cloud copy. Reads no network.
func local_changed(account: String) -> bool:
	return canonical(_store.export_data()).sha256_text() != _base_for(account)


## Brings both sides together for [param account]. [param may_replace_local] is false while a mission is
## running, when the saves must not change under the player.
func sync_async(account: String, may_replace_local: bool) -> Result:
	if busy:
		return Result.WAITING
	busy = true
	var result := await _sync(account, may_replace_local)
	busy = false
	return result


## Applies the player's choice after a CONFLICT: the cloud copy, or this computer's.
func resolve_async(account: String, keep_cloud: bool) -> Result:
	if busy:
		return Result.WAITING
	busy = true
	var result := await _resolve(account, keep_cloud)
	busy = false
	return result


## The body of [method sync_async].
func _sync(account: String, may_replace_local: bool) -> Result:
	var fetched: Dictionary = await _fetch(account)
	if not fetched["ok"]:
		return Result.FAILED
	var cloud: String = fetched["text"]
	var local := canonical(_store.export_data())
	var action := decide(_hash(local), _hash(cloud), _base_for(account), _store.list_slots().is_empty())
	if action != Action.ASK:
		conflict = {}
	match action:
		Action.UPLOAD:
			return await _upload(account, local)
		Action.DOWNLOAD:
			return _download(account, cloud) if may_replace_local else Result.WAITING
		Action.ASK:
			conflict = {"local": summary(local), "cloud": summary(cloud)}
			return Result.CONFLICT
	if local == cloud:
		_remember(account, local)
	return Result.IN_SYNC


## The body of [method resolve_async].
func _resolve(account: String, keep_cloud: bool) -> Result:
	var fetched: Dictionary = await _fetch(account)
	if not fetched["ok"] or str(fetched["text"]).is_empty():
		return Result.FAILED
	var cloud: String = fetched["text"]
	var result: Result
	if keep_cloud:
		result = _download(account, cloud)
	else:
		_keep_replaced_cloud(cloud)
		result = await _upload(account, canonical(_store.export_data()))
	if result != Result.FAILED:
		conflict = {}
	return result


## The cloud copy in canonical form ("" when there is none). Not ok when it cannot be read, is not a save, or
## the logged-in player changed meanwhile; nothing may be written then.
func _fetch(account: String) -> Dictionary:
	var reply: Dictionary = await _remote.load_cloud_async()
	if not reply["ok"] or _remote.player_id() != account:
		return {"ok": false, "text": ""}
	var text: String = reply["text"]
	if text.is_empty():
		return {"ok": true, "text": ""}
	var readable := canonical(text)
	return {"ok": not readable.is_empty(), "text": readable}


## Writes [param text] to the cloud.
func _upload(account: String, text: String) -> Result:
	if _remote.player_id() != account or not await _remote.save_cloud_async(text):
		return Result.FAILED
	_remember(account, text)
	return Result.UPLOADED


## Replaces this computer's saves with [param text]; the store keeps the file it replaces.
func _download(account: String, text: String) -> Result:
	if not _store.replace_data(text):
		return Result.FAILED
	_remember(account, text)
	return Result.DOWNLOADED


## Hash of a save text; "" for no save.
static func _hash(text: String) -> String:
	return "" if text.is_empty() else text.sha256_text()


## The agreed hash for [param account], or "" when the last agreement was another player's or there is none.
func _base_for(account: String) -> String:
	var data: Variant = JSON.parse_string(FileAccess.get_file_as_string(_state_path)) \
			if FileAccess.file_exists(_state_path) else null
	if data is Dictionary and data.get("account") == account:
		return str(data.get("hash", ""))
	return ""


## Records that both sides now hold [param text].
func _remember(account: String, text: String) -> void:
	_write(_state_path, JSON.stringify({"account": account, "hash": _hash(text)}))


## Keeps the cloud copy that is about to be overwritten.
func _keep_replaced_cloud(text: String) -> void:
	_write(_state_path.get_base_dir().path_join("cloud-replaced.json"), text)


## Writes a small text file; a failure only costs a repeated comparison or a backup.
static func _write(path: String, text: String) -> void:
	DirAccess.make_dir_recursive_absolute(path.get_base_dir())
	var file := FileAccess.open(path, FileAccess.WRITE)
	if file == null:
		push_warning("Cloud saves: could not write %s." % path)
		return
	file.store_string(text)
