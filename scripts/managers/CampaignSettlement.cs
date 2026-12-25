using System;
using Godot;

namespace Wardline;

/// <summary>Result of a settlement.</summary>
public enum CompletionSaveStatus { Saved, Failed, NoActiveCampaign }

/// <summary>What a settlement returned.</summary>
public sealed record CompletionSaveResult(CompletionSaveStatus Status, int CurrentLevel = 0, int TotalScore = 0, string Error = "");

/// <summary>
/// Mission settlement on the save slot. One commit carries the run's receipt (its per-run token), the
/// progress and score update and the return to Los Angeles, so a retry cannot award twice.
/// </summary>
public static class CampaignSettlement
{
    /// <summary>Receipt kind stored with each settled run.</summary>
    public const string ReceiptKind = "mission_completion";

    /// <summary>
    /// Settles one run. Never lowers progress; reusing a token for a different result is refused. A
    /// store is passed only by tests.
    /// </summary>
    public static CompletionSaveResult Save(int sessionId, int mission, int score, string runToken,
        SaveStore store = null, string operative = OperativeRoster.Starter)
    {
        if (sessionId <= 0)
            return new CompletionSaveResult(CompletionSaveStatus.NoActiveCampaign);
        if (mission < 1 || mission > LevelCatalog.Count || score < 0 || !WorldTransactionService.IsGuid(runToken))
            return new CompletionSaveResult(CompletionSaveStatus.Failed, Error: "Invalid mission completion receipt.");
        string receipt = Json.Stringify(new Godot.Collections.Dictionary { { "mission", mission }, { "score", score } });
        bool invalid = false;
        var result = SlotTransaction.Run(store ?? SaveStore.Current, sessionId, snapshot =>
        {
            // The receipt makes a retry a no-op, so the return is never reapplied over later travel.
            SaveStore.SlotDocWrite doc = WorldStorage.WriteDoc(WorldStorage.SettleReturn(snapshot, mission, operative));
            if (doc == null)
            {
                invalid = true;
                return null;
            }
            return new SaveStore.SlotCommit(snapshot.Slot.Revision)
            {
                Token = runToken, ReceiptKind = ReceiptKind, ReceiptJson = receipt, Character = operative,
                LevelAtLeast = LevelCatalog.ClampNumber(mission + 1), ScoreAdd = score, Docs = new() { doc },
            };
        });
        const string failed = "Campaign save could not be confirmed. Retry Save uses the same receipt.";
        if (invalid)
            return new CompletionSaveResult(CompletionSaveStatus.Failed, Error: failed);
        switch (result.Outcome)
        {
            case SaveStore.CommitOutcome.Committed or SaveStore.CommitOutcome.AlreadyCommitted:
                // Real play only counts toward achievements.
                if (store == null)
                    GameAchievements.Instance?.MissionCleared(mission);
                return new CompletionSaveResult(CompletionSaveStatus.Saved, result.Snapshot.Slot.CurrentLevel,
                    (int)Math.Min(int.MaxValue, (long)result.Snapshot.Slot.TotalScore));
            case SaveStore.CommitOutcome.ReceiptMismatch:
                return new CompletionSaveResult(CompletionSaveStatus.Failed, Error: "Completion receipt does not match this run.");
            case SaveStore.CommitOutcome.NotFound:
                return new CompletionSaveResult(CompletionSaveStatus.Failed, Error: "The selected campaign no longer exists.");
            case SaveStore.CommitOutcome.NotSignedIn:
                return new CompletionSaveResult(CompletionSaveStatus.Failed, Error: "Sign in to save. Retry Save uses the same receipt.");
            default:
                return new CompletionSaveResult(CompletionSaveStatus.Failed, Error: failed);
        }
    }
}
