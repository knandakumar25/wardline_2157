class_name WorldStorage
extends RefCounted
## World persistence on the account's save slot. Each city's record is one slot document: Los Angeles
## is "world", any other city "world:<cityId>". Writes go through one all-or-nothing commit per action
## ([SlotTransaction]), so travel stores the departure, the arrival and Los Angeles' current-city
## marker together, and a conflicting save from elsewhere is recomputed, not lost. The pure helpers
## ([method travel_arrival], [method settle_return], [method read]) hold the rules and are shared with
## the settlement and quest code.
##
## GDScript has no exceptions, so operations that threw in C# return an error message instead: ""
## means success; otherwise the text is safe to show.


## Result of [method read_checked]: the record, or why it could not be read.
class ReadResult:
	var state: WorldSave = null
	var error: String = ""

	## Creates a result.
	func _init(p_state: WorldSave = null, p_error: String = "") -> void:
		state = p_state
		error = p_error


## Slot document key of a city's record: "world" for Los Angeles, "world:<id>" otherwise.
static func doc_key(city: WorldDefinition) -> String:
	return "world" if city == null or city == WorldCatalog.definition() else "world:%s" % city.id


## The old database key of a city's record (before saves moved to accounts). Kept as a pure helper
## for tests and tools that still reason about per-campaign keys.
static func state_key(session: int, city: WorldDefinition) -> String:
	return "world:%d" % session if city == null or city == WorldCatalog.definition() else "world:%d:%s" % [session, city.id]


## A city's record from a slot snapshot, with the reason on failure. A missing record is a success
## with a null state; a damaged record or one saved by a newer game version is an error, so callers
## cannot overwrite it with defaults.
static func read_checked(snapshot: SaveStore.SlotSnapshot, city: WorldDefinition = null) -> ReadResult:
	var key := doc_key(city)
	if not snapshot.docs.has(key):
		return ReadResult.new()
	var doc: SaveStore.SlotDoc = snapshot.docs[key]
	if doc.schema_version != 1:
		return ReadResult.new(null, "Unsupported world version.")
	var parsed: Variant = null
	if not doc.json.is_empty():
		var parser := JSON.new()
		if parser.parse(doc.json) == OK:
			parsed = parser.data
	var state := WorldSave.from_json_dict(parsed)
	if state == null or not state.valid():
		return ReadResult.new(null, "Invalid world state.")
	return ReadResult.new(state)


## Like [method read_checked] but returns only the record (null when missing or unreadable).
static func read(snapshot: SaveStore.SlotSnapshot, city: WorldDefinition = null) -> WorldSave:
	return read_checked(snapshot, city).state


## The document write for a record, or null when the record is invalid. The record's own identity
## picks the key, so a city can never overwrite Los Angeles.
static func write_doc(state: WorldSave) -> SaveStore.SlotDocWrite:
	if not state.valid():
		return null
	return SaveStore.SlotDocWrite.new(doc_key(CityRegistry.for_identity(state.world)), JSON.stringify(state.to_json_dict()))


## The safe post-mission arrival in Los Angeles, merged into the existing record so quests, choices,
## vehicles, the waypoint and the clock survive a mission. An absent or invalid record falls back to
## fresh defaults. Campaign missions always finish in Los Angeles.
static func settle_return(snapshot: SaveStore.SlotSnapshot, mission: int, operative: String) -> WorldSave:
	var fresh := WorldSave.after_mission(mission, operative)
	var existing := read(snapshot)
	if existing == null:
		return fresh
	var merged := existing.copy()
	merged.world = fresh.world
	merged.position = fresh.position
	merged.last_extraction = fresh.last_extraction
	merged.resume = "world"
	merged.mission = fresh.mission
	merged.operative = fresh.operative
	merged.active_vehicle = ""
	merged.current_city = ""
	return merged


## The store to use: the given one, or the game's current store.
static func _store(store: SaveStore) -> SaveStore:
	return store if store != null else SaveStore.current()


## Reads one campaign's Los Angeles record, filling unvisited campaigns at their latest safe mission
## terminal. Null when [param session] is not positive, or the campaign has no record and no progress.
static func load_record(session: int, progress: int, store: SaveStore = null, preferred_operative: String = "") -> WorldSave:
	if session <= 0:
		return null
	var snapshot := _store(store).get_slot(session)
	if snapshot == null:
		return null
	var record := read(snapshot)
	if record != null:
		return record
	if progress <= 1:
		return null
	return WorldSave.after_mission(progress - 1, preferred_operative if not preferred_operative.is_empty() else OperativeRoster.STARTER)


## Loads the record of the city the player is currently in. Los Angeles stores which city that is. A
## missing city record falls back to Los Angeles rather than stranding the player.
static func load_active(session: int, progress: int, store: SaveStore = null, preferred_operative: String = "") -> WorldSave:
	var home := load_record(session, progress, store, preferred_operative)
	if home == null or home.current_city.is_empty():
		return home
	var city := CityRegistry.by_id(home.current_city)
	if city == null or city == WorldCatalog.definition():
		return home
	var snapshot := _store(store).get_slot(session)
	var visit := read(snapshot, city) if snapshot != null else null
	if visit != null:
		return visit
	var fallback := home.copy()
	fallback.current_city = ""
	return fallback


## Saves one record and the slot's current operative in one commit; a conflict is retried on the
## newer slot. Returns "" on success, otherwise an error message.
static func save_record(session: int, state: WorldSave, store: SaveStore = null) -> String:
	if session <= 0 or not state.valid():
		return "An active campaign and valid world state are required."
	var write := write_doc(state)
	var result := SlotTransaction.run(_store(store), session,
		func(snapshot: SaveStore.SlotSnapshot) -> SaveStore.SlotCommit:
			var commit := SaveStore.SlotCommit.new(snapshot.slot.revision)
			commit.character = state.operative
			commit.docs = [write]
			return commit)
	return _error_unless_saved(result)


