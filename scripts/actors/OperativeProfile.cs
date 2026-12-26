using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>Statistics, abilities, mobility and neon styling of one playable operative.</summary>
public sealed record OperativeProfile(string Id, string DisplayName, string CivilianName, string ClassTag,
    string PrimaryAbilityName, string SecondaryAbilityName, string DashAbilityName, float MaxHealth, float MaxShield,
    float MoveSpeed, float JumpVelocity, float DashCooldown, float DashSpeed, float MeleePrimaryDamage,
    float MeleeSecondaryDamage, float ShieldRegenRate, float DamageReduction, Color ThemeColor, Color AuraModulate);

/// <summary>Operative profiles and lookups for deployment.</summary>
public static class OperativeRegistry
{
    private static readonly Dictionary<string, OperativeProfile> Profiles = new()
    {
        ["Cyber Shogun"] = new("cyber_shogun", "Cyber Shogun", "Kaito Kurogane", "VANGUARD // STRIKER", "Shogun's Flash", "Kinetic Parry", "Blade Dash",
            100, 50, 400, -1000, 1.0f, 800, 35, 25, 15, 0.0f, new Color(0f, 0.94f, 1f), new Color(1f, 1f, 1f)),
        ["Surya Prime"] = new("surya_prime", "Surya Prime", "Arjun Varma", "SOLAR BULWARK // TANK", "Solar Shield Bash", "Aegis of the Sun", "Vanguard Dash",
            140, 80, 360, -960, 1.4f, 700, 45, 30, 20, 0.15f, new Color(1f, 0.84f, 0.1f), new Color(1.2f, 1.05f, 0.7f)),
        ["Oceanus"] = new("oceanus", "Oceanus", "Kiana Vaea", "HYDRO VANGUARD // TACTICIAN", "Tidal Torrent", "Maelstrom Vortex", "Aqua Jet",
            90, 70, 430, -1020, 0.8f, 860, 30, 22, 25, 0.05f, new Color(0f, 0.92f, 0.85f), new Color(0.8f, 1.15f, 1.1f)),
        ["Mirage Blade"] = new("mirage_blade", "Mirage Blade", "Zayd Al-Mansoor", "PHANTOM INFILTRATOR // ASSASSIN", "Phase Blink", "Holographic Decoy", "Phase Dash",
            80, 40, 460, -1060, 0.6f, 1000, 44, 28, 12, 0.0f, new Color(0.1f, 1f, 0.5f), new Color(0.75f, 1.25f, 0.85f)),
        ["Apex Titan"] = new("apex_titan", "Apex Titan", "King Tariq Nzinga", "ELECTRO-MAGNETIC // JUGGERNAUT", "Tectonic Slam", "Magnetic Tether", "Titan Surge",
            160, 60, 340, -940, 1.6f, 750, 52, 35, 16, 0.20f, new Color(0.7f, 0.2f, 1f), new Color(1.15f, 0.85f, 1.3f)),
        ["Aura Phoenicia"] = new("phoenicia", "Aura Phoenicia", "Maya Khoury", "PRISMATIC RESONANCE // SOUND WEAVER", "Harmonic Pulse", "Prism Reverberation", "Wave Glide",
            95, 55, 420, -1010, 0.85f, 830, 34, 24, 18, 0.08f, new Color(1f, 0.2f, 0.65f), new Color(1.2f, 0.85f, 1.15f)),
    };

    private static readonly (string Name, string[] Words)[] Aliases =
    {
        ("Cyber Shogun", new[] { "shogun", "kaito" }), ("Surya Prime", new[] { "surya", "arjun" }),
        ("Oceanus", new[] { "oceanus", "kiana" }), ("Mirage Blade", new[] { "mirage", "zayd" }),
        ("Apex Titan", new[] { "titan", "tariq", "apex" }), ("Aura Phoenicia", new[] { "phoenicia", "maya", "aura" }),
    };

    /// <summary>All six profiles.</summary>
    public static IReadOnlyList<OperativeProfile> All => Profiles.Values.ToList();

    /// <summary>
    /// The profile for a name: exact names ignoring case, then aliases such as "kaito". Blank or
    /// unknown names give Cyber Shogun.
    /// </summary>
    public static OperativeProfile GetProfile(string name = "")
    {
        string trimmed = (name ?? "").Trim();
        foreach (var (key, profile) in Profiles)
        {
            if (key.Equals(trimmed, StringComparison.OrdinalIgnoreCase))
                return profile;
        }
        string lower = trimmed.ToLowerInvariant();
        foreach (var (key, words) in Aliases)
        {
            if (words.Any(lower.Contains))
                return Profiles[key];
        }
        return Profiles["Cyber Shogun"];
    }
}
