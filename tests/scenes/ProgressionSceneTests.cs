using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Operative progression rules on a manager outside the tree (so nothing is saved), and the UI tone builder.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class ProgressionSceneTests
{
    /// <summary>Frees the managers.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>The spark curve, then 0 at the cap.</summary>
    [GdUnit4.TestCase]
    public void SparkCurve()
    {
        int[] expected = { 100, 250, 420, 610, 820, 1050, 1300, 1570, 1860 };
        for (int i = 0; i < expected.Length; i++)
            Assert.That(CharacterProgressionManager.GetRequiredSparksForLevel(i + 1), Is.EqualTo(expected[i]));
        Assert.That(CharacterProgressionManager.GetRequiredSparksForLevel(10), Is.EqualTo(0));
    }

    /// <summary>Level-up spends sparks and gives a point; a point buys a rank; respec refunds.</summary>
    [GdUnit4.TestCase]
    public void LevelUpgradeAndRespec()
    {
        var manager = Own(new CharacterProgressionManager());
        manager.AddSparks("Cyber Shogun", 100);
        Assert.That(manager.CanLevelUp("Cyber Shogun"), Is.True);
        Assert.That(manager.LevelUp("Cyber Shogun"), Is.True);
        var hero = manager.GetOperativeData("Cyber Shogun");
        Assert.That((hero.Level, hero.Points), Is.EqualTo((2, 1)));
        Assert.That(manager.PurchaseUpgrade("Cyber Shogun", 0), Is.True);
        Assert.That(manager.PurchaseUpgrade("Cyber Shogun", 0), Is.False);
        Assert.That(manager.PurchaseUpgrade("Cyber Shogun", 3), Is.False);
        manager.RespecUpgrades("Cyber Shogun");
        Assert.That((hero.Points, hero.Ranks[0]), Is.EqualTo((1, 0)));
    }

    /// <summary>Level scaling plus the damage track; Phoenicia is an alias of Aura Phoenicia.</summary>
    [GdUnit4.TestCase]
    public void ModifiersAndAlias()
    {
        var manager = Own(new CharacterProgressionManager());
        var hero = manager.GetOperativeData("Cyber Shogun");
        hero.Level = 3;
        hero.Ranks[0] = 2;
        var modifiers = manager.GetEffectiveModifiers("Cyber Shogun");
        Assert.That(modifiers.Health, Is.EqualTo(0.06f).Within(0.0001f));
        Assert.That(modifiers.Damage, Is.EqualTo(0.29f).Within(0.0001f));
        Assert.That(manager.GetOperativeData("Phoenicia"), Is.SameAs(manager.GetOperativeData("Aura Phoenicia")));
    }

    /// <summary>The UI sound synthesiser builds a 16-bit stream of the expected length.</summary>
    [GdUnit4.TestCase]
    public void UiSoundTone()
    {
        var wav = (AudioStreamWav)Call(typeof(UISoundManager), "SynthTone", 1200.0, 1600.0, 0.04, 0.4);
        Assert.That(wav.Data.Length, Is.EqualTo((int)(44100 * 0.04) * 2));
        Assert.That(wav.Format, Is.EqualTo(AudioStreamWav.FormatEnum.Format16Bits));
    }
}
