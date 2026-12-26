using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The operative table and the open-world player rules, on a player outside the scene tree.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class ExplorationPlayerTests
{
    /// <summary>Frees the players.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>Names, aliases and blanks resolve to the six operatives.</summary>
    [GdUnit4.TestCase]
    public void RegistryLookupAndAliases()
    {
        (string, string)[] expected = { ("oceanus", "Oceanus"), ("Kaito", "Cyber Shogun"), ("King Tariq", "Apex Titan"),
            ("Phoenicia", "Aura Phoenicia"), ("", "Cyber Shogun"), ("nobody", "Cyber Shogun") };
        foreach (var (name, display) in expected)
            Assert.That(OperativeRegistry.GetProfile(name).DisplayName, Is.EqualTo(display), name);
    }

    /// <summary>The stats in the project notes are unchanged.</summary>
    [GdUnit4.TestCase]
    public void RegistryStatsMatchTheDesignNotes()
    {
        var surya = OperativeRegistry.GetProfile("Surya Prime");
        Assert.That((surya.MaxHealth, surya.MaxShield), Is.EqualTo((140.0, 80.0)).Using<(double, double), (double, double)>((a, b) => a == b));
        Assert.That(surya.DamageReduction, Is.EqualTo(0.15).Within(0.0001));
        var mirage = OperativeRegistry.GetProfile("Mirage Blade");
        Assert.That(mirage.MoveSpeed, Is.EqualTo(460));
        Assert.That(mirage.DashSpeed, Is.EqualTo(1000));
        Assert.That(mirage.DashCooldown, Is.EqualTo(0.6).Within(0.0001));
        Assert.That(OperativeRegistry.GetProfile("Oceanus").ShieldRegenRate, Is.EqualTo(25));
        Assert.That(OperativeRegistry.GetProfile("Apex Titan").MaxHealth, Is.EqualTo(160));
        Assert.That(OperativeRegistry.GetProfile("Aura Phoenicia").DashCooldown, Is.EqualTo(0.85).Within(0.0001));
        Assert.That(OperativeRegistry.GetProfile("Aura Phoenicia").ClassTag, Is.EqualTo("PRISMATIC RESONANCE // SOUND WEAVER"));
    }

    /// <summary>Stand-in lookups stay empty for missing files.</summary>
    [GdUnit4.TestCase]
    public void StandInAssetsAreNullWhenFilesAreMissing() => Assert.That(StandInAssets.Texture("res://nope.png"), Is.Null);

    /// <summary>The bike and boat are exclusive, need the right terrain and cannot be used in interiors.</summary>
    [GdUnit4.TestCase]
    public void MountRules()
    {
        var player = Own(new ExplorationPlayer());
        WorldPoint land = new(64000, 64000), water = new(0, 0);
        foreach (var candidate in new WorldPoint[] { new(1000, 1000), new(30000, 30000), new(100000, 100000), new(5000, 120000) })
        {
            if (player.City.Water(candidate)) water = candidate;
            else land = candidate;
        }
        Assert.That(player.City.Water(land), Is.False);
        Assert.That(player.ToggleBoatAt(land), Is.False, "a boat needs water");
        Assert.That(player.ToggleBikeAt(land), Is.True);
        Assert.That(player.IsRidingBike, Is.True);
        Assert.That(player.ToggleBoatAt(water), Is.False, "not while on the bike");
        Assert.That(player.ExecuteAttack(), Is.False, "no attack while mounted");
        Assert.That(player.ExecuteDodge(), Is.False);
        Assert.That(player.ToggleBikeAt(land), Is.True);
        Assert.That(player.IsRidingBike, Is.False);
        player.InInterior = true;
        Assert.That(player.ToggleBikeAt(land), Is.False, "no bike indoors");
    }

    /// <summary>A Cyber Shogun player outside the tree.</summary>
    private static ExplorationPlayer Shogun()
    {
        var player = Own(new ExplorationPlayer());
        Set(player, "_operative", "Cyber Shogun");
        return player;
    }

    /// <summary>Damage goes to the shield first and is halved by guarding; defeat fires once.</summary>
    [GdUnit4.TestCase]
    public void DamageShieldGuardAndSingleDefeatSignal()
    {
        var player = Shogun();
        int count = 0;
        player.Defeated += () => count++;
        player.TakeDamage(30);
        Assert.That((player.CurrentShield, player.CurrentHealth), Is.EqualTo((20.0, 100.0)));
        player.IsDefending = true;
        player.TakeDamage(40);
        Assert.That((player.CurrentShield, player.CurrentHealth), Is.EqualTo((0.0, 100.0)));
        player.IsDefending = false;
        player.TakeDamage(500);
        player.TakeDamage(500);
        Assert.That(player.CurrentHealth, Is.EqualTo(0.0));
        Assert.That(count, Is.EqualTo(1), "defeat is raised once");
        player.RestoreFullVitals();
        Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth));
        player.TakeDamage(500);
        Assert.That(count, Is.EqualTo(2));
    }

    /// <summary>Attacks have a cooldown, and dodging makes the player immune for its burst.</summary>
    [GdUnit4.TestCase]
    public void AttackCooldownAndDodgeImmunity()
    {
        var player = Shogun();
        Assert.That(player.ExecuteAttack(), Is.True);
        Assert.That(player.ExecuteAttack(), Is.False);
        Assert.That(player.ExecuteDodge(), Is.True);
        Assert.That(player.ExecuteDodge(), Is.False, "dodge cooldown");
        Assert.That(player.IsDodging, Is.True);
        player.TakeDamage(50);
        Assert.That(player.CurrentShield, Is.EqualTo(50.0), "immune while dodging");
    }

    /// <summary>Local offsets use the angled ground plane.</summary>
    [GdUnit4.TestCase]
    public void Projection() => Assert.That(ExplorationPlayer.Project(10, 10).DistanceTo(new Vector2(160f, 104f)), Is.LessThan(0.001f));
}
