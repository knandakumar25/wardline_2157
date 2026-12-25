using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Wardline;
namespace AxiomForce.Tests;


[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class CharacterProgressionTests
{
    [GdUnit4.TestCase]
    public void TestProgressionCurve_Values()
    {
        // Level 1 -> 2: 100
        Assert.That(CharacterProgressionManager.GetRequiredSparksForLevel(1), Is.EqualTo(100));

        // Level 2 -> 3: 100 + 140*1 + 10*1 = 250
        Assert.That(CharacterProgressionManager.GetRequiredSparksForLevel(2), Is.EqualTo(250));

        // Level 3 -> 4: 100 + 140*2 + 10*4 = 420
        Assert.That(CharacterProgressionManager.GetRequiredSparksForLevel(3), Is.EqualTo(420));

        // Max Level (10) or beyond should return 0 required sparks
        Assert.That(CharacterProgressionManager.GetRequiredSparksForLevel(10), Is.EqualTo(0));
        Assert.That(CharacterProgressionManager.GetRequiredSparksForLevel(15), Is.EqualTo(0));
    }

    [GdUnit4.TestCase]
    public void TestHeroUpgradeDefs_AllSixOperativesExist()
    {
        string[] operatives = {
            "Cyber Shogun",
            "Oceanus",
            "Surya Prime",
            "Mirage Blade",
            "Apex Titan",
            "Aura Phoenicia"
        };

        foreach (var op in operatives)
        {
            var defs = CharacterUpgradeDefs.GetDefs(op);
            Assert.That(defs, Is.Not.Null, $"Upgrade tracks for {op} should not be null");
            Assert.That(defs.Count, Is.EqualTo(3), $"{op} should have exactly 3 upgrade tracks");

            for (int i = 0; i < defs.Count; i++)
            {
                Assert.That(defs[i].Name, Is.Not.Empty, $"{op} track {i} must have a name");
                Assert.That(defs[i].StatBonusPerRank, Is.GreaterThan(0), $"{op} track {i} bonus must be positive");
                Assert.That(defs[i].RankDescriptions.Count, Is.GreaterThanOrEqualTo(5), $"{op} track {i} descriptions");
            }
        }
    }

    [GdUnit4.TestCase]
    public void TestOperativeProgression_ProgressionDataModel()
    {
        var data = new CharacterProgressionManager.OperativeData();
        Assert.That(data.Level, Is.EqualTo(1));
        Assert.That(data.Sparks, Is.EqualTo(0));
        Assert.That(data.Points, Is.EqualTo(0));
        Assert.That(data.Ranks.Length, Is.EqualTo(3));
        Assert.That(data.Ranks[0], Is.EqualTo(0));
    }

    [GdUnit4.TestCase]
    public void TestOperativeProgression_SaveDataModelDefaults()
    {
        var manager = new CharacterProgressionManager();
        Assert.That(manager.GlobalSparksBank, Is.EqualTo(250));
        manager.Free();
    }
}
