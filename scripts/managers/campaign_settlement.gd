class_name CampaignSettlement
extends RefCounted
## Mission settlement on the account's save slot. Port of CampaignSettlement.cs. One commit carries
## the run's receipt (its stable per-run token), the progress and score update and the return to
## Los Angeles, so retrying a lost answer cannot award twice.

## Result of a settlement.
enum CompletionSaveStatus { SAVED, FAILED, NO_ACTIVE_CAMPAIGN }

## Receipt kind stored with each settled run.
const RECEIPT_KIND := "mission_completion"


## What a settlement returned (safe to pass around; touches no nodes).
class CompletionSaveResult:
	var status: CompletionSaveStatus
	var current_level: int = 0
	var total_score: int = 0
	var error: String = ""

	## Creates a result.
	func _init(p_status: CompletionSaveStatus, p_level: int = 0, p_score: int = 0, p_error: String = "") -> void:
		status = p_status
		current_level = p_level
		total_score = p_score
		error = p_error


## Settles one run. Never lowers progress; reusing a token for a different result is refused.
## [param store] is for tests; the game uses [method SaveStore.current].
static func save(session_id: int, mission: int, score: int, run_token: String, store: SaveStore = null, operative: String = OperativeRoster.STARTER) -> CompletionSaveResult:
	if session_id <= 0:
		return CompletionSaveResult.new(CompletionSaveStatus.NO_ACTIVE_CAMPAIGN)
	if mission < 1 or mission > LevelCatalog.count() or score < 0 or not WorldTransactionService._is_guid(run_token):
		return CompletionSaveResult.new(CompletionSaveStatus.FAILED, 0, 0, "Invalid mission completion receipt.")
	var receipt := JSON.stringify({"mission": mission, "score": score})
	var invalid: Array = [false]
	var result := SlotTransaction.run(store if store != null else SaveStore.current(), session_id, func(snapshot: SaveStore.SlotSnapshot) -> SaveStore.SlotCommit:
		var commit := SaveStore.SlotCommit.new(snapshot.slot.revision)
		commit.token = run_token
		commit.receipt_kind = RECEIPT_KIND
		commit.receipt_json = receipt
		commit.character = operative
		commit.level_at_least = LevelCatalog.clamp_number(mission + 1)
		commit.score_add = score
		# A lost settlement answer must never reapply the return over later transit or a new mission
		# entry; the receipt makes a retry a no-op, so this write happens once.
		var doc := WorldStorage.write_doc(WorldStorage.settle_return(snapshot, mission, operative))
		if doc == null:
			invalid[0] = true
			return null
		commit.docs = [doc]
		return commit)
	var failed_text := "Campaign save could not be confirmed. Retry Save uses the same receipt."
	if invalid[0]:
		return CompletionSaveResult.new(CompletionSaveStatus.FAILED, 0, 0, failed_text)
	match result.outcome:
		SaveStore.CommitOutcome.COMMITTED, SaveStore.CommitOutcome.ALREADY_COMMITTED:
			# Real play only (tests pass their own store): count the clear toward achievements and stats.
			if store == null:
				GameAchievements.mission_cleared(mission)
			return CompletionSaveResult.new(CompletionSaveStatus.SAVED, result.snapshot.slot.current_level, mini(2147483647, result.snapshot.slot.total_score))
		SaveStore.CommitOutcome.RECEIPT_MISMATCH:
			return CompletionSaveResult.new(CompletionSaveStatus.FAILED, 0, 0, "Completion receipt does not match this run.")
		SaveStore.CommitOutcome.NOT_FOUND:
			return CompletionSaveResult.new(CompletionSaveStatus.FAILED, 0, 0, "The selected campaign no longer exists.")
		SaveStore.CommitOutcome.NOT_SIGNED_IN:
			return CompletionSaveResult.new(CompletionSaveStatus.FAILED, 0, 0, "Sign in to save. Retry Save uses the same receipt.")
	return CompletionSaveResult.new(CompletionSaveStatus.FAILED, 0, 0, failed_text)
