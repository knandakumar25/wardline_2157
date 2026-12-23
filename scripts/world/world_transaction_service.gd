class_name WorldTransactionService
extends RefCounted
## Atomic world actions on the account's save slot: quest completion, city operation clears and
## purchases. Port of WorldTransactionService.cs. Each action is one commit carrying its action
## token, so a retry after a lost answer reports ALREADY_COMMITTED instead of rewarding or charging
## twice. The receipt text stored with the token describes the action (not its time), so the same
## action always matches its own receipt. The stores are synchronous, so these are plain functions.

## Result codes of a transaction.
enum TransactionStatus { SUCCESS, ALREADY_COMMITTED, PREREQUISITES_NOT_MET, INSUFFICIENT_FUNDS, INVALID_OPERATION, DATABASE_ERROR }

## Paid repeat clears allowed per operation, so replaying cannot become a credit farm.
const MAX_PAID_REPEAT_CLEARS := 5


## Receipt of a transaction: what was asked, the status and a player-safe explanation.
class TransactionReceipt:
	var action_token: String
	var session_id: int
	var action_type: String
	var target_id: String
	var status: TransactionStatus
	var timestamp_unix_seconds: int
	var details: String

	## Creates a receipt stamped with the current time.
	func _init(p_token: String, p_session: int, p_type: String, p_target: String, p_status: TransactionStatus, p_details: String) -> void:
		action_token = p_token
		session_id = p_session
		action_type = p_type
		target_id = p_target
		status = p_status
		timestamp_unix_seconds = int(Time.get_unix_time_from_system())
		details = p_details


## True when [param text] is a GUID in the 8-4-4-4-12 form (the C# Guid.TryParse check).
static func _is_guid(text: String) -> bool:
	var regex := RegEx.new()
	regex.compile("^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$")
	return regex.search(text) != null


## Maps a failed commit to a receipt.
static func _failure(result: SaveStore.CommitResult, make: Callable) -> TransactionReceipt:
	match result.outcome:
		SaveStore.CommitOutcome.NOT_FOUND:
			return make.call(TransactionStatus.INVALID_OPERATION, "Campaign session not found")
		SaveStore.CommitOutcome.RECEIPT_MISMATCH:
			return make.call(TransactionStatus.INVALID_OPERATION, "Action token was already used for a different action")
	return make.call(TransactionStatus.DATABASE_ERROR, "The save could not be confirmed" if result.error.is_empty() else result.error)


