using System.Collections.Generic;

namespace Wardline;

// Data shapes of authored open-world content.

/// <summary>Kinds of regional challenge.</summary>
public enum ChallengeType { Race, OperativePuzzle, DiscoveryTrail }

/// <summary>A dense cluster of residents, services, interiors and activities within a region.</summary>
public sealed record ActivityPocket(string Id, string Name, int RegionId, WorldPoint Center, double RadiusMetres,
    bool IsSafeZone, IReadOnlyList<string> ResidentIds, IReadOnlyList<string> InteriorIds, IReadOnlyList<string> ActivityIds);

/// <summary>A named resident with a daily routine.</summary>
public sealed record NamedResident(string Id, string Name, string Title, string Faction, int RegionId, string HomePocketId,
    WorldPoint DayLocation, WorldPoint EveningLocation, string GreetingDialogue, string DialogGraphId);

/// <summary>An enterable building.</summary>
public sealed record InteriorDefinition(string Id, string Name, string PocketId, WorldPoint EntranceLocation,
    string InteriorKind, IReadOnlyList<string> ProvidedServices);

/// <summary>A traversal vehicle.</summary>
public sealed record VehicleDefinition(string Id, string Name, double MaxSpeedMetresPerSec, double Acceleration,
    double Handling, bool CanEnterWater, int UnlockCostCredits);

/// <summary>A regional challenge with time thresholds and rewards.</summary>
public sealed record RegionalChallenge(string Id, string Name, int RegionId, ChallengeType Type, WorldPoint StartLocation,
    double GoldTimeSeconds, double SilverTimeSeconds, int FirstClearSparks, int RepeatCredits);

/// <summary>A replayable side-scrolling operation.</summary>
public sealed record SideOperationDefinition(string Id, string Name, string OperationFamily, int RegionId,
    WorldPoint TerminalLocation, string ScenePath, int FirstClearSparks, int RepeatCredits);
