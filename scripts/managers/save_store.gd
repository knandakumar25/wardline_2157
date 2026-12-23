class_name SaveStore
extends RefCounted
## Per-account save storage contract plus the plain data types it passes around.
##
## The game calculates rewards and world state; a store keeps them per account with all-or-nothing
## commits, retry-safe receipts and revision conflicts. This file is both the base class every store
## extends and the home of the shared types ([SaveSlot], [SlotDoc], [SlotSnapshot], [SlotDocWrite],
## [SlotCommit], [CommitResult]). Every method is synchronous: the stores are local files, so there
## is nothing to wait for (the C# version returned Tasks). Callers may still [code]await[/code] a
## result; awaiting a plain value returns at once.
##
## A read that fails (only possible for a test store set [code]offline[/code]) returns null or an
## empty result and records the reason in [member last_error]; commits report failure through
## [CommitResult] instead.

## What happened to a commit.
enum CommitOutcome {
	COMMITTED,
	ALREADY_COMMITTED,
	REVISION_CONFLICT,
	RECEIPT_MISMATCH,
	SCHEMA_NEWER,
	NOT_FOUND,
	NOT_SIGNED_IN,
	FAILED,
}


## One campaign save slot as it is stored (2026-11-18: saves belong to accounts).
class SaveSlot:
	var id: int = 0
	var character: String = ""
	var current_level: int = 1
	var total_score: int = 0
	var collectables: int = 0
	var created_at: String = ""
	var last_played: String = ""
	var revision: int = 0

	## Creates a slot row.
	func _init(p_id: int = 0, p_character: String = "", p_current_level: int = 1, p_total_score: int = 0,
			p_collectables: int = 0, p_created_at: String = "", p_last_played: String = "", p_revision: int = 0) -> void:
		id = p_id
		character = p_character
		current_level = p_current_level
		total_score = p_total_score
		collectables = p_collectables
		created_at = p_created_at
		last_played = p_last_played
		revision = p_revision

	## Returns an independent copy, so a snapshot never shares state with the store.
	func duplicate_row() -> SaveSlot:
		return SaveSlot.new(id, character, current_level, total_score, collectables, created_at, last_played, revision)

	## Converts to the file format (PascalCase keys, the same layout the C# version wrote).
	func to_file() -> Dictionary:
		return {"Id": id, "Character": character, "CurrentLevel": current_level, "TotalScore": total_score,
			"Collectables": collectables, "CreatedAt": created_at, "LastPlayed": last_played, "Revision": revision}

	## Builds a slot from the file format; missing or mistyped fields fall back to defaults.
	static func from_file(row: Dictionary) -> SaveSlot:
		return SaveSlot.new(int(row.get("Id", 0)), str(row.get("Character", "")), int(row.get("CurrentLevel", 1)),
			int(row.get("TotalScore", 0)), int(row.get("Collectables", 0)), str(row.get("CreatedAt", "")),
			str(row.get("LastPlayed", "")), int(row.get("Revision", 0)))


## One stored document of a slot: its schema version and JSON text.
class SlotDoc:
	var schema_version: int = 1
	var json: String = ""

	## Creates a document.
	func _init(p_schema_version: int = 1, p_json: String = "") -> void:
		schema_version = p_schema_version
		json = p_json


## A slot with every document it holds (keys "world", "world:<city>", "progression").
class SlotSnapshot:
	var slot: SaveSlot
	## document key -> [SlotDoc]
	var docs: Dictionary = {}

	## Creates a snapshot.
	func _init(p_slot: SaveSlot = null, p_docs: Dictionary = {}) -> void:
		slot = p_slot
		docs = p_docs

	## The JSON of one document, or "" when the slot has none under that key; check [method has_doc]
	## to tell an empty document from a missing one.
	func json(key: String) -> String:
		return docs[key].json if docs.has(key) else ""

	## True when the slot holds a document under [param key].
	func has_doc(key: String) -> bool:
		return docs.has(key)


## One document to write in a commit.
class SlotDocWrite:
	var key: String
	var json: String
	var schema_version: int

	## Creates a document write.
	func _init(p_key: String, p_json: String, p_schema_version: int = 1) -> void:
		key = p_key
		json = p_json
		schema_version = p_schema_version


## One all-or-nothing write to a slot. [member expect_revision] is the revision that was read; a
## [member token] with its receipt makes the commit safe to retry. Fields left at their "unset"
## value (empty string, -1) are not applied.
class SlotCommit:
	var expect_revision: int = 0
	## Retry token; "" for none.
	var token: String = ""
	var receipt_kind: String = ""
	## Receipt JSON text; "" for none (stored as "null").
	var receipt_json: String = ""
	## New active character; "" keeps the current one.
	var character: String = ""
	## Raises current_level to at least this value; -1 leaves it alone.
	var level_at_least: int = -1
	## Added to the total score; 0 adds nothing.
	var score_add: int = 0
	## Added to the collectables count.
	var collectables_add: int = 0
	## Array of [SlotDocWrite].
	var docs: Array = []

	## Creates a commit expecting [param p_expect_revision].
	func _init(p_expect_revision: int = 0) -> void:
		expect_revision = p_expect_revision


## A commit's outcome and, where the store sent one, the slot as it now stands.
class CommitResult:
	var outcome: CommitOutcome = CommitOutcome.FAILED
	var snapshot: SlotSnapshot = null
	var error: String = ""

	## Creates a result.
	func _init(p_outcome: CommitOutcome = CommitOutcome.FAILED, p_snapshot: SlotSnapshot = null, p_error: String = "") -> void:
		outcome = p_outcome
		snapshot = p_snapshot
		error = p_error


## Why the last failed read failed ("" when none has failed). Set by stores that can fail.
var last_error: String = ""
## True when the failed read was because the player is not signed in.
var last_error_not_signed_in: bool = false

## The store the game uses; tests replace it with an [InMemorySaveStore].
static var _current: SaveStore = null


## The active store: the local file store ([LocalSaveStore]) unless a test installed another.
static func current() -> SaveStore:
	if _current == null:
		_current = LocalSaveStore.open_default()
	return _current


## Installs [param store] as the active store (tests), or clears it with null.
static func set_current(store: SaveStore) -> void:
	_current = store


## The player's slots ([SaveSlot]), most recently played first.
func list_slots() -> Array[SaveSlot]:
	return []


## Creates a slot starting with the given operative.
func create_slot(_character: String) -> SaveSlot:
	return null


## A slot with its documents, or null when it does not exist for this player (or the read failed;
## see [member last_error]).
func get_slot(_slot_id: int) -> SlotSnapshot:
	return null


## Applies one all-or-nothing commit.
func commit(_slot_id: int, _commit: SlotCommit) -> CommitResult:
	return CommitResult.new(CommitOutcome.FAILED, null, "Not implemented.")


## Deletes one slot; false when it did not exist.
func delete_slot(_slot_id: int) -> bool:
	return false


## Deletes all of the player's slots and returns how many.
func delete_all_slots() -> int:
	return 0


## The player's account documents (settings, key bindings, prompt style, operative progression) as
## key to JSON text.
func get_account_docs() -> Dictionary:
	return {}


## Replaces one account document.
func put_account_doc(_key: String, _json: String) -> void:
	pass