## Completes an authored quest: one-time Hero Sparks, City Credits, faction reputation and any bonus
## module or gadget, and records the completion (and branch choice) in the quest's city.
## [param branch_choice_id] is a String, or null for none.
static func complete_quest(session: int, quest_id: String, branch_choice_id: Variant, action_token: String, store: SaveStore = null) -> TransactionReceipt:
	var make := func(status: TransactionStatus, details: String) -> TransactionReceipt:
		return TransactionReceipt.new(action_token, session, "quest_completion", quest_id, status, details)
	if session <= 0 or quest_id.strip_edges().is_empty() or not _is_guid(action_token):
		return make.call(TransactionStatus.INVALID_OPERATION, "Invalid arguments")
	var quest := CityRegistry.find_quest(quest_id)
	if quest == null:
		return make.call(TransactionStatus.INVALID_OPERATION, "Quest definition not found")
	var receipt_text := JSON.stringify({"questId": quest_id, "branch": branch_choice_id})
	var early: Array = [null]
	var result := SlotTransaction.run(store if store != null else SaveStore.current(), session, func(snapshot: SaveStore.SlotSnapshot) -> SaveStore.SlotCommit:
		early[0] = null
		# Repeats and invalid requests are refused before any reward; a city's quest lives in that city's record.
		var city := CityRegistry.city_of_quest(quest_id)
		var checked := WorldStorage.read_checked(snapshot, city)
		# A damaged or newer-version record is refused, never replaced by defaults that erase the campaign.
		if not checked.error.is_empty():
			early[0] = make.call(TransactionStatus.DATABASE_ERROR, checked.error)
			return null
		var world := checked.state
		if world == null:
			world = WorldSave.after_mission(1) if city == WorldCatalog.definition() else WorldSave.arrival_in(city, 1, OperativeRoster.STARTER)
		if world.completed_quests.has(quest_id):
			early[0] = make.call(TransactionStatus.ALREADY_COMMITTED, "Quest already completed")
			return null
		if not quest.prerequisite_quest_id.is_empty() and not world.completed_quests.has(quest.prerequisite_quest_id):
			early[0] = make.call(TransactionStatus.PREREQUISITES_NOT_MET, "Requires " + quest.prerequisite_quest_id)
			return null
		if branch_choice_id != null:
			var known := false
			for choice: QuestModels.QuestBranchChoice in quest.branch_choices:
				known = known or choice.choice_id == branch_choice_id
			if not known:
				early[0] = make.call(TransactionStatus.INVALID_OPERATION, "Unknown branch choice")
				return null
		var progression := CampaignProgressionState.from_snapshot(snapshot)
		progression.global_sparks_bank += quest.reward.hero_sparks
		progression.city_credits += quest.reward.city_credits
		if not quest.reward.faction_id.is_empty() and quest.reward.faction_reputation > 0:
			progression.add_faction_reputation(quest.reward.faction_id, quest.reward.faction_reputation)
		if not quest.reward.bonus_module_id.is_empty():
			progression.unlocked_modules[quest.reward.bonus_module_id] = true
		if not quest.reward.bonus_gadget_id.is_empty():
			progression.unlocked_gadgets[quest.reward.bonus_gadget_id] = true
		var commit := SaveStore.SlotCommit.new(snapshot.slot.revision)
		commit.token = action_token
		commit.receipt_kind = "quest_completion"
		commit.receipt_json = receipt_text
		var world_doc := WorldStorage.write_doc(world.with_quest_completed(quest_id, branch_choice_id))
		if world_doc == null:
			early[0] = make.call(TransactionStatus.DATABASE_ERROR, "The world record is invalid")
			return null
		commit.docs = [progression.to_doc(), world_doc]
		return commit)
	if early[0] != null:
		return early[0]
	match result.outcome:
		SaveStore.CommitOutcome.COMMITTED:
			return make.call(TransactionStatus.SUCCESS, "Earned %d Sparks, %d Credits" % [quest.reward.hero_sparks, quest.reward.city_credits])
		SaveStore.CommitOutcome.ALREADY_COMMITTED:
			return make.call(TransactionStatus.ALREADY_COMMITTED, "Quest already completed")
	return _failure(result, make)


## Reward for one clear given the clears before it: Sparks once, then a limited run of credits.
## Returns {"sparks": int, "credits": int}.
static func operation_reward(operation: WorldContentModels.SideOperationDefinition, prior_clears: int) -> Dictionary:
	if prior_clears <= 0:
		return {"sparks": operation.first_clear_sparks, "credits": 0}
	if prior_clears <= MAX_PAID_REPEAT_CLEARS:
		return {"sparks": 0, "credits": operation.repeat_credits}
	return {"sparks": 0, "credits": 0}


