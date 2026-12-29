using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Online co-op, first stage: a dedicated server moves both heroes and each game sends it only its controls.
/// It is movement only (no enemies or mission progress), listens on this computer alone, has no sign-in or
/// encryption, and starts from the command line in debug builds.
/// </summary>
public partial class NetPlay : Node
{
    /// <summary>The same name on both ends, so their messages find each other.</summary>
    public NetPlay() => Name = "Net";

    /// <summary>The port the server listens on unless told otherwise.</summary>
    public const int DefaultPort = 24570;

    /// <summary>True on the dedicated server.</summary>
    public bool Server;

    /// <summary>The server a game joins.</summary>
    public string Address = "127.0.0.1";

    /// <summary>The server's port.</summary>
    public int Port = DefaultPort;

    /// <summary>Which player this game is, 1 or 2; 0 until the server says, and on the server.</summary>
    public int Slot { get; private set; }

    /// <summary>True while the mission needs player 2's hero.</summary>
    public bool PartnerPresent { get; private set; }

    private readonly Dictionary<long, int> _slots = new();
    private readonly NetInput[] _inputs = { new(), new() };
    private Mission3D _mission;
    private ENetMultiplayerPeer _peer;
    private Label _status;

    /// <summary>"-- --server" makes this run the server, "-- --join=ADDRESS" joins one; otherwise null.</summary>
    public static NetPlay FromCommandLine()
    {
        if (!OS.IsDebugBuild())
            return null;
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg == "--server")
                return new NetPlay { Server = true };
            if (arg.StartsWith("--join="))
                return new NetPlay { Address = arg["--join=".Length..] };
        }
        return null;
    }

    /// <summary>Opens the connection.</summary>
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _mission = GetParent<Mission3D>();
        _peer = new ENetMultiplayerPeer();
        Error error;
        if (Server)
        {
            _peer.SetBindIP("127.0.0.1");
            error = _peer.CreateServer(Port, 2);
            _mission.Hero.Remote = _inputs[0];
            Multiplayer.PeerConnected += OnJoined;
            Multiplayer.PeerDisconnected += OnLeft;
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
            _status.Text = "Connecting to the server...";
            _mission.Hero.Puppet = true;
            error = _peer.CreateClient(Address, Port);
            Multiplayer.ConnectionFailed += OnLost;
            Multiplayer.ServerDisconnected += OnLost;
        }
        if (error != Error.Ok)
        {
            GD.PushError($"Online: could not {(Server ? "host" : "join")} on port {Port}: {error}");
            return;
        }
        Multiplayer.MultiplayerPeer = _peer;
        if (Server)
            GD.Print($"Online: server listening on 127.0.0.1:{Port}.");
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
            Multiplayer.ConnectionFailed -= OnLost;
            Multiplayer.ServerDisconnected -= OnLost;
        }
        _peer.Close();
        Multiplayer.MultiplayerPeer = null;
    }

    /// <summary>A game sends its controls; the server sends where both heroes are.</summary>
    public override void _PhysicsProcess(double delta)
    {
        if (Server)
            SendState();
        else if (Slot > 0)
            SendControls();
    }

    /// <summary>Sends this player's controls, or none while the game is paused.</summary>
    private void SendControls()
    {
        Vector2 stick = Vector2.Zero;
        int held = 0;
        if (!GetTree().Paused)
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

    /// <summary>Server: gives a new game the first free player.</summary>
    private void OnJoined(long id)
    {
        int slot = _slots.ContainsValue(1) ? 2 : 1;
        _slots[id] = slot;
        PartnerPresent = _slots.ContainsValue(2);
        RpcId(id, MethodName.Welcome, slot);
        GD.Print($"Online: player {slot} joined.");
    }

    /// <summary>Server: stops the leaver's hero and frees the player.</summary>
    private void OnLeft(long id)
    {
        if (!_slots.Remove(id, out int slot))
            return;
        _inputs[slot - 1].Clear();
        PartnerPresent = _slots.ContainsValue(2);
        GD.Print($"Online: player {slot} left.");
    }

    /// <summary>Game: learns which player it is.</summary>
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Welcome(int slot)
    {
        Slot = slot;
        _status.Text = $"Online: you are player {slot}";
        GD.Print($"Online: joined as player {slot}.");
    }

    /// <summary>Game: the server is gone or never answered.</summary>
    private void OnLost()
    {
        Slot = 0;
        _status.Text = "No connection to the server";
        GD.Print("Online: no connection to the server.");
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
    }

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
