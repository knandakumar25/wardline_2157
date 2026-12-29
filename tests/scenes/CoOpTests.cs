using System.Linq;
using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>Local co-op with a simulated second controller. It does not cover real hardware.</summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class CoOpTests
{
    private const int Pad = 1;

    /// <summary>Starts from the default bindings with nobody joined.</summary>
    [GdUnit4.BeforeTest]
    public void Before()
    {
        InputActionDefaults.Initialize();
        CoOp.Leave();
        CoOpJoin.ForgetDevices();
    }

    /// <summary>Lets go of the simulated pad and frees the scenes.</summary>
    [GdUnit4.AfterTest]
    public void After()
    {
        Stick(0);
        Button(JoyButton.X, false);
        CoOp.Leave();
        Cleanup();
    }

    /// <summary>Player 2's pad drives no shared action until they leave.</summary>
    [GdUnit4.TestCase]
    public void JoiningTakesThePadFromPlayerOne()
    {
        var press = new InputEventJoypadButton { ButtonIndex = JoyButton.X, Pressed = true, Device = Pad };
        CoOp.Join(Pad);
        Assert.That(InputMap.EventIsAction(press, "world_bike"), Is.False);
        CoOp.Leave();
        Assert.That(InputMap.EventIsAction(press, "world_bike"), Is.True);
    }

    /// <summary>A controller joins only when player 1 has another device, and leaves the same way.</summary>
    [GdUnit4.TestCase]
    public void JoinNeedsAnotherDevice()
    {
        CoOpJoin join = Add(new CoOpJoin());
        join.Toggle(Pad);
        Assert.That(CoOp.Active, Is.False, "the only controller stays with player 1");

        join._Input(new InputEventKey { Keycode = Key.W, Pressed = true });
        join.Toggle(Pad);
        Assert.That(CoOp.Device, Is.EqualTo(Pad));
        join.Toggle(Pad);
        Assert.That(CoOp.Active, Is.False);
    }

    /// <summary>Player 2 gets a hero of their own, another operative, who moves without moving player 1.</summary>
    [GdUnit4.TestCase]
    public async Task PartnerMovesOnItsOwn()
    {
        GridlockMission mission = await Mission();
        CoOp.Join(Pad);
        await Frames(3);
        StreetHero partner = mission.Partner;
        Assert.That(partner, Is.Not.Null);
        float hero = mission.Hero.Position.X, start = partner.Position.X;

        Stick(1);
        await Frames(30);
        Assert.That(partner.Position.X, Is.GreaterThan(start + 0.5f));
        Assert.That(mission.Hero.Position.X, Is.EqualTo(hero).Within(0.05f));

        CoOp.Leave();
        await Frames(3);
        Assert.That(mission.Partner, Is.Null);
    }

    /// <summary>One down gets up beside the other; both down returns both to the checkpoint.</summary>
    [GdUnit4.TestCase]
    public async Task DownedPlayersRecover()
    {
        GridlockMission mission = await Mission();
        CoOp.Join(Pad);
        await Frames(3);

        mission.Hero.TakeDamage(1000);
        Assert.That(mission.Hero.Nearest(mission.Hero.Position), Is.SameAs(mission.Partner), "enemies turn to player 2");
        await Frames((int)(Mission3D.ReviveAfter * 60) + 30);
        Assert.That(mission.Hero.Defeated, Is.False);

        mission.Hero.TakeDamage(1000);
        mission.Partner.TakeDamage(1000);
        await Frames(150);
        Assert.That(mission.Hero.Health, Is.EqualTo(mission.Hero.MaxHealth));
        Assert.That(mission.Partner.Health, Is.EqualTo(mission.Partner.MaxHealth));
    }

    /// <summary>In the open world player 2 appears beside player 1 and walks away from them.</summary>
    [GdUnit4.TestCase]
    public async Task PartnerWalksTheOpenWorld()
    {
        NeoKyotoWorld world = Add(new NeoKyotoWorld());
        await Frames(120);
        CoOp.Join(Pad);
        await Frames(5);
        var partner = world.GetNode<WorldPartner>("WorldPartner");
        Assert.That(partner.Visible, Is.True);
        WorldPoint before = world.PositionMetres;
        Vector2 start = partner.Position;

        Stick(1);
        await Frames(30);
        Assert.That(partner.Position.X, Is.GreaterThan(start.X + 5));
        Assert.That(world.PositionMetres.Distance(before), Is.LessThan(0.1));
    }

    /// <summary>Loads Mission 1 without its sentries.</summary>
    private static async Task<GridlockMission> Mission()
    {
        var mission = Add(GD.Load<PackedScene>("res://scenes/prototype3d/mission1.tscn").Instantiate<GridlockMission>());
        await Frames(2);
        foreach (SentryRobot sentry in mission.GetChildren().OfType<SentryRobot>().ToArray())
            sentry.Free();
        return mission;
    }

    /// <summary>Pushes the simulated pad's left stick sideways.</summary>
    private static void Stick(float x)
    {
        Input.ParseInputEvent(new InputEventJoypadMotion { Device = Pad, Axis = JoyAxis.LeftX, AxisValue = x });
        Input.FlushBufferedEvents();
    }

    /// <summary>Presses or releases a button on the simulated pad.</summary>
    private static void Button(JoyButton button, bool down)
    {
        Input.ParseInputEvent(new InputEventJoypadButton { Device = Pad, ButtonIndex = button, Pressed = down });
        Input.FlushBufferedEvents();
    }

    /// <summary>Waits for a number of physics frames.</summary>
    private static async Task Frames(int count)
    {
        // Player 2 joins on a drawn frame, which several physics frames can precede.
        for (int i = 0; i < 2; i++)
            await Root.ToSignal(SceneTest.Tree, SceneTree.SignalName.ProcessFrame);
        for (int i = 0; i < count; i++)
            await Root.ToSignal(SceneTest.Tree, SceneTree.SignalName.PhysicsFrame);
    }
}
