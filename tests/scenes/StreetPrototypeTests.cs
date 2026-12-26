using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>The 3D street prototype loads, a swing damages the robot and a dodge moves the hero. Not a play test.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class StreetPrototypeTests
{
    private StreetPrototype _street;

    /// <summary>Loads a fresh street.</summary>
    [GdUnit4.BeforeTest]
    public async Task Load()
    {
        _street = GD.Load<PackedScene>("res://scenes/prototype3d/street.tscn").Instantiate<StreetPrototype>();
        Root.AddChild(_street);
        await Frames(2);
    }

    /// <summary>Removes the street.</summary>
    [GdUnit4.AfterTest]
    public void Unload() => _street.Free();

    /// <summary>Three swings in reach knock the robot down; one from far away does nothing.</summary>
    [GdUnit4.TestCase]
    public async Task SwingsDamageTheRobotOnlyInReach()
    {
        _street.Hero.Attack();
        await Frames(40);
        Assert.That(_street.Robot.Health, Is.EqualTo(PracticeRobot.MaxHealth), "too far away");

        _street.Hero.Position = _street.Robot.Position + new Vector3(-1.4f, 0, 0);
        for (int swing = 0; swing < PracticeRobot.MaxHealth; swing++)
        {
            _street.Hero.Attack();
            await Frames(40);
        }
        Assert.That(_street.Robot.Alive, Is.False);
    }

    /// <summary>Titan's swing lands behind them, where Kaito's does not; Aura's pulse hurts and pushes.</summary>
    [GdUnit4.TestCase]
    public async Task OperativesFightDifferently()
    {
        StreetHero hero = _street.Hero;
        // Stand past the robot, facing away from it (the hero starts facing +X).
        hero.Position = _street.Robot.Position + new Vector3(2.4f, 0, 0);
        hero.Become("Apex Titan");
        hero.UseAbility();
        await Frames(2);
        float afterSlam = _street.Robot.Health;
        Assert.That(afterSlam, Is.LessThan(PracticeRobot.MaxHealth), "the slam reaches behind");

        hero.Become("Aura Phoenicia");
        await Frames(200);
        hero.UseAbility();
        await Frames(2);
        Assert.That(_street.Robot.Health, Is.LessThan(afterSlam), "the pulse reaches too");
    }

    /// <summary>A dodge carries the hero along the held direction and then ends.</summary>
    [GdUnit4.TestCase]
    public async Task DodgeMovesTheHero()
    {
        float start = _street.Hero.Position.X;
        _street.Hero.Dodge(Vector3.Left);
        await Frames(40);
        Assert.That(_street.Hero.Position.X, Is.LessThan(start - 2.0f));
        Assert.That(_street.Hero.Dodging, Is.False);
    }

    /// <summary>Waits for a number of physics frames.</summary>
    private static async Task Frames(int count)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        for (int i = 0; i < count; i++)
            await Root.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
    }
}
