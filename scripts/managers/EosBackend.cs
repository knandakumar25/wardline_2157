using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Epic.OnlineServices;
using Epic.OnlineServices.Achievements;
using Epic.OnlineServices.Connect;
using Epic.OnlineServices.PlayerDataStorage;
using Epic.OnlineServices.Stats;
using Godot;

namespace Wardline;

/// <summary>What the achievements autoload needs from Epic: connect, unlock and add to a stat.</summary>
public interface IAchievementBackend
{
    /// <summary>Signs in silently; true when connected.</summary>
    Task<bool> ConnectAsync();

    /// <summary>Unlocks one achievement; true when accepted.</summary>
    Task<bool> UnlockAsync(string achievementId);

    /// <summary>Adds to a stat; true when accepted.</summary>
    Task<bool> IngestAsync(string statName, int amount);
}

/// <summary>The signed-in player's cloud save file.</summary>
public interface ICloudRemote
{
    /// <summary>The logged-in EOS player, or "".</summary>
    string PlayerId { get; }

    /// <summary>The cloud save. A player with none gets Ok and ""; an unreachable one is not Ok.</summary>
    Task<(bool Ok, string Text)> LoadCloudAsync();

    /// <summary>Writes the cloud save; true when EOS accepted it.</summary>
    Task<bool> SaveCloudAsync(string text);
}

/// <summary>Google, Amazon and email accounts on EOS Connect.</summary>
public interface IAccountBackend : IAchievementBackend, ICloudRemote
{
    /// <summary>The accounts linked to this player; empty for a guest or when offline.</summary>
    Task<List<string>> LinkedProvidersAsync();

    /// <summary>Ties the account behind a token to this player, or moves this device to its player.</summary>
    Task<EosBackend.SignIn> SignInAsync(string provider, string token);

    /// <summary>Starts a new guest on this device; true when it worked.</summary>
    Task<bool> SignOutAsync();

    /// <summary>Deletes the cloud save; true when it is gone, including when there was none.</summary>
    Task<bool> DeleteCloudAsync();
}

/// <summary>
/// The only code that talks to Epic Online Services, through Epic's C# SDK. It signs in silently with
/// a Device ID, unlocks achievements, ingests stat increases, links a Google, Amazon or email account,
/// and reads and writes the signed-in player's save in Player Data Storage. The ids and client secret
/// come from the git-ignored eos_config.cfg, never from Project Settings. Without the file, the library
/// or a network, every call returns false and the game carries on.
/// <para>
/// The game always starts with the device login. Signing in ties an account to that player: an account
/// EOS has never seen is linked to the current player; an account with its own player takes over this
/// device; an account of someone else is refused while another account is signed in here.
/// </para>
/// </summary>
public sealed class EosBackend : IAccountBackend
{
    /// <summary>What <see cref="SignInAsync"/> returns.</summary>
    public enum SignIn { Linked, Switched, OtherPlayer, Failed }

    /// <summary>Looked up in this order: a player or developer override, then the file packed with the game.</summary>
    public static readonly string[] ConfigPaths = { "user://eos_config.cfg", "res://eos_config.cfg" };

    private static readonly string[] RequiredKeys = { "product_id", "sandbox_id", "deployment_id", "client_id", "client_secret" };

    /// <summary>Shown by EOS for this player; the game has no player names.</summary>
    private const string DisplayName = "Player";

    /// <summary>The one file in Player Data Storage.</summary>
    private const string CloudFile = "saves.json";

    private const int ChunkBytes = 4096;

    private readonly EosPlatform _platform = new();
    private ProductUserId _user;
    private ulong _expiryNotice;

    /// <inheritdoc/>
    public string PlayerId => _user?.ToString() ?? "";

    /// <summary>The signed-in player, or null before <see cref="ConnectAsync"/> succeeds. Used by online voice.</summary>
    public ProductUserId User => _user;

    /// <summary>Lobbies, which carry the online voice room.</summary>
    public Epic.OnlineServices.Lobby.LobbyInterface Lobbies => _platform.Handle.GetLobbyInterface();

    /// <summary>The voice room's sound.</summary>
    public Epic.OnlineServices.RTCAudio.RTCAudioInterface Audio => _platform.Handle.GetRTCInterface().GetAudioInterface();

    private ConnectInterface Connect => _platform.Handle.GetConnectInterface();
    private PlayerDataStorageInterface Storage => _platform.Handle.GetPlayerDataStorageInterface();