## Records a finished city operation and grants its reward once. Touches only the city record and
## shared rewards, never campaign mission progress. [param operative] ("" = unchanged) is the
## operative active at the finish, so a swap during the operation is not undone on return.
static func complete_operation(session: int, operation_id: String, action_token: String, operative: String = "", store: SaveStore = null) -> TransactionReceipt:
	var make := func(status: TransactionStatus, details: String) -> TransactionReceipt:
		return TransactionReceipt.new(action_token, session, "operation_clear", operation_id, status, details)
	var found := CityRegistry.find_operation(operation_id)
	if session <= 0 or found.is_empty() or not _is_guid(action_token):
		return make.call(TransactionStatus.INVALID_OPERATION, "Invalid arguments")
	var city: WorldDefinition = found["city"]
	var operation: WorldContentModels.SideOperationDefinition = found["operation"]
	var receipt_text := JSON.stringify({"operationId": operation_id})
	var early: Array = [null]
	var reward := {"sparks": 0, "credits": 0}
	var result := SlotTransaction.run(store if store != null else SaveStore.current(), session, func(snapshot: SaveStore.SlotSnapshot) -> SaveStore.SlotCommit:
		early[0] = null
		var checked := WorldStorage.read_checked(snapshot, city)
		if not checked.error.is_empty():
			early[0] = make.call(TransactionStatus.DATABASE_ERROR, checked.error)
			return null
		var state := checked.state
		if state == null:
			early[0] = make.call(TransactionStatus.PREREQUISITES_NOT_MET, "City has not been visited")
			return null
		var prior := int(state.operation_clears.get(operation_id, 0))
		var earned := operation_reward(operation, prior)
		reward["sparks"] = earned["sparks"]
		reward["credits"] = earned["credits"]
		var progression := CampaignProgressionState.from_snapshot(snapshot)
		progression.global_sparks_bank += earned["sparks"]
		progression.city_credits += earned["credits"]
		var updated := state.copy()
		updated.operation_clears[operation_id] = prior + 1
		if not operative.is_empty():
			updated.operative = operative
		var world_doc := WorldStorage.write_doc(updated)
		if world_doc == null:
			early[0] = make.call(TransactionStatus.DATABASE_ERROR, "The world record is invalid")
			return null
		var commit := SaveStore.SlotCommit.new(snapshot.slot.revision)
		commit.token = action_token
		commit.receipt_kind = "operation_clear"
		commit.receipt_json = receipt_text
		commit.docs = [progression.to_doc(), world_doc]
		return commit)
	if early[0] != null:
		return early[0]
	match result.outcome:
		SaveStore.CommitOutcome.COMMITTED:
			return make.call(TransactionStatus.SUCCESS, "Earned %d Sparks, %d Credits" % [reward["sparks"], reward["credits"]])
		SaveStore.CommitOutcome.ALREADY_COMMITTED:
			return make.call(TransactionStatus.ALREADY_COMMITTED, "Operation already recorded")
	return _failure(result, make)


## The catalog price of a module or gadget, or -1 for an unknown item. Prices come from game data,
## never from the caller.
static func item_price(item_type: String, item_id: String) -> int:
	if item_type == "module":
		for m: CampaignProgressionState.TacticalModule in CampaignProgressionState.module_catalog():
			if m.id == item_id:
				return m.cost_credits
	elif item_type == "gadget":
		for g: CampaignProgressionState.TacticalGadget in CampaignProgressionState.gadget_catalog():
			if g.id == item_id:
				return g.cost_credits
	return -1


## Buys a catalog module or gadget with City Credits, once per action token.
static func purchase_item(session: int, item_type: String, item_id: String, action_token: String, store: SaveStore = null) -> TransactionReceipt:
	var make := func(status: TransactionStatus, details: String) -> TransactionReceipt:
		return TransactionReceipt.new(action_token, session, "purchase", item_id, status, details)
	var price := item_price(item_type, item_id)
	if session <= 0 or price < 0 or not _is_guid(action_token):
		return make.call(TransactionStatus.INVALID_OPERATION, "Invalid arguments")
	var receipt_text := JSON.stringify({"itemType": item_type, "itemId": item_id, "price": price})
	var early: Array = [null]
	var result := SlotTransaction.run(store if store != null else SaveStore.current(), session, func(snapshot: SaveStore.SlotSnapshot) -> SaveStore.SlotCommit:
		early[0] = null
		var progression := CampaignProgressionState.from_snapshot(snapshot)
		if progression.city_credits < price:
			early[0] = make.call(TransactionStatus.INSUFFICIENT_FUNDS, "Required: %d, Available: %d" % [price, progression.city_credits])
			return null
		progression.city_credits -= price
		if item_type == "module":
			progression.unlocked_modules[item_id] = true
		else:
			progression.unlocked_gadgets[item_id] = true
		var commit := SaveStore.SlotCommit.new(snapshot.slot.revision)
		commit.token = action_token
		commit.receipt_kind = "purchase"
		commit.receipt_json = receipt_text
		commit.docs = [progression.to_doc()]
		return commit)
	if early[0] != null:
		return early[0]
	match result.outcome:
		SaveStore.CommitOutcome.COMMITTED:
			return make.call(TransactionStatus.SUCCESS, "Purchased %s for %d credits" % [item_id, price])
		SaveStore.CommitOutcome.ALREADY_COMMITTED:
			return make.call(TransactionStatus.ALREADY_COMMITTED, "Purchase already recorded")
	return _failure(result, make)
