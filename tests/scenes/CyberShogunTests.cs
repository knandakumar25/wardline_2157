using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The player's damage, shield, parry, swap, combo, heal and defeat, without the player scene.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class CyberShogunTests
{
    /// <summary>Frees the player.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>A player with the three children the class needs.</summary>
    private static CyberShogun Make()
    {
        var player = new CyberShogun { ExternalRespawn = true };
        player.AddChild(new AnimatedSprite2D { Name = "Sprite2D" });
        player.AddChild(new AudioStreamPlayer { Name = "JumpSound" });
        var area = new Area2D { Name = "AttackArea" };
        area.AddChild(new CollisionShape2D { Name = "CollisionShape2D", Shape = new RectangleShape2D() });
        player.AddChild(area);
        return Add(player);
    }

    /// <summary>Starts as Cyber Shogun with full health and shield.</summary>
    [GdUnit4.TestCase]
    public void StartsWithProfileStats()
    {
        var player = Make();
        Assert.That(player.ActiveProfile.DisplayName, Is.EqualTo("Cyber Shogun"));
        Assert.That(player.CurrentHealth, Is.EqualTo((float)player.ActiveProfile.MaxHealth));
        Assert.That(player.CurrentShield, Is.EqualTo((float)player.ActiveProfile.MaxShield));
    }

    /// <summary>The shield drains first, then health; defeat is raised once and stops movement.</summary>
    [GdUnit4.TestCase]
    public void DamageOrderAndDefeat()
    {
        var player = Make();
        int defeated = 0;
        player.PlayerDefeated += () => defeated++;
        float shield = player.CurrentShield;
        player.TakeDamage(shield * 0.5f);
        Assert.That(player.CurrentShield, Is.EqualTo(shield * 0.5f).Within(0.01f));
        Assert.That(player.CurrentHealth, Is.EqualTo(player.MaxHealth));
        Set(player, "_invulnerabilityTimer", 0f);
        player.TakeDamage(10000f);
        Assert.That((player.CurrentHealth, defeated), Is.EqualTo((0f, 1)));
        Assert.That(Get<bool>(player, "IsMoving"), Is.False);
    }

    /// <summary>A hit opens a window that blocks the next one.</summary>
    [GdUnit4.TestCase]
    public void InvulnerabilityWindow()
    {
        var player = Make();
        player.TakeDamage(5f);
        float after = player.CurrentShield;
        player.TakeDamage(5f);
        Assert.That(player.CurrentShield, Is.EqualTo(after));
    }

    /// <summary>Healing never exceeds the maximums.</summary>
    [GdUnit4.TestCase]
    public void HealClamps()
    {
        var player = Make();
        player.TakeDamage(20f);
        player.Heal(1000f, 1000f);
        Assert.That((player.CurrentHealth, player.CurrentShield), Is.EqualTo((player.MaxHealth, player.MaxShield)));
    }

    /// <summary>The combo counts hits and signals each one.</summary>
    [GdUnit4.TestCase]
    public void Combo()
    {
        var player = Make();
        var seen = new List<int>();
        player.ComboChanged += count => seen.Add(count);
        player.RegisterHit();
        player.RegisterHit();
        Assert.That(seen, Is.EqualTo(new[] { 1, 2 }));
        Assert.That(player.ComboTimer, Is.EqualTo(CyberShogun.ComboWindow));
    }

    /// <summary>A parry deflects a reflectable shot, takes no damage and says so.</summary>
    [GdUnit4.TestCase]
    public void ParryReflectsRanged()
    {
        var player = Make();
        Set(player, "_parryRemaining", 1f);
        var bolt = Add(new SpirePlasmaBolt2D());
        int deflected = 0;
        player.ParryDeflected += _ => deflected++;
        var before = (player.CurrentHealth, player.CurrentShield);
        player.TakeDamageFrom(30f, Vector2.Zero, bolt);
        Assert.That(deflected, Is.EqualTo(1));
        Assert.That((player.CurrentHealth, player.CurrentShield), Is.EqualTo(before));
    }

    /// <summary>Bulwark ignores damage; phase ignores sourceless hazards but not ranged hits.</summary>
    [GdUnit4.TestCase]
    public void BulwarkAndPhase()
    {
        var player = Make();
        Set(player, "_bulwarkRemaining", 1f);
        float shield = player.CurrentShield;
        player.TakeDamage(30f);
        Assert.That(player.CurrentShield, Is.EqualTo(shield));
        Set(player, "_bulwarkRemaining", 0f);
        Set(player, "_phaseRemaining", 1f);
        player.TakeDamage(30f);
        Assert.That(player.CurrentShield, Is.EqualTo(shield));
        player.TakeDamageFrom(30f, Vector2.Zero, Add(new Node2D()));
        Assert.That(player.CurrentShield, Is.LessThan(shield));
    }

    /// <summary>A locked operative is refused; a checkpoint reset clears the combat state.</summary>
    [GdUnit4.TestCase]
    public void SwapRefusedAndCheckpointReset()
    {
        var player = Make();
        Assert.That(player.SwapOperative("Not An Operative"), Is.False);
        player.RegisterHit();
        Set(player, "_invulnerabilityTimer", 3f);
        player.ResetAtCheckpoint(new Vector2(10, 20));
        Assert.That((player.ComboCount, player.CurrentHealth), Is.EqualTo((0, player.MaxHealth)));
        Assert.That(player.Position, Is.EqualTo(new Vector2(10, 20)));
    }
}
