using System.Linq;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// Operative, enemy and boss art. Each check holds the full contract when a file exists and the invisible
/// placeholder when it does not, so it passes before and after art is regenerated.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class RenderedArtTests
{
    private const string Art = "res://assets/characters/rendered/";

    private static readonly (string Name, string Id)[] Operatives =
    {
        ("Cyber Shogun", "cyber_shogun"), ("Surya Prime", "surya_prime"), ("Oceanus", "oceanus"),
        ("Mirage Blade", "mirage_blade"), ("Apex Titan", "apex_titan"), ("Aura Phoenicia", "phoenicia"),
    };

    private static readonly string[] Animations = { "idle", "running", "jumping", "blade_dash", "sword_attack", "karate_attack" };

    /// <summary>Frees actors.</summary>
    [GdUnit4.AfterTest]
    public void After() => Cleanup();

    /// <summary>Every animation actors play exists with one empty frame, so Play never errors and nothing draws.</summary>
    private static void AssertPlaceholder(SpriteFrames frames)
    {
        Assert.That(frames, Is.Not.Null);
        foreach (string animation in Animations.Append("default").Append("finished"))
        {
            Assert.That(frames.HasAnimation(animation), Is.True, animation);
            Assert.That(frames.GetFrameCount(animation), Is.EqualTo(1), animation);
            Assert.That(frames.GetFrameTexture(animation, 0), Is.Null, animation);
        }
    }

    /// <summary>A 768x1024 portrait and six 8-frame animations from the operative's atlas, with the original timings.</summary>
    [GdUnit4.TestCase]
    public void PresentOperativeArtMatchesTheContract()
    {
        foreach (var (_, id) in Operatives)
        {
            string prefix = Art + id;
            if (ResourceLoader.Exists(prefix + "_portrait.png"))
                Assert.That(GD.Load<Texture2D>(prefix + "_portrait.png").GetSize(), Is.EqualTo(new Vector2(768, 1024)), id);
            if (!ResourceLoader.Exists(prefix + ".tres"))
                continue;
            var frames = GD.Load<SpriteFrames>(prefix + ".tres");
            Assert.That(frames, Is.Not.Null, id);
            foreach (string animation in Animations)
            {
                Assert.That(frames.GetFrameCount(animation), Is.EqualTo(8), $"{id} {animation}");
                var first = (AtlasTexture)frames.GetFrameTexture(animation, 0);
                var last = (AtlasTexture)frames.GetFrameTexture(animation, 7);
                Assert.That(first.Atlas.ResourcePath, Is.EqualTo(prefix + "_atlas.png"));
                Assert.That(first.Region, Is.Not.EqualTo(last.Region), $"{id} {animation}");
            }
            Assert.That(frames.GetAnimationLoopMode("sword_attack"), Is.EqualTo(SpriteFrames.LoopMode.None));
            Assert.That(frames.GetAnimationLoopMode("karate_attack"), Is.EqualTo(SpriteFrames.LoopMode.None));
            Assert.That(8.0 / frames.GetAnimationSpeed("sword_attack"), Is.EqualTo(0.25).Within(0.001));
            Assert.That(8.0 / frames.GetAnimationSpeed("karate_attack"), Is.EqualTo(0.3).Within(0.001));
            Assert.That(8.0 / frames.GetAnimationSpeed("blade_dash"), Is.EqualTo(1.0 / 7.0).Within(0.001));
        }
    }

    /// <summary>A deployed operative uses its own frames or the placeholder, unshaded and untinted.</summary>
    [GdUnit4.TestCase]
    public void DeployingUsesFramesOrPlaceholder()
    {
        Node player = Own(GD.Load<PackedScene>("res://scenes/gameplay/cyber_shogun.tscn").Instantiate());
        player._Ready();
        var sprite = player.GetNode<AnimatedSprite2D>("Sprite2D");
        Assert.That(((CanvasItemMaterial)sprite.Material).LightMode, Is.EqualTo(CanvasItemMaterial.LightModeEnum.Unshaded));
        foreach (var (name, id) in Operatives)
        {
            Call(player, "ApplyOperativeProfile", name);
            if (ResourceLoader.Exists(Art + id + ".tres"))
                Assert.That(sprite.SpriteFrames.ResourcePath, Is.EqualTo(Art + id + ".tres"));
            else
                AssertPlaceholder(sprite.SpriteFrames);
            Assert.That(sprite.Modulate, Is.EqualTo(Colors.White));
        }
    }

    /// <summary>The selection card shows the operative's own portrait, or stays empty.</summary>
    [GdUnit4.TestCase]
    public void SelectionUsesTheMatchingPortrait()
    {
        Node menu = Load("res://scenes/main_menu/character_selection.tscn");
        var card = menu.GetNode<TextureRect>("MainLayout/RightShowcasePanel/VBox/CardImage");
        foreach (var (name, id) in Operatives)
        {
            Call(menu, "SelectOperative", name);
            if (ResourceLoader.Exists(Art + id + "_portrait.png"))
                Assert.That(card.Texture.ResourcePath, Is.EqualTo(Art + id + "_portrait.png"));
            else
                Assert.That(card.Texture, Is.Null);
        }
    }

    /// <summary>Enemies load their own frames in code, with the placeholder as fallback.</summary>
    [GdUnit4.TestCase("cyber_drone_2d", "vanguard")]
    [GdUnit4.TestCase("cyber_boss_mech_2d", "heavy")]
    public void EnemiesUseTheirOwnFrames(string scene, string family)
    {
        Node enemy = Load($"res://scenes/gameplay/{scene}.tscn");
        var sprite = enemy.GetNode<AnimatedSprite2D>("Sprite2D");
        string path = Art + family + ".tres";
        if (ResourceLoader.Exists(path))
        {
            Assert.That(sprite.SpriteFrames.ResourcePath, Is.EqualTo(path));
            Assert.That(sprite.SpriteFrames.GetFrameCount("idle"), Is.EqualTo(8));
        }
        else
            AssertPlaceholder(sprite.SpriteFrames);
    }

    /// <summary>The old portraits and reused sheets stay deleted.</summary>
    [GdUnit4.TestCase]
    public void RollbackArtStaysRemoved()
    {
        var paths = Operatives.Select(operative => $"res://assets/images/operatives/{operative.Id}.jpg")
            .Append("res://assets/images/A-16-bit-pixel-art-2D-side-scroller-sprite-of-a-fu-64px-9.png")
            .Append("res://assets/images/Gemini_Generated_Image_iv7rnaiv7rnaiv7r.png");
        foreach (string path in paths)
            Assert.That(Godot.FileAccess.FileExists(path), Is.False, path);
    }

    /// <summary>Campaign bosses wear the SpriteCook body with no old polygon chassis, and keep their effects.</summary>
    [GdUnit4.TestCase("BastionPraetorBoss2D", "apex_bastion", "EnergyShield")]
    [GdUnit4.TestCase("IgnisColossusBoss2D", "foundry_forge", "")]
    [GdUnit4.TestCase("AeroCenturionBoss2D", "stratos_docks", "")]
    [GdUnit4.TestCase("SpireSentinelBoss2D", "spire_outer_hull", "")]
    [GdUnit4.TestCase("NexusOverseerBoss2D", "cyber_nexus", "OrbitalRing")]
    [GdUnit4.TestCase("VoidCommanderBoss2D", "judgment_day", "DarkAura")]
    public void BossesUseSpriteCookBodies(string actor, string family, string effect)
    {
        var boss = Add((Node2D)System.Activator.CreateInstance(typeof(RenderedArtTests).Assembly.GetType("Wardline." + actor, true)));
        boss.SetPhysicsProcess(false);
        var visual = boss.GetNodeOrNull<Node2D>("VisualRoot") ?? boss;
        var armor = visual.GetNode<Sprite2D>("Armor_structure");
        Assert.That(armor.Texture.ResourcePath, Is.EqualTo($"res://assets/environments/later_campaign/{family}/boss_structure.png"));
        Assert.That(armor.TextureFilter, Is.EqualTo(CanvasItem.TextureFilterEnum.Nearest));
        Assert.That(((CanvasItemMaterial)armor.Material).LightMode, Is.EqualTo(CanvasItemMaterial.LightModeEnum.Unshaded));
        Assert.That(visual.GetChildren().OfType<Polygon2D>(), Is.Empty);
        // The body follows the root the controller flips and rotates.
        visual.Scale = new Vector2(-1, visual.Scale.Y);
        Assert.That(armor.GlobalTransform.X.X, Is.LessThan(0));
        Assert.That(boss.GetNode<CollisionShape2D>("CollisionShape2D").Shape, Is.Not.Null);
        // The Praetor's shield only shows from phase 2.
        if (actor == "BastionPraetorBoss2D")
            Call(boss, "TakeDamage", 10000f);
        if (effect != "")
            Assert.That(visual.GetNode<CanvasItem>(effect).Visible, Is.True);
    }
}
