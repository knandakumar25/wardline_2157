using Godot;

namespace Wardline;

/// <summary>
/// Instance calls over the static campaign classes for the GDScript scene tests, which cannot call C#
/// static methods.
/// </summary>
public partial class LevelCatalogBridge : RefCounted
{
    /// <summary>Number of playable missions.</summary>
    public int Count() => LevelCatalog.Count;

    /// <summary>Scene path for a mission number (clamped into range).</summary>
    public string ScenePath(int number) => LevelCatalog.ScenePath(number);

    /// <summary>Display title for a mission number (clamped into range).</summary>
    public string Title(int number) => LevelCatalog.GetEntry(number).Title;

    /// <summary>Rebuilds the squad for a mission about to be launched from a menu.</summary>
    public void PrepareMission(int number) => CampaignProgress.PrepareMission(number);

    /// <summary>Adds an operative to the live squad; true only the first time.</summary>
    public bool UnlockOperative(string operative) => OperativeRoster.Current.Unlock(operative);

    /// <summary>True when the operative has joined the live squad.</summary>
    public bool IsOperativeUnlocked(string operative) => OperativeRoster.Current.IsUnlocked(operative);

    /// <summary>The operative being controlled.</summary>
    public string ActiveOperative() => OperativeRoster.Current.Active;

    /// <summary>How many operatives the live squad contains.</summary>
    public int UnlockedCount() => OperativeRoster.Current.Unlocked().Count;

    /// <summary>Routes a mission card through the world entrance logic.</summary>
    public void SelectEntrance(Node owner, int number) => WorldNavigation.SelectEntrance(owner, number);
}
