using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// Opens and closes the voice room. The server opens one only while both players have chat and voice on, are
/// old enough and neither has blocked the other; player 1 makes it and the server passes its id to player 2.
/// </summary>
public partial class NetPlay
{
    private bool _voiceOpen;

    /// <summary>Game: the voice side of chat.</summary>
    public VoiceChat Voice { get; private set; }

    /// <summary>Game: a stand-in voice room for tests; otherwise Epic's.</summary>
    public IVoiceRoom VoiceRoom;

    /// <summary>Game: builds the voice side.</summary>
    private void OpenVoice()
    {
        var achievements = GetNodeOrNull<GameAchievements>("/root/GameAchievements");
        Voice = new VoiceChat { Name = "Voice", Room = VoiceRoom ?? new EosVoiceRoom(achievements?.Epic), Say = text => Panel.Add("", text) };
        AddChild(Voice);
    }

    /// <summary>Game: true when this player wants voice and it can be checked here.</summary>
    private bool WantsVoice => Chat.On && Chat.MayChat && Chat.Voice && (VoiceRoom != null || VoiceCheck.Available());

    /// <summary>Server: opens or closes the room to match what both players now allow.</summary>
    private void SettleVoice()
    {
        bool open = _slots.Count == 2 && _slots.Keys.All(id => _chatters.TryGetValue(id, out Chatter chatter)
            && chatter is { On: true, OldEnough: true, Voice: true, Blocking: false });
        if (open == _voiceOpen)
            return;
        _voiceOpen = open;
        if (open)
            RpcId(_slots.First(slot => slot.Value == 1).Key, MethodName.VoiceStart, "");
        else
            foreach (long id in _slots.Keys)
                RpcId(id, MethodName.VoiceStop);
    }

    /// <summary>Game: makes the room (empty id) or joins it.</summary>
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private async void VoiceStart(string id)
    {
        if (!WantsVoice)
            return;
        string made = await Voice.Enter(id.Length == 0 ? null : id);
        if (made != null && IsInstanceValid(this) && IsInsideTree() && Slot > 0)
            RpcId(1, MethodName.VoiceMade, made);
    }

    /// <summary>Game: the server closed the room.</summary>
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void VoiceStop() => Voice.Leave();

    /// <summary>Server: passes player 1's room to player 2.</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void VoiceMade(string id)
    {
        long sender = Multiplayer.GetRemoteSenderId();
        if (!Server || !_voiceOpen || id.Length is 0 or > 100 || !_slots.TryGetValue(sender, out int slot) || slot != 1)
            return;
        RpcId(_slots.First(other => other.Value == 2).Key, MethodName.VoiceStart, id);
    }
}
