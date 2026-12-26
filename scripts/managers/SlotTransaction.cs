using System;

namespace Wardline;

/// <summary>
/// Runs "read the slot, compute, commit" with the conflict rule: if another commit landed first, the
/// computation runs again on the current slot, at most <see cref="MaxAttempts"/> times.
/// </summary>
public static class SlotTransaction
{
    /// <summary>How many times a conflicted commit is recomputed before giving up.</summary>
    public const int MaxAttempts = 3;

    /// <summary>
    /// Loads <paramref name="slotId"/>, asks <paramref name="plan"/> for a commit (null stops without
    /// writing), commits, and repeats on a revision conflict. A missing slot returns NotFound.
    /// </summary>
    public static SaveStore.CommitResult Run(SaveStore store, int slotId, Func<SaveStore.SlotSnapshot, SaveStore.SlotCommit> plan)
    {
        store.LastError = "";
        SaveStore.SlotSnapshot snapshot = store.GetSlot(slotId);
        if (snapshot == null)
        {
            // A failed read (offline test store) is a failure; an absent slot is NotFound.
            if (store.LastError.Length > 0)
            {
                var failure = store.LastErrorNotSignedIn ? SaveStore.CommitOutcome.NotSignedIn : SaveStore.CommitOutcome.Failed;
                return new SaveStore.CommitResult(failure, null, store.LastError);
            }
            return new SaveStore.CommitResult(SaveStore.CommitOutcome.NotFound, null, "The selected campaign no longer exists.");
        }
        for (int attempt = 1; ; attempt++)
        {
            SaveStore.SlotCommit commit = plan(snapshot);
            if (commit == null)
                return new SaveStore.CommitResult(SaveStore.CommitOutcome.Committed, snapshot);
            SaveStore.CommitResult result = store.Commit(slotId, commit);
            if (result.Outcome != SaveStore.CommitOutcome.RevisionConflict || attempt >= MaxAttempts || result.Snapshot == null)
                return result;
            snapshot = result.Snapshot;
        }
    }
}
