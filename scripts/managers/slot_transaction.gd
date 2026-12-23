class_name SlotTransaction
extends RefCounted
## Runs "read the slot, compute, commit" with the conflict rule: if another commit landed first, the
## store returns the current slot and the computation runs again on it (at most [constant
## MAX_ATTEMPTS] times).

## How many times a conflicted commit is recomputed before giving up.
const MAX_ATTEMPTS: int = 3


## Loads [param slot_id], asks [param plan] for a commit (or a final answer without writing),
## commits, and repeats on a revision conflict. A missing slot returns NOT_FOUND; any other failure
## is returned as is.
##
## [param plan] is a Callable taking the current [SaveStore.SlotSnapshot] and returning the
## [SaveStore.SlotCommit] to send, or null to stop without writing.
static func run(store: SaveStore, slot_id: int, plan: Callable) -> SaveStore.CommitResult:
	store.last_error = ""
	var snapshot := store.get_slot(slot_id)
	if snapshot == null:
		# A failed read (offline test store) is a failure; an absent slot is NOT_FOUND.
		if not store.last_error.is_empty():
			var failure := SaveStore.CommitOutcome.NOT_SIGNED_IN if store.last_error_not_signed_in else SaveStore.CommitOutcome.FAILED
			return SaveStore.CommitResult.new(failure, null, store.last_error)
		return SaveStore.CommitResult.new(SaveStore.CommitOutcome.NOT_FOUND, null, "The selected campaign no longer exists.")
	var attempt := 1
	while true:
		var commit: SaveStore.SlotCommit = plan.call(snapshot)
		if commit == null:
			return SaveStore.CommitResult.new(SaveStore.CommitOutcome.COMMITTED, snapshot)
		var result := store.commit(slot_id, commit)
		if result.outcome != SaveStore.CommitOutcome.REVISION_CONFLICT or attempt >= MAX_ATTEMPTS or result.snapshot == null:
			return result
		snapshot = result.snapshot
		attempt += 1
	return null