## Moves the player between cities as one commit: the departure is stored, the arrival record is
## created or updated, and Los Angeles records the new location. A failed commit changes nothing.
## Returns {"arrival": WorldSave, "error": String}; the arrival is the record the scene should now use.
static func travel(session: int, departing: WorldSave, destination: WorldDefinition, store: SaveStore = null) -> Dictionary:
	if session <= 0 or not departing.valid():
		return {"arrival": null, "error": "An active campaign and valid world state are required."}
	var holder := {"arrival": null, "error": ""}
	var result := SlotTransaction.run(_store(store), session,
		func(snapshot: SaveStore.SlotSnapshot) -> SaveStore.SlotCommit:
			var leaving_home := CityRegistry.is_los_angeles(departing.world)
			var home: WorldSave = departing if leaving_home else read(snapshot)
			if home == null:
				holder["error"] = "Campaign has no Los Angeles record."
				return null
			var arrival := travel_arrival(home, departing, destination, read(snapshot, destination))
			holder["arrival"] = arrival
			var docs: Array = []
			if not leaving_home:
				docs.append(write_doc(departing))
			if destination == WorldCatalog.definition():
				docs.append(write_doc(arrival))
			else:
				var marked := home.copy()
				marked.current_city = destination.id
				docs.append(write_doc(marked))
				docs.append(write_doc(arrival))
			var commit := SaveStore.SlotCommit.new(snapshot.slot.revision)
			commit.character = departing.operative
			commit.docs = docs
			return commit)
	if not String(holder["error"]).is_empty():
		return {"arrival": null, "error": holder["error"]}
	var error := _error_unless_saved(result)
	return {"arrival": holder["arrival"] if error.is_empty() else null, "error": error}


## Builds the record for arriving in a city, keeping that city's own quests. Pure, so tests and the
## unsaved preview use exactly the same rule as a real campaign.
static func travel_arrival(home: WorldSave, departing: WorldSave, destination: WorldDefinition, existing: WorldSave) -> WorldSave:
	var base: WorldSave
	if destination == WorldCatalog.definition():
		base = home.copy()
		base.current_city = ""
	elif existing != null:
		base = existing.copy()
	else:
		base = WorldSave.arrival_in(destination, departing.mission, departing.operative)
	# last_extraction is left alone: a safehouse rested at in this city stays the defeat return point.
	# Mission is the last campaign mission cleared. Missions only finish in Los Angeles, so the
	# departing record always knows the newest value; a city record keeps the highest one it has
	# seen, which the Skyport reads to open the late-game places. It never goes down.
	var cleared := maxi(base.mission, maxi(home.mission, departing.mission))
	base.position = destination.skyport
	base.resume = "world"
	base.operative = departing.operative
	base.world_time_minutes = departing.world_time_minutes
	base.active_vehicle = ""
	base.waypoint = null
	base.mission = cleared
	return base


## Reads the Los Angeles record and every visited city's own record from one campaign slot, for the
## side missions list. A place the player has never visited maps to null.
## Returns {"home": WorldSave or null, "records": Dictionary WorldDefinition -> WorldSave or null}.
static func load_all_records(session: int, store: SaveStore = null) -> Dictionary:
	var records := {}
	if session <= 0:
		return {"home": null, "records": records}
	var snapshot := _store(store).get_slot(session)
	if snapshot == null:
		return {"home": null, "records": records}
	for city: WorldDefinition in CityRegistry.all():
		if city != WorldCatalog.definition():
			records[city] = read(snapshot, city)
	return {"home": read(snapshot), "records": records}


## Makes [param city] the place the open world resumes in, so a side mission started from the mission
## select screen returns to its own city. Los Angeles stores which city is current; this changes only
## that field. Does nothing when the record already says so. Returns "" on success.
static func select_city_for_operation(session: int, city: WorldDefinition, store: SaveStore = null) -> String:
	if session <= 0:
		return "An active campaign is required."
	var holder := {"error": ""}
	var result := SlotTransaction.run(_store(store), session,
		func(snapshot: SaveStore.SlotSnapshot) -> SaveStore.SlotCommit:
			var home := read(snapshot)
			if home == null:
				holder["error"] = "Campaign has no Los Angeles record."
				return null
			var wanted := "" if city == WorldCatalog.definition() else city.id
			if home.current_city == wanted:
				return null
			var changed := home.copy()
			changed.current_city = wanted
			var commit := SaveStore.SlotCommit.new(snapshot.slot.revision)
			commit.character = home.operative
			commit.docs = [write_doc(changed)]
			return commit)
	if not String(holder["error"]).is_empty():
		return holder["error"]
	return _error_unless_saved(result)


## Turns a failed commit into a player-safe message (callers show Retry); "" means saved.
static func _error_unless_saved(result: SaveStore.CommitResult) -> String:
	match result.outcome:
		SaveStore.CommitOutcome.COMMITTED, SaveStore.CommitOutcome.ALREADY_COMMITTED:
			return ""
		SaveStore.CommitOutcome.NOT_FOUND:
			return "Campaign no longer exists."
		SaveStore.CommitOutcome.NOT_SIGNED_IN:
			return "Sign in to save."
		SaveStore.CommitOutcome.SCHEMA_NEWER:
			return "Unsupported world save version."
	return result.error if not result.error.is_empty() else "The campaign could not be saved. Retry."
