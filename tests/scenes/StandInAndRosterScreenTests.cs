using System.Linq;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// The fallbacks used while the deleted stand-in art and sounds are absent, and the two operative screens:
/// character selection and upgrades.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class StandInAndRosterScreenTests
{
    private const string Packs = "res://assets/stand_in/";
    private const string Bike = Packs + "kenney_racing/motorcycle_blue.png";
    private const string Drone = Packs + "foozle_mecha_boss/drone_idle.png";
    private const string Explosion = Packs + "kenney_scifi_sounds/explosionCrunch_000.ogg";
    private const string Selection = "res://scenes/main_menu/character_selection.tscn";
    private const string Upgrades = "res://scenes/main_menu/operative_upgrade_screen.tscn";
    private const string Showcase = "MainLayout/RightShowcasePanel/VBox/";

    private static readonly string[] Operatives =
        { "Cyber Shogun", "Oceanus", "Surya Prime", "Mirage Blade", "Apex Titan", "Aura Phoenicia" };

    /// <summary>Frees actors and screens.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>A scene instance outside the tree.</summary>
    private static Node Instance(string path) => Own(GD.Load<PackedScene>(path).Instantiate());

    /// <summary>A stand-in file that exists imports; a missing one is not loadable.</summary>
    [GdUnit4.TestCase]
    public void PresentFilesImportAndAbsentOnesAreNotLoadable()
    {
        string[] sounds = { "spaceEngineLow_000", "laserLarge_000", "laserRetro_000", "impactMetal_000", "explosionCrunch_000" };
        foreach (string path in sounds.Select(name => $"{Packs}kenney_scifi_sounds/{name}.ogg").Append(Bike).Append(Drone))
        {
            if (Godot.FileAccess.FileExists(path))
                Assert.That(GD.Load(path), Is.Not.Null, path);
            else
                Assert.That(ResourceLoader.Exists(path), Is.False, path);
        }
    }

    /// <summary>Directions match the sheets (8 south, 2 west, 4 north, 6 east); the body exists only with art.</summary>
    [GdUnit4.TestCase]
    public void RobotDirectionMatchesTheArt()
    {
        var hostile = Add(new WorldHostile());
        Assert.That(hostile.RobotDirection(0f, 1f), Is.EqualTo(8));
        Assert.That(hostile.RobotDirection(-1f, 0f), Is.EqualTo(2));
        Assert.That(hostile.RobotDirection(0f, -1f), Is.EqualTo(4));
        Assert.That(hostile.RobotDirection(1f, 0f), Is.EqualTo(6));
        Assert.That(hostile.GetNodeOrNull("StandInBody") != null, Is.EqualTo(ResourceLoader.Exists(Packs + "hormelz_robot/IdleAim_dir8.png")));
    }

    /// <summary>The drone sprite, when present, draws behind the sentry's beam and health bar.</summary>
    [GdUnit4.TestCase]
    public void SentryShowsTheDroneSprite()
    {
        var body = Add(new PalaceSentry()).GetNodeOrNull<Sprite2D>("StandInBody");
        if (!ResourceLoader.Exists(Drone))
        {
            Assert.That(body, Is.Null);
            return;
        }
        Assert.That(body.ShowBehindParent, Is.True);
        Assert.That(body.Hframes, Is.EqualTo(8));
    }

    /// <summary>The bike uses art that turns with travel, or else the code-drawn side frame that never rotates.</summary>
    [GdUnit4.TestCase]
    public void BikeArtOrFrame()
    {
        var player = Add(new ExplorationPlayer());
        var bike = player.GetNode<Sprite2D>("BikeMountSprite");
        bool art = ResourceLoader.Exists(Bike);
        Assert.That(bike.Texture != null, Is.EqualTo(art));
        Assert.That(bike.GetNodeOrNull("BikeFrame") != null, Is.EqualTo(!art));
        Assert.That(player.ToggleBikeAt(new WorldPoint(44000, 44000, 0)), Is.True);
        Assert.That(bike.Rotation, Is.EqualTo(art ? Mathf.Pi : 0f).Within(0.001f));
        Assert.That(bike.Visible, Is.True);
        player.ToggleBikeAt(new WorldPoint(44000, 44000, 0));
        Assert.That(bike.Visible, Is.False);
    }

    /// <summary>The explosion sound goes on the root, not the dying sentry or the parent that holds enemies.</summary>
    [GdUnit4.TestCase]
    public void DestroyedSentryLeavesItsExplosionOnTheRoot()
    {
        var arena = Add(new Node2D());
        var sentry = new PalaceSentry();
        arena.AddChild(sentry);
        var before = SceneTest.Root.GetChildren().OfType<AudioStreamPlayer2D>().ToHashSet();
        Call(sentry, "TakeDamage", 9999f);
        Assert.That(arena.GetChildren().OfType<AudioStreamPlayer2D>(), Is.Empty);
        var added = SceneTest.Root.GetChildren().OfType<AudioStreamPlayer2D>().Where(node => !before.Contains(node)).ToList();
        Assert.That(added, Has.Count.EqualTo(ResourceLoader.Exists(Explosion) ? 1 : 0));
        foreach (var sound in added)
            sound.Free();
    }

    /// <summary>The upgrade screen has its header, meters, three tracks and stat matrix.</summary>
    [GdUnit4.TestCase]
    public void UpgradeScreenHierarchy()
    {
        Node screen = Instance(Upgrades);
        const string Card = "MainVBox/TopCard/VBox/";
        foreach (string node in new[]
        {
            "Header/Title", "Header/BackBtn", "Header/BankSparksLabel", Card + "OperativeName", Card + "LevelRow/LevelBadge",
            Card + "SparksBox/SparksProgressLabel", Card + "SparksBox/SparksProgressBar", Card + "ActionRow/LevelUpBtn",
            Card + "ActionRow/HarvestSparksBtn", Card + "ActionRow/SkillPointsLabel", Card + "ActionRow/RespecBtn",
            "MainVBox/TracksContainer/TrackCard_0", "MainVBox/TracksContainer/TrackCard_1",
            "MainVBox/TracksContainer/TrackCard_2", "MainVBox/StatsPanel/HBox/HealthBox/Value",
            "MainVBox/StatsPanel/HBox/SpeedBox/Value", "MainVBox/StatsPanel/HBox/DamageBox/Value",
            "MainVBox/StatsPanel/HBox/CdrBox/Value",
        })
            Assert.That(screen.GetNodeOrNull(node), Is.Not.Null, node);
    }

    /// <summary>The upgrade screen binds each operative's name.</summary>
    [GdUnit4.TestCase]
    public void UpgradeScreenBindsEveryOperative()
    {
        Node screen = Instance(Upgrades);
        foreach (string operative in Operatives)
        {
            Call(screen, "OpenForOperative", operative);
            Assert.That(screen.GetNode<Label>("MainVBox/TopCard/VBox/OperativeName").Text, Does.Contain(operative.ToUpper()));
        }
    }

    /// <summary>Character selection offers upgrades, with the upgrade screen hidden at first.</summary>
    [GdUnit4.TestCase]
    public void SelectionHasAnUpgradeButton()
    {
        Node screen = Instance(Selection);
        Assert.That(screen.GetNodeOrNull(Showcase + "Footer/UpgradeOperativeBtn"), Is.Not.Null);
        Assert.That(screen.GetNode<CanvasItem>("OperativeUpgradeScreen").Visible, Is.False);
    }

    /// <summary>The ability buttons and labels exist, and every operative's four previews run.</summary>
    [GdUnit4.TestCase]
    public void AbilityNodesAndPreviews()
    {
        Node screen = Instance(Selection);
        const string Box = Showcase + "AbilitiesBox/";
        foreach (string node in new[]
        {
            "AbilityButtonsGrid/PrimaryAbilityBtn", "AbilityButtonsGrid/SecondaryAbilityBtn", "AbilityButtonsGrid/DashAbilityBtn",
            "AbilityButtonsGrid/SlamAbilityBtn", "AbilityDescPanel/DescVBox/AbilityBadgeLabel",
            "AbilityDescPanel/DescVBox/AbilityDescLabel", "AbilityDescPanel/DescVBox/AbilityStatusLabel",
        })
            Assert.That(screen.GetNodeOrNull(Box + node), Is.Not.Null, node);
        foreach (string operative in Operatives)
        {
            Call(screen, "SelectOperative", operative);
            for (int ability = 0; ability < 4; ability++)
                Call(screen, "PreviewAbility", ability);
        }
    }

    /// <summary>The dossier is driven by keyboard and controller only, so its buttons ignore the mouse.</summary>
    [GdUnit4.TestCase]
    public void ButtonsIgnoreTheMouse()
    {
        Node screen = Instance(Selection);
        const string Grid = "MainLayout/LeftListPanel/VBox/CharacterGrid/";
        const string Abilities = Showcase + "AbilitiesBox/AbilityButtonsGrid/";
        foreach (string path in new[]
        {
            Grid + "CyberShogun", Grid + "Oceanus", Grid + "SuryaPrime", Grid + "MirageBlade", Grid + "ApexTitan",
            Grid + "Phoenicia", Abilities + "PrimaryAbilityBtn", Abilities + "SecondaryAbilityBtn",
            Abilities + "DashAbilityBtn", Abilities + "SlamAbilityBtn", Showcase + "Footer/DeployButton",
        })
            Assert.That(screen.GetNode<Button>(path).MouseFilter, Is.EqualTo(Control.MouseFilterEnum.Ignore), path);
    }

    /// <summary>Each operative's card shows its portrait when one exists, and nothing is 3D.</summary>
    [GdUnit4.TestCase]
    public void CardsAre2D()
    {
        Node screen = Instance(Selection);
        var card = screen.GetNode<TextureRect>(Showcase + "CardImage");
        foreach (var (operative, id) in Operatives.Zip(new[] { "cyber_shogun", "oceanus", "surya_prime", "mirage_blade", "apex_titan", "phoenicia" }))
        {
            Call(screen, "SelectOperative", operative);
            Assert.That(card.Texture != null, Is.EqualTo(ResourceLoader.Exists($"res://assets/characters/rendered/{id}_portrait.png")), operative);
        }
        Assert.That(screen.FindChildren("*", "Node3D", true, false), Is.Empty);
    }
}
