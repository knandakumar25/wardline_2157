using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Pure rules of the code-built missions, on levels that are never added to the tree.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class CodeLevelRuleTests
{
    /// <summary>Frees the levels.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>Each later mission maps to its art family.</summary>
    [GdUnit4.TestCase]
    public void EnvironmentFamily()
    {
        (LaterCodeLevel, string)[] missions =
        {
            (new CyberGraveMission(), "cyber_grave"), (new FoundryForgeMission(), "foundry_forge"),
            (new StratosDocksMission(), "stratos_docks"), (new SpireOuterHullMission(), "spire_outer_hull"),
            (new CyberNexusMission(), "cyber_nexus"), (new ApexBastionMission(), "apex_bastion"), (new JudgmentDayMission(), "judgment_day"),
        };
        foreach (var (mission, family) in missions)
            Assert.That(Get<string>(Own(mission), "EnvironmentFamily"), Is.EqualTo(family));
    }

    /// <summary>Evidence is only needed for actions the mission registered.</summary>
    [GdUnit4.TestCase]
    public void ActionEvidence()
    {
        var mission = Own(new CyberGraveMission());
        Assert.That(mission.HasActionEvidence("x"), Is.True);
        Get<HashSet<string>>(mission, "_requiredActions").Add("x");
        Assert.That(mission.HasActionEvidence("x"), Is.False);
        Get<HashSet<string>>(mission, "_actions").Add("x");
        Assert.That(mission.HasActionEvidence("x"), Is.True);
    }

    /// <summary>The span clamp accepts bounds in either order; the defaults are the documented ones.</summary>
    [GdUnit4.TestCase]
    public void ClampSpanAndDefaults()
    {
        float Clamp(float value, float a, float b) => (float)Call(typeof(CodeLevel), "ClampSpan", value, a, b);
        Assert.That((Clamp(5f, 10f, 0f), Clamp(-5f, 10f, 0f), Clamp(50f, 0f, 10f)), Is.EqualTo((5f, 0f, 10f)));
        var level = Own(new BareLevel());
        Assert.That(Get<Rect2I>(level, "WorldBounds"), Is.EqualTo(new Rect2I(0, -1300, 9460, 2120)));
        Assert.That((string)Call(level, "FragmentLog", 1), Does.Contain("district"));
        Assert.That(level.MusicPath, Is.EqualTo("res://assets/music/wardline/side-operation.ogg"));
    }
}
