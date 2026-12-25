using System;
using System.Collections.Generic;
using System.Linq;

namespace Wardline;

/// <summary>
/// Tracks which operatives the player has earned, which is active and which ability lessons have
/// been shown. The roster is derived from campaign progress, not stored: the squad at the start of
/// mission N is the starter plus everyone granted before N. Joins during a mission are applied with
/// <see cref="Unlock"/> and replay if the mission reloads. It has no node dependencies.
/// </summary>
public sealed class OperativeRoster
{
    /// <summary>Raised after an operative is newly unlocked, with the display name.</summary>
    public event Action<string> OperativeUnlocked;

    /// <summary>Raised after the active operative changes, with the new display name.</summary>
    public event Action<string> ActiveChanged;

    /// <summary>The operative every new campaign begins with.</summary>
    public const string Starter = "Cyber Shogun";

    /// <summary>Canonical roster order, used for cycling and for listing locked operatives.</summary>
    public static readonly IReadOnlyList<string> RosterOrder = new[]
    {
        "Cyber Shogun", "Oceanus", "Apex Titan", "Aura Phoenicia", "Mirage Blade", "Surya Prime",
    };

    /// <summary>Display name of the operative the player is controlling.</summary>
    public string Active { get; private set; } = Starter;

    private int _mission;
    private readonly HashSet<string> _unlocked = new();
    private readonly HashSet<string> _lessonsSeen = new();
    private static OperativeRoster _current;

    /// <summary>The roster used by whatever mission is currently loaded; built on first use.</summary>
    public static OperativeRoster Current => _current ??= ForLevelStart(1);

    /// <summary>Signature-ability tag of an operative, or "" if unknown.</summary>
    public static string AbilityTagOf(string operative) => Normalize(operative) switch
    {
        "Cyber Shogun" => LevelCatalog.Parry,
        "Oceanus" => LevelCatalog.Douse,
        "Apex Titan" => LevelCatalog.Slam,
        "Aura Phoenicia" => LevelCatalog.Resonate,
        "Mirage Blade" => LevelCatalog.Phase,
        "Surya Prime" => LevelCatalog.Bulwark,
        _ => "",
    };

    /// <summary>Unlocked operatives in canonical roster order.</summary>
    public List<string> Unlocked() => RosterOrder.Where(_unlocked.Contains).ToList();

    /// <summary>Unlocked operatives fielded on this mission; Surya stays at the queue in Mission 5.</summary>
    public List<string> Available() => Unlocked().Where(IsAvailable).ToList();

    /// <summary>Separates story ownership from mission deployment without altering save data.</summary>
    public bool IsAvailable(string name) => IsUnlocked(name) && !(_mission == 5 && Normalize(name) == "Surya Prime");

    /// <summary>Explains a known operative's off-field role in the squad screen.</summary>
    public string AvailabilityReason(string name) => IsUnlocked(name) && !IsAvailable(name) ? "Protecting the queue" : "";

    /// <summary>The roster a player has at the start of mission <paramref name="level"/>.</summary>
    public static OperativeRoster ForLevelStart(int level)
    {
        var roster = new OperativeRoster { _mission = level };
        roster._unlocked.Add(Starter);
        foreach (string name in LevelCatalog.GrantedBefore(level))
            roster._unlocked.Add(Normalize(name));
        // Anyone who joined earlier already had their lesson; the starter's belongs to mission 1.
        foreach (string name in roster._unlocked)
        {
            if (level > 1 || name != Starter)
                roster._lessonsSeen.Add(name);
        }
        return roster;
    }

    /// <summary>Replaces <see cref="Current"/> with the roster for <paramref name="level"/> and returns it.</summary>
    public static OperativeRoster BeginLevel(int level) => _current = ForLevelStart(level);

    /// <summary>Maps any alias ("titan", "Kaito") to the operative's display name; unknown names become the starter.</summary>
    public static string Normalize(string name)
    {
        string trimmed = (name ?? "").Trim();
        if (trimmed.Length == 0)
            return Starter;
        foreach (string known in RosterOrder)
        {
            if (string.Equals(known, trimmed, StringComparison.OrdinalIgnoreCase))
                return known;
        }
        string lower = trimmed.ToLowerInvariant();
        bool Has(params string[] aliases) => aliases.Any(alias => lower.Contains(alias, StringComparison.Ordinal));
        if (Has("surya", "arjun"))
            return "Surya Prime";
        if (Has("oceanus", "kiana"))
            return "Oceanus";
        if (Has("mirage", "zayd"))
            return "Mirage Blade";
        if (Has("titan", "tariq", "apex"))
            return "Apex Titan";
        if (Has("phoenicia", "maya", "aura"))
            return "Aura Phoenicia";
        return Starter;
    }

    /// <summary>True when the operative has joined the squad.</summary>
    public bool IsUnlocked(string name) => _unlocked.Contains(Normalize(name));

    /// <summary>True when the squad has an operative whose signature ability has this tag.</summary>
    public bool HasAbility(string tag) => _unlocked.Any(name => AbilityTagOf(name) == tag);

    /// <summary>Adds an operative. Returns true only the first time, so recruit beats fire once.</summary>
    public bool Unlock(string name)
    {
        string normalized = Normalize(name);
        if (!_unlocked.Add(normalized))
            return false;
        OperativeUnlocked?.Invoke(normalized);
        return true;
    }

    /// <summary>Makes an unlocked operative active; locked operatives are refused.</summary>
    public bool SetActive(string name)
    {
        string normalized = Normalize(name);
        if (!IsAvailable(normalized))
            return false;
        if (Active != normalized)
        {
            Active = normalized;
            ActiveChanged?.Invoke(normalized);
        }
        return true;
    }

    /// <summary>Steps to the next (+1) or previous (-1) available operative, wrapping; returns the active name.</summary>
    public string Cycle(int direction)
    {
        List<string> list = Available();
        if (list.Count <= 1)
            return Active;
        int step = list.IndexOf(Active) + Math.Sign(direction);
        SetActive(list[((step % list.Count) + list.Count) % list.Count]);
        return Active;
    }

    /// <summary>True once the operative's ability lesson has been shown.</summary>
    public bool LessonSeen(string operative) => _lessonsSeen.Contains(Normalize(operative));

    /// <summary>Records that the operative's lesson is complete.</summary>
    public void MarkLessonSeen(string operative) => _lessonsSeen.Add(Normalize(operative));
}
