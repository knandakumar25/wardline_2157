using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Squad unlock rules, the mission catalogue, the language list and template filling.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class RosterAndCatalogTests
{
    /// <summary>Mission 1 has only the starter and the squad grows with the mission number.</summary>
    [GdUnit4.TestCase]
    public void SquadGrowsWithMissionNumber()
    {
        var first = OperativeRoster.ForLevelStart(1);
        Assert.That(first.Unlocked(), Is.EqualTo(new[] { "Cyber Shogun" }));
        Assert.That(first.Active, Is.EqualTo("Cyber Shogun"));
        foreach (var (mission, size) in new[] { (2, 1), (3, 3), (4, 5), (5, 6) })
            Assert.That(OperativeRoster.ForLevelStart(mission).Unlocked().Count, Is.EqualTo(size), $"mission {mission}");
    }

    /// <summary>Unlocking raises once, and aliases count.</summary>
    [GdUnit4.TestCase]
    public void UnlockIsIdempotent()
    {
        var roster = OperativeRoster.ForLevelStart(2);
        int raised = 0;
        roster.OperativeUnlocked += _ => raised++;
        Assert.That(roster.Unlock("oceanus"), Is.True);
        Assert.That(roster.Unlock("Oceanus"), Is.False);
        Assert.That(raised, Is.EqualTo(1));
        Assert.That(roster.IsUnlocked("Kiana"), Is.True);
    }

    /// <summary>Locked operatives are refused and cycling wraps through unlocked ones only.</summary>
    [GdUnit4.TestCase]
    public void ActiveAndCycle()
    {
        var one = OperativeRoster.ForLevelStart(1);
        Assert.That(one.SetActive("Apex Titan"), Is.False);
        Assert.That(one.Active, Is.EqualTo("Cyber Shogun"));
        Assert.That(one.Cycle(1), Is.EqualTo("Cyber Shogun"));
        var three = OperativeRoster.ForLevelStart(3);
        foreach (var (step, name) in new[] { (1, "Oceanus"), (1, "Apex Titan"), (1, "Cyber Shogun"), (-1, "Apex Titan") })
            Assert.That(three.Cycle(step), Is.EqualTo(name));
    }

    /// <summary>Lessons count as seen only for earlier joiners.</summary>
    [GdUnit4.TestCase]
    public void LessonsAreSeenOnlyForEarlierJoiners()
    {
        Assert.That(OperativeRoster.ForLevelStart(1).LessonSeen("Cyber Shogun"), Is.False);
        var later = OperativeRoster.ForLevelStart(3);
        Assert.That(later.LessonSeen("Cyber Shogun") && later.LessonSeen("Oceanus"), Is.True);
        later.Unlock("Aura Phoenicia");
        Assert.That(later.LessonSeen("Aura Phoenicia"), Is.False);
        later.MarkLessonSeen("Aura Phoenicia");
        Assert.That(later.LessonSeen("Aura Phoenicia"), Is.True);
    }

    /// <summary>Six distinct ability tags, each owned by the end of the mission that needs it.</summary>
    [GdUnit4.TestCase]
    public void AbilitiesAreAvailableByTheirMission()
    {
        var tags = OperativeRoster.RosterOrder.Select(OperativeRoster.AbilityTagOf).ToList();
        Assert.That(tags, Has.None.Empty);
        Assert.That(tags.Distinct().Count(), Is.EqualTo(6));
        foreach (var level in LevelCatalog.All)
        {
            var squad = OperativeRoster.ForLevelStart(level.Number);
            foreach (string name in level.Grants)
                squad.Unlock(name);
            foreach (string tag in level.Abilities)
                Assert.That(squad.HasAbility(tag), Is.True, $"mission {level.Number} requires {tag}");
        }
    }

    /// <summary>Missions are numbered without gaps and out-of-range numbers clamp.</summary>
    [GdUnit4.TestCase]
    public void CatalogIsContiguousAndClamps()
    {
        Assert.That(LevelCatalog.All.Select(level => level.Number), Is.EqualTo(Enumerable.Range(1, LevelCatalog.Count)));
        Assert.That(LevelCatalog.ClampNumber(0), Is.EqualTo(1));
        Assert.That(LevelCatalog.ClampNumber(12), Is.EqualTo(LevelCatalog.Count));
        Assert.That(LevelCatalog.HasNext(LevelCatalog.Count), Is.False);
        Assert.That(LevelCatalog.ScenePath(1), Does.EndWith("mission1.tscn"));
    }

    /// <summary>Every operative but the starter is granted exactly once.</summary>
    [GdUnit4.TestCase]
    public void EveryNonStarterOperativeIsGrantedOnce()
    {
        var granted = LevelCatalog.All.SelectMany(level => level.Grants).Select(OperativeRoster.Normalize).ToList();
        Assert.That(granted, Is.Unique);
        Assert.That(granted, Is.EquivalentTo(OperativeRoster.RosterOrder.Where(name => name != OperativeRoster.Starter)));
    }

    /// <summary>Seventeen languages that round-trip by key and code.</summary>
    [GdUnit4.TestCase]
    public void SeventeenLanguagesRoundTrip()
    {
        var languages = LocaleCatalog.All.ToList();
        Assert.That(languages.Count, Is.EqualTo(17));
        Assert.That(languages.Select(language => language.DisplayName), Is.Unique);
        foreach (var language in languages)
        {
            Assert.That(LocaleCatalog.Resolve(language.Key), Is.SameAs(language));
            Assert.That(LocaleCatalog.Resolve(language.Iso.Replace("_", "-")), Is.SameAs(language));
        }
    }

    /// <summary>Regional codes resolve to the intended language, with the right font and direction.</summary>
    [GdUnit4.TestCase]
    public void AliasesFontsAndDirection()
    {
        foreach (var (code, key) in new[] { ("zh-Hant-HK", "traditionalchinese"), ("zh-Hans-SG", "mandarin"), ("zh-HK", "traditionalchinese"),
            ("zh-CN", "mandarin"), ("zh", "mandarin"), ("iw-IL", "hebrew"), ("in-ID", "indonesian"), ("fr-CA", "eurofrench"),
            ("pt-PT", "brazilianportuguese"), ("tr-TR", "turkish"), ("unsupported", "english") })
            Assert.That(LocaleCatalog.Resolve(code).Key, Is.EqualTo(key), code);
        Assert.That(LocaleCatalog.Resolve("mandarin").Font, Is.EqualTo("NotoSansCJKsc-Regular.otf"));
        Assert.That(LocaleCatalog.Resolve("traditionalchinese").Font, Is.EqualTo("NotoSansCJKtc-Regular.otf"));
        Assert.That(LocaleCatalog.All.Where(language => language.Rtl).Select(language => language.Key), Is.EquivalentTo(new[] { "arabic", "hebrew" }));
    }

    /// <summary>Placeholder values are inserted once, not expanded again.</summary>
    [GdUnit4.TestCase]
    public void PlaceholderValuesAreInsertedOnlyOnce()
    {
        var values = new Dictionary<string, object> { ["name"] = "User {count}", ["count"] = 3 };
        Assert.That(LocalizedTemplate.Fill("{count}: {name} / {count}", values), Is.EqualTo("3: User {count} / 3"));
        Assert.That(LocalizedTemplate.Fill("{unknown}", values), Is.EqualTo("{unknown}"));
    }
}
