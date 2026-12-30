using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Online co-op: a dedicated server runs the mission and both heroes, each game sends it only its controls and
/// shows what it is told. So far missions and city operations only, on this computer alone, with no sign-in, encryption or saved
/// progress, started from the command line in debug builds. With a <see cref="IGameHost"/> the server takes only
/// players holding a ticket, which a game gets by hosting a mission or giving a join code.
/// </summary>
public partial class NetPlay : Node
{
    /// <summary>The same name on both ends, so their messages find each other.</summary>
    public NetPlay() => Name = "Net";

    /// <summary>The port the server listens on unless told otherwise.</summary>
    public const int DefaultPort = 24570;

    /// <summary>How long a game waits after losing the server before it tries again.</summary>
    private const float RetrySeconds = 3;

    /// <summary>True on the dedicated server.</summary>
    public bool Server;

    /// <summary>The server a game joins.</summary>
    public string Address = "127.0.0.1";

    /// <summary>The server's port.</summary>
    public int Port = DefaultPort;

    /// <summary>Server: the service that runs its games, or null to take whoever connects.</summary>
    public IGameHost Host;

    /// <summary>Game: the join code service.</summary>
    public string ServiceUrl;

    /// <summary>Game: the mission to start a new game of.</summary>
    public string HostScene;

    /// <summary>Game: the code of the game to join, or of the game joined.</summary>
    public string Code;

    /// <summary>Game: what lets it into a hosted server.</summary>
    private string _ticket;

    /// <summary>A place found while another mission was loaded, waiting for the right one.</summary>
    private static GamePlace _arrived;

    /// <summary>The code of the game this process is in, so that it can get back in.</summary>
    private static string _code;

    /// <summary>The service this process's server runs under, kept while missions change.</summary>
    private static IGameHost _hosting;

    /// <summary>How long a hosted game waits with nobody in it before it ends.</summary>
    private const double IdleSeconds = 120;

    /// <summary>How long a connection has to show its ticket.</summary>
    private const double TicketSeconds = 5;

    /// <summary>Hosted server: connections yet to show a ticket, and how long each has had.</summary>
    private readonly Dictionary<long, double> _waiting = new();

    private readonly Dictionary<long, string> _tickets = new();
    private double _idle;
    private bool _open, _changing;

    /// <summary>Which player this game is, 1 or 2; 0 until the server says, and on the server.</summary>
    public int Slot { get; private set; }

    /// <summary>True while the mission needs player 2's hero.</summary>
    public bool PartnerPresent { get; private set; }

    /// <summary>Server: true while player 1 is in.</summary>
    public bool HasPlayerOne => _slots.ContainsValue(1);

    /// <summary>Server: has every game show and speak a line.</summary>
    public void SendLine(string text, float seconds)
    {
        foreach (long id in _slots.Keys)
            RpcId(id, MethodName.ReceiveLine, text, seconds);
    }

    /// <summary>Server: has every game play a voiced line.</summary>
    public void SendCue(string cue)
    {
        foreach (long id in _slots.Keys)
            RpcId(id, MethodName.ReceiveCue, cue);
    }

    /// <summary>Game: a voiced line from the server's mission.</summary>
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveCue(string cue) => _mission.SpeakCue(cue);

