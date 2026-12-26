using System.Collections.Generic;

namespace Wardline;

// Quest data shapes.

/// <summary>Kind of quest.</summary>
public enum QuestCategory { District, Operative, Faction }

/// <summary>Progress states of a quest.</summary>
public enum QuestStatus { NotStarted, Active, ReadyToTurnIn, Completed, Failed }

/// <summary>Kinds of quest step.</summary>
public enum ObjectiveType { Interact, Investigate, DefeatHostiles, RepairConduit, DeliverPayload, MakeConsequentialChoice }

/// <summary>One authored step of a quest. TargetEntityId is "" when it targets no resident.</summary>
public sealed record QuestObjective(string Id, string Description, ObjectiveType Type, WorldPoint TargetLocation,
    double InteractionRadius = 16.0, string TargetEntityId = "", int RequiredCount = 3);

/// <summary>A branch choice with visible tradeoffs.</summary>
public sealed record QuestBranchChoice(string ChoiceId, string Title, string Description, string ConsequenceSummary,
    string UnlockedServiceId);

/// <summary>One-time rewards of a quest; "" means none.</summary>
public sealed record QuestReward(int HeroSparks, int CityCredits, string BonusModuleId = "", string BonusGadgetId = "",
    string FactionId = "", int FactionReputation = 0)
{
    /// <summary>The catalogs pass null for unused ids.</summary>
    public string BonusModuleId { get; init; } = BonusModuleId ?? "";

    /// <summary>The catalogs pass null for unused ids.</summary>
    public string BonusGadgetId { get; init; } = BonusGadgetId ?? "";

    /// <summary>The catalogs pass null for unused ids.</summary>
    public string FactionId { get; init; } = FactionId ?? "";
}

/// <summary>The complete authored quest. Prerequisite and operative are "" when not required.</summary>
public sealed record QuestDefinition(string Id, string Title, string Summary, int RegionId, QuestCategory Category,
    int MinCampaignMission, string PrerequisiteQuestId, string RequiredOperative,
    IReadOnlyList<QuestObjective> Objectives, IReadOnlyList<QuestBranchChoice> BranchChoices, QuestReward Reward);
