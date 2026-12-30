using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using FileAccess = Godot.FileAccess;

namespace Wardline;

/// <summary>
/// The game's achievements and stats (autoload). Game code calls the event methods;
/// <see cref="AchievementRules"/> decides what unlocks; the result is kept in a local file and passed
/// to Epic when connected. Nothing here is required: offline or headless, they are still counted.
/// It owns the only Epic connection, so sign-in and cloud saves run from here too.
/// </summary>
public partial class GameAchievements : Node
{
    /// <summary>Raised once per newly unlocked achievement.</summary>
    [Signal] public delegate void AchievementUnlockedEventHandler(string id);

    /// <summary>Raised when cloud and computer first disagree and the player has to choose.</summary>
    [Signal] public delegate void CloudConflictEventHandler();

    private const string FilePath = "user://saves/local/achievements.json";
    private const string CloudStateFile = "user://saves/local/cloud.json";

    /// <summary>How often play time is added and stats are reported, seconds.</summary>
    private const double TickSeconds = 30.0;

    /// <summary>With nothing changed here, the cloud is still checked every this many ticks.</summary>
    private const int CloudCheckTicks = 10;

    /// <summary>The autoload.</summary>
    public static GameAchievements Instance { get; private set; }

    /// <summary>Counters and unlocked ids.</summary>
    public AchievementRules Rules { get; private set; } = new();

    /// <summary>True when damage was taken since the mission scene started.</summary>
    public bool DamageTaken { get; private set; }

    private bool _persist = true;
    private IAchievementBackend _backend;

    /// <summary>The Epic connection, or null when there is none; online voice shares it.</summary>
    public EosBackend Epic => _backend as EosBackend;
    private bool _connected;
    private bool _flushing;
    private bool _dirty;
    private readonly List<string> _pending = new();
    private Dictionary<string, int> _statsSent = new();
    private double _tick;
    private string _path = FilePath;
    private string _cloudStatePath = CloudStateFile;
    private CloudSync _cloud;
    private bool _signedIn;
    private int _cloudTicks;

    /// <inheritdoc/>
    public override void _EnterTree() => Instance = this;

    /// <summary>Loads state, then starts Epic unless headless (tests, servers).</summary>
    public override void _Ready()
    {
        // Epic callbacks must keep running while the game is paused.
        ProcessMode = ProcessModeEnum.Always;
        _persist = DisplayServer.GetName() != "headless";
        if (_persist)
        {
            LoadFile();
            _ = StartBackend(new EosBackend());
        }
    }

    /// <summary>Ticks Epic every frame; counts play time while not paused.</summary>
    public override void _Process(double delta)
    {
        (_backend as EosBackend)?.Tick();
        if (GetTree().Paused)
            return;
        Rules.AddPlaytime(delta);
        _tick += delta;
        if (_tick >= TickSeconds)
        {
            _tick = 0.0;
            SaveFile();
            _ = Flush();
            CloudTick();
        }
    }

