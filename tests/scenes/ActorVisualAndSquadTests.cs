using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>SpriteCook bodies on enemies, menu backdrops, squad swapping and the unsaved world preview.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class ActorVisualAndSquadTests
{
    private const string Vanguard = "res://assets/characters/rendered/vanguard.tres";
    private const string Atlas = "res://assets/characters/rendered/vanguard_atlas.png";

    private int _unlocked;
    private string _character;

    /// <summary>Remembers the shared state a case may change.</summary>
    [GdUnit4.BeforeTest]
    public void Before()
    {
        _unlocked = Game.UnlockedLevels;
        _character = Game.SelectedCharacter;
    }

    /// <summary>Restores it, and rebuilds the squad to match.</summary>
    [GdUnit4.AfterTest]
    public void After()
    {
        Cleanup();
        CampaignProgress.PrepareMission(_unlocked);
        Game.UnlockedLevels = _unlocked;
        Game.SelectedCharacter = _character;
    }

    /// <summary>The Global autoload.</summary>
    private static Global Game => Autoload<Global>("Global");

    /// <summary>The body is the unshaded, pixel-filtered SpriteCook idle animation, with no stand-in.</summary>
    private static AnimatedSprite2D AssertSpriteCookBody(Node actor)
    {
        var body = actor.GetNode<AnimatedSprite2D>("SpriteCookBody");
        Assert.That(actor.GetNodeOrNull("StandInBody"), Is.Null);
        Assert.That(body.ShowBehindParent, Is.True);
        Assert.That(body.TextureFilter, Is.EqualTo(CanvasItem.TextureFilterEnum.Nearest));
        Assert.That(((CanvasItemMaterial)body.Material).LightMode, Is.EqualTo(CanvasItemMaterial.LightModeEnum.Unshaded));
        Assert.That(body.SpriteFrames.ResourcePath, Is.EqualTo(Vanguard));
        Assert.That(body.Animation.ToString(), Is.EqualTo("idle"));
        Assert.That(body.SpriteFrames.GetFrameCount("idle"), Is.EqualTo(8));
        var first = (AtlasTexture)body.SpriteFrames.GetFrameTexture("idle", 0);
        var last = (AtlasTexture)body.SpriteFrames.GetFrameTexture("idle", 7);
        Assert.That(first.Atlas.ResourcePath, Is.EqualTo(Atlas));
        Assert.That(first.Region, Is.Not.EqualTo(last.Region));
        return body;
    }

    /// <summary>A campaign sentry wears the SpriteCook body and keeps its hurtbox.</summary>
    [GdUnit4.TestCase]
    public void CampaignSentryUsesSpriteCook()
    {
        var sentry = Own(new PalaceSentry());
        sentry._Ready();
        AssertSpriteCookBody(sentry);
        Assert.That(sentry.CollisionLayer, Is.EqualTo(2));
        Assert.That(sentry.CollisionMask, Is.EqualTo(0));
        var shapes = sentry.GetChildren().OfType<CollisionShape2D>().ToArray();
        Assert.That(shapes, Has.Length.EqualTo(1));
        Assert.That(((CircleShape2D)shapes[0].Shape).Radius, Is.EqualTo(34f));
        Assert.That(Get<float>(sentry, "CurrentHealth"), Is.EqualTo(70f));
    }

    /// <summary>An open-world hostile stands with its feet on the ground ring and faces the right way.</summary>
    [GdUnit4.TestCase]
    public void WorldHostileStandsOnItsGroundRing()
    {
        var hostile = Own(new WorldHostile());
        hostile._Ready();
        AnimatedSprite2D body = AssertSpriteCookBody(hostile);
        // The cell baseline is y=224 in a centred 256-pixel cell.
        float feet = (224f - 128f + body.Offset.Y) * body.Scale.Y + body.Position.Y;
        Assert.That(feet, Is.EqualTo(0f).Within(0.001f));
        Assert.That(hostile.Health, Is.EqualTo(60.0));
        Assert.That(hostile.RobotDirection(0f, 1f), Is.EqualTo(8));
        Assert.That(hostile.RobotDirection(1f, 0f), Is.EqualTo(6));
    }

    /// <summary>Both menus draw their layered backdrop behind the UI, with layers absent or 1920x1080.</summary>
    [GdUnit4.TestCase]
    public void MenusHaveLayeredBackdropsBehindTheUi()
    {
        foreach (string name in new[] { "main_menu", "character_selection" })
        {
            Node menu = Own(GD.Load<PackedScene>($"res://scenes/main_menu/{name}.tscn").Instantiate());
            var backdrop = menu.GetNode<Control>("AnimatedBackdrop");
            Assert.That(backdrop.GetIndex(), Is.EqualTo(0), name);
            Assert.That(backdrop.MouseFilter, Is.EqualTo(Control.MouseFilterEnum.Ignore));
            Assert.That(backdrop.FocusMode, Is.EqualTo(Control.FocusModeEnum.None));
            // Layers load by path in _Ready.
            backdrop._Ready();
            foreach (var (suffix, property) in new[] { ("base", "Foundation"), ("structure", "Architecture"), ("lights", "Illumination") })
            {
                string path = $"{Get<string>(backdrop, "LayerFolder")}{Call(backdrop, "LayerPrefix")}_{suffix}.png";
                var texture = Get<Texture2D>(backdrop, property);
                if (ResourceLoader.Exists(path))
                    Assert.That(texture.GetSize(), Is.EqualTo(new Vector2(1920, 1080)), path);
                else
                    Assert.That(texture, Is.Null, path);
            }
            Assert.That(menu.FindChildren("*", "Node3D", true, false), Is.Empty);
        }
    }

    /// <summary>The backdrop animates, and stops when motion is turned off.</summary>
    [GdUnit4.TestCase]
    public void BackdropMotionCanBeDisabled()
    {
        Node menu = Load("res://scenes/main_menu/character_selection.tscn");
        Node backdrop = menu.GetNode("AnimatedBackdrop");
        double start = System.Convert.ToDouble(Get<object>(backdrop, "Elapsed"));
        backdrop._Process(0.5);
        Assert.That(System.Convert.ToDouble(Get<object>(backdrop, "Elapsed")), Is.GreaterThan(start));
        Set(backdrop, "MotionEnabled", false);
        double frozen = System.Convert.ToDouble(Get<object>(backdrop, "Elapsed"));
        backdrop._Process(0.5);
        Assert.That(System.Convert.ToDouble(Get<object>(backdrop, "Elapsed")), Is.EqualTo(frozen));
        Assert.That(backdrop.IsProcessing(), Is.False);
    }

    /// <summary>Mission 1 and its player.</summary>
    private static (Node Level, CyberShogun Player) MissionOne()
    {
        CampaignProgress.PrepareMission(1);
        Node level = Load("res://scenes/gameplay/level1.tscn");
        return (level, level.GetNode<CyberShogun>("Actors/CyberShogun"));
    }

    /// <summary>The name of the operative the player is controlling.</summary>
    private static string Fielded(CyberShogun player) => Get<string>(Get<object>(player, "ActiveProfile"), "DisplayName");

    /// <summary>A new campaign has only Shogun, so locked operatives are refused.</summary>
    [GdUnit4.TestCase]
    public void LockedOperativesCannotBeFielded()
    {
        var (_, player) = MissionOne();
        Assert.That(OperativeRoster.Current.Unlocked().Count, Is.EqualTo(1));
        Assert.That((bool)Call(player, "SwapOperative", "Oceanus"), Is.False);
        Assert.That((bool)Call(player, "CycleOperative", 1), Is.False);
        Assert.That(Fielded(player), Is.EqualTo("Cyber Shogun"));
    }

    /// <summary>A swap changes the profile and keeps the health ratio instead of healing.</summary>
    [GdUnit4.TestCase]
    public void SwapKeepsTheHealthRatio()
    {
        var (_, player) = MissionOne();
        OperativeRoster.Current.Unlock("Oceanus");
        Call(player, "TakeDamage", 80f, Vector2.Zero);
        float ratio = Get<float>(player, "CurrentHealth") / Get<float>(player, "MaxHealth");
        Assert.That((bool)Call(player, "SwapOperative", "Oceanus"), Is.True);
        Assert.That(Fielded(player), Is.EqualTo("Oceanus"));
        Assert.That(Get<float>(player, "CurrentHealth") / Get<float>(player, "MaxHealth"), Is.EqualTo(ratio).Within(0.02f));
        Assert.That(Game.SelectedCharacter, Is.EqualTo("Oceanus"));
    }

    /// <summary>A second swap inside the lockout is refused, and works after it expires.</summary>
    [GdUnit4.TestCase]
    public async Task SwapLockout()
    {
        var (_, player) = MissionOne();
        OperativeRoster.Current.Unlock("Oceanus");
        Assert.That((bool)Call(player, "SwapOperative", "Oceanus"), Is.True);
        Assert.That((bool)Call(player, "SwapOperative", "Cyber Shogun"), Is.False);
        await Physics(70);
        Assert.That((bool)Call(player, "SwapOperative", "Cyber Shogun"), Is.True);
    }

    /// <summary>Cycling moves through unlocked operatives and the HUD strip lists all six.</summary>
    [GdUnit4.TestCase]
    public void CycleAndSquadStrip()
    {
        var (level, player) = MissionOne();
        OperativeRoster.Current.Unlock("Oceanus");
        OperativeRoster.Current.Unlock("Apex Titan");
        Assert.That((bool)Call(player, "CycleOperative", 1), Is.True);
        Assert.That(Fielded(player), Is.EqualTo("Oceanus"));
        Node strip = level.FindChild("SquadStrip", true, false);
        Assert.That(strip, Is.Not.Null);
        Assert.That(strip.GetChildCount(), Is.EqualTo(6));
    }

    /// <summary>The preview streams its chunks, faces the four directions and stops moving under the map.</summary>
    [GdUnit4.TestCase]
    public async Task WorldStreamsChunksAndTheMapBlocksMovement()
    {
        var sessions = Autoload<SessionManager>("SessionManager");
        int previous = sessions.CurrentSessionId;
        sessions.CurrentSessionId = -1;
        Game.UnlockedLevels = 12;
        try
        {
            Node world = Load("res://scenes/world/neo_kyoto.tscn");
            for (int frame = 0; frame < 120 && Get<int>(world, "ResidentChunks") != 9; frame++)
                await Frames();
            Assert.That(Get<int>(world, "ResidentChunks"), Is.EqualTo(9));
            Assert.That(Get<int>(world, "CachedChunks"), Is.EqualTo(25));
            Node player = world.GetNode("ExplorationPlayer");
            await Frames();
            Assert.That(Get<bool>(player, "MovementEnabled"), Is.True);
            // The atlas orders its rows opposite to screen-space angles.
            foreach (var (action, facing) in new[] { ("world_right", 6), ("world_left", 2), ("world_up", 4), ("world_down", 0) })
            {
                Input.ActionPress(action);
                await Physics();
                await Frames();
                Input.ActionRelease(action);
                Assert.That(Get<int>(player, "Facing"), Is.EqualTo(facing), action);
            }
            world._UnhandledInput(new InputEventAction { Action = "world_map", Pressed = true });
            await Frames();
            Assert.That(Get<bool>(player, "MovementEnabled"), Is.False);
            var lists = world.FindChildren("*", "ItemList", true, false);
            Assert.That(lists, Has.Count.EqualTo(1));
            // 16 terminals, 48 landmarks, the Skyport, 2 listed safehouses and 256 stations.
            Assert.That(((ItemList)lists[0]).ItemCount, Is.EqualTo(323));
        }
        finally
        {
            sessions.CurrentSessionId = previous;
        }
    }

    /// <summary>Every results screen offers extraction back to the city, finale included.</summary>
    [GdUnit4.TestCase]
    public void EveryScorecardExposesExtraction()
    {
        var card = Own(GD.Load<PackedScene>("res://scenes/ui/cyber_victory_scorecard.tscn").Instantiate());
        card._Ready();
        foreach (string method in new[] { "ShowScorecard", "ShowActScorecard", "ShowActIIScorecard", "ShowCampaignCompleteScorecard" })
        {
            Call(card, method, 150, 4, "Cyber Shogun");
            Node box = card.GetNode("RootPanel/MainVBox");
            Assert.That(box.GetNode<CanvasItem>("ContinueBtn").Visible, Is.True, method);
            Assert.That(box.GetNode<Button>("ContinueBtn").Text, Is.EqualTo(card.Tr("Return to Neo-Los Angeles")), method);
            Assert.That(box.GetNode<CanvasItem>("PreviewBtn").Visible, Is.False, method);
            Assert.That(box.GetNode<CanvasItem>("ButtonsHBox/ReplayBtn").Visible, Is.True, method);
        }
    }
}