    /// <summary>The first complete [eos] section among <paramref name="paths"/>, or null.</summary>
    public static Dictionary<string, string> ReadConfig(IEnumerable<string> paths = null)
    {
        foreach (string path in paths ?? ConfigPaths)
        {
            var file = new ConfigFile();
            if (file.Load(path) != Error.Ok)
                continue;
            var values = RequiredKeys.ToDictionary(key => key, key => file.GetValue("eos", key, "").AsString().Trim());
            if (values.Values.All(value => value.Length > 0))
                return values;
            GD.Print($"EOS: {path} is missing a value.");
        }
        return null;
    }

    /// <summary>The cloud save key from the first config that has one; "" turns cloud saves off.</summary>
    public static string ReadEncryptionKey(IEnumerable<string> paths = null)
    {
        foreach (string path in paths ?? ConfigPaths)
        {
            var file = new ConfigFile();
            if (file.Load(path) != Error.Ok)
                continue;
            string key = file.GetValue("eos", "encryption_key", "").AsString().Trim();
            if (key.Length > 0)
                return key;
        }
        return "";
    }

    /// <summary>Runs pending SDK callbacks; the owner calls this every frame.</summary>
    public void Tick() => _platform.Tick();

    /// <summary>Releases the SDK when the game closes.</summary>
    public void Shutdown()
    {
        _user = null;
        _platform.Release();
    }

    /// <inheritdoc/>
    public async Task<bool> ConnectAsync()
    {
        Dictionary<string, string> config = ReadConfig();
        if (config == null)
        {
            GD.Print("EOS: no complete eos_config.cfg, playing offline.");
            return false;
        }
        if (!_platform.Create(config, ReadEncryptionKey()))
            return false;
        if (_expiryNotice == 0)
        {
            var options = new AddNotifyAuthExpirationOptions();
            // A login lasts about an hour; the stored device id renews it.
            _expiryNotice = Connect.AddNotifyAuthExpiration(ref options, null, (ref AuthExpirationCallbackInfo info) => _ = LoginDeviceAsync());
        }
        return await LoginDeviceAsync();
    }

    /// <summary>Creates this device's id if needed and signs in with it, creating the player on first use.</summary>
    private async Task<bool> LoginDeviceAsync()
    {
        Result made = await EosPlatform.Await<Result>(done =>
        {
            var options = new CreateDeviceIdOptions { DeviceModel = $"{OS.GetName()} {OS.GetModelName()}".Left(64) };
            Connect.CreateDeviceId(ref options, null, (ref CreateDeviceIdCallbackInfo info) => done(info.ResultCode));
        });
        if (made is not (Result.Success or Result.DuplicateNotAllowed))
            return Refuse("creating the device id", made);
        LoginCallbackInfo login = await LoginAsync(ExternalCredentialType.DeviceidAccessToken, null, DisplayName);
        if (login.ResultCode == Result.InvalidUser && login.ContinuanceToken != null)
        {
            CreateUserCallbackInfo created = await EosPlatform.Await<CreateUserCallbackInfo>(done =>
            {
                var options = new CreateUserOptions { ContinuanceToken = login.ContinuanceToken };
                Connect.CreateUser(ref options, null, (ref CreateUserCallbackInfo info) => done(info));
            });
            if (created.ResultCode != Result.Success)
                return Refuse("creating the player", created.ResultCode);
            _user = created.LocalUserId;
            return true;
        }
        if (login.ResultCode != Result.Success)
            return Refuse("signing in", login.ResultCode);
        _user = login.LocalUserId;
        return true;
    }

    /// <summary>One Connect login; a null token and name are left unset.</summary>
    private Task<LoginCallbackInfo> LoginAsync(ExternalCredentialType type, string token, string name) =>
        EosPlatform.Await<LoginCallbackInfo>(done =>
        {
            var credentials = new Credentials { Type = type };
            if (token != null)
                credentials.Token = token;
            var options = new LoginOptions { Credentials = credentials };
            if (name != null)
                options.UserLoginInfo = new UserLoginInfo { DisplayName = name };
            Connect.Login(ref options, null, (ref LoginCallbackInfo info) => done(info));
        });

    /// <summary>Logs a failed step by its result code and returns false.</summary>
    private static bool Refuse(string step, Result result)
    {
        GD.PushWarning($"EOS: {step} failed ({result}).");
        return false;
    }

    /// <inheritdoc/>
    public async Task<bool> UnlockAsync(string achievementId)
    {
        if (_user == null)
            return false;
        Result result = await EosPlatform.Await<Result>(done =>
        {
            var options = new UnlockAchievementsOptions { UserId = _user, AchievementIds = new Utf8String[] { achievementId } };
            _platform.Handle.GetAchievementsInterface().UnlockAchievements(ref options, null,
                (ref OnUnlockAchievementsCompleteCallbackInfo info) => done(info.ResultCode));
        });
        return result == Result.Success || Refuse($"unlocking {achievementId}", result);
    }

