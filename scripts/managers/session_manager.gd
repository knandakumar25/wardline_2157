extends Node
## Campaign save slots and account settings (autoload; no class_name, because a global class named
## like an autoload hides the autoload).
##
## Since 2026-12-16 saves are local: [SaveStore] keeps them in one file on this computer
## ([LocalSaveStore]), and there is no sign-in. At start-up the local player's settings documents
## and slot list are loaded into memory ([AccountDocs]), and [signal account_loaded] fires so
## settings, key bindings, prompt style and operative progression can re-apply. Failures are
## reported in [member last_storage_error]; nothing is written elsewhere.
##
## Every method is synchronous (the C# version returned Tasks and had blocking aliases). The
## snake_case method names are the ones the menus already used.

## Raised after the account's data loaded (true) or after sign-out (false).
signal account_loaded(signed_in: bool)

## Most recent save failure, in player-safe words; empty after a success.
var last_storage_error: String = ""
## The selected campaign slot id, or -1 for none (direct scene play saves nothing).
var current_session_id: int = -1
## The selected slot's summary in the dictionary shape the menus use (id, character,
## current_level, ...).
var current_session_data: Dictionary = {}

## Slot summaries from the last load, for the synchronous Continue check.
var _slots: Array[SaveStore.SaveSlot] = []


## True when the player is ready and their account data has loaded.
var account_ready: bool:
	get:
		return not AuthManager.current_user.is_empty() and AccountDocs.loaded


## Follows start-up of the local player (AuthManager loads earlier, so connect once the tree is up).
func _ready() -> void:
	_connect_auth.call_deferred()


## Connects to AuthManager's profile signal.
func _connect_auth() -> void:
	if not AuthManager.profile_updated.is_connected(_on_auth_changed):
		AuthManager.profile_updated.connect(_on_auth_changed)


## Stops following sign-in changes.
func _exit_tree() -> void:
	if AuthManager and AuthManager.profile_updated.is_connected(_on_auth_changed):
		AuthManager.profile_updated.disconnect(_on_auth_changed)


## Loads the account after sign-in; clears everything after sign-out.
func _on_auth_changed() -> void:
	if not AuthManager.current_user.is_empty():
		load_account()
	else:
		AccountDocs.clear()
		_slots = []
		current_session_id = -1
		current_session_data = {}
		if is_inside_tree():
			account_loaded.emit(false)


## Fetches the account's documents and slot list. Returns false (and sets [member
## last_storage_error]) when the store cannot be read.
func load_account() -> bool:
	var store := SaveStore.current()
	store.last_error = ""
	var docs := store.get_account_docs()
	var slots := store.list_slots()
	if not store.last_error.is_empty():
		last_storage_error = store.last_error
		push_error("SessionManager: account load failed (%s)." % store.last_error)
		return false
	AccountDocs.replace_all(docs)
	_slots = slots
	last_storage_error = ""
	if is_inside_tree():
		account_loaded.emit(true)
	return true


## The dictionary shape the menus use for one slot.
static func _row_of(slot: SaveStore.SaveSlot) -> Dictionary:
	return {"id": slot.id, "character": slot.character, "current_level": slot.current_level,
		"total_score": mini(slot.total_score, 2147483647), "collectables": slot.collectables,
		"created_at": slot.created_at, "last_played": slot.last_played}


## Records the store's failure (or a generic message) and logs it without details that could leak
## tokens.
func _fail(store: SaveStore, action: String) -> void:
	last_storage_error = store.last_error if not store.last_error.is_empty() else "The save service could not be reached. Retry."
	push_error("SessionManager: %s failed." % action)


## Creates a campaign slot and selects it; returns -1 on failure.
func create_new_session(character_name: String) -> int:
	var store := SaveStore.current()
	store.last_error = ""
	var slot := store.create_slot(character_name)
	if slot == null:
		_fail(store, "creating a campaign")
		return -1
	_slots.insert(0, slot)
	current_session_id = slot.id
	current_session_data = _row_of(slot)
	last_storage_error = ""
	return slot.id


## Lists the campaigns, newest first, as menu dictionaries; returns an empty array on failure.
func get_all_sessions() -> Array:
	var result: Array = []
	var store := SaveStore.current()
	store.last_error = ""
	var slots := store.list_slots()
	if not store.last_error.is_empty():
		_fail(store, "listing campaigns")
		return result
	_slots = slots
	for slot in _slots:
		result.append(_row_of(slot))
	last_storage_error = ""
	return result


