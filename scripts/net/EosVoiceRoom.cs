using System.Threading.Tasks;
using Epic.OnlineServices;
using Epic.OnlineServices.Lobby;
using Epic.OnlineServices.RTCAudio;

namespace Wardline;

/// <summary>A two-player voice room that is sent finished, checked audio and never the open microphone.</summary>
public interface IVoiceRoom
{
    /// <summary>Makes a room; its id, or null when it cannot.</summary>
    Task<string> HostAsync();

    /// <summary>Joins the partner's room; true when in.</summary>
    Task<bool> JoinAsync(string id);

    /// <summary>Sends 10 ms of 48 kHz mono sound; false when the room is not ready for it.</summary>
    bool Send(short[] frame);

    /// <summary>Stops or resumes playing the partner here.</summary>
    void SetPartnerMuted(bool muted);

    /// <summary>Leaves the room, if in one.</summary>
    void Leave();
}

/// <summary>
/// The voice room on Epic Online Services: an invite-only lobby of two with voice, joined by an id our own
/// game server passes on, so the game never searches for lobbies. Needs the client policy actions Lobbies
/// "connect" and Voice "createLobbyConference". Manual audio input keeps Epic from reading the microphone.
/// </summary>
public sealed class EosVoiceRoom : IVoiceRoom
{
    private readonly EosBackend _epic;
    private string _lobby;
    private Utf8String _room;
    private bool _muted;

    /// <summary>A room for the player the backend signs in.</summary>
    public EosVoiceRoom(EosBackend epic) => _epic = epic;

    /// <summary>Why the last call failed, for the log and tests.</summary>
    public string Failure { get; private set; }

    /// <summary>Signs in if needed.</summary>
    private async Task<bool> Ready() => _epic != null && (_epic.User != null || await _epic.ConnectAsync());

    /// <summary>Voice with the game, not Epic, supplying the sound.</summary>
    private static LocalRTCOptions Manual => new() { UseManualAudioInput = true };

    /// <inheritdoc/>
    public async Task<string> HostAsync()
    {
        if (!await Ready())
            return null;
        CreateLobbyCallbackInfo made = await EosPlatform.Await<CreateLobbyCallbackInfo>(done =>
        {
            var options = new CreateLobbyOptions
            {
                LocalUserId = _epic.User, MaxLobbyMembers = 2, PermissionLevel = LobbyPermissionLevel.Inviteonly,
                BucketId = "coop", EnableRTCRoom = true, EnableJoinById = true, DisableHostMigration = true,
                LocalRTCOptions = Manual,
            };
            _epic.Lobbies.CreateLobby(ref options, null, (ref CreateLobbyCallbackInfo info) => done(info));
        });
        if (made.ResultCode != Result.Success)
            return Fail("creating the voice room", made.ResultCode);
        Enter(made.LobbyId);
        return _lobby;
    }

    /// <inheritdoc/>
    public async Task<bool> JoinAsync(string id)
    {
        if (!await Ready())
            return false;
        JoinLobbyByIdCallbackInfo joined = await EosPlatform.Await<JoinLobbyByIdCallbackInfo>(done =>
        {
            var options = new JoinLobbyByIdOptions { LocalUserId = _epic.User, LobbyId = id, LocalRTCOptions = Manual };
            _epic.Lobbies.JoinLobbyById(ref options, null, (ref JoinLobbyByIdCallbackInfo info) => done(info));
        });
        if (joined.ResultCode != Result.Success)
        {
            Fail("joining the voice room", joined.ResultCode);
            return false;
        }
        Enter(id);
        return true;
    }

    /// <summary>Remembers the lobby and its voice room's name.</summary>
    private void Enter(string id)
    {
        _lobby = id;
        var options = new GetRTCRoomNameOptions { LobbyId = id, LocalUserId = _epic.User };
        Result found = _epic.Lobbies.GetRTCRoomName(ref options, out _room);
        if (found != Result.Success)
            Fail("finding the voice room", found);
    }

    /// <inheritdoc/>
    public bool Send(short[] frame)
    {
        if (_room == null)
            return false;
        var options = new SendAudioOptions
        {
            LocalUserId = _epic.User, RoomName = _room,
            Buffer = new AudioBuffer { Frames = frame, SampleRate = 48000, Channels = 1 },
        };
        Result sent = _epic.Audio.SendAudio(ref options);
        if (sent != Result.Success)
            Failure = $"sending audio: {sent}";
        else if (_muted)
            SetPartnerMuted(true);
        return sent == Result.Success;
    }

    /// <inheritdoc/>
    public void SetPartnerMuted(bool muted)
    {
        _muted = muted;
        if (_room == null)
            return;
        var options = new UpdateReceivingOptions { LocalUserId = _epic.User, RoomName = _room, AudioEnabled = !muted };
        _epic.Audio.UpdateReceiving(ref options, null, (ref UpdateReceivingCallbackInfo info) => { });
    }

    /// <inheritdoc/>
    public void Leave()
    {
        if (_lobby == null || _epic.User == null)
            return;
        var options = new LeaveLobbyOptions { LocalUserId = _epic.User, LobbyId = _lobby };
        _epic.Lobbies.LeaveLobby(ref options, null, (ref LeaveLobbyCallbackInfo info) => { });
        (_lobby, _room) = (null, null);
    }

    /// <summary>Records and logs a failure; returns null.</summary>
    private string Fail(string doing, Result result)
    {
        Failure = $"{doing}: {result}";
        Godot.GD.Print($"Online: {Failure}.");
        return null;
    }
}