    /// <inheritdoc/>
    public async Task<bool> IngestAsync(string statName, int amount)
    {
        if (_user == null)
            return false;
        Result result = await EosPlatform.Await<Result>(done =>
        {
            var options = new IngestStatOptions
            {
                LocalUserId = _user, TargetUserId = _user,
                Stats = new[] { new IngestData { StatName = statName, IngestAmount = amount } },
            };
            _platform.Handle.GetStatsInterface().IngestStat(ref options, null,
                (ref IngestStatCompleteCallbackInfo info) => done(info.ResultCode));
        });
        return result == Result.Success || Refuse($"sending the stat {statName}", result);
    }

    /// <inheritdoc/>
    public async Task<List<string>> LinkedProvidersAsync()
    {
        var names = new List<string>();
        if (_user == null)
            return names;
        Result queried = await EosPlatform.Await<Result>(done =>
        {
            var options = new QueryProductUserIdMappingsOptions { LocalUserId = _user, ProductUserIds = new[] { _user } };
            Connect.QueryProductUserIdMappings(ref options, null,
                (ref QueryProductUserIdMappingsCallbackInfo info) => done(info.ResultCode));
        });
        if (queried != Result.Success)
            return names;
        var count = new GetProductUserExternalAccountCountOptions { TargetUserId = _user };
        uint total = Connect.GetProductUserExternalAccountCount(ref count);
        for (uint i = 0; i < total; i++)
        {
            var copy = new CopyProductUserExternalAccountByIndexOptions { TargetUserId = _user, ExternalAccountInfoIndex = i };
            if (Connect.CopyProductUserExternalAccountByIndex(ref copy, out ExternalAccountInfo? account) != Result.Success || account == null)
                continue;
            string name = account.Value.AccountIdType switch
            {
                ExternalAccountType.Google => "google",
                ExternalAccountType.Amazon => "amazon",
                ExternalAccountType.Openid => "email",
                _ => null,
            };
            if (name != null)
                names.Add(name);
        }
        return names;
    }

    /// <inheritdoc/>
    public async Task<SignIn> SignInAsync(string provider, string token)
    {
        if (_user == null)
            return SignIn.Failed;
        ProductUserId current = _user;
        List<string> linked = await LinkedProvidersAsync();
        ExternalCredentialType type = provider switch
        {
            "google" => ExternalCredentialType.GoogleIdToken,
            "amazon" => ExternalCredentialType.AmazonAccessToken,
            // Email accounts are Epic's OpenID provider, which checks the ID token against our published key.
            "email" => ExternalCredentialType.OpenidAccessToken,
            _ => throw new ArgumentException($"Unknown provider {provider}.", nameof(provider)),
        };
        // OpenID takes the name from the token, and sending one is rejected as InvalidParameters.
        LoginCallbackInfo result = await LoginAsync(type, token, provider == "email" ? null : DisplayName);
        if (result.ResultCode == Result.InvalidUser && result.ContinuanceToken != null)
        {
            Result link = await EosPlatform.Await<Result>(done =>
            {
                var options = new LinkAccountOptions { LocalUserId = current, ContinuanceToken = result.ContinuanceToken };
                Connect.LinkAccount(ref options, null, (ref LinkAccountCallbackInfo info) => done(info.ResultCode));
            });
            if (link == Result.Success)
                return SignIn.Linked;
            Refuse("linking the account", link);
            return SignIn.Failed;
        }
        if (result.ResultCode != Result.Success)
        {
            Refuse("sign-in", result.ResultCode);
            return SignIn.Failed;
        }
        ProductUserId found = result.LocalUserId;
        if (found.ToString() == current.ToString())
            return SignIn.Linked;
        if (linked.Count > 0)
        {
            // Giving up this player would orphan the account already linked to it.
            await LogoutAsync(found);
            return SignIn.OtherPlayer;
        }
        Result moved = await EosPlatform.Await<Result>(done =>
        {
            var options = new TransferDeviceIdAccountOptions
            {
                PrimaryLocalUserId = found, LocalDeviceUserId = current, ProductUserIdToPreserve = found,
            };
            Connect.TransferDeviceIdAccount(ref options, null, (ref TransferDeviceIdAccountCallbackInfo info) => done(info.ResultCode));
        });
        if (moved != Result.Success)
            Refuse("moving this device to the account", moved);
        // Log in afresh by device id so the game and the SDK agree on who is playing.
        await LogoutAsync(found);
        await LogoutAsync(current);
        _user = null;
        if (!await LoginDeviceAsync() || moved != Result.Success)
            return SignIn.Failed;
        return SignIn.Switched;
    }

