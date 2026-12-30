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

        // Each has a camera of their own, so neither is pulled along when far apart.
        float apart = server.Partner.Position.X + Mission3D.Tether + 5;
        server.Hero.Position = server.Hero.Position with { X = apart };
        float stayed = server.Partner.Position.X;
        for (int i = 0; i < 30; i++)
            await Root.ToSignal(SceneTest.Tree, SceneTree.SignalName.ProcessFrame);
        Assert.That(server.Partner.Position.X, Is.EqualTo(stayed).Within(0.1f));

        // Player 1 leaves, and player 2 carries on as player 1.
        first.GetParent().RemoveChild(first);
        first.QueueFree();
        await Until(() => second.Net.Slot == 1 && server.Partner == null && second.Partner == null);
    }

    /// <summary>
    /// Messages pass only between adults, typed ones after the check; a block stops all of them and the hero stands
    /// still while the chat box is open.
    /// </summary>
    [GdUnit4.TestCase]
    public async Task ChatReachesOnlyThoseWhoMayHaveIt()
    {
        InputActionDefaults.Initialize();
        var adult = new ChatSettings { BirthYear = 1990 };
        var childChoices = new ChatSettings { BirthYear = System.DateTime.Now.Year - 10 };
        Mission3D server = Side("Server", new NetPlay { Server = true, Port = Port });
        Mission3D first = Side("First", new NetPlay { Port = Port, Chat = adult });
        await Until(() => first.Net.Slot == 1);
        Mission3D second = Side("Second", new NetPlay { Port = Port, Chat = childChoices });
        await Until(() => second.Net.Slot == 2);
        ChatPanel one = first.Net.Panel, two = second.Net.Panel;
        await Until(() => server.Net.ChatChoices == 2);

        first.Net.SendPreset(0);
        await Until(() => one.Text.Contains("cannot get messages"));
        second.Net.SendPreset(0);
        await Until(() => two.Text.Contains("not available"));
        Assert.That(two.Text, Does.Not.Contain("Follow me"));
        Assert.That(one.Text, Does.Not.Contain("Partner:"));
        two.Show(true);
        Assert.That(two.Entry, Is.Null, "a child has no box to type in");
        two.Show(false);

        childChoices.BirthYear = 1990;
        second.Net.DeclareChat();
        // The two games' messages can arrive in either order.
        for (int i = 0; i < 30; i++)
            await Root.ToSignal(SceneTest.Tree, SceneTree.SignalName.ProcessFrame);
        first.Net.SendPreset(0);
        await Until(() => two.Text.Contains("Partner: Follow me"));
        first.Net.SendTyped("hello again");
        await Until(() => two.Text.Contains("Partner: hello again"));
        first.Net.SendTyped("you idiot");
        await Until(() => one.Text.Contains("breaks the chat rules"));
        Assert.That(two.Text, Does.Not.Contain("idiot"));

        float hero = server.Hero.Position.X, partner = server.Partner.Position.X;
        one.Show(true);
        Input.ActionPress("world_right");
        await Until(() => server.Partner.Position.X > partner + 1);
        Assert.That(server.Hero.Position.X, Is.EqualTo(hero).Within(0.1f));
        Input.ActionRelease("world_right");
        one.Show(false);

        second.Net.BlockPartner();
        await Until(() => two.Text.Contains("Partner blocked"));
        first.Net.SendPreset(1);
        await Until(() => one.Text.Contains("cannot get messages"));
        Assert.That(two.Text, Does.Not.Contain("Wait here"));
    }

    /// <summary>
    /// A voice room opens only between two adults with voice on, only checked clips are sent, and a block closes it.
    /// </summary>
    [GdUnit4.TestCase]
    public async Task VoiceOpensOnlyBetweenAdultsAndSendsOnlyCheckedClips()
    {
        InputActionDefaults.Initialize();
        var other = new ChatSettings { BirthYear = System.DateTime.Now.Year - 10, Voice = true };
        var hostRoom = new FakeRoom();
        var guestRoom = new FakeRoom();
        Mission3D server = Side("Server", new NetPlay { Server = true, Port = Port });
        Mission3D first = Side("First", new NetPlay { Port = Port, VoiceRoom = hostRoom, Chat = new ChatSettings { BirthYear = 1990, Voice = true } });
        await Until(() => first.Net.Slot == 1);
        Mission3D second = Side("Second", new NetPlay { Port = Port, VoiceRoom = guestRoom, Chat = other });
        await Until(() => second.Net.Slot == 2 && server.Net.ChatChoices == 2);
        for (int i = 0; i < 30; i++)
            await Root.ToSignal(SceneTest.Tree, SceneTree.SignalName.ProcessFrame);
        Assert.That(first.Net.Voice.Active || second.Net.Voice.Active, Is.False, "no voice with a child");

        other.BirthYear = 1990;
        second.Net.DeclareChat();
        await Until(() => first.Net.Voice.Active && second.Net.Voice.Active);
        Assert.That(guestRoom.Joined, Is.EqualTo("room1"));

        VoiceChat voice = first.Net.Voice;
        var clip = new short[16000];
        voice.Check = (_, _) => "That breaks the chat rules.";
        await voice.Submit(clip, 16000);
        for (int i = 0; i < 10; i++)
            await Root.ToSignal(SceneTest.Tree, SceneTree.SignalName.ProcessFrame);
        Assert.That(hostRoom.Frames, Is.Zero, "a refused clip is never sent");
        voice.Check = (_, _) => null;
        await voice.Submit(clip, 16000);
        // One second of sound is a hundred pieces of 10 ms.
        await Until(() => hostRoom.Frames == 100);

        second.Net.BlockPartner();
        await Until(() => !first.Net.Voice.Active && !second.Net.Voice.Active);
        Assert.That(hostRoom.Left && guestRoom.Left, Is.True);
    }

    /// <summary>Stands in for Epic's voice room and counts what is sent.</summary>
    private sealed class FakeRoom : IVoiceRoom
    {
        public string Joined;
        public int Frames;
        public bool Left;
        public Task<string> HostAsync() => Task.FromResult("room1");
        public Task<bool> JoinAsync(string id) => Task.FromResult((Joined = id) != null);
        public bool Send(short[] frame) => ++Frames > 0 && frame.Length == 480;
        public void SetPartnerMuted(bool muted) { }
        public void Leave() => Left = true;
    }

    /// <summary>The server's sentries fight, and the game sees the same sentries, shots, damage and beacon.</summary>
    [GdUnit4.TestCase]
    public async Task TheServerRunsTheFight()
    {
        InputActionDefaults.Initialize();
        var server = (GridlockMission)Side("Server", new NetPlay { Server = true, Port = Port });
        var game = (GridlockMission)Side("First", new NetPlay { Port = Port });
        await Until(() => game.Net.Slot == 1 && Sentries(server) > 0 && Sentries(game) == Sentries(server));

        SentryRobot sentry = System.Linq.Enumerable.First(System.Linq.Enumerable.OfType<SentryRobot>(server.GetChildren()));
        server.Hero.Position = sentry.Position + new Vector3(-6, 0, 0);
        await Until(() => System.Linq.Enumerable.Any(System.Linq.Enumerable.OfType<EnergyBolt>(game.GetChildren())));
        await Until(() => game.Hero.Shield < game.Hero.MaxShield && game.Hero.Position.X > 5);

        int before = Sentries(server);
        sentry.TakeHit(1000);
        await Until(() => Sentries(server) == before - 1 && Sentries(game) == before - 1);

        server.DemolitionBeacon.HitShield();
        server.DemolitionBeacon.HitShield();
        server.DemolitionBeacon.TakeHit(1000);
        await Until(() => !game.DemolitionBeacon.Alive);
    }

    /// <summary>Every mission and a city operation can be joined, and both ends list the same built objects.</summary>
    [GdUnit4.TestCase]
    public async Task EveryMissionCanBeJoined()
    {
        InputActionDefaults.Initialize();
        var scenes = new System.Collections.Generic.List<string>();
        for (int i = 1; i <= 12; i++)
            scenes.Add($"mission{i}");
        scenes.Add("operations/kyoto_kamo_locks");
        foreach (string scene in scenes)
        {
            Mission3D server = Side("Server", new NetPlay { Server = true, Port = Port }, scene);
            Mission3D game = Side("First", new NetPlay { Port = Port }, scene);
            await Until(() => game.Net.Slot == 1);
            for (int i = 0; i < 30; i++)
                await Root.ToSignal(SceneTest.Tree, SceneTree.SignalName.ProcessFrame);
            Assert.That(game.BuiltCount, Is.EqualTo(server.BuiltCount), scene);
            Assert.That(server.Arriving || game.Arriving, Is.False, scene);
            foreach (Mission3D side in new[] { game, server })
            {
                SubViewport view = (SubViewport)side.GetParent();
                SceneTest.Tree.SetMultiplayer(null, view.GetPath());
                _sides.Remove(view.GetPath());
                view.GetParent().RemoveChild(view);
                view.QueueFree();
            }
        }
    }

    /// <summary>
    /// A game hosts by asking the service, a second joins with the code, a hosted server takes only good tickets,
    /// frees a place when a player leaves and ends when the last one does.
    /// </summary>
    [GdUnit4.TestCase]
    public async Task PlayersJoinAHostedGameByCode()
    {
        InputActionDefaults.Initialize();
        using var service = new System.Net.HttpListener();
        service.Prefixes.Add($"http://127.0.0.1:{Port + 1}/");
        service.Start();
        _ = Serve(service);
        string url = $"http://127.0.0.1:{Port + 1}/";
        var host = new FakeHost();
        Side("Server", new NetPlay { Server = true, Port = Port, Host = host });
        await Until(() => host.Active);

        Mission3D first = Side("First", new NetPlay { ServiceUrl = url, HostScene = "mission1" });
        await Until(() => first.Net.Slot == 1);
        Assert.That(first.Net.Code, Is.EqualTo("ABC234"));
        Mission3D stranger = Side("Stranger", new NetPlay { Port = Port });
        Mission3D second = Side("Second", new NetPlay { ServiceUrl = url, Code = "ABC234" });
        await Until(() => second.Net.Slot == 2);
        Assert.That(stranger.Net.Slot, Is.EqualTo(0), "no ticket, no place");

        Leave(second);
        await Until(() => host.Removed.Count == 1);
        Assert.That(host.Over, Is.False);
        Leave(first);
        await Until(() => host.Over);
        service.Stop();
    }

    /// <summary>Stands in for the join code service: every request gets a new ticket for this computer.</summary>
    private static async Task Serve(System.Net.HttpListener service)
    {
        for (int ticket = 1; service.IsListening; ticket++)
        {
            System.Net.HttpListenerContext context;
            try
            {
                context = await service.GetContextAsync();
            }
            catch (System.Exception error) when (error is System.Net.HttpListenerException or System.ObjectDisposedException)
            {
                return;
            }
            byte[] reply = System.Text.Encoding.UTF8.GetBytes(
                $"{{\"code\":\"ABC234\",\"scene\":\"mission1\",\"address\":\"127.0.0.1\",\"port\":{Port},\"ticket\":\"t{ticket}\"}}");
            context.Response.OutputStream.Write(reply);
            context.Response.Close();
        }
    }

    /// <summary>Stands in for GameLift: accepts the service's tickets once each and records what it is told.</summary>
    private sealed class FakeHost : IGameHost
    {
        public readonly System.Collections.Generic.HashSet<string> Used = new();
        public readonly System.Collections.Generic.List<string> Removed = new();
        public bool Over;
        public string Scene => "mission1";
        public bool Active { get; private set; }
        public bool Stopping => false;
        public void Ready(int port) { }
        public void Activate() => Active = true;
        public bool Accept(string ticket) => ticket.StartsWith('t') && Used.Add(ticket);
        public void Remove(string ticket) => Removed.Add(ticket);
        public void Ended() => Over = true;
    }

    /// <summary>Takes a game out of the test, as closing it would.</summary>
    private static void Leave(Mission3D mission)
    {
        mission.GetParent().RemoveChild(mission);
        mission.QueueFree();
    }

    /// <summary>How many sentries a side has.</summary>
    private static int Sentries(Node mission) => System.Linq.Enumerable.Count(
        System.Linq.Enumerable.OfType<SentryRobot>(mission.GetChildren()), s => !s.IsQueuedForDeletion());

    /// <summary>A copy of a mission, Mission 1 unless named, in its own viewport and world, with its own multiplayer.</summary>
    private Mission3D Side(string name, NetPlay net, string scene = "mission1")
    {
        SubViewport side = Add(new SubViewport { Name = name, OwnWorld3D = true });
        SceneTest.Tree.SetMultiplayer(MultiplayerApi.CreateDefaultInterface(), side.GetPath());
        _sides.Add(side.GetPath());
        var mission = GD.Load<PackedScene>($"res://scenes/prototype3d/{scene}.tscn").Instantiate<Mission3D>();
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
