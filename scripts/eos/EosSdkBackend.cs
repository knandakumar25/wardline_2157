#if EOS_SDK
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using Epic.OnlineServices;
using Epic.OnlineServices.Achievements;
using Epic.OnlineServices.Connect;
using Epic.OnlineServices.Platform;
using Epic.OnlineServices.Stats;
using Godot;

namespace AxiomForce.Eos;

/// <summary>
/// The real Epic Online Services backend. Compiled only when Epic's C# SDK is in <c>scripts/eos/sdk</c>
/// (<c>AxiomForce.csproj</c> then defines <c>EOS_SDK</c>). Signs in silently with a Device ID (no Epic account, no
/// screen), then unlocks achievements and ingests stat increases. Cloud saves, leaderboards and presence are not used.
/// <para>
/// Credentials are read from <c>eos_config.json</c> (see <c>docs/EOS_PLAN.md</c>), looked up in the user-data folder
/// first, then beside the SDK. The file stays out of git. Without it, or without the native library, every call
/// reports failure and the game plays offline. UNVERIFIED against Epic's servers: it compiles and the guard paths
/// are exercised, but no real connection has been made.
/// </para>
/// </summary>
public sealed class EosSdkBackend : IEosBackend
{
    private const string ConfigName = "eos_config.json";
    private const string LedgerPath = "user://eos_stats_sent.json";
    private static bool _resolverSet;

    private PlatformInterface? _platform;
    private ProductUserId? _user;
    private StatLedger _ledger = new();

    /// <summary>Connects: loads the config, starts the SDK, creates or reuses a device id and logs in.</summary>
    public async Task<bool> ConnectAsync()
    {
        try
        {
            if (!TryLoadConfig(out var config)) return false;
            if (!StartPlatform(config)) return false;
            var connect = _platform!.GetConnectInterface();

            // Device ids are per install; "already exists" is the normal case after the first run.
            var createOptions = new CreateDeviceIdOptions { DeviceModel = "PC" };
            var created = new TaskCompletionSource<Result>(TaskCreationOptions.RunContinuationsAsynchronously);
            connect.CreateDeviceId(ref createOptions, null, (ref CreateDeviceIdCallbackInfo info) => created.TrySetResult(info.ResultCode));
            Result createResult = await created.Task;
            if (createResult != Result.Success && createResult != Result.DuplicateNotAllowed)
            {
                GD.Print($"EOS: device id failed ({createResult}).");
                return false;
            }

            var loginOptions = new Epic.OnlineServices.Connect.LoginOptions
            {
                Credentials = new Epic.OnlineServices.Connect.Credentials { Token = null, Type = ExternalCredentialType.DeviceidAccessToken },
                UserLoginInfo = new UserLoginInfo { DisplayName = "Player" },
            };
            var login = new TaskCompletionSource<LoginCallbackInfo>(TaskCreationOptions.RunContinuationsAsynchronously);
            connect.Login(ref loginOptions, null, (ref Epic.OnlineServices.Connect.LoginCallbackInfo info) => login.TrySetResult(info));
            LoginCallbackInfo result = await login.Task;

            // First login for this device id: EOS asks to create the user, then the user id is ours.
            if (result.ResultCode == Result.InvalidUser && result.ContinuanceToken != null)
            {
                var createUser = new CreateUserOptions { ContinuanceToken = result.ContinuanceToken };
                var made = new TaskCompletionSource<CreateUserCallbackInfo>(TaskCreationOptions.RunContinuationsAsynchronously);
                connect.CreateUser(ref createUser, null, (ref CreateUserCallbackInfo info) => made.TrySetResult(info));
                CreateUserCallbackInfo user = await made.Task;
                if (user.ResultCode != Result.Success) { GD.Print($"EOS: create user failed ({user.ResultCode})."); return false; }
                _user = user.LocalUserId;
            }
            else if (result.ResultCode == Result.Success)
            {
                _user = result.LocalUserId;
            }
            else
            {
                GD.Print($"EOS: login failed ({result.ResultCode}).");
                return false;
            }

            _ledger = StatLedger.FromJson(ReadUserFile(LedgerPath));
            return _user != null;
        }
        catch (Exception e)
        {
            // DllNotFoundException, BadImageFormatException and the like: the SDK is unusable here.
            GD.Print($"EOS: SDK unavailable ({e.GetType().Name}).");
            return false;
        }
    }

    /// <summary>Unlocks one achievement for the signed-in user.</summary>
    public async Task<bool> UnlockAchievementAsync(string achievementId)
    {
        if (_platform == null || _user == null) return false;
        var options = new UnlockAchievementsOptions { UserId = _user, AchievementIds = new Utf8String[] { achievementId } };
        var done = new TaskCompletionSource<Result>(TaskCreationOptions.RunContinuationsAsynchronously);
        _platform.GetAchievementsInterface().UnlockAchievements(ref options, null, (ref OnUnlockAchievementsCompleteCallbackInfo info) => done.TrySetResult(info.ResultCode));
        Result r = await done.Task;
        if (r != Result.Success) GD.Print($"EOS: unlock '{achievementId}' failed ({r}).");
        return r == Result.Success;
    }

