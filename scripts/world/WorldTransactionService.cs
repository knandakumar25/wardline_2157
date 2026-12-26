using System;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>Result codes of a transaction.</summary>
public enum TransactionStatus { Success, AlreadyCommitted, PrerequisitesNotMet, InsufficientFunds, InvalidOperation, DatabaseError }

/// <summary>What was asked, the status and a player-safe explanation.</summary>
public sealed record TransactionReceipt(string ActionToken, int SessionId, string ActionType, string TargetId,
    TransactionStatus Status, string Details)
{
    /// <summary>When the receipt was made.</summary>
    public long TimestampUnixSeconds { get; init; } = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
}

/// <summary>
/// Atomic world actions: quest completion, city operation clears and purchases. Each is one commit
/// carrying its action token, so a retry reports AlreadyCommitted instead of rewarding twice.
/// </summary>
public static class WorldTransactionService
{
    /// <summary>Paid repeat clears per operation, so replaying cannot become a credit farm.</summary>
    public const int MaxPaidRepeatClears = 5;

    private delegate TransactionReceipt Receipt(TransactionStatus status, string details);

    /// <summary>True for a GUID in the 8-4-4-4-12 form.</summary>
    public static bool IsGuid(string text) => Guid.TryParseExact(text, "D", out _);

    /// <summary>A failed commit as a receipt.</summary>
    private static TransactionReceipt Failure(SaveStore.CommitResult result, Receipt make) => result.Outcome switch
    {
        SaveStore.CommitOutcome.NotFound => make(TransactionStatus.InvalidOperation, "Campaign session not found"),
        SaveStore.CommitOutcome.ReceiptMismatch => make(TransactionStatus.InvalidOperation, "Action token was already used for a different action"),
        _ => make(TransactionStatus.DatabaseError, string.IsNullOrEmpty(result.Error) ? "The save could not be confirmed" : result.Error),
    };

    /// <summary>
    /// Completes a quest: one-time sparks, credits, reputation and items, and records it (and any
    /// branch choice) in the quest's city.
    /// </summary>
    public static TransactionReceipt CompleteQuest(int session, string questId, string branchChoiceId, string actionToken,
        SaveStore store = null)
    {
        Receipt make = (status, details) => new(actionToken, session, "quest_completion", questId, status, details);
        if (session <= 0 || questId.Trim().Length == 0 || !IsGuid(actionToken))
            return make(TransactionStatus.InvalidOperation, "Invalid arguments");
        QuestDefinition quest = CityRegistry.FindQuest(questId);
        if (quest == null)
            return make(TransactionStatus.InvalidOperation, "Quest definition not found");
        string receipt = Json.Stringify(new Godot.Collections.Dictionary
        {
            { "questId", questId }, { "branch", branchChoiceId == null ? default : Variant.From(branchChoiceId) },
        });
        TransactionReceipt early = null;
        var result = SlotTransaction.Run(store ?? SaveStore.Current, session, snapshot =>
        {
            early = null;
            WorldDefinition city = CityRegistry.CityOfQuest(questId);
            WorldReadResult checkedRecord = WorldStorage.ReadChecked(snapshot, city);
            // A damaged or newer record is refused, never replaced by defaults that erase the campaign.
            if (checkedRecord.Error.Length > 0)
            {
                early = make(TransactionStatus.DatabaseError, checkedRecord.Error);
                return null;
            }
            WorldSave world = checkedRecord.State
                ?? (city == WorldCatalog.Definition ? WorldSave.AfterMission(1) : WorldSave.ArrivalIn(city, 1, OperativeRoster.Starter));
            if (world.CompletedQuests.ContainsKey(questId))
                early = make(TransactionStatus.AlreadyCommitted, "Quest already completed");
            else if (quest.PrerequisiteQuestId.Length > 0 && !world.CompletedQuests.ContainsKey(quest.PrerequisiteQuestId))
                early = make(TransactionStatus.PrerequisitesNotMet, "Requires " + quest.PrerequisiteQuestId);
            else if (branchChoiceId != null && !quest.BranchChoices.Any(c => c.ChoiceId == branchChoiceId))
                early = make(TransactionStatus.InvalidOperation, "Unknown branch choice");
            if (early != null)
                return null;

            CampaignProgressionState progression = CampaignProgressionState.FromSnapshot(snapshot);
            progression.GlobalSparksBank += quest.Reward.HeroSparks;
            progression.CityCredits += quest.Reward.CityCredits;
            if (quest.Reward.FactionId.Length > 0 && quest.Reward.FactionReputation > 0)
                progression.AddFactionReputation(quest.Reward.FactionId, quest.Reward.FactionReputation);
            if (quest.Reward.BonusModuleId.Length > 0)
                progression.UnlockedModules[quest.Reward.BonusModuleId] = true;
            if (quest.Reward.BonusGadgetId.Length > 0)
                progression.UnlockedGadgets[quest.Reward.BonusGadgetId] = true;
            SaveStore.SlotDocWrite worldDoc = WorldStorage.WriteDoc(world.WithQuestCompleted(questId, branchChoiceId));
            if (worldDoc == null)
            {
                early = make(TransactionStatus.DatabaseError, "The world record is invalid");
                return null;
            }
            return new SaveStore.SlotCommit(snapshot.Slot.Revision)
            {
                Token = actionToken, ReceiptKind = "quest_completion", ReceiptJson = receipt,
                Docs = new() { progression.ToDoc(), worldDoc },
            };
        });
        if (early != null)
            return early;
        return result.Outcome switch
        {
            SaveStore.CommitOutcome.Committed => make(TransactionStatus.Success, $"Earned {quest.Reward.HeroSparks} Sparks, {quest.Reward.CityCredits} Credits"),
            SaveStore.CommitOutcome.AlreadyCommitted => make(TransactionStatus.AlreadyCommitted, "Quest already completed"),
            _ => Failure(result, make),
        };
    }

