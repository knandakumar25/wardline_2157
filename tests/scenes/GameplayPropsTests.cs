using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Small gameplay props: the objective marker and the skyline's hash and palettes.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class GameplayPropsTests
{
    /// <summary>Frees the props.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>A beacon objective loses health, then neutralises exactly once.</summary>
    [GdUnit4.TestCase]
    public void BeaconNeutralisesOnce()
    {
        var objective = new IsometricLevelObjective { Kind = "Beacon" };
        Add(objective);
        int fired = 0;
        objective.Neutralized += () => fired++;
        objective.TakeDamage(100f);
        Assert.That(objective.CurrentHealth, Is.EqualTo(160f));
        objective.TakeDamage(1000f);
        objective.TakeDamage(1000f);
        Assert.That(fired, Is.EqualTo(1));
    }

    /// <summary>Non-beacons ignore damage.</summary>
    [GdUnit4.TestCase]
    public void FragmentIgnoresDamage()
    {
        var objective = Add(new IsometricLevelObjective());
        objective.TakeDamage(500f);
        Assert.That(objective.CurrentHealth, Is.EqualTo(260f));
    }

    /// <summary>The skyline hash is stable and in range; every palette gives seven colours.</summary>
    [GdUnit4.TestCase]
    public void SkylineHashAndPalettes()
    {
        float Hash(float x, float y) => (float)Call(typeof(SkylineBackdrop), "Hash", x, y);
        Assert.That(Hash(3f, 4f), Is.EqualTo(Hash(3f, 4f)));
        Assert.That(Hash(7f, 1f), Is.InRange(0f, 0.999999f));
        var skyline = Own(new SkylineBackdrop());
        foreach (SkylinePalette palette in Enum.GetValues<SkylinePalette>())
        {
            skyline.Palette = palette;
            var colours = (System.Runtime.CompilerServices.ITuple)Call(skyline, "Colours");
            Assert.That(colours.Length, Is.EqualTo(7), palette.ToString());
        }
    }
}