    /// <summary>Sends the increase of a stat since the last accepted send (see <see cref="StatLedger"/>).</summary>
    public async Task<bool> IngestStatAsync(string statName, int amount)
    {
        if (_platform == null || _user == null) return false;
        int delta = _ledger.Delta(statName, amount);
        if (delta == 0) return true;
        var options = new IngestStatOptions
        {
            LocalUserId = _user,
            TargetUserId = _user,
            Stats = new[] { new IngestData { StatName = statName, IngestAmount = delta } },
        };
        var done = new TaskCompletionSource<Result>(TaskCreationOptions.RunContinuationsAsynchronously);
        _platform.GetStatsInterface().IngestStat(ref options, null, (ref IngestStatCompleteCallbackInfo info) => done.TrySetResult(info.ResultCode));
        Result r = await done.Task;
        if (r != Result.Success) { GD.Print($"EOS: stat '{statName}' failed ({r})."); return false; }
        _ledger.Confirm(statName, amount);
        WriteUserFile(LedgerPath, _ledger.ToJson());
        return true;
    }

    /// <summary>Delivers the SDK's pending callbacks; must run every frame.</summary>
    public void Tick() => _platform?.Tick();

    /// <summary>Releases the platform and shuts the SDK down.</summary>
    public void Shutdown()
    {
        try { _platform?.Release(); PlatformInterface.Shutdown(); }
        catch (Exception) { /* quitting anyway */ }
        _platform = null;
    }

    /// <summary>The ids and secret from <c>eos_config.json</c>.</summary>
    private sealed record Config(string ProductId, string SandboxId, string DeploymentId, string ClientId, string ClientSecret);

    /// <summary>Finds and reads the config file; logs one line and returns false when missing or incomplete.</summary>
    private static bool TryLoadConfig(out Config config)
    {
        config = new Config("", "", "", "", "");
        string text = ReadUserFile("user://" + ConfigName);
        if (text.Length == 0) text = ReadFile(ProjectSettings.GlobalizePath("res://scripts/eos/sdk/" + ConfigName));
        if (text.Length == 0) { GD.Print("EOS: no eos_config.json, playing offline."); return false; }
        try
        {
            using var doc = JsonDocument.Parse(text);
            string Get(string key) => doc.RootElement.TryGetProperty(key, out var v) ? v.GetString() ?? "" : "";
            config = new Config(Get("product_id"), Get("sandbox_id"), Get("deployment_id"), Get("client_id"), Get("client_secret"));
        }
        catch (JsonException) { GD.Print("EOS: eos_config.json is not valid JSON."); return false; }
        if (config.ProductId.Length == 0 || config.SandboxId.Length == 0 || config.DeploymentId.Length == 0 || config.ClientId.Length == 0 || config.ClientSecret.Length == 0)
        {
            GD.Print("EOS: eos_config.json is missing a value.");
            return false;
        }
        return true;
    }

    /// <summary>Points the SDK's native-library lookup at <c>scripts/eos/sdk/bin</c>, initialises it and creates the platform.</summary>
    private bool StartPlatform(Config config)
    {
        if (!_resolverSet)
        {
            string dir = ProjectSettings.GlobalizePath("res://scripts/eos/sdk/bin/");
            NativeLibrary.SetDllImportResolver(typeof(Bindings).Assembly, (name, _, _) =>
                name.StartsWith("EOSSDK", StringComparison.OrdinalIgnoreCase) && NativeLibrary.TryLoad(Path.Combine(dir, "EOSSDK-Win64-Shipping.dll"), out var handle) ? handle : IntPtr.Zero);
            _resolverSet = true;
        }
        var init = new InitializeOptions { ProductName = "Wardline 2157", ProductVersion = "1.0" };
        Result r = PlatformInterface.Initialize(ref init);
        if (r != Result.Success && r != Result.AlreadyConfigured) { GD.Print($"EOS: initialise failed ({r})."); return false; }
        var options = new Options
        {
            ProductId = config.ProductId,
            SandboxId = config.SandboxId,
            DeploymentId = config.DeploymentId,
            ClientCredentials = new ClientCredentials { ClientId = config.ClientId, ClientSecret = config.ClientSecret },
            Flags = PlatformFlags.DisableOverlay | PlatformFlags.DisableSocialOverlay,
            CacheDirectory = ProjectSettings.GlobalizePath("user://eos_cache"),
        };
        Directory.CreateDirectory(options.CacheDirectory);
        _platform = PlatformInterface.Create(ref options);
        if (_platform == null) GD.Print("EOS: could not create the platform (check the ids).");
        return _platform != null;
    }

    /// <summary>Reads a text file given as a Godot path; empty when missing.</summary>
    private static string ReadUserFile(string godotPath) => ReadFile(ProjectSettings.GlobalizePath(godotPath));

    /// <summary>Reads a text file; empty when missing or unreadable.</summary>
    private static string ReadFile(string path)
    {
        try { return File.Exists(path) ? File.ReadAllText(path) : ""; }
        catch (IOException) { return ""; }
    }

    /// <summary>Writes a text file given as a Godot path; failures are ignored.</summary>
    private static void WriteUserFile(string godotPath, string text)
    {
        try { File.WriteAllText(ProjectSettings.GlobalizePath(godotPath), text); }
        catch (IOException) { /* the next send will repeat the increase at worst */ }
    }
}
#endif