    /// <summary>The reward of one clear given the clears before it: sparks once, then limited credits.</summary>
    public static (int Sparks, int Credits) OperationReward(SideOperationDefinition operation, int priorClears) =>
        priorClears <= 0 ? (operation.FirstClearSparks, 0)
        : priorClears <= MaxPaidRepeatClears ? (0, operation.RepeatCredits) : (0, 0);

    /// <summary>
    /// Records a finished city operation and grants its reward once, without touching mission progress.
    /// An empty operative leaves the saved one.
    /// </summary>
    public static TransactionReceipt CompleteOperation(int session, string operationId, string actionToken,
        string operative = "", SaveStore store = null)
    {
        Receipt make = (status, details) => new(actionToken, session, "operation_clear", operationId, status, details);
        CityOperation found = CityRegistry.FindOperation(operationId);
        if (session <= 0 || found == null || !IsGuid(actionToken))
            return make(TransactionStatus.InvalidOperation, "Invalid arguments");
        string receipt = Json.Stringify(new Godot.Collections.Dictionary { { "operationId", operationId } });
        TransactionReceipt early = null;
        (int Sparks, int Credits) reward = (0, 0);
        var result = SlotTransaction.Run(store ?? SaveStore.Current, session, snapshot =>
        {
            early = null;
            WorldReadResult checkedRecord = WorldStorage.ReadChecked(snapshot, found.City);
            if (checkedRecord.Error.Length > 0)
                early = make(TransactionStatus.DatabaseError, checkedRecord.Error);
            else if (checkedRecord.State == null)
                early = make(TransactionStatus.PrerequisitesNotMet, "City has not been visited");
            if (early != null)
                return null;
            WorldSave state = checkedRecord.State;
            int prior = state.OperationClears.TryGetValue(operationId, out Variant clears) ? clears.AsInt32() : 0;
            reward = OperationReward(found.Operation, prior);
            CampaignProgressionState progression = CampaignProgressionState.FromSnapshot(snapshot);
            progression.GlobalSparksBank += reward.Sparks;
            progression.CityCredits += reward.Credits;
            WorldSave updated = state.Copy();
            updated.OperationClears[operationId] = prior + 1;
            if (!string.IsNullOrEmpty(operative))
                updated.Operative = operative;
            SaveStore.SlotDocWrite worldDoc = WorldStorage.WriteDoc(updated);
            if (worldDoc == null)
            {
                early = make(TransactionStatus.DatabaseError, "The world record is invalid");
                return null;
            }
            return new SaveStore.SlotCommit(snapshot.Slot.Revision)
            {
                Token = actionToken, ReceiptKind = "operation_clear", ReceiptJson = receipt,
                Docs = new() { progression.ToDoc(), worldDoc },
            };
        });
        if (early != null)
            return early;
        return result.Outcome switch
        {
            SaveStore.CommitOutcome.Committed => make(TransactionStatus.Success, $"Earned {reward.Sparks} Sparks, {reward.Credits} Credits"),
            SaveStore.CommitOutcome.AlreadyCommitted => make(TransactionStatus.AlreadyCommitted, "Operation already recorded"),
            _ => Failure(result, make),
        };
    }

    /// <summary>The catalog price of a module or gadget, or -1. Prices never come from the caller.</summary>
    public static int ItemPrice(string itemType, string itemId) => itemType switch
    {
        "module" => CampaignProgressionState.ModuleCatalog.FirstOrDefault(m => m.Id == itemId)?.CostCredits ?? -1,
        "gadget" => CampaignProgressionState.GadgetCatalog.FirstOrDefault(g => g.Id == itemId)?.CostCredits ?? -1,
        _ => -1,
    };

    /// <summary>Buys a module or gadget with City Credits, once per action token.</summary>
    public static TransactionReceipt PurchaseItem(int session, string itemType, string itemId, string actionToken,
        SaveStore store = null)
    {
        Receipt make = (status, details) => new(actionToken, session, "purchase", itemId, status, details);
        int price = ItemPrice(itemType, itemId);
        if (session <= 0 || price < 0 || !IsGuid(actionToken))
            return make(TransactionStatus.InvalidOperation, "Invalid arguments");
        string receipt = Json.Stringify(new Godot.Collections.Dictionary { { "itemType", itemType }, { "itemId", itemId }, { "price", price } });
        TransactionReceipt early = null;
        var result = SlotTransaction.Run(store ?? SaveStore.Current, session, snapshot =>
        {
            early = null;
            CampaignProgressionState progression = CampaignProgressionState.FromSnapshot(snapshot);
            if (progression.CityCredits < price)
            {
                early = make(TransactionStatus.InsufficientFunds, $"Required: {price}, Available: {progression.CityCredits}");
                return null;
            }
            progression.CityCredits -= price;
            (itemType == "module" ? progression.UnlockedModules : progression.UnlockedGadgets)[itemId] = true;
            return new SaveStore.SlotCommit(snapshot.Slot.Revision)
            {
                Token = actionToken, ReceiptKind = "purchase", ReceiptJson = receipt, Docs = new() { progression.ToDoc() },
            };
        });
        if (early != null)
            return early;
        return result.Outcome switch
        {
            SaveStore.CommitOutcome.Committed => make(TransactionStatus.Success, $"Purchased {itemId} for {price} credits"),
            SaveStore.CommitOutcome.AlreadyCommitted => make(TransactionStatus.AlreadyCommitted, "Purchase already recorded"),
            _ => Failure(result, make),
        };
    }
}
