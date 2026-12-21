using System;
using System.Threading.Tasks;
using Godot;

namespace AxiomForce.Eos;

/// <summary>
/// The game's one entry point to Epic Online Services, added as a child of the <c>Achievements</c> autoload
/// by <c>scripts/managers/achievements.gd</c> (GDScript calls <c>Unlock</c> and <c>ReportStat</c>).
/// <para>
/// It connects once, silently, after the game has started; queues achievements and stats while
/// disconnected; and sends them when connected. Every failure ends as one log line and never reaches the
/// player. Saves stay local: nothing here reads or writes a save.
/// </para>
/// </summary>
public partial class EosService : Node
{
    /// <summary>How long the connection attempt may take before it counts as failed.</summary>
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(30);

    private readonly EosQueue _queue = new();
    private IEosBackend _backend = CreateDefaultBackend();
    private bool _connected;
    private bool _connecting;

    /// <summary>Emitted after a connection attempt, with its result.</summary>
    [Signal] public delegate void ConnectionChangedEventHandler(bool connected);

    /// <summary>The real Epic backend when the SDK is built in (see <c>AxiomForce.csproj</c>), otherwise the offline one.</summary>
    private static IEosBackend CreateDefaultBackend()
    {
#if EOS_SDK
        return new EosSdkBackend();
#else
        return new OfflineEosBackend();
#endif
    }

    /// <summary>Replaces the backend (the SDK adapter, or a test double). Call before <see cref="Start"/>.</summary>
    public void UseBackend(IEosBackend backend) => _backend = backend ?? new OfflineEosBackend();

    /// <summary>True when EOS accepted the connection.</summary>
    public bool IsConnected() => _connected;

    /// <summary>Items still waiting to be sent (achievements plus stats).</summary>
    public int PendingCount() => _queue.PendingAchievements + _queue.PendingStats;

    /// <summary>Starts the single connection attempt. Safe to call again; later calls do nothing.</summary>
    public async void Start()
    {
        if (_connected || _connecting) return;
        _connecting = true;
        try
        {
            Task<bool> attempt = _backend.ConnectAsync();
            if (await Task.WhenAny(attempt, Task.Delay(ConnectTimeout)) != attempt)
                GD.Print("EOS: no answer, continuing offline.");
            else
                _connected = await attempt;
        }
        catch (Exception e)
        {
            GD.Print($"EOS: connection failed ({e.GetType().Name}), continuing offline.");
        }
        _connecting = false;
        EmitSignal(SignalName.ConnectionChanged, _connected);
        if (_connected) await FlushAsync();
    }

    /// <summary>Gives the backend its per-frame tick (the SDK delivers callbacks from it).</summary>
    public override void _Process(double delta) => _backend.Tick();

    /// <summary>Releases the backend when the game quits.</summary>
    public override void _ExitTree() => _backend.Shutdown();

    /// <summary>Queues an achievement and sends it now if connected.</summary>
    public async void Unlock(string achievementId)
    {
        _queue.Unlock(achievementId);
        if (_connected) await FlushAsync();
    }

    /// <summary>Queues a stat total and sends it now if connected.</summary>
    public async void ReportStat(string statName, int amount)
    {
        _queue.SetStat(statName, amount);
        if (_connected) await FlushAsync();
    }

    /// <summary>Sends whatever is queued, logging one line when something stays behind.</summary>
    private async Task FlushAsync()
    {
        await _queue.FlushAsync(_backend);
        if (PendingCount() > 0) GD.Print($"EOS: {PendingCount()} item(s) not accepted yet; will retry.");
    }
}
