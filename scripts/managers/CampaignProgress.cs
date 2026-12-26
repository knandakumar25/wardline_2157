namespace Wardline;

/// <summary>
/// Glue between the campaign rules and the Global autoload and saves. Every entry point that starts a
/// mission goes through here, so the squad is always rebuilt from progress.
/// </summary>
public static class CampaignProgress
{
    /// <summary>
    /// Starts a campaign with the starter operative at mission 1. Returns the new session id, or a
    /// non-positive number when saving failed (the menu must stay open).
    /// </summary>
    public static int StartNewCampaign()
    {
        int id = SessionManager.Instance?.CreateNewSession(OperativeRoster.Starter) ?? -1;
        if (id <= 0)
            return id;
        // Reset runtime progress only after the save service has created the campaign.
        if (Global.Instance != null)
        {
            Global.Instance.UnlockedLevels = 1;
            Global.Instance.SelectedCharacter = OperativeRoster.Starter;
        }
        PrepareMission(1);
        return id;
    }

    /// <summary>
    /// Rebuilds the squad for a mission and syncs Global. The preferred operative is honoured only if
    /// unlocked; "" uses the one picked on the roster screen.
    /// </summary>
    public static OperativeRoster PrepareMission(int mission, string preferredOperative = "")
    {
        int level = LevelCatalog.ClampNumber(mission);
        OperativeRoster roster = OperativeRoster.BeginLevel(level);
        Global global = Global.Instance;
        if (string.IsNullOrEmpty(preferredOperative) && global != null)
            preferredOperative = global.SelectedCharacter;
        if (!string.IsNullOrWhiteSpace(preferredOperative))
            roster.SetActive(preferredOperative);
        if (global != null)
        {
            global.SelectedCharacter = roster.Active;
            // Highest mission reached; replaying an old one must not re-lock later ones.
            if (level > global.UnlockedLevels)
                global.UnlockedLevels = level;
        }
        return roster;
    }

    /// <summary>
    /// Settles the save, then applies runtime unlocks. A failed save keeps forward actions disabled.
    /// </summary>
    public static CompletionSaveResult CompleteMission(int completedMission, int points, string runToken, int sessionId)
    {
        Global global = Global.Instance;
        string operative = global?.SelectedCharacter ?? OperativeRoster.Current.Active;
        CompletionSaveResult result = CampaignSettlement.Save(sessionId, completedMission, points, runToken, null, operative);
        if (result.Status != CompletionSaveStatus.Failed && LevelCatalog.HasNext(completedMission))
            global?.UnlockNextLevel(completedMission);
        return result;
    }
}