    /// <summary>Game: objects the server's mission changed. Reliable, as each change is sent once.</summary>
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = 2)]
    private void ReceiveScenery(Godot.Collections.Array changes, int built)
    {
        // Both ends match objects by their place in the list, so the lists must be the same length.
        if (built != _mission.BuiltCount)
            GD.PushError($"Online: the server built {built} objects, this game {_mission.BuiltCount}.");
        _mission.ShowScenery(changes);
    }

    /// <summary>Game: a line from the server's mission.</summary>
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveLine(string text, float seconds) => _mission.SayFromServer(text, seconds);

    private readonly Dictionary<long, int> _slots = new();
    private readonly NetInput[] _inputs = { new(), new() };
    private Mission3D _mission;
    private ENetMultiplayerPeer _peer;
    private Label _status;

    /// <summary>
    /// After "--": "--server" runs the server (with "--gamelift", under GameLift), "--join=ADDRESS" joins one
    /// directly, "--host=mission1" starts a hosted game and "--code=ABC123" joins one; otherwise null. The join
    /// code service's address is read from WARDLINE_ONLINE_URL.
    /// </summary>
    public static NetPlay FromCommandLine()
    {
        if (!OS.IsDebugBuild())
            return null;
        string url = System.Environment.GetEnvironmentVariable("WARDLINE_ONLINE_URL");
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg == "--server")
                return new NetPlay { Server = true, Host = OS.GetCmdlineUserArgs().Contains("--gamelift") ? Hosting() : null };
            if (arg.StartsWith("--host="))
                return new NetPlay { ServiceUrl = url, HostScene = _code == null ? arg["--host=".Length..] : null, Code = _code };
            if (arg.StartsWith("--code="))
                return new NetPlay { ServiceUrl = url, Code = _code ?? arg["--code=".Length..] };
            if (arg.StartsWith("--join="))
                return new NetPlay { Address = arg["--join=".Length..] };
        }
        return null;
    }

    /// <summary>The GameLift service, made once; null in a build without the SDK.</summary>
    private static IGameHost Hosting()
    {
#if GAMELIFT
        return _hosting ??= new GameLiftHost();
#else
        GD.PushError("Online: this build has no GameLift SDK.");
        return _hosting;
#endif
    }

    /// <summary>Opens the connection.</summary>
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _mission = GetParent<Mission3D>();
        _peer = new ENetMultiplayerPeer();
        if (Server)
        {
            _peer.SetBindIP("127.0.0.1");
            // A hosted server has room to hear a newcomer out without that newcomer holding a player's place.
            Error error = _peer.CreateServer(Port, Host == null ? 2 : 8);
            _mission.Hero.Remote = _inputs[0];
            Multiplayer.PeerConnected += OnJoined;
            Multiplayer.PeerDisconnected += OnLeft;
            if (Open(error))
            {
                GD.Print($"Online: server listening on 127.0.0.1:{Port}.");
                Host?.Ready(Port);
            }
        }
        else
        {
            var layer = new CanvasLayer { Layer = 96 };
            AddChild(layer);
            _status = new Label { HorizontalAlignment = HorizontalAlignment.Center };
            _status.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
            _status.OffsetTop = 140;
            _status.AddThemeFontSizeOverride("font_size", 24);
            _status.AddThemeColorOverride("font_outline_color", Colors.Black);
            _status.AddThemeConstantOverride("outline_size", 6);
            layer.AddChild(_status);
            _mission.Hero.Puppet = true;
            OpenChat();
            OpenVoice();
            Multiplayer.ConnectedToServer += OnConnected;
            Multiplayer.ConnectionFailed += OnLost;
            Multiplayer.ServerDisconnected += OnLost;
            if (_arrived != null)
            {
                Take(_arrived);
                _arrived = null;
            }
            else if (HostScene != null || Code != null)
                FindGame();
            else
                Connect();
        }
    }

    /// <summary>Starts using the connection, or says why it cannot.</summary>
    private bool Open(Error error)
    {
        if (error != Error.Ok)
        {
            GD.PushError($"Online: could not {(Server ? "host" : "join")} on port {Port}: {error}");
            return false;
        }
        _open = true;
        Multiplayer.MultiplayerPeer = _peer;
        return true;
    }

    /// <summary>Game: connects to the server.</summary>
    private void Connect()
    {
        _status.Text = "Connecting to the server...";
        Open(_peer.CreateClient(Address, Port));
    }

    /// <summary>Game: asks the service for a place, then connects to it.</summary>
    private async void FindGame()
    {
        _status.Text = "Asking for a game...";
        (GamePlace place, string error) = HostScene != null
            ? await JoinCodes.Host(ServiceUrl, HostScene)
            : await JoinCodes.Join(ServiceUrl, Code);
        if (!IsInstanceValid(this) || !IsInsideTree())
            return;
        if (place == null)
        {
            _status.Text = error;
            GD.Print($"Online: {error}.");
            return;
        }
        Take(place);
    }

    /// <summary>Game: loads the place's mission if it is not this one, then connects.</summary>
    private void Take(GamePlace place)
    {
        (Address, Port, _ticket, Code) = (place.Address, place.Port, place.Ticket, place.Code);
        _code = place.Code;
        if (place.Scene == SceneName)
        {
            Connect();
            return;
        }
        _arrived = place;
        if (GetTree().CurrentScene == _mission)
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, ScenePath(place.Scene));
    }

    /// <summary>The mission this is, such as "mission1".</summary>
    private string SceneName => _mission.SceneFilePath.Replace("res://scenes/prototype3d/", "").Replace(".tscn", "");

    /// <summary>The file of a mission.</summary>
    private static string ScenePath(string scene) => $"res://scenes/prototype3d/{scene}.tscn";

    /// <summary>Game: shows its ticket to a hosted server.</summary>
    private void OnConnected()
    {
        if (_ticket != null)
            RpcId(1, MethodName.Present, _ticket);
    }

    /// <summary>Closes the connection.</summary>
    public override void _ExitTree()
    {
        if (Server)
        {
            Multiplayer.PeerConnected -= OnJoined;
            Multiplayer.PeerDisconnected -= OnLeft;
        }
        else
        {
            Multiplayer.ConnectedToServer -= OnConnected;
            Multiplayer.ConnectionFailed -= OnLost;
            Multiplayer.ServerDisconnected -= OnLost;
        }
        if (!_open)
            return;
        _peer.Close();
        Multiplayer.MultiplayerPeer = null;
    }

    /// <summary>A game sends its controls; the server sends where both heroes are.</summary>
    public override void _PhysicsProcess(double delta)
    {
        if (Server)
        {
            if (Host != null)
                Follow(delta);
            SendState();
        }
        else if (Slot > 0)
            SendControls();
    }

    /// <summary>Server: does what the hosting service asks.</summary>
    private void Follow(double delta)
    {
        if (_changing)
            return;
        foreach (long id in _waiting.Keys.ToArray())
            if ((_waiting[id] += delta) > TicketSeconds)
            {
                _waiting.Remove(id);
                _peer.DisconnectPeer((int)id);
            }
        _idle = Host.Active && _slots.Count == 0 ? _idle + delta : 0;
        if (Host.Stopping || _idle > IdleSeconds)
        {
            End();
            return;
        }
        if (Host.Active || Host.Scene is not { } scene)
            return;
        if (!JoinCodes.IsScene(scene) || !ResourceLoader.Exists(ScenePath(scene)))
            End();
        else if (scene == SceneName)
            Host.Activate();
        else if (GetTree().CurrentScene == _mission)
        {
            _changing = true;
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, ScenePath(scene));
        }
    }

    /// <summary>Server: ends a hosted game, once.</summary>
    private void End()
    {
        _changing = true;
        Host.Ended();
    }

    /// <summary>Server: lets in a player whose ticket the service accepts, and turns away any other.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Present(string ticket)
    {
        long id = Multiplayer.GetRemoteSenderId();
        if (!Server || Host == null || !_waiting.Remove(id))
            return;
        if (ticket.Length > 100 || _slots.Count >= 2 || !Host.Accept(ticket))
        {
            _peer.DisconnectPeer((int)id);
            return;
        }
        _tickets[id] = ticket;
        Admit(id);
    }

    /// <summary>Sends this player's controls, or none while the game is paused or the chat box is open.</summary>
    private void SendControls()
    {
        Vector2 stick = Vector2.Zero;
        int held = 0;
        if (!GetTree().Paused && !Chatting)
        {
            stick = Input.GetVector("world_left", "world_right", "world_up", "world_down");
            for (int i = 0; i < NetInput.Names.Length; i++)
                if (Input.IsActionPressed(NetInput.Names[i]) || Input.IsActionJustPressed(NetInput.Names[i]))
                    held |= 1 << i;
        }
        RpcId(1, MethodName.ReceiveControls, stick, held);
    }

    /// <summary>Server: keeps a player's latest controls.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    private void ReceiveControls(Vector2 stick, int held)
    {
        if (!Server || !stick.IsFinite() || !_slots.TryGetValue(Multiplayer.GetRemoteSenderId(), out int slot))
            return;
        NetInput input = _inputs[slot - 1];
        input.Stick = stick.LimitLength(1);
        input.Bits = held;
    }

    /// <summary>Server: takes a new game at once, unless it must show a ticket first.</summary>
    private void OnJoined(long id)
    {
        if (Host == null)
            Admit(id);
        else
            _waiting[id] = 0;
    }

    /// <summary>Server: gives a new game the first free player.</summary>
    private void Admit(long id)
    {
        int slot = _slots.ContainsValue(1) ? 2 : 1;
        _slots[id] = slot;
        PartnerPresent = _slots.ContainsValue(2);
        _mission.ResendScenery();
        RpcId(id, MethodName.Welcome, slot);
        GD.Print($"Online: player {slot} joined.");
    }

    /// <summary>Server: stops the leaver's hero and frees the player.</summary>
    private void OnLeft(long id)
    {
        _waiting.Remove(id);
        _chatters.Remove(id);
        if (!_slots.Remove(id, out int slot))
            return;
        if (_tickets.Remove(id, out string ticket))
            Host?.Remove(ticket);
        _inputs[slot - 1].Clear();
        SettleVoice();
        GD.Print($"Online: player {slot} left.");
        // Player 1 drives the mission, so player 2 takes over, from where their hero stands.
        if (slot == 1 && _slots.Count > 0)
        {
            long other = _slots.Keys.First();
            _slots[other] = 1;
            _inputs[1].Clear();
            if (_mission.Partner is { } partner)
                _mission.Hero.Position = partner.Position;
            RpcId(other, MethodName.Welcome, 1);
        }
        PartnerPresent = _slots.ContainsValue(2);
        // With everyone gone, a hosted game is over; otherwise the next game finds a fresh mission.
        if (_slots.Count == 0 && Host != null)
            End();
        else if (_slots.Count == 0 && GetTree().CurrentScene == _mission)
            GetTree().CallDeferred(SceneTree.MethodName.ReloadCurrentScene);
    }

    /// <summary>Game: learns which player it is.</summary>
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Welcome(int slot)
    {
        Slot = slot;
        _status.Text = $"Online: you are player {slot}" + (Code == null ? "" : $". Join code {Code}");
        GD.Print($"Online: joined as player {slot}.");
        DeclareChat();
    }

    /// <summary>Game: the server is gone or never answered.</summary>
    private void OnLost()
    {
        Slot = 0;
        _status.Text = "No connection to the server. Trying again...";
        GD.Print("Online: no connection to the server.");
        GetTree().CreateTimer(RetrySeconds).Timeout += Retry;
    }

    /// <summary>Game: starts the mission afresh, which connects again; the server then sends everything.</summary>
    private void Retry()
    {
        if (IsInstanceValid(this) && IsInsideTree() && GetTree().CurrentScene == _mission)
            GetTree().ReloadCurrentScene();
    }

    /// <summary>Server: sends both heroes to everyone joined.</summary>
    private void SendState()
    {
        StreetHero partner = _mission.Partner;
        if (partner != null)
            partner.Remote = _inputs[1];
        if (_slots.Count == 0)
            return;
        StreetHero one = _mission.Hero, two = partner ?? _mission.Hero;
        foreach (long id in _slots.Keys.ToArray())
            RpcId(id, MethodName.ReceiveState, one.Position, one.Turn, one.Animation, one.Profile.DisplayName,
                partner != null, two.Position, two.Turn, two.Animation, two.Profile.DisplayName);
        Godot.Collections.Array state = _mission.NetState(), changes = _mission.SceneryChanges();
        if (changes.Count > 0)
            foreach (long id in _slots.Keys.ToArray())
                RpcId(id, MethodName.ReceiveScenery, changes, _mission.BuiltCount);
        foreach (long id in _slots.Keys.ToArray())
            RpcId(id, MethodName.ReceiveMission, state);
    }

    /// <summary>Game: shows the rest of the server's mission.</summary>
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = 1)]
    private void ReceiveMission(Godot.Collections.Array state) => _mission.ShowNetState(state);

    /// <summary>Game: shows the heroes where the server has them.</summary>
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    private void ReceiveState(Vector3 position, Vector3 turn, string animation, string operative,
        bool hasPartner, Vector3 partnerPosition, Vector3 partnerTurn, string partnerAnimation, string partnerOperative)
    {
        _mission.Hero.Show(position, turn, animation, operative);
        PartnerPresent = hasPartner;
        if (hasPartner)
            _mission.Partner?.Show(partnerPosition, partnerTurn, partnerAnimation, partnerOperative);
    }
}

/// <summary>A player's controls as the server last heard them.</summary>
public sealed class NetInput
{
    /// <summary>The controls a game sends, one bit each, in this order.</summary>
    public static readonly string[] Names =
        { "world_dodge", "street_dodge", "world_attack", "street_attack", "world_defend", "street_special", "world_swap", "world_run" };

    /// <summary>Movement, no longer than 1.</summary>
    public Vector2 Stick;

    /// <summary>One bit for each held action.</summary>
    public int Bits;

    /// <summary>True while the player holds an action.</summary>
    public bool Held(string action)
    {
        int index = System.Array.IndexOf(Names, action);
        return index >= 0 && (Bits & 1 << index) != 0;
    }

    /// <summary>Lets go of everything.</summary>
    public void Clear() => (Stick, Bits) = (Vector2.Zero, 0);
}
