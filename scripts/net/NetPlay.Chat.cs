using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Chat between the two players, through the server. The server decides what is delivered: nothing unless both
/// have chat on and are old enough, and typed text only if it also passes <see cref="ChatRules"/>.
/// Nothing said is stored or logged.
/// </summary>
public partial class NetPlay
{
    /// <summary>How many messages a player may send within <see cref="RateSeconds"/>.</summary>
    private const int RateCount = 5;

    private const double RateSeconds = 10;

    /// <summary>How many refused typed messages end a player's chat for the game.</summary>
    private const int Strikes = 3;

    /// <summary>Server: what is known about one player's chat.</summary>
    private sealed class Chatter
    {
        public bool On, OldEnough, Voice, Blocking;
        public int Refused;
        public readonly Queue<ulong> Sent = new();
    }

    /// <summary>Server: chat state by connection, dropped when it leaves.</summary>
    private readonly Dictionary<long, Chatter> _chatters = new();

    /// <summary>Server: how many players' choices have arrived; until then their chat is off.</summary>
    public int ChatChoices => _chatters.Count;

    /// <summary>Game: this computer's choices.</summary>
    public ChatSettings Chat;

    /// <summary>Game: the chat box, once built.</summary>
    public ChatPanel Panel { get; private set; }

    /// <summary>Game: true while the chat box has the controls, so the hero must not move.</summary>
    private bool Chatting => Panel?.Open == true;

    /// <summary>Game: builds the chat box.</summary>
    private void OpenChat()
    {
        Chat ??= ChatSettings.Load();
        Panel = new ChatPanel(this) { Name = "Chat" };
        AddChild(Panel);
    }

    /// <summary>Game: tells the server what this player accepts.</summary>
    public void DeclareChat()
    {
        if (Slot > 0)
            RpcId(1, MethodName.ReceiveChatChoice, Chat.On, Chat.MayChat, WantsVoice);
    }

    /// <summary>Game: sends a quick message by its place in <see cref="ChatRules.Presets"/>.</summary>
    public void SendPreset(int preset)
    {
        if (Slot > 0)
            RpcId(1, MethodName.ReceivePreset, preset);
    }

    /// <summary>Game: sends a typed message.</summary>
    public void SendTyped(string text)
    {
        if (Slot > 0)
            RpcId(1, MethodName.ReceiveTyped, text);
    }

    /// <summary>Game: stops all messages from the partner until this player leaves the game.</summary>
    public void BlockPartner()
    {
        if (Slot > 0)
            RpcId(1, MethodName.ReceiveBlock);
    }

    /// <summary>Server: the chat state of whoever sent this call, or null if they are not a player.</summary>
    private Chatter Sender(out long id)
    {
        id = Multiplayer.GetRemoteSenderId();
        if (!Server || !_slots.ContainsKey(id))
            return null;
        if (!_chatters.TryGetValue(id, out Chatter chatter))
            _chatters[id] = chatter = new Chatter();
        return chatter;
    }

    /// <summary>Server: keeps a player's choices. Until this arrives their chat is off.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveChatChoice(bool on, bool oldEnough, bool voice)
    {
        if (Sender(out _) is not { } chatter)
            return;
        (chatter.On, chatter.OldEnough, chatter.Voice) = (on, oldEnough, voice);
        SettleVoice();
    }

    /// <summary>Server: a partner is blocked for as long as the blocker stays, however often the other rejoins.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveBlock()
    {
        if (Sender(out long id) is not { } chatter)
            return;
        chatter.Blocking = true;
        SettleVoice();
        Notice(id, "Partner blocked. No messages will pass in this game.");
    }

    /// <summary>Server: passes on a quick message.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceivePreset(int preset)
    {
        if (Sender(out long id) is { } chatter && preset >= 0 && preset < ChatRules.Presets.Length && MaySend(id, chatter))
            Deliver(id, ChatRules.Presets[preset]);
    }

    /// <summary>Server: checks a typed message and passes it on, or tells only its sender why not.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveTyped(string text)
    {
        if (Sender(out long id) is not { } chatter || !MaySend(id, chatter))
            return;
        if (ChatRules.Refusal(text) is { } refusal)
        {
            if (++chatter.Refused >= Strikes)
                refusal += " Your chat is now off for this game.";
            Notice(id, refusal);
        }
        else
            Deliver(id, text.Trim());
    }

    /// <summary>Server: true when a player has chat on, is old enough, is not muted and is not sending too fast.</summary>
    private bool MaySend(long id, Chatter chatter)
    {
        if (!chatter.On)
            return false;
        if (!chatter.OldEnough)
        {
            Notice(id, "Chat is not available.");
            return false;
        }
        if (chatter.Refused >= Strikes)
        {
            Notice(id, "Your chat is off for this game.");
            return false;
        }
        ulong now = Time.GetTicksMsec();
        while (chatter.Sent.Count > 0 && now - chatter.Sent.Peek() > RateSeconds * 1000)
            chatter.Sent.Dequeue();
        if (chatter.Sent.Count >= RateCount)
        {
            Notice(id, "Slow down.");
            return false;
        }
        chatter.Sent.Enqueue(now);
        return true;
    }

    /// <summary>Server: sends a message to the partner, if they accept it, and echoes it to its sender.</summary>
    private void Deliver(long from, string text)
    {
        long to = _slots.Keys.FirstOrDefault(id => id != from);
        _chatters.TryGetValue(to, out Chatter partner);
        // A block is not announced to the person blocked.
        if (to != 0 && partner is { On: true, OldEnough: true, Blocking: false } && !_chatters[from].Blocking)
        {
            RpcId(to, MethodName.ReceiveChat, "Partner", text);
            RpcId(from, MethodName.ReceiveChat, "You", text);
        }
        else if (_chatters[from].Blocking)
            Notice(from, "You blocked your partner.");
        else
            Notice(from, "Your partner cannot get messages.");
    }

    /// <summary>Server: a line for one player about their own chat.</summary>
    private void Notice(long id, string text) => RpcId(id, MethodName.ReceiveChat, "", text);

    /// <summary>Game: shows a message, or a notice when nobody is named.</summary>
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveChat(string from, string text)
    {
        if (Chat.On)
            Panel.Add(from, text);
    }
}
