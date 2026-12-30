using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Operative profiles on the player, its damage, combo and air moves, the combat HUD and the scorecard ranks.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class OperativeProfileAndHudTests
{
    private const string Status = "RootControl/PlayerStatusContainer/VBox/";
    private const string Scorecard = "res://scenes/ui/cyber_victory_scorecard.tscn";

    /// <summary>Frees players, HUDs and levels.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>A scene instance outside the tree.</summary>
    private static Node Instance(string path) => Own(GD.Load<PackedScene>(path).Instantiate());

    /// <summary>A readied player outside the tree.</summary>
    private static Node Shogun()
    {
        Node shogun = Instance("res://scenes/gameplay/cyber_shogun.tscn");
        shogun._Ready();
        return shogun;
    }

    private static double Number(object target, string name) => Convert.ToDouble(Get<object>(target, name));
    private static string Profile(Node player, string name) => Get<object>(Get<object>(player, "ActiveProfile"), name).ToString();
    private static void Field(Node player, string operative) => Call(player, "ApplyOperativeProfile", operative);
    private static void Hit(Node player, float damage) => Call(player, "TakeDamage", damage, Vector2.Zero);

    /// <summary>The default profile is Kaito's.</summary>
    [GdUnit4.TestCase]
    public void DefaultProfile()
    {
        Node shogun = Shogun();
        Assert.That(Profile(shogun, "DisplayName"), Is.EqualTo("Cyber Shogun"));
        Assert.That(Profile(shogun, "CivilianName"), Is.EqualTo("Kaito Kurogane"));
        Assert.That(Profile(shogun, "ClassTag"), Is.EqualTo("VANGUARD // STRIKER"));
        Assert.That(Number(shogun, "MaxHealth"), Is.EqualTo(100.0).Within(0.01));
        Assert.That(Number(shogun, "MaxShield"), Is.EqualTo(50.0).Within(0.01));
        Assert.That(Number(shogun, "DashCooldown"), Is.EqualTo(1.0).Within(0.01));
    }

    /// <summary>Surya is the solar tank.</summary>
    [GdUnit4.TestCase]
    public void SuryaProfile()
    {
        Node shogun = Shogun();
        Field(shogun, "Surya Prime");
        Assert.That(Profile(shogun, "DisplayName"), Is.EqualTo("Surya Prime"));
        Assert.That(Profile(shogun, "CivilianName"), Is.EqualTo("Arjun Varma"));
        Assert.That(Profile(shogun, "PrimaryAbilityName"), Is.EqualTo("Solar Shield Bash"));
        Assert.That(Number(shogun, "MaxHealth"), Is.EqualTo(140.0).Within(0.01));
        Assert.That(Number(shogun, "CurrentHealth"), Is.EqualTo(140.0).Within(0.01));
        Assert.That(Number(shogun, "MaxShield"), Is.EqualTo(80.0).Within(0.01));
        Assert.That(Number(shogun, "CurrentShield"), Is.EqualTo(80.0).Within(0.01));
        Assert.That(Number(shogun, "DashCooldown"), Is.EqualTo(1.4).Within(0.01));
        Assert.That(Number(Get<object>(shogun, "ActiveProfile"), "DamageReduction"), Is.EqualTo(0.15).Within(0.01));
    }

    /// <summary>Mirage is the fast assassin.</summary>
    [GdUnit4.TestCase]
    public void MirageProfile()
    {
        Node shogun = Shogun();
        Field(shogun, "Mirage Blade");
        Assert.That(Profile(shogun, "DisplayName"), Is.EqualTo("Mirage Blade"));
        Assert.That(Profile(shogun, "CivilianName"), Is.EqualTo("Zayd Al-Mansoor"));
        Assert.That(Number(shogun, "MaxHealth"), Is.EqualTo(80.0).Within(0.01));
        Assert.That(Number(shogun, "MaxShield"), Is.EqualTo(40.0).Within(0.01));
        Assert.That(Number(shogun, "DashCooldown"), Is.EqualTo(0.6).Within(0.01));
        Assert.That(Number(Get<object>(shogun, "ActiveProfile"), "DashSpeed"), Is.EqualTo(1000.0).Within(0.01));
    }

    /// <summary>Titan's armour takes 20% off before the shield: 50 damage leaves 20 of 60 shield.</summary>
    [GdUnit4.TestCase]
    public void TitanArmour()
    {
        Node shogun = Shogun();
        Field(shogun, "Apex Titan");
        Assert.That(Number(shogun, "CurrentShield"), Is.EqualTo(60.0).Within(0.01));
        Hit(shogun, 50);
        Assert.That(Number(shogun, "CurrentShield"), Is.EqualTo(20.0).Within(0.01));
        Assert.That(Number(shogun, "CurrentHealth"), Is.EqualTo(160.0).Within(0.01));
    }

    /// <summary>The shield absorbs first, overflow hits health, and healing restores both.</summary>
    [GdUnit4.TestCase]
    public void ShieldThenHealthThenHeal()
    {
        Node player = Instance("res://scenes/gameplay/cyber_shogun.tscn");
        Assert.That((Number(player, "CurrentHealth"), Number(player, "CurrentShield")), Is.EqualTo((100.0, 50.0)));
        Hit(player, 30);
        Assert.That((Number(player, "CurrentHealth"), Number(player, "CurrentShield")), Is.EqualTo((100.0, 20.0)));
        Set(player, "_invulnerabilityTimer", Convert.ChangeType(0, Get<object>(player, "_invulnerabilityTimer").GetType()));
        Hit(player, 30);
        Assert.That((Number(player, "CurrentHealth"), Number(player, "CurrentShield")), Is.EqualTo((90.0, 0.0)));
        Call(player, "Heal", 10f, 30f);
        Assert.That((Number(player, "CurrentHealth"), Number(player, "CurrentShield")), Is.EqualTo((100.0, 30.0)));
    }

    /// <summary>Each hit raises the combo.</summary>
    [GdUnit4.TestCase]
    public void ComboCounts()
    {
        Node player = Instance("res://scenes/gameplay/cyber_shogun.tscn");
        Assert.That(Number(player, "ComboCount"), Is.EqualTo(0));
        for (int hit = 1; hit <= 3; hit++)
        {
            Call(player, "RegisterHit");
            Assert.That(Number(player, "ComboCount"), Is.EqualTo(hit));
        }
    }

    /// <summary>Attack, dash and signature strike all work in the air.</summary>
    [GdUnit4.TestCase]
    public async Task AirborneAttacksAndDash()
    {
        var player = Load<CharacterBody2D>("res://scenes/gameplay/cyber_shogun.tscn");
        await Frames();
        player.Position = new Vector2(100, 100);
        Assert.That(player.IsOnFloor(), Is.False);
        string ActiveAction() => Get<object>(player, "ActiveAction").ToString();
        Call(player, "PerformPrimaryAttack");
        Assert.That(ActiveAction(), Is.EqualTo("primary"));
        player._PhysicsProcess(0.4);
        Assert.That(ActiveAction(), Is.EqualTo("idle"));
        Call(player, "PerformBladeDash");
        Assert.That(ActiveAction(), Is.EqualTo("dash"));
        player._PhysicsProcess(0.4);
        Assert.That(ActiveAction(), Is.EqualTo("idle"));
        Call(player, "PerformSecondaryAttack");
        Assert.That(ActiveAction(), Is.EqualTo("secondary"));
    }

    /// <summary>The HUD scene has its bars, status, score and combo.</summary>
    [GdUnit4.TestCase]
    public void HudSceneNodes()
    {
        Node hud = Instance("res://scenes/gameplay/cyber_combat_hud.tscn");
        foreach (string node in new[]
        {
            Status + "HealthBar", Status + "ShieldBar", Status + "StatusLabel",
            "RootControl/ScorePanel/PointsLabel", "RootControl/ComboContainer/ComboLabel",
        })
            Assert.That(hud.GetNodeOrNull(node), Is.Not.Null, node);
    }

    /// <summary>The HUD shows the bound operative's abilities and name.</summary>
    [GdUnit4.TestCase]
    public void HudReflectsTheOperative()
    {
        Node hud = Instance("res://scenes/gameplay/cyber_combat_hud.tscn");
        hud._Ready();
        Node shogun = Shogun();
        Field(shogun, "Oceanus");
        Call(hud, "BindPlayer", shogun);
        Assert.That(hud.GetNode<Label>(Status + "AbilitiesHBox/KatanaBadge").Text, Does.Contain("TIDAL TORRENT"));
        Assert.That(hud.GetNode<Label>(Status + "AbilitiesHBox/DashBadge").Text, Does.Contain("AQUA JET"));
        Assert.That(hud.GetNode<Label>(Status + "StatusLabel").Text, Does.Contain("OCEANUS"));
    }

    /// <summary>The scorecard shows the operative, the totals and the S, A and B ranks.</summary>
    [GdUnit4.TestCase]
    public void ScorecardRanks()
    {
        Node card = Instance(Scorecard);
        card._Ready();
        Label Stat(string path) => card.GetNode<Label>("RootPanel/MainVBox/" + path);
        Call(card, "ShowScorecard", 160, 5, "ARJUN VARMA // SURYA PRIME");
        Assert.That(Stat("StatsGrid/OperativeLabel").Text, Does.Contain("ARJUN VARMA // SURYA PRIME"));
        Call(card, "ShowScorecard", 150, 4, "KAITO KUROGANE // CYBER SHOGUN");
        Assert.That(Stat("RankPanel/RankLabel").Text, Does.Contain("S RANK"));
        Assert.That(Stat("StatsGrid/ScoreLabel").Text, Does.Contain("150 PTS"));
        Assert.That(Stat("StatsGrid/ComboLabel").Text, Does.Contain("4x STRIKE"));
        Call(card, "ShowScorecard", 80, 1, "KAITO KUROGANE // CYBER SHOGUN");
        Assert.That(Stat("RankPanel/RankLabel").Text, Does.Contain("A RANK"));
        Call(card, "ShowScorecard", 30, 1, "KAITO KUROGANE // CYBER SHOGUN");
        Assert.That(Stat("RankPanel/RankLabel").Text, Does.Contain("B RANK"));
    }

    /// <summary>Missions 1 to 4 have a HUD and real enemy bodies once their arrival is skipped and a group wakes.</summary>
    [GdUnit4.TestCase(1, "", "")]
    [GdUnit4.TestCase(2, "ConcreteWildfireIntro", "Encounter_road-parry")]
    [GdUnit4.TestCase(3, "NeonRustIntro", "Encounter_s1-1")]
    [GdUnit4.TestCase(4, "ShatteredAegisIntro", "Encounter_s1_1")]
    public async Task EarlyLevelsHaveHudAndEnemies(int number, string intro, string encounter)
    {
        Node level = Load($"res://scenes/gameplay/level{number}.tscn");
        if (intro != "")
            Call(level.GetNode(intro), "Finish");
        await Frames(2);
        if (encounter != "")
        {
            Node group = level.GetNode("Actors/" + encounter);
            Assert.That(group.GetChildCount(), Is.EqualTo(0));
            Call(group, "Activate");
        }
        Assert.That(level.GetNodeOrNull("CyberCombatHud"), Is.Not.Null);
        Node actors = level.GetNode("Actors");
        int crew = actors.FindChildren("*", "CharacterBody2D", true, false).Count(actor => actor.IsInGroup("enemies"));
        Assert.That(crew, Is.GreaterThanOrEqualTo(2));
    }
}
