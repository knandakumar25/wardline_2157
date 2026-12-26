using System;
using System.Collections.Generic;
using Godot;

namespace Wardline;

/// <summary>
/// The rules for the 13 approved achievements and 6 stats (docs/EOS_ACHIEVEMENTS_PROPOSAL.md). Pure
/// logic with no save or network access. The achievements autoload feeds it game events, stores its
/// state locally and passes what it reports to Epic Online Services. Every event method returns the
/// achievement ids that the event unlocked for the first time. Stats never go down.
/// </summary>
public sealed class AchievementRules
{
    public const string FirstBlood = "first_blood", Act1Clear = "act_1_clear", Act2Clear = "act_2_clear",
        Act3Clear = "act_3_clear", VanguardXDown = "vanguard_x_down", AllBosses = "all_bosses",
        SquadComplete = "squad_complete", OpenWorld = "open_world", SkyportOpen = "skyport_open",
        FarCities = "far_cities", FlawlessMission = "flawless_mission", ParryMaster = "parry_master",
        MirageBladeDash = "mirage_blade_dash";

    /// <summary>Every achievement id, in the order the proposal lists them.</summary>
    public static readonly IReadOnlyList<string> AllIds = new[]
    {
        FirstBlood, Act1Clear, Act2Clear, Act3Clear, VanguardXDown, AllBosses, SquadComplete, OpenWorld,
        SkyportOpen, FarCities, FlawlessMission, ParryMaster, MirageBladeDash,
    };

    /// <summary>Script class names of the seven bosses, which is how a defeated boss is identified.</summary>
    public static readonly IReadOnlyList<string> Bosses = new[]
    {
        "CyberBossMech2D", "AeroCenturionBoss2D", "BastionPraetorBoss2D", "IgnisColossusBoss2D",
        "NexusOverseerBoss2D", "SpireSentinelBoss2D", "VoidCommanderBoss2D",
    };

    /// <summary>City ids that open only after the campaign is cleared.</summary>
    public static readonly IReadOnlyList<string> FarCityIds = new[] { "rio", "reykjavik", "sydney", "mothership" };

    public const int ParriesNeeded = 50;
    public const int DashesNeeded = 100;
    public const int OperativesTotal = 6;

    private static readonly string[] Nothing = Array.Empty<string>();

    /// <summary>Achievement ids already unlocked, in unlock order.</summary>
    public readonly List<string> Unlocked = new();

    /// <summary>Distinct bosses defeated.</summary>
    public readonly List<string> BossesDown = new();

    public int MissionsCleared;
    public int OperativesUnlocked = 1;
    public int CitiesUnlocked;
    public int ParriesLandedCount;
    public int MirageDashes;
    public double PlaytimeSeconds;

    /// <summary>Unlocks <paramref name="id"/> once; returns it, or nothing if it was already unlocked.</summary>
    private IReadOnlyList<string> Unlock(string id)
    {
        if (Unlocked.Contains(id))
            return Nothing;
        Unlocked.Add(id);
        return new[] { id };
    }

    /// <summary>An enemy was defeated. The first one unlocks first_blood.</summary>
    public IReadOnlyList<string> EnemyDefeated() => Unlock(FirstBlood);

    /// <summary>A boss was defeated, identified by its script class name. Unknown names are ignored.</summary>
    public IReadOnlyList<string> BossDefeated(string bossClass)
    {
        var result = new List<string>();
        if (!((IList<string>)Bosses).Contains(bossClass))
            return result;
        if (!BossesDown.Contains(bossClass))
            BossesDown.Add(bossClass);
        if (bossClass == "CyberBossMech2D")
            result.AddRange(Unlock(VanguardXDown));
        if (BossesDown.Count >= Bosses.Count)
            result.AddRange(Unlock(AllBosses));
        return result;
    }

    /// <summary>A parry deflected an attack.</summary>
    public IReadOnlyList<string> ParryLanded() => ++ParriesLandedCount >= ParriesNeeded ? Unlock(ParryMaster) : Nothing;

    /// <summary>Mirage Blade dashed.</summary>
    public IReadOnlyList<string> MirageDashed() => ++MirageDashes >= DashesNeeded ? Unlock(MirageBladeDash) : Nothing;

