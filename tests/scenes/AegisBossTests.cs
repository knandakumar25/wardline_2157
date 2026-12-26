using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The Vanguard-X fortress rules: damage only in recovery, phase boundaries, pylon shielding and cancel.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class AegisBossTests
{
    /// <summary>Frees the controller.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>A controller with a fake boss and mission.</summary>
    private static (AegisBossController, FortressMission) Make()
    {
        var mission = Add(new FortressMission());
        var controller = new AegisBossController { Mission = mission, Boss = Own(new CyberBossMech2D()) };
        Add(controller);
        return (controller, mission);
    }

    /// <summary>Hits are ignored unless the core is exposed or the hit is reflected counterfire.</summary>
    [GdUnit4.TestCase]
    public void DamageOnlyWhenExposedOrReflected()
    {
        var (controller, _) = Make();
        Assert.That(controller.ResolveDamage(300f, 50f), Is.EqualTo(300f));
        Assert.That(controller.ResolveDamage(300f, 50f, true), Is.EqualTo(250f));
        Set(controller, "Stage", "recovery");
        Assert.That(controller.ResolveDamage(300f, 50f), Is.EqualTo(250f));
    }

    /// <summary>Health stops at 200, then phase 2 starts with two shielding pylons.</summary>
    [GdUnit4.TestCase]
    public void PhaseTwoPylonsShield()
    {
        var (controller, mission) = Make();
        float health = controller.ResolveDamage(210f, 500f, true);
        Assert.That((health, controller.Phase), Is.EqualTo((200f, 2)));
        Assert.That(mission.Devices.Count, Is.EqualTo(2));
        Assert.That((controller.Shielded, controller.Stage), Is.EqualTo((true, "lockdown")));
        Assert.That(controller.ResolveDamage(200f, 50f, true), Is.EqualTo(200f), "shielded");
        foreach (var device in mission.Devices)
            Set(device, "IsOffline", true);
        Assert.That(controller.Shielded, Is.False);
        Assert.That(controller.ResolveDamage(200f, 500f, true), Is.EqualTo(100f));
        Assert.That(controller.Phase, Is.EqualTo(3));
        Assert.That(mission.Beats, Is.EqualTo(new[] { "phase2", "phase3" }));
    }

    /// <summary>Cancelling the attempt sets the stage offline and drops the shield.</summary>
    [GdUnit4.TestCase]
    public void CancelAttempt()
    {
        var (controller, _) = Make();
        controller.ResolveDamage(210f, 500f, true);
        controller.CancelAttempt();
        Assert.That((controller.Stage, controller.Shielded), Is.EqualTo(("offline", false)));
    }
}
