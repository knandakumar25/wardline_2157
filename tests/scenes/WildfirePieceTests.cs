using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Finite encounters, artillery warnings and the shielded objective.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class WildfirePieceTests
{
    /// <summary>Frees the pieces.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>A host with one encounter of this many members.</summary>
    private static (CombatHost, WildfireEncounter) Make(string id, int members)
    {
        var host = Add(new CombatHost());
        var encounter = new WildfireEncounter { Id = id, Mission = host,
            Members = Enumerable.Range(0, members).Select(i => (new Vector2(i * 50, 0), i == 0)).ToArray() };
        host.AddChild(encounter);
        return (host, encounter);
    }

    /// <summary>A member's defeat, as the enemy would report it.</summary>
    private static void Defeat(WildfireEncounter encounter, int member, object generation) => Call(encounter, "MemberDefeated", member, generation);

    /// <summary>An encounter wakes once and completes when every member falls.</summary>
    [GdUnit4.TestCase]
    public void EncounterActivatesOnceAndCompletes()
    {
        var (host, encounter) = Make("g1", 2);
        encounter.Activate();
        encounter.Activate();
        Assert.That((encounter.GetChildCount(), encounter.LivingMembers), Is.EqualTo((2, 2)));
        var generation = Get<object>(encounter, "_generation");
        Defeat(encounter, 0, generation);
        Defeat(encounter, 0, generation);
        Assert.That(encounter.RemainingMembers, Is.EqualTo(1));
        Defeat(encounter, 1, generation);
        Assert.That((encounter.Completed, encounter.Active), Is.EqualTo((true, false)));
        Assert.That(host.Rewards, Is.EqualTo(new[] { "g1:0", "g1:1" }));
    }

    /// <summary>A defeat reported for an abandoned attempt changes nothing.</summary>
    [GdUnit4.TestCase]
    public void ResetIgnoresStaleCallbacks()
    {
        var (host, encounter) = Make("g2", 1);
        encounter.Activate();
        var old = Get<object>(encounter, "_generation");
        encounter.ResetIncomplete();
        Defeat(encounter, 0, old);
        Assert.That(encounter.Completed, Is.False);
        Assert.That(host.Rewards, Is.Empty);
    }

    /// <summary>The combat budget can refuse a group.</summary>
    [GdUnit4.TestCase]
    public void BudgetRefuses()
    {
        var (host, encounter) = Make("g3", 1);
        host.Budget = 0;
        encounter.Activate();
        Assert.That(encounter.Active, Is.False);
    }

    /// <summary>One warning at a time, snapped inside a lane, and none after the guns stop.</summary>
    [GdUnit4.TestCase]
    public void ArtilleryLanes()
    {
        var host = Add(new CombatHost());
        var mission = Own(new ConcreteWildfireMission());
        Set(mission, "_player", Own(new PalaceOperative()));
        var artillery = new WildfireArtillery { Mission = mission, Lanes = new[] { new Rect2(0, 0, 1000, 500) } };
        host.AddChild(artillery);
        artillery.SetPhysicsProcess(false);
        Assert.That(artillery.TryWarn(new Vector2(2000, 100)), Is.False);
        Assert.That(artillery.TryWarn(new Vector2(50, 100)), Is.True);
        Assert.That(artillery.LockedTarget, Is.EqualTo(new Vector2(120, 500)));
        Assert.That(artillery.TryWarn(new Vector2(500, 100)), Is.False);
        artillery.StopForever();
        Assert.That(artillery.WarningRemaining, Is.EqualTo(0f));
        Assert.That(artillery.TryWarn(new Vector2(500, 100)), Is.False);
    }

    /// <summary>A shield absorbs damage until it is broken, and the beacon neutralises once.</summary>
    [GdUnit4.TestCase]
    public void ShieldedObjective()
    {
        var objective = Add(new PalaceObjective { Kind = "Beacon", ShieldCharges = 1 });
        int fired = 0;
        objective.Neutralized += () => fired++;
        objective.TakeDamage(500f);
        Assert.That(objective.CurrentHealth, Is.EqualTo(210f));
        Assert.That(objective.HitShield(), Is.True);
        objective.TakeDamage(500f);
        objective.TakeDamage(500f);
        Assert.That((fired, objective.Collected), Is.EqualTo((1, true)));
    }
}