    /// <summary>Logs one player out; a player already gone is not an error.</summary>
    private Task<Result> LogoutAsync(ProductUserId user) => EosPlatform.Await<Result>(done =>
    {
        var options = new LogoutOptions { LocalUserId = user };
        Connect.Logout(ref options, null, (ref LogoutCallbackInfo info) => done(info.ResultCode));
    });

    /// <inheritdoc/>
    public async Task<bool> SignOutAsync()
    {
        if (_user == null)
            return false;
        Result deleted = await EosPlatform.Await<Result>(done =>
        {
            var options = new DeleteDeviceIdOptions();
            Connect.DeleteDeviceId(ref options, null, (ref DeleteDeviceIdCallbackInfo info) => done(info.ResultCode));
        });
        if (deleted is not (Result.Success or Result.NotFound))
            return Refuse("forgetting this device", deleted);
        await LogoutAsync(_user);
        _user = null;
        return await LoginDeviceAsync();
    }

    /// <summary>The names of the player's cloud files; null when EOS cannot be reached.</summary>
    private async Task<List<string>> ListFilesAsync()
    {
        Result queried = await EosPlatform.Await<Result>(done =>
        {
            var options = new QueryFileListOptions { LocalUserId = _user };
            Storage.QueryFileList(ref options, null, (ref QueryFileListCallbackInfo info) => done(info.ResultCode));
        });
        if (queried != Result.Success)
            return null;
        var count = new GetFileMetadataCountOptions { LocalUserId = _user };
        Storage.GetFileMetadataCount(ref count, out int total);
        var names = new List<string>();
        for (uint i = 0; i < total; i++)
        {
            var copy = new CopyFileMetadataAtIndexOptions { LocalUserId = _user, Index = i };
            if (Storage.CopyFileMetadataAtIndex(ref copy, out FileMetadata? file) == Result.Success && file != null)
                names.Add(file.Value.Filename.ToString());
        }
        return names;
    }

    /// <inheritdoc/>
    public async Task<(bool Ok, string Text)> LoadCloudAsync()
    {
        if (_user == null)
            return (false, "");
        // Listing first tells "there is none" from "could not reach it".
        List<string> files = await ListFilesAsync();
        if (files == null)
            return (false, "");
        if (!files.Contains(CloudFile))
            return (true, "");
        var bytes = new MemoryStream();
        Result read = await EosPlatform.Await<Result>(done =>
        {
            var options = new ReadFileOptions
            {
                LocalUserId = _user, Filename = CloudFile, ReadChunkLengthBytes = ChunkBytes,
                ReadFileDataCallback = (ref ReadFileDataCallbackInfo info) =>
                {
                    bytes.Write(info.DataChunk.Array, info.DataChunk.Offset, info.DataChunk.Count);
                    return ReadResult.ContinueReading;
                },
            };
            Storage.ReadFile(ref options, null, (ref ReadFileCallbackInfo info) => done(info.ResultCode));
        });
        return read == Result.Success && bytes.Length > 0 ? (true, Encoding.UTF8.GetString(bytes.ToArray())) : (false, "");
    }

    /// <inheritdoc/>
    public async Task<bool> SaveCloudAsync(string text)
    {
        if (_user == null)
            return false;
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        int sent = 0;
        Result written = await EosPlatform.Await<Result>(done =>
        {
            var options = new WriteFileOptions
            {
                LocalUserId = _user, Filename = CloudFile, ChunkLengthBytes = ChunkBytes,
                WriteFileDataCallback = (ref WriteFileDataCallbackInfo info, out ArraySegment<byte> buffer) =>
                {
                    int size = Math.Min((int)info.DataBufferLengthBytes, bytes.Length - sent);
                    buffer = new ArraySegment<byte>(bytes, sent, size);
                    sent += size;
                    return sent >= bytes.Length ? WriteResult.CompleteRequest : WriteResult.ContinueWriting;
                },
            };
            Storage.WriteFile(ref options, null, (ref WriteFileCallbackInfo info) => done(info.ResultCode));
        });
        return written == Result.Success || Refuse("writing the cloud save", written);
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteCloudAsync()
    {
        if (_user == null)
            return false;
        Result deleted = await EosPlatform.Await<Result>(done =>
        {
            var options = new DeleteFileOptions { LocalUserId = _user, Filename = CloudFile };
            Storage.DeleteFile(ref options, null, (ref DeleteFileCallbackInfo info) => done(info.ResultCode));
        });
        return deleted is Result.Success or Result.NotFound || Refuse("deleting the cloud save", deleted);
    }
}
