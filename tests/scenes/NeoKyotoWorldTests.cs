using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The weather cycle and a preview load of the open world with no campaign.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class NeoKyotoWorldTests
{
    /// <summary>Frees the world.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>The 48-minute weather cycle: clear, rain, fog, storm, then wraps.</summary>
    [GdUnit4.TestCase]
    public void WeatherCycle()
    {
        (double, WeatherState)[] expected = { (0.0, WeatherState.Clear), (23.9, WeatherState.Clear), (24.0, WeatherState.Rain),
            (32.0, WeatherState.Fog), (40.0, WeatherState.RegionalStorm), (48.0, WeatherState.Clear) };
        foreach (var (minutes, weather) in expected)
            Assert.That(NeoKyotoWorld.WeatherForTime(minutes), Is.EqualTo(weather), $"minute {minutes}");
    }

    /// <summary>The scene builds its HUD, loads the unsaved preview and streams chunks.</summary>
    [GdUnit4.TestCase]
    public async Task PreviewLoadsAndStreams()
    {
        NeoKyotoWorld world = Add(new NeoKyotoWorld());
        await Frames(120);
        var state = world.InspectionState();
        Assert.That(state["busy"].AsBool(), Is.False);
        Assert.That(state["weather"].AsString(), Is.EqualTo("Clear"));
        Assert.That(state["resident"].AsInt32(), Is.GreaterThan(0));
    }
}