## Loads one campaign summary by id; returns an empty dictionary when absent or unavailable.
func get_session(session_id: int) -> Dictionary:
	var store := SaveStore.current()
	store.last_error = ""
	var snapshot := store.get_slot(session_id)
	if snapshot == null:
		if not store.last_error.is_empty():
			_fail(store, "reading a campaign")
		return {}
	return _row_of(snapshot.slot)


## Selects an existing campaign. Its last-played time updates with its next save.
func load_session(session_id: int) -> bool:
	var data := get_session(session_id)
	if data.is_empty():
		return false
	current_session_id = session_id
	current_session_data = data
	return true


## Adds score and collectibles while advancing the saved mission (never lowers it), as one commit.
func update_session(session_id: int, level: int, score_increment: int, collectables_increment: int) -> void:
	var plan := func(snapshot: SaveStore.SlotSnapshot) -> SaveStore.SlotCommit:
		var request := SaveStore.SlotCommit.new(snapshot.slot.revision)
		request.level_at_least = clampi(level, 1, 99)
		request.score_add = maxi(0, score_increment)
		request.collectables_add = maxi(0, collectables_increment)
		return request
	var result := SlotTransaction.run(SaveStore.current(), session_id, plan)
	if result.outcome == SaveStore.CommitOutcome.COMMITTED or result.outcome == SaveStore.CommitOutcome.ALREADY_COMMITTED:
		last_storage_error = ""
		if session_id == current_session_id and result.snapshot != null:
			current_session_data = _row_of(result.snapshot.slot)
	else:
		last_storage_error = result.error if not result.error.is_empty() else "The campaign could not be saved. Retry."


## Kept for older callers: a slot's last-played time now updates with every save.
func update_last_played(_session_id: int) -> void:
	pass


## Deletes one campaign and clears the selection if it was selected.
func delete_session(session_id: int) -> void:
	var store := SaveStore.current()
	store.last_error = ""
	store.delete_slot(session_id)
	if not store.last_error.is_empty():
		_fail(store, "deleting a campaign")
		return
	_slots = _slots.filter(func(slot: SaveStore.SaveSlot) -> bool: return slot.id != session_id)
	if session_id == current_session_id:
		current_session_id = -1
		current_session_data = {}
	last_storage_error = ""


## Deletes all campaigns and clears the selection.
func delete_all_sessions() -> void:
	var store := SaveStore.current()
	store.last_error = ""
	store.delete_all_slots()
	if not store.last_error.is_empty():
		_fail(store, "deleting campaigns")
		return
	_slots = []
	current_session_id = -1
	current_session_data = {}
	last_storage_error = ""


## True when the account has campaigns (from the last load; no disk read).
func has_sessions() -> bool:
	return account_ready and not _slots.is_empty()


## Formats a saved ISO timestamp to minute precision for the menu.
func format_datetime(datetime_str: String) -> String:
	if datetime_str.is_empty():
		return "Unknown"
	var formatted := datetime_str.replace("T", " ")
	var parts := formatted.split(":")
	return parts[0] + ":" + parts[1] if parts.size() >= 2 else formatted


## An account settings document; empty before the account loads or when the text is not JSON.
func read_state(key: String) -> Dictionary:
	var text := AccountDocs.get_doc(key) if AccountDocs.has(key) else "{}"
	var parsed: Variant = JSON.parse_string(text)
	if parsed is Dictionary:
		return parsed
	push_error("Account settings could not be read.")
	return {}


## Saves an account settings document: the cache updates at once and the stored copy is written.
## Returns false when no account is loaded (nothing is written anywhere).
func write_state(key: String, value: Dictionary) -> bool:
	return write_state_json(key, JSON.stringify(value))


## Like [method write_state], for callers that already hold JSON text.
func write_state_json(key: String, json: String) -> bool:
	if not account_ready:
		return false
	AccountDocs.set_doc(key, json)
	var store := SaveStore.current()
	store.last_error = ""
	store.put_account_doc(key, json)
	if store.last_error.is_empty():
		last_storage_error = ""
	else:
		_fail(store, "saving %s" % key)
	return true


## Test hook: routes every save through a fresh in-memory store with the server's commit rules, so
## tests never touch the player's real saves. Pair with [method use_service_store].
func use_in_memory_store_for_tests() -> void:
	SaveStore.set_current(InMemorySaveStore.new())


## Test hook: restores the real local file store.
func use_service_store() -> void:
	SaveStore.set_current(LocalSaveStore.open_default())