    /// <summary>
    /// A campaign mission was settled. <paramref name="flawless"/> means the player took no damage;
    /// <paramref name="cities"/> counts cities open beyond Los Angeles and <paramref name="farCities"/>
    /// the post-campaign ones.
    /// </summary>
    public IReadOnlyList<string> MissionCleared(int mission, bool flawless, int operatives, int cities, int farCities)
    {
        var result = new List<string>();
        MissionsCleared = Math.Max(MissionsCleared, mission);
        OperativesUnlocked = Math.Max(OperativesUnlocked, operatives);
        CitiesUnlocked = Math.Max(CitiesUnlocked, cities);
        void Grant(bool earned, string id)
        {
            if (earned)
                result.AddRange(Unlock(id));
        }
        Grant(mission >= 1, OpenWorld);
        Grant(mission >= 4, Act1Clear);
        Grant(mission >= 8, Act2Clear);
        Grant(mission >= 12, Act3Clear);
        Grant(flawless, FlawlessMission);
        Grant(operatives >= OperativesTotal, SquadComplete);
        Grant(cities >= 1, SkyportOpen);
        Grant(farCities >= FarCityIds.Count, FarCities);
        return result;
    }

    /// <summary>Adds play time.</summary>
    public void AddPlaytime(double seconds) => PlaytimeSeconds += Math.Max(0.0, seconds);

    /// <summary>The six stats as running totals, keyed by the EOS stat names.</summary>
    public Dictionary<string, int> Stats() => new()
    {
        { "missions_cleared", MissionsCleared },
        { "bosses_defeated", BossesDown.Count },
        { "operatives_unlocked", OperativesUnlocked },
        { "cities_unlocked", CitiesUnlocked },
        { "parries_landed", ParriesLandedCount },
        { "total_playtime_seconds", (int)PlaytimeSeconds },
    };

    /// <summary>The state to write to the local file.</summary>
    public Godot.Collections.Dictionary ToDictionary()
    {
        var unlocked = new Godot.Collections.Array();
        foreach (string id in Unlocked)
            unlocked.Add(id);
        var bosses = new Godot.Collections.Array();
        foreach (string boss in BossesDown)
            bosses.Add(boss);
        return new Godot.Collections.Dictionary
        {
            { "unlocked", unlocked }, { "bosses", bosses }, { "missions_cleared", MissionsCleared },
            { "operatives_unlocked", OperativesUnlocked }, { "cities_unlocked", CitiesUnlocked },
            { "parries_landed", ParriesLandedCount }, { "mirage_dashes", MirageDashes }, { "playtime_seconds", PlaytimeSeconds },
        };
    }

    /// <summary>
    /// Restores state written by <see cref="ToDictionary"/>. Missing or wrong-typed fields keep their
    /// defaults, so a damaged file can never crash the game.
    /// </summary>
    public static AchievementRules FromDictionary(Variant data)
    {
        var rules = new AchievementRules();
        if (data.VariantType != Variant.Type.Dictionary)
            return rules;
        var file = data.AsGodotDictionary();
        double Number(string key, double fallback) =>
            file.TryGetValue(key, out Variant value) && value.VariantType is Variant.Type.Int or Variant.Type.Float
                ? value.AsDouble() : fallback;
        void Keep(string key, IReadOnlyList<string> known, List<string> into)
        {
            if (!file.TryGetValue(key, out Variant list) || list.VariantType != Variant.Type.Array)
                return;
            foreach (Variant item in list.AsGodotArray())
            {
                string name = item.AsString();
                if (((IList<string>)known).Contains(name) && !into.Contains(name))
                    into.Add(name);
            }
        }
        Keep("unlocked", AllIds, rules.Unlocked);
        Keep("bosses", Bosses, rules.BossesDown);
        rules.MissionsCleared = (int)Math.Clamp(Number("missions_cleared", 0), 0, 12);
        rules.OperativesUnlocked = (int)Math.Clamp(Number("operatives_unlocked", 1), 1, OperativesTotal);
        rules.CitiesUnlocked = (int)Math.Clamp(Number("cities_unlocked", 0), 0, 16);
        rules.ParriesLandedCount = (int)Math.Max(0, Number("parries_landed", 0));
        rules.MirageDashes = (int)Math.Max(0, Number("mirage_dashes", 0));
        rules.PlaytimeSeconds = Math.Max(0.0, Number("playtime_seconds", 0));
        return rules;
    }
}
