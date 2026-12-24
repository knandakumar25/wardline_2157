class_name LocalSaveStore
extends SaveStore
## The game's save store since 2026-12-16: every campaign slot and account document lives in one
## JSON file on this computer ([code]user://saves/local/saves.json[/code]). There is no sign-in, no
## network and no cloud copy.
##
## It applies the same commit rules as the old server by delegating to an [InMemorySaveStore], then
## writes the whole state to disk after every change that succeeds. The file is written to a
## temporary name and moved over the old one, so a crash during a write leaves the previous file
## intact. If the file cannot be read at start-up it is renamed to [code]saves.json.corrupt[/code]
## (never deleted) and the game starts with an empty store.
##
## The file is signed with an HMAC (key shipped in the game), which shows accidental damage and
## casual edits, not a determined cheat. Each write keeps the file before it as
## [code]saves.json.bak[/code]; when the main file is unreadable or its signature does not match,
## the backup is tried before the game gives up and starts empty.
##
## File layout (unchanged from the C# version, so existing saves load): a JSON object
## [code]{"hmac": base64, "data": text}[/code] where data is [method InMemorySaveStore.export_json].

## HMAC key; it ships with the game, so the signature only reveals damage and casual edits.
const SIGNING_KEY := "wardline-2157-local-saves-v1"

var _inner := InMemorySaveStore.new()
var _path: String
## Called with a message when something goes wrong. Tests pass their own.
var _log: Callable


## Opens the store at [param path] (an operating-system path or a user:// path), loading it if the
## file exists. [param log] receives problem messages; it defaults to the engine error log.
func _init(path: String = "", log: Callable = Callable()) -> void:
	_path = path
	_log = log if log.is_valid() else Callable(self, "_default_log")
	if not path.is_empty():
		_load()


## Opens the store in the player's Godot user-data folder (user://saves/local/saves.json).
static func open_default() -> LocalSaveStore:
	return LocalSaveStore.new(ProjectSettings.globalize_path("user://saves/local/saves.json"))


## Default problem reporter: the engine error log.
func _default_log(message: String) -> void:
	push_error(message)


## Reads the file into memory. A missing file means a new player. A file that cannot be read or
## whose signature is wrong is set aside as .corrupt, and the backup from the previous write is
## tried instead.
func _load() -> void:
	if not FileAccess.file_exists(_path) and not FileAccess.file_exists(_path + ".bak"):
		return
	if _try_read(_path):
		return
	if FileAccess.file_exists(_path):
		_log.call("LocalSaveStore: %s is damaged or was edited; keeping it as .corrupt and trying the backup." % _path)
		# rename_absolute replaces an existing .corrupt; failure leaves the file where it is.
		DirAccess.rename_absolute(_path, _path + ".corrupt")
	if not _try_read(_path + ".bak"):
		_log.call("LocalSaveStore: no usable backup; starting with an empty store.")


## Reads and checks one signed file into the in-memory store; false when missing, unreadable or the
## signature is wrong.
func _try_read(file: String) -> bool:
	if not FileAccess.file_exists(file):
		return false
	var parser := JSON.new()
	if parser.parse(FileAccess.get_file_as_string(file)) != OK or not parser.data is Dictionary:
		return false
	var wrapper: Dictionary = parser.data
	if not wrapper.get("data") is String or not wrapper.get("hmac") is String:
		return false
	if not _signatures_match(sign_data(wrapper["data"]), wrapper["hmac"]):
		return false
	return _inner.import_json(wrapper["data"])


## HMAC-SHA256 of the saved text, base64.
static func sign_data(data: String) -> String:
	var digest := Crypto.new().hmac_digest(HashingContext.HASH_SHA256, SIGNING_KEY.to_utf8_buffer(), data.to_utf8_buffer())
	return Marshalls.raw_to_base64(digest)


## Compares two signatures without stopping at the first difference.
static func _signatures_match(a: String, b: String) -> bool:
	var left := a.to_utf8_buffer()
	var right := b.to_utf8_buffer()
	if left.size() != right.size():
		return false
	var difference := 0
	for i in left.size():
		difference |= left[i] ^ right[i]
	return difference == 0


## Writes the current state to disk through a temporary file. Failures are logged, never thrown
## into gameplay.
func _save() -> void:
	var data := _inner.export_json()
	var json := JSON.stringify({"hmac": sign_data(data), "data": data})
	var directory := _path.get_base_dir()
	if DirAccess.make_dir_recursive_absolute(directory) != OK and not DirAccess.dir_exists_absolute(directory):
		_log.call("LocalSaveStore: could not write %s (no folder)." % _path)
		return
	var temp := _path + ".tmp"
	var handle := FileAccess.open(temp, FileAccess.WRITE)
	if handle == null:
		_log.call("LocalSaveStore: could not write %s (error %d)." % [_path, FileAccess.get_open_error()])
		return
	handle.store_string(json)
	handle.close()
	# The file before this write becomes the backup; the new file replaces it.
	if FileAccess.file_exists(_path):
		DirAccess.copy_absolute(_path, _path + ".bak")
	if DirAccess.rename_absolute(temp, _path) != OK:
		_log.call("LocalSaveStore: could not replace %s." % _path)


## The whole store as text, which is what cloud saves hold.
func export_data() -> String:
	return _inner.export_json()


## Replaces everything with [param data] (a cloud copy) and saves. The file it replaces is kept as
## [code]saves.json.before-cloud[/code]. Returns false, changing nothing, when the text is not a save.
func replace_data(data: String) -> bool:
	if not InMemorySaveStore.new().import_json(data):
		return false
	if FileAccess.file_exists(_path):
		DirAccess.copy_absolute(_path, _path + ".before-cloud")
	_inner.import_json(data)
	_save()
	return true


## Erases every save on this computer, with all the copies kept beside it (account deletion).
func wipe() -> void:
	_inner = InMemorySaveStore.new()
	for suffix: String in ["", ".bak", ".tmp", ".corrupt", ".before-cloud", ".before-cloud-test"]:
		if FileAccess.file_exists(_path + suffix):
			DirAccess.remove_absolute(_path + suffix)


## The slots, most recently played first.
func list_slots() -> Array[SaveStore.SaveSlot]:
	return _inner.list_slots()


## Creates a slot and saves.
func create_slot(character: String) -> SaveStore.SaveSlot:
	var slot := _inner.create_slot(character)
	_save()
	return slot


## A slot with its documents, or null.
func get_slot(slot_id: int) -> SaveStore.SlotSnapshot:
	return _inner.get_slot(slot_id)


## Applies a commit and saves when it was applied.
func commit(slot_id: int, commit_request: SaveStore.SlotCommit) -> SaveStore.CommitResult:
	var result := _inner.commit(slot_id, commit_request)
	if result.outcome == SaveStore.CommitOutcome.COMMITTED:
		_save()
	return result


## Deletes one slot and saves; false when it did not exist.
func delete_slot(slot_id: int) -> bool:
	var removed := _inner.delete_slot(slot_id)
	if removed:
		_save()
	return removed


## Deletes every slot and saves; returns how many were deleted.
func delete_all_slots() -> int:
	var count := _inner.delete_all_slots()
	if count > 0:
		_save()
	return count


## The account documents as key to JSON text.
func get_account_docs() -> Dictionary:
	return _inner.get_account_docs()


## Replaces one account document and saves.
func put_account_doc(key: String, json: String) -> void:
	_inner.put_account_doc(key, json)
	_save()
