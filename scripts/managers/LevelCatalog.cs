using System;
using System.Collections.Generic;
using System.Linq;

namespace Wardline;

/// <summary>
/// The single ordered list of campaign missions. Level selection, save and resume, level-to-level
/// transitions and the operative unlock schedule all read this, so adding a mission is one new row
/// plus one scene.
/// </summary>
public static class LevelCatalog
{
    /// <summary>Ability tags, one per operative's signature ability.</summary>
    public const string Parry = "parry", Douse = "douse", Slam = "slam", Resonate = "resonate", Phase = "phase", Bulwark = "bulwark";

    /// <summary>Every ability tag, in the order the late missions list them.</summary>
    public static readonly IReadOnlyList<string> AllAbilities = new[] { Parry, Douse, Slam, Resonate, Phase, Bulwark };

    /// <summary>
    /// One mission. <c>Number</c> is 1-based and is the value stored in a save's current level;
    /// <c>NarrativeKey</c> is the key into assets/narrative/*.json "levels"; <c>Grants</c> are the
    /// operatives who join during the mission, in order; <c>Abilities</c> are the tags the mission's
    /// required route needs.
    /// </summary>
    public sealed record Entry(int Number, string Title, IReadOnlyList<string> Grants, IReadOnlyList<string> Abilities)
    {
        public string ScenePath => Number <= 3 ? $"res://scenes/prototype3d/mission{Number}.tscn" : $"res://scenes/gameplay/level{Number}.tscn";
        public string NarrativeKey => Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private static readonly string[] None = Array.Empty<string>();

    /// <summary>All missions in play order.</summary>
    public static readonly IReadOnlyList<Entry> All = new Entry[]
    {
        new(1, "Ghost in the Gridlock", None, new[] { Parry }),
        new(2, "The Concrete Wildfire", new[] { "Oceanus", "Apex Titan" }, new[] { Parry, Douse, Slam }),
        new(3, "Neon Rust and Data Dust", new[] { "Aura Phoenicia", "Mirage Blade" }, new[] { Slam, Resonate, Phase }),
        new(4, "Shattered Aegis", new[] { "Surya Prime" }, new[] { Phase, Bulwark }),
        new(5, "Names Without Numbers", None, new[] { Phase, Resonate, Douse, Slam }),
        new(6, "Cyber-Grave Labs", None, AllAbilities),
        new(7, "The Foundry Forge", None, AllAbilities),
        new(8, "Stratos Docks", None, AllAbilities),
        new(9, "Spire Outer Hull", None, AllAbilities),
        new(10, "The Cyber-Nexus", None, AllAbilities),
        new(11, "The Apex Bastion", None, AllAbilities),
        new(12, "Judgment Day", None, AllAbilities),
    };

    /// <summary>Number of playable missions.</summary>
    public static int Count => All.Count;

    /// <summary>Clamps any saved or requested number into 1..Count (old saves may hold 0).</summary>
    public static int ClampNumber(int number) => Math.Clamp(number, 1, Count);

    /// <summary>The entry for a (clamped) mission number.</summary>
    public static Entry GetEntry(int number) => All[ClampNumber(number) - 1];

    /// <summary>Scene path for a (clamped) mission number.</summary>
    public static string ScenePath(int number) => GetEntry(number).ScenePath;

    /// <summary>True when a mission follows <paramref name="number"/>.</summary>
    public static bool HasNext(int number) => number < Count;

    /// <summary>Operatives who have joined by the start of a mission: everyone granted earlier.</summary>
    public static List<string> GrantedBefore(int number) =>
        All.Where(entry => entry.Number < number).SelectMany(entry => entry.Grants).ToList();
}
