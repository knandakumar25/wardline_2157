using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Jumping and the ground pound of the 3D missions, called by hand in Mission 7.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class HeroJumpTests
{
    private static readonly string[] Operatives =
        { "Cyber Shogun", "Surya Prime", "Oceanus", "Mirage Blade", "Apex Titan", "Aura Phoenicia" };

    private LaterStreet _mission;

    /// <summary>Removes the mission.</summary>
    [GdUnit4.AfterTest]
    public void Unload()
    {
        _mission?.Free();
        _mission = null;
        Engine.TimeScale = 1;
        Cleanup();
    }

    /// <summary>Loads Mission 7 with the hero standing on clear street.</summary>
    private async Task<StreetHero> Setup()
    {
        _mission = GD.Load<PackedScene>(LevelCatalog.ScenePath(7)).Instantiate<LaterStreet>();
        Root.AddChild(_mission);
        await Frames(2);
        _mission.Hero.Restore(new Vector3(2, 0, 0));
        return _mission.Hero;
    }

    /// <summary>A sentry that does not act and survives everything.</summary>
    private SentryRobot AddSentry(Vector3 position)
    {
        var sentry = new SentryRobot { Hero = _mission.Hero, Position = position, ProcessMode = Node.ProcessModeEnum.Disabled };
        _mission.AddChild(sentry);
        sentry.Health = 1000;
        return sentry;
    }

    /// <summary>Every operative can leave the ground, high enough to clear shots, and comes back down.</summary>
    [GdUnit4.TestCase]
    public async Task EveryOperativeJumpsAndLands()
    {
        StreetHero hero = await Setup();
        foreach (string operative in Operatives)
        {
            hero.Become(operative);
            hero.Restore(new Vector3(2, 0, 0));
            hero.Jump();
            await Physics(20);
            Assert.That(hero.Vaulting, Is.True, operative);
            Assert.That(hero.Position.Y, Is.EqualTo(0).Within(0.01f), operative);
            await Physics(40);
            Assert.That(hero.Airborne, Is.False, operative);
        }
    }

    /// <summary>A ground pound comes down at once and hurts what is near, not what is far.</summary>
    [GdUnit4.TestCase]
    public async Task GroundPoundHitsAround()
    {
        StreetHero hero = await Setup();
        foreach (string operative in Operatives)
        {
            hero.Become(operative);
            hero.Restore(new Vector3(2, 0, 0));
            SentryRobot near = AddSentry(new Vector3(0, 0, 1)), far = AddSentry(new Vector3(9, 0, 0));
            hero.Jump();
            await Physics(20);
            hero.GroundPound();
            Assert.That(hero.Pounding, Is.True, operative);
            await Physics(10);
            Assert.That(hero.Airborne, Is.False, operative);
            Assert.That(hero.Animation, Is.EqualTo(operative == "Cyber Shogun" ? "pound-land" : "crouch"), operative);
            Assert.That(near.Health, Is.EqualTo(1000 - hero.Profile.MeleePrimaryDamage * 1.5f).Within(0.01f), operative);
            Assert.That(far.Health, Is.EqualTo(1000), operative);
            near.Free();
            far.Free();
        }
    }

    /// <summary>Dodging is for the ground and pounding for the air.</summary>
    [GdUnit4.TestCase]
    public async Task DodgeAndPoundKeepToTheirPlaces()
    {
        StreetHero hero = await Setup();
        hero.GroundPound();
        Assert.That(hero.Pounding, Is.False);
        hero.Jump();
        await Physics(10);
        hero.Dodge(Vector3.Right);
        Assert.That(hero.Dodging, Is.False);
    }

    /// <summary>A lit barrier hurts on foot and not mid-jump; a phase-only curtain cannot be jumped.</summary>
    [GdUnit4.TestCase]
    public async Task JumpClearsBarriersButNotCurtains()
    {
        StreetHero hero = await Setup();
        float full = hero.Health + hero.Shield;
        hero.Jump();
        await Physics(15);
        var barrier = new StreetHazard { Hero = hero, Position = new Vector3(2, 0, 0), Size = new Vector2(2, 2) };
        _mission.AddChild(barrier);
        await Physics(5);
        Assert.That(hero.Health + hero.Shield, Is.EqualTo(full));
        barrier.PhaseOnly = true;
        await Physics(2);
        Assert.That(Mathf.Abs(hero.Position.X - 2), Is.GreaterThan(1));
    }

    /// <summary>A shot passes under a jumping hero.</summary>
    [GdUnit4.TestCase]
    public async Task ShotPassesUnderAJump()
    {
        StreetHero hero = await Setup();
        float full = hero.Health + hero.Shield;
        hero.Jump();
        await Physics(15);
        _mission.AddChild(new EnergyBolt { Position = new Vector3(2.5f, 0.9f, 0), Direction = Vector3.Left, Hero = hero, Speed = 3 });
        await Physics(10);
        Assert.That(hero.Health + hero.Shield, Is.EqualTo(full));
    }

    /// <summary>Jump and dodge have their own buttons, online play sends the jump and every hero animates it.</summary>
    [GdUnit4.TestCase]
    public async Task ControlsAndAnimationsAreThere()
    {
        await Setup();
        Assert.That(InputMap.ActionGetEvents("world_jump").OfType<InputEventKey>().Single().PhysicalKeycode, Is.EqualTo(Key.Space));
        Assert.That(InputMap.ActionGetEvents("street_dodge").OfType<InputEventKey>().Single().PhysicalKeycode, Is.EqualTo(Key.V));
        Assert.That(InputMap.ActionGetEvents("street_dodge").OfType<InputEventJoypadButton>().Single().ButtonIndex,
            Is.EqualTo(JoyButton.RightShoulder));
        Assert.That(NetInput.Names, Does.Contain("world_jump"));
        Assert.That(TouchLayout.Street3D().Actions(), Is.SupersetOf(new[] { "world_jump", "street_dodge" }));
        foreach (string operative in Operatives)
        {
            AnimationPlayer animation = CharacterModel.Add(Add(new Node3D()), StreetHero.ModelOf(operative));
            Assert.That(animation.HasAnimation("jump") && animation.HasAnimation("crouch"), Is.True, operative);
        }
    }
}
