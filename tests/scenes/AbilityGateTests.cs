using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Ability gates and timed hazards.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class AbilityGateTests
{
    /// <summary>Frees the gates.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>A gate of this kind at the origin, in the tree.</summary>
    private static AbilityGate Gate(GateKind kind) => Add(new AbilityGate { Kind = kind });

    /// <summary>Only the matching ability, in range, clears a rubble wall; the signal fires once.</summary>
    [GdUnit4.TestCase]
    public void RubbleNeedsSlamInRange()
    {
        var gate = Gate(GateKind.RubbleWall);
        int fired = 0;
        gate.GateCleared += () => fired++;
        Assert.That(gate.ReceiveAbility(LevelCatalog.Douse, Vector2.Zero, 1f), Is.False);
        Assert.That(gate.ReceiveAbility(LevelCatalog.Slam, new Vector2(1000, 0), 1f), Is.False);
        Assert.That(gate.ReceiveAbility(LevelCatalog.Slam, new Vector2(200, 0), 1f), Is.True);
        Assert.That(gate.Cleared, Is.True);
        Assert.That(gate.ReceiveAbility(LevelCatalog.Slam, new Vector2(200, 0), 1f), Is.False);
        Assert.That(fired, Is.EqualTo(1));
    }

    /// <summary>Fire must be ahead of the player; dousing is temporary unless secured for evacuation.</summary>
    [GdUnit4.TestCase]
    public void FireDirectionAndEvacuation()
    {
        var gate = Gate(GateKind.FireVent);
        Assert.That(gate.ReceiveAbility(LevelCatalog.Douse, new Vector2(-400, 0), -1f), Is.False);
        Assert.That(gate.ReceiveAbility(LevelCatalog.Douse, new Vector2(-400, 0), 1f), Is.True);
        Assert.That(gate.SecureForEvacuation(), Is.True);
        Set(gate, "_douseRemaining", 0f);
        gate._PhysicsProcess(0.1);
        Assert.That(gate.Cleared, Is.True);
    }

    /// <summary>A refusing acceptance callback blocks any change.</summary>
    [GdUnit4.TestCase]
    public void AcceptanceBlocks()
    {
        var gate = Gate(GateKind.SonicLock);
        gate.Acceptance = () => false;
        Assert.That(gate.ReceiveAbility(LevelCatalog.Resonate, Vector2.Zero, 1f), Is.False);
        Assert.That(gate.Cleared, Is.False);
    }

    /// <summary>Hazard timers cycle and the vent can be neutralised for good.</summary>
    [GdUnit4.TestCase]
    public void HazardCycles()
    {
        var vent = Add(new CoolantVent());
        Assert.That(vent.IsVenting, Is.True);
        vent._Process(2.5);
        Assert.That(vent.IsVenting, Is.False);
        vent._Process(2.0);
        Assert.That(vent.IsVenting, Is.True);
        vent.Neutralize();
        vent._Process(10.0);
        Assert.That(vent.IsVenting, Is.False);
        var grid = Add(new CyberLaserGrid2D());
        Assert.That(grid.IsLaserActive, Is.True);
        grid._Process(2.6);
        Assert.That(grid.IsLaserActive, Is.False);
    }
}