    /// <summary>Saves on quit so the last seconds of play time are kept.</summary>
    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest || what == NotificationPredelete)
            SaveFile();
    }

    /// <summary>Releases Epic when the game closes.</summary>
    public override void _ExitTree() => (_backend as EosBackend)?.Shutdown();

    /// <summary>Connects, then sends what was earned before. Unlocking twice is harmless. Tests pass a fake.</summary>
    public async Task StartBackend(IAchievementBackend backend)
    {
        _backend = backend;
        _connected = false;
        _pending.Clear();
        _pending.AddRange(Rules.Unlocked);
        _connected = await _backend.ConnectAsync();
        if (!_connected)
            return;
        await Flush();
        if (_backend is IAccountBackend)
        {
            await LinkedProvidersAsync();
            await SyncCloudAsync();
        }
    }

    /// <summary>Uploads soon after a change here, and now and then looks for one from another computer.</summary>
    private void CloudTick()
    {
        if (!_signedIn || _backend is not IAccountBackend account)
            return;
        _cloudTicks++;
        if (_cloud == null || _cloudTicks >= CloudCheckTicks || _cloud.LocalChanged(account.PlayerId))
        {
            _cloudTicks = 0;
            _ = SyncCloudAsync();
        }
    }

    /// <summary>
    /// Syncs the signed-in player's saves; null for a guest or offline. Saves are replaced only in a menu.
    /// </summary>
    public async Task<CloudSync.Result?> SyncCloudAsync()
    {
        if (!_connected || !_signedIn || SaveStore.Current is not LocalSaveStore store || _backend is not IAccountBackend account)
            return null;
        _cloud ??= new CloudSync(store, account, _cloudStatePath);
        bool asked = _cloud.Conflict != null;
        Node scene = GetTree().CurrentScene;
        bool inMenu = scene != null && scene.SceneFilePath.StartsWith("res://scenes/main_menu/");
        CloudSync.Result result = await _cloud.SyncAsync(account.PlayerId, inMenu);
        // A newer cloud copy is waiting for a menu: try again on the next tick.
        if (result == CloudSync.Result.Waiting)
            _cloudTicks = CloudCheckTicks;
        if (result == CloudSync.Result.Downloaded)
            SessionManager.Instance.LoadAccount();
        else if (result == CloudSync.Result.Conflict && !asked)
            EmitSignal(SignalName.CloudConflict);
        return result;
    }

    /// <summary>What the player has to choose between, or null.</summary>
    public CloudSync.Choice Conflict => _signedIn ? _cloud?.Conflict : null;

    /// <summary>Applies the player's choice.</summary>
    public async Task<CloudSync.Result> ResolveConflictAsync(bool keepCloud)
    {
        if (_cloud == null || !_signedIn || _backend is not IAccountBackend account)
            return CloudSync.Result.Failed;
        CloudSync.Result result = await _cloud.ResolveAsync(account.PlayerId, keepCloud);
        if (result == CloudSync.Result.Downloaded)
            SessionManager.Instance.LoadAccount();
        return result;
    }

    /// <summary>Waits for a running sync so the player is not changed under it.</summary>
    private async Task WaitForCloud()
    {
        while (_cloud is { Busy: true })
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>Sends queued unlocks and stat increases; what Epic refuses waits for the next flush.</summary>
    private async Task Flush()
    {
        if (!_connected)
            return;
        if (_flushing)
        {
            _dirty = true;
            return;
        }
        _flushing = true;
        _dirty = true;
        while (_dirty)
        {
            _dirty = false;
            foreach (string id in _pending.ToList())
            {
                if (await _backend.UnlockAsync(id))
                    _pending.Remove(id);
            }
            foreach (var (name, total) in Rules.Stats())
            {
                int delta = total - _statsSent.GetValueOrDefault(name);
                if (delta > 0 && await _backend.IngestAsync(name, delta))
                {
                    _statsSent[name] = total;
                    SaveFile();
                }
            }
        }
        _flushing = false;
    }

    /// <summary>True once Epic is connected, which account sign-in needs.</summary>
    public bool Online => _connected;

    /// <summary>The accounts this player is signed in with.</summary>
    public async Task<List<string>> LinkedProvidersAsync()
    {
        if (!_connected || _backend is not IAccountBackend account)
            return new List<string>();
        List<string> linked = await account.LinkedProvidersAsync();
        _signedIn = linked.Count > 0;
        return linked;
    }

    /// <summary>
    /// Signs in with a provider's token. When the device moved to another player, unlocks are sent again
    /// and only later stat increases, because that account's totals already exist.
    /// </summary>
    public async Task<EosBackend.SignIn> SignInAsync(string provider, string token)
    {
        if (!_connected || _backend is not IAccountBackend account)
            return EosBackend.SignIn.Failed;
        await WaitForCloud();
        EosBackend.SignIn outcome = await account.SignInAsync(provider, token);
        if (outcome == EosBackend.SignIn.Switched)
        {
            _statsSent = Rules.Stats();
            SaveFile();
            _pending.AddRange(Rules.Unlocked.Except(_pending));
            _ = Flush();
        }
        return outcome;
    }

    /// <summary>Signs out to a new guest; true when it worked.</summary>
    public async Task<bool> SignOutAsync()
    {
        if (!_connected || _backend is not IAccountBackend account)
            return false;
        await WaitForCloud();
        if (!await account.SignOutAsync())
            return false;
        // The next account starts from its own comparison.
        _signedIn = false;
        _cloud = null;
        return true;
    }

    /// <summary>The signed-in Epic player, or "".</summary>
    public string PlayerId => _connected && _backend is ICloudRemote remote ? remote.PlayerId : "";

    /// <summary>A mission scene started: damage tracking begins again.</summary>
    public void RunStarted() => DamageTaken = false;

    /// <summary>The player took damage that was not blocked.</summary>
    public void PlayerDamaged() => DamageTaken = true;

    /// <summary>An enemy was defeated.</summary>
    public void EnemyDefeated() => Apply(Rules.EnemyDefeated());

    /// <summary>A boss was defeated; its class name identifies it.</summary>
    public void BossDefeated(GodotObject boss)
    {
        // Bosses still written in GDScript carry their class name on the script.
        string name = boss.GetScript().As<Script>() is GDScript script ? script.GetGlobalName() : boss.GetType().Name;
        BossDefeated(name);
    }

    /// <summary>A boss was defeated, by the name the rules know it by; the 3D bosses share classes.</summary>
    public void BossDefeated(string bossClass)
    {
        Apply(Rules.BossDefeated(bossClass));
        _ = Flush();
    }

    /// <summary>A parry deflected an attack.</summary>
    public void ParryLanded() => Apply(Rules.ParryLanded());

    /// <summary>A dash by an operative; only Mirage Blade's count.</summary>
    public void Dashed(string operative)
    {
        if (operative == "Mirage Blade")
            Apply(Rules.MirageDashed());
    }

    /// <summary>A mission was settled; operative and city counts come from the game's own rules.</summary>
    public void MissionCleared(int mission)
    {
        // The squad of the next mission includes this mission's recruit.
        OperativeRoster roster = OperativeRoster.ForLevelStart(mission + 1);
        var open = CityRegistry.All
            .Where(city => city != WorldCatalog.Definition && CityRegistry.IsOpen(city, roster.IsUnlocked, mission)).ToList();
        Apply(Rules.MissionCleared(mission, !DamageTaken, roster.Unlocked().Count, open.Count,
            open.Count(city => AchievementRules.FarCityIds.Contains(city.Id))));
        _ = Flush();
        SaveFile();
    }

    /// <summary>Records and forwards new unlocks.</summary>
    private void Apply(IReadOnlyList<string> newly)
    {
        foreach (string id in newly)
        {
            EmitSignal(SignalName.AchievementUnlocked, id);
            _pending.Add(id);
        }
        if (newly.Count > 0)
        {
            SaveFile();
            _ = Flush();
        }
    }

    /// <summary>Writes the local file; a failure is ignored (not worth interrupting play).</summary>
    public void SaveFile()
    {
        if (!_persist)
            return;
        DirAccess.MakeDirRecursiveAbsolute(_path.GetBaseDir());
        using FileAccess file = FileAccess.Open(_path, FileAccess.ModeFlags.Write);
        if (file == null)
            return;
        Godot.Collections.Dictionary data = Rules.ToDictionary();
        var sent = new Godot.Collections.Dictionary();
        foreach (var (name, total) in _statsSent)
            sent[name] = total;
        data["stats_sent"] = sent;
        file.StoreString(Json.Stringify(data));
    }

    /// <summary>Reads the local file; missing or damaged leaves fresh state.</summary>
    public void LoadFile()
    {
        if (!_persist || !FileAccess.FileExists(_path))
            return;
        Variant data = Json.ParseString(FileAccess.GetFileAsString(_path));
        Rules = AchievementRules.FromDictionary(data);
        _statsSent = new Dictionary<string, int>();
        if (data.VariantType == Variant.Type.Dictionary && data.AsGodotDictionary().TryGetValue("stats_sent", out Variant sent)
            && sent.VariantType == Variant.Type.Dictionary)
        {
            foreach (var (name, total) in sent.AsGodotDictionary())
                _statsSent[name.ToString()] = (int)total.AsDouble();
        }
    }

    /// <summary>Points the autoload at another file and resets state, so tests never touch real progress.</summary>
    public void UseFileForTests(string path)
    {
        _path = path;
        _cloudStatePath = path.GetBaseDir().PathJoin("cloud.json");
        _persist = true;
        Rules = new AchievementRules();
        _statsSent = new Dictionary<string, int>();
        _pending.Clear();
        _backend = null;
        _connected = false;
        DamageTaken = false;
    }
}
