class_name InMemorySaveStore
extends SaveStore
## In-memory store with the same commit rules as the old server (ownership is implicit: one
## player). Used by tests, by direct scene play in the editor, and as the engine of
## [LocalSaveStore], which writes its state to disk. Commits run one at a time because every call is
## synchronous.

## One slot with its documents and commit receipts.
class Slot:
	var row: SaveStore.SaveSlot
	## document key -> [SaveStore.SlotDoc]
	var docs: Dictionary = {}
	## token -> {"kind": String, "json": String}
	var receipts: Dictionary = {}

## slot id -> [Slot]
var _slots: Dictionary = {}
## account document key -> JSON text.
var _account: Dictionary = {}
var _next_id: int = 1
## When true every call fails as if the service were unreachable (outage tests).
var offline: bool = false


## Records the outage reason and returns true when the store is [member offline].
func _fail_if_offline() -> bool:
	if offline:
		last_error = "The save service could not be reached."
		last_error_not_signed_in = false
	return offline


## A sortable UTC timestamp with millisecond precision, so commits in the same second still order.
static func _now() -> String:
	var unix := Time.get_unix_time_from_system()
	return "%s.%03dZ" % [Time.get_datetime_string_from_unix_time(int(unix)), int(fmod(unix, 1.0) * 1000.0)]


## Copies a slot so callers never share state with the store.
static func _snap(slot: Slot) -> SaveStore.SlotSnapshot:
	var docs := {}
	for key in slot.docs:
		docs[key] = SaveStore.SlotDoc.new(slot.docs[key].schema_version, slot.docs[key].json)
	return SaveStore.SlotSnapshot.new(slot.row.duplicate_row(), docs)


## The slots, most recently played first (ties broken by newest id).
func list_slots() -> Array[SaveStore.SaveSlot]:
	var rows: Array[SaveStore.SaveSlot] = []
	if _fail_if_offline():
		return rows
	for slot in _slots.values():
		rows.append(slot.row.duplicate_row())
	rows.sort_custom(func(a: SaveStore.SaveSlot, b: SaveStore.SaveSlot) -> bool:
		if a.last_played != b.last_played:
			return a.last_played > b.last_played
		return a.id > b.id)
	return rows


## Creates a slot starting with the given operative.
func create_slot(character: String) -> SaveStore.SaveSlot:
	if _fail_if_offline():
		return null
	var stamp := _now()
	var row := SaveStore.SaveSlot.new(_next_id, character, 1, 0, 0, stamp, stamp, 0)
	_next_id += 1
	var slot := Slot.new()
	slot.row = row
	_slots[row.id] = slot
	return row.duplicate_row()


## A slot with its documents, or null when it does not exist.
func get_slot(slot_id: int) -> SaveStore.SlotSnapshot:
	if _fail_if_offline():
		return null
	return _snap(_slots[slot_id]) if _slots.has(slot_id) else null


## Applies one all-or-nothing commit using the server's rules: receipt check first, then the
## revision check, then the schema check, then every change at once.
func commit(slot_id: int, commit_request: SaveStore.SlotCommit) -> SaveStore.CommitResult:
	if offline:
		return SaveStore.CommitResult.new(SaveStore.CommitOutcome.FAILED, null, "The save service could not be reached.")
	if not _slots.has(slot_id):
		return SaveStore.CommitResult.new(SaveStore.CommitOutcome.NOT_FOUND)
	var slot: Slot = _slots[slot_id]
	# Receipts are checked before the revision, as on the server.
	if not commit_request.token.is_empty() and slot.receipts.has(commit_request.token):
		var receipt: Dictionary = slot.receipts[commit_request.token]
		if receipt["kind"] == commit_request.receipt_kind and _json_equal(receipt["json"], commit_request.receipt_json):
			return SaveStore.CommitResult.new(SaveStore.CommitOutcome.ALREADY_COMMITTED, _snap(slot))
		return SaveStore.CommitResult.new(SaveStore.CommitOutcome.RECEIPT_MISMATCH, null, "This token was already used for a different result.")
	if slot.row.revision != commit_request.expect_revision:
		return SaveStore.CommitResult.new(SaveStore.CommitOutcome.REVISION_CONFLICT, _snap(slot))
	for write in commit_request.docs:
		if slot.docs.has(write.key) and slot.docs[write.key].schema_version > write.schema_version:
			return SaveStore.CommitResult.new(SaveStore.CommitOutcome.SCHEMA_NEWER, null, "Document %s was saved by a newer game version." % write.key)
	for write in commit_request.docs:
		slot.docs[write.key] = SaveStore.SlotDoc.new(write.schema_version, write.json)
	if not commit_request.character.is_empty():
		slot.row.character = commit_request.character
	if commit_request.level_at_least >= 0:
		slot.row.current_level = maxi(slot.row.current_level, commit_request.level_at_least)
	slot.row.total_score += commit_request.score_add
	slot.row.collectables += commit_request.collectables_add
	slot.row.last_played = _now()
	slot.row.revision += 1
	if not commit_request.token.is_empty():
		slot.receipts[commit_request.token] = {"kind": commit_request.receipt_kind,
			"json": commit_request.receipt_json if not commit_request.receipt_json.is_empty() else "null"}
	return SaveStore.CommitResult.new(SaveStore.CommitOutcome.COMMITTED, _snap(slot))


