using System.Linq;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Jumping and the ground pound's rules, and the open world's buttons for them.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class WorldJumpTests
{
    /// <summary>Removes what a test added.</summary>
    [GdUnit4.AfterTest]
    public void Unload() => Cleanup();

    /// <summary>Steps an arc until it is on the ground; returns how many pounds landed.</summary>
    private static int Settle(JumpArc arc)
    {
        int landed = 0;
        for (int step = 0; step < 120; step++)
            if (arc.Tick(1 / 60f))
                landed++;
        return landed;
    }

    /// <summary>A jump leaves and returns; a pound needs the air, lands once and holds the hero briefly.</summary>
    [GdUnit4.TestCase]
    public void ArcJumpsAndPounds()
    {
        var arc = new JumpArc();
        Assert.That(arc.Pound(), Is.False);
        Assert.That(arc.Jump(), Is.True);
        Assert.That(arc.Jump(), Is.False);
        Assert.That(Settle(arc), Is.Zero);
        Assert.That(arc.Airborne, Is.False);
        arc.Jump();
        for (int step = 0; step < 15; step++)
            arc.Tick(1 / 60f);
        Assert.That(arc.Vaulting, Is.True);
        Assert.That(arc.Pound(), Is.True);
        int landed = 0;
        while (!arc.Recovering)
            if (arc.Tick(1 / 60f))
                landed++;
        Assert.That(arc.Rooted, Is.True);
        Assert.That(arc.Jump(), Is.False);
        Assert.That(landed + Settle(arc), Is.EqualTo(1));
        Assert.That(arc.Rooted, Is.False);
    }

    /// <summary>In the open world a jump clears a drone's strike and a dodge is refused in the air.</summary>
    [GdUnit4.TestCase]
    public void WorldPlayerJumpsOverStrikes()
    {
        InputActionDefaults.Initialize();
        var player = Add(new ExplorationPlayer());
        double full = player.CurrentHealth + player.CurrentShield;
        Assert.That(player.ExecuteJump(), Is.True);
        for (int step = 0; step < 15; step++)
            player.Air.Tick(1 / 60f);
        player.TakeDamage(20);
        Assert.That(player.CurrentHealth + player.CurrentShield, Is.EqualTo(full));
        Assert.That(player.ExecuteDodge(), Is.False);
        Assert.That(player.ExecuteGroundPound(), Is.True);
    }

    /// <summary>A pound hits every drone near the hero, behind as well as ahead, and no far one.</summary>
    [GdUnit4.TestCase]
    public void PoundHitsDronesAllAround()
    {
        var encounter = Add(new WorldEncounterController());
        encounter.TrySpawn(2, 0);
        encounter.TrySpawn(-2, 0);
        encounter.TrySpawn(20, 0);
        Assert.That(encounter.ResolvePound(new WorldPoint(0, 0), WorldHostile.MaxHealth), Is.EqualTo(2));
        Assert.That(encounter.LiveCount, Is.EqualTo(1));
    }

    /// <summary>The open world's jump, dodge and vehicle keys do not collide, and touch has a Jump button.</summary>
    [GdUnit4.TestCase]
    public void WorldButtons()
    {
        InputActionDefaults.Initialize();
        Key Bound(string action) => InputMap.ActionGetEvents(action).OfType<InputEventKey>().First().PhysicalKeycode;
        Assert.That(Bound("world_jump"), Is.EqualTo(Key.Space));
        Assert.That(Bound("world_dodge"), Is.EqualTo(Key.V));
        Assert.That(Bound("world_bike"), Is.EqualTo(Key.B));
        Assert.That(TouchLayout.World().Actions(), Does.Contain("world_jump"));
    }
}
