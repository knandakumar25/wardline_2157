using System;
using System.Collections.Generic;

namespace Wardline;

/// <summary>A district's historical status in the campaign.</summary>
public enum DistrictEra { PreMission, Aftermath, Liberated }

/// <summary>Relationship tiers with resistance organizations.</summary>
public enum FactionTier { Contact, Trusted, Partner }

/// <summary>
/// State of one district within a campaign, and the faction and headquarters ids the open world shares.
/// </summary>
public sealed class DistrictState
{
    /// <summary>The four resistance factions.</summary>
    public const string FactionCivicRecovery = "civic_recovery", FactionIndependentCouriers = "independent_couriers",
        FactionReclamationGuild = "reclamation_guild", FactionFreeSignalCollective = "free_signal_collective";

    /// <summary>Headquarters amenities.</summary>
    public const string HqTacticalHoloTable = "hq_tactical_holo_table", HqSquadQuarters = "hq_squad_quarters",
        HqMemorialShrine = "hq_memorial_shrine", HqReclamationWorkbench = "hq_reclamation_workbench",
        HqSignalArray = "hq_signal_array";

    /// <summary>Every amenity.</summary>
    public static readonly IReadOnlyList<string> HqAmenities = new[]
    {
        HqTacticalHoloTable, HqSquadQuarters, HqMemorialShrine, HqReclamationWorkbench, HqSignalArray,
    };

    /// <summary>District number.</summary>
    public int RegionId;

    /// <summary>District name.</summary>
    public string RegionName = "";

    /// <summary>Current era.</summary>
    public DistrictEra Era = DistrictEra.PreMission;

    /// <summary>Chosen reconstruction project, or "".</summary>
    public string ActiveReconstructionChoice = "";

    /// <summary>Unlocked service ids.</summary>
    public readonly HashSet<string> UnlockedServices = new(StringComparer.Ordinal);

    /// <summary>250 or more is Partner, 100 or more Trusted, otherwise Contact.</summary>
    public static FactionTier CalculateTier(int points) =>
        points >= 250 ? FactionTier.Partner : points >= 100 ? FactionTier.Trusted : FactionTier.Contact;

    /// <summary>The era from campaign progress; after mission 12 every district is liberated.</summary>
    public static DistrictEra DetermineEra(int regionId, int unlockedCampaignMission)
    {
        if (unlockedCampaignMission > 12)
            return DistrictEra.Liberated;
        // The mission after which each district leaves PreMission.
        int threshold = regionId switch
        {
            9 => 2, 13 => 3, 10 => 4, 6 => 6, 14 => 7, 7 => 8, 4 => 8, 0 => 9, 2 => 10, 12 => 11, _ => 1,
        };
        return unlockedCampaignMission > threshold ? DistrictEra.Aftermath : DistrictEra.PreMission;
    }
}
