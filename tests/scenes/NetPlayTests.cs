using System.Threading.Tasks;
using Godot;
using NUnit.Framework;
using static Wardline.SceneTest;

namespace Wardline;

/// <summary>
/// A server and two games in one process, each with its own world and multiplayer, talking over this computer's
/// network. It does not cover two real processes or any delay or loss.
/// </summary>
[GdUnit4.TestSuite, GdUnit4.RequireGodotRuntime]
public class NetPlayTests
{
    private const int Port = 24599;

    private readonly System.Collections.Generic.List<NodePath> _sides = new();

    /// <summary>Lets go of the keys and frees the three sides.</summary>
    [GdUnit4.AfterTest]
    public void After()
    {
        Input.ActionRelease("world_right");
        Cleanup();
        foreach (NodePath side in _sides)
            SceneTest.Tree.SetMultiplayer(null, side);
        _sides.Clear();
    }

    /// <summary>Two games join as players 1 and 2, the server moves them, and both games see it.</summary>
    [GdUnit4.TestCase]
    public async Task TwoGamesSeeEachOtherMove()
    {
        InputActionDefaults.Initialize();
        Mission3D server = Side("Server", new NetPlay { Server = true, Port = Port });
        Mission3D first = Side("First", new NetPlay { Port = Port });
        await Until(() => first.Net.Slot == 1);
        Mission3D second = Side("Second", new NetPlay { Port = Port });
        await Until(() => second.Net.Slot == 2 && server.Partner != null && first.Partner != null && second.Partner != null);

        float hero = server.Hero.Position.X, partner = server.Partner.Position.X;
        // Both games read the same simulated keyboard, so both heroes walk.
        Input.ActionPress("world_right");
        await Until(() => server.Hero.Position.X > hero + 1 && server.Partner.Position.X > partner + 1);
        Input.ActionRelease("world_right");
        await Until(() => server.Hero.Velocity == Vector3.Zero && server.Partner.Velocity == Vector3.Zero);
        await Until(() => first.Hero.Position.DistanceTo(server.Hero.Position) < 0.05f
            && first.Partner.Position.DistanceTo(server.Partner.Position) < 0.05f
            && second.Hero.Position.DistanceTo(server.Hero.Position) < 0.05f);

        second.GetParent().RemoveChild(second);
        second.QueueFree();
        await Until(() => server.Partner == null && first.Partner == null);
    }

    /// <summary>A copy of Mission 1 in its own viewport and world, with its own multiplayer.</summary>
    private Mission3D Side(string name, NetPlay net)
    {
        SubViewport side = Add(new SubViewport { Name = name, OwnWorld3D = true });
        SceneTest.Tree.SetMultiplayer(MultiplayerApi.CreateDefaultInterface(), side.GetPath());
        _sides.Add(side.GetPath());
        var mission = GD.Load<PackedScene>("res://scenes/prototype3d/mission1.tscn").Instantiate<Mission3D>();
        mission.Net = net;
        side.AddChild(mission);
        return mission;
    }

    /// <summary>Waits until something is true, and fails after ten seconds.</summary>
    private static async Task Until(System.Func<bool> done)
    {
        ulong end = Time.GetTicksMsec() + 10000;
        while (!done())
        {
            Assert.That(Time.GetTicksMsec(), Is.LessThan(end), "timed out");
            await Root.ToSignal(SceneTest.Tree, SceneTree.SignalName.ProcessFrame);
        }
    }
}