## Serialises every slot, receipt and account document to one JSON text, for [LocalSaveStore]. The
## layout (PascalCase keys) is the one the C# version wrote, so existing save files still load.
func export_json() -> String:
	var slots: Array = []
	for slot in _slots.values():
		var docs := {}
		for key in slot.docs:
			docs[key] = {"SchemaVersion": slot.docs[key].schema_version, "Json": slot.docs[key].json}
		var receipts := {}
		for token in slot.receipts:
			receipts[token] = [slot.receipts[token]["kind"], slot.receipts[token]["json"]]
		slots.append({"Row": slot.row.to_file(), "Docs": docs, "Receipts": receipts})
	return JSON.stringify({"NextId": _next_id, "Slots": slots, "Account": _account})


## Replaces the store's contents with a text made by [method export_json]. Returns false (leaving
## the store unchanged) when the text is not valid.
func import_json(json: String) -> bool:
	var parser := JSON.new()
	if parser.parse(json) != OK or not parser.data is Dictionary:
		return false
	var file: Dictionary = parser.data
	var slots: Dictionary = {}
	var next_id := maxi(1, int(file.get("NextId", 1)))
	for entry in file.get("Slots", []):
		if not entry is Dictionary or not entry.get("Row") is Dictionary:
			return false
		var slot := Slot.new()
		slot.row = SaveStore.SaveSlot.from_file(entry["Row"])
		for key in entry.get("Docs", {}):
			var doc: Dictionary = entry["Docs"][key]
			slot.docs[key] = SaveStore.SlotDoc.new(int(doc.get("SchemaVersion", 1)), str(doc.get("Json", "")))
		for token in entry.get("Receipts", {}):
			var pair: Array = entry["Receipts"][token]
			slot.receipts[token] = {"kind": str(pair[0]), "json": str(pair[1])}
		slots[slot.row.id] = slot
		next_id = maxi(next_id, slot.row.id + 1)
	_slots = slots
	_next_id = next_id
	_account = {}
	for key in file.get("Account", {}):
		_account[key] = str(file["Account"][key])
	return true


## JSON equality by content (property order and spacing ignored), like PostgreSQL jsonb.
static func _json_equal(a: String, b: String) -> bool:
	return _parse_or_null(a if not a.is_empty() else "null") == _parse_or_null(b if not b.is_empty() else "null")


## Parses JSON text to a value; invalid text becomes null.
static func _parse_or_null(text: String) -> Variant:
	var parser := JSON.new()
	return parser.data if parser.parse(text) == OK else null


## Deletes one slot; false when it did not exist.
func delete_slot(slot_id: int) -> bool:
	if _fail_if_offline():
		return false
	return _slots.erase(slot_id)


## Deletes all of the player's slots and returns how many.
func delete_all_slots() -> int:
	if _fail_if_offline():
		return 0
	var count := _slots.size()
	_slots.clear()
	return count


## The player's account documents as key to JSON text.
func get_account_docs() -> Dictionary:
	if _fail_if_offline():
		return {}
	return _account.duplicate()


## Replaces one account document.
func put_account_doc(key: String, json: String) -> void:
	if _fail_if_offline():
		return
	_account[key] = json
