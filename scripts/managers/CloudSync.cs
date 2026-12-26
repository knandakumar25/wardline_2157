using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using FileAccess = Godot.FileAccess;

namespace Wardline;

/// <summary>
/// Keeps one signed-in player's saves the same on this computer and in Player Data Storage. The local
/// file stays the working and offline copy. It remembers what both sides last agreed on (a hash and
/// whose account it was). If only one side changed, that side is copied over the other; if both did,
/// or there is nothing to compare with, the player is asked. Whatever is replaced is kept in a file.
/// </summary>
public sealed class CloudSync
{
    /// <summary>What <see cref="Decide"/> says to do.</summary>
    public enum Action { Nothing, Upload, Download, Ask }

    /// <summary>What a sync did. Waiting means the saves cannot be swapped now, or a sync is running.</summary>
    public enum Result { InSync, Uploaded, Downloaded, Conflict, Waiting, Failed }

    /// <summary>Campaign count and latest play time of one side of a conflict.</summary>
    public sealed record Summary(int Campaigns, string LastPlayed);

    /// <summary>What the player has to choose between.</summary>
    public sealed record Choice(Summary Local, Summary Cloud);

    /// <summary>True while a sync or a choice is running.</summary>
    public bool Busy { get; private set; }

    /// <summary>Null, or what the player has to choose between.</summary>
    public Choice Conflict { get; private set; }

    private readonly LocalSaveStore _store;
    private readonly ICloudRemote _remote;
    private readonly string _statePath;

    /// <summary>Creates a sync for the local store; <paramref name="remote"/> is EOS, or a fake in tests.</summary>
    public CloudSync(LocalSaveStore store, ICloudRemote remote, string statePath)
    {
        _store = store;
        _remote = remote;
        _statePath = statePath;
    }

    /// <summary>Where the cloud copy that was overwritten is kept.</summary>
    private static string ReplacedPath(string statePath) => statePath.GetBaseDir().PathJoin("cloud-replaced.json");

    /// <summary>Removes the record of the last agreement and the kept cloud copy (account deletion).</summary>
    public static void Forget(string statePath)
    {
        foreach (string path in new[] { statePath, ReplacedPath(statePath) })
        {
            if (FileAccess.FileExists(path))
                DirAccess.RemoveAbsolute(path);
        }
    }

    /// <summary>
    /// The rule, from hashes of the three versions ("" means none). An empty computer never overwrites
    /// the cloud without asking: it may have lost its file.
    /// </summary>
    public static Action Decide(string local, string cloud, string agreed, bool localEmpty)
    {
        if (cloud.Length == 0)
            return localEmpty ? Action.Nothing : Action.Upload;
        if (local == cloud)
            return Action.Nothing;
        if (localEmpty)
            return cloud == agreed ? Action.Ask : Action.Download;
        if (cloud == agreed)
            return Action.Upload;
        return local == agreed ? Action.Download : Action.Ask;
    }

    /// <summary>The text as this game version writes it, so equal saves compare equal; "" when it is not a save.</summary>
    public static string Canonical(string text)
    {
        var store = new InMemorySaveStore();
        return store.ImportJson(text) ? store.ExportJson() : "";
    }

    /// <summary>Campaign count and latest play time of a save text.</summary>
    public static Summary Summarize(string text)
    {
        var store = new InMemorySaveStore();
        store.ImportJson(text);
        List<SaveStore.SaveSlot> slots = store.ListSlots();
        return new Summary(slots.Count, slots.Count == 0 ? "" : slots[0].LastPlayed);
    }

    /// <summary>True when this computer changed since it last agreed with the account. Reads no network.</summary>
    public bool LocalChanged(string account) => Canonical(_store.ExportData()).Sha256Text() != AgreedFor(account);

    /// <summary>Brings both sides together. <paramref name="mayReplaceLocal"/> is false during a mission.</summary>
    public async Task<Result> SyncAsync(string account, bool mayReplaceLocal)
    {
        if (Busy)
            return Result.Waiting;
        Busy = true;
        try
        {
            return await Sync(account, mayReplaceLocal);
        }
        finally
        {
            Busy = false;
        }
    }

    /// <summary>Applies the player's choice after a conflict: the cloud copy, or this computer's.</summary>
    public async Task<Result> ResolveAsync(string account, bool keepCloud)
    {
        if (Busy)
            return Result.Waiting;
        Busy = true;
        try
        {
            return await Resolve(account, keepCloud);
        }
        finally
        {
            Busy = false;
        }
    }

    /// <summary>The body of <see cref="SyncAsync"/>.</summary>
    private async Task<Result> Sync(string account, bool mayReplaceLocal)
    {
        var (ok, cloud) = await Fetch(account);
        if (!ok)
            return Result.Failed;
        string local = Canonical(_store.ExportData());
        Action action = Decide(Hash(local), Hash(cloud), AgreedFor(account), _store.ListSlots().Count == 0);
        if (action != Action.Ask)
            Conflict = null;
        switch (action)
        {
            case Action.Upload:
                return await Upload(account, local);
            case Action.Download:
                return mayReplaceLocal ? Download(account, cloud) : Result.Waiting;
            case Action.Ask:
                Conflict = new Choice(Summarize(local), Summarize(cloud));
                return Result.Conflict;
        }
        if (local == cloud)
            Remember(account, local);
        return Result.InSync;
    }

    /// <summary>The body of <see cref="ResolveAsync"/>.</summary>
    private async Task<Result> Resolve(string account, bool keepCloud)
    {
        var (ok, cloud) = await Fetch(account);
        if (!ok || cloud.Length == 0)
            return Result.Failed;
        Result result;
        if (keepCloud)
        {
            result = Download(account, cloud);
        }
        else
        {
            Write(ReplacedPath(_statePath), cloud);
            result = await Upload(account, Canonical(_store.ExportData()));
        }
        if (result != Result.Failed)
            Conflict = null;
        return result;
    }

    /// <summary>
    /// The cloud copy in canonical form ("" when there is none). Not Ok when it cannot be read, is not a
    /// save, or the logged-in player changed meanwhile; nothing may be written then.
    /// </summary>
    private async Task<(bool Ok, string Text)> Fetch(string account)
    {
        var (ok, text) = await _remote.LoadCloudAsync();
        if (!ok || _remote.PlayerId != account)
            return (false, "");
        if (text.Length == 0)
            return (true, "");
        string readable = Canonical(text);
        return (readable.Length > 0, readable);
    }

    /// <summary>Writes the text to the cloud.</summary>
    private async Task<Result> Upload(string account, string text)
    {
        if (_remote.PlayerId != account || !await _remote.SaveCloudAsync(text))
            return Result.Failed;
        Remember(account, text);
        return Result.Uploaded;
    }

    /// <summary>Replaces this computer's saves; the store keeps the file it replaces.</summary>
    private Result Download(string account, string text)
    {
        if (!_store.ReplaceData(text))
            return Result.Failed;
        Remember(account, text);
        return Result.Downloaded;
    }

    /// <summary>Hash of a save text; "" for no save.</summary>
    private static string Hash(string text) => text.Length == 0 ? "" : text.Sha256Text();

    /// <summary>The agreed hash for the account, or "" when there is none or it was another player's.</summary>
    private string AgreedFor(string account)
    {
        if (!FileAccess.FileExists(_statePath))
            return "";
        Variant data = Json.ParseString(FileAccess.GetFileAsString(_statePath));
        if (data.VariantType != Variant.Type.Dictionary)
            return "";
        var state = data.AsGodotDictionary();
        return state.TryGetValue("account", out Variant owner) && owner.AsString() == account
            && state.TryGetValue("hash", out Variant hash) ? hash.AsString() : "";
    }

    /// <summary>Records that both sides now hold the text.</summary>
    private void Remember(string account, string text) =>
        Write(_statePath, Json.Stringify(new Godot.Collections.Dictionary { { "account", account }, { "hash", Hash(text) } }));

    /// <summary>Writes a small text file; a failure only costs a repeated comparison or a backup.</summary>
    private static void Write(string path, string text)
    {
        DirAccess.MakeDirRecursiveAbsolute(path.GetBaseDir());
        using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        if (file == null)
        {
            GD.PushWarning($"Cloud saves: could not write {path}.");
            return;
        }
        file.StoreString(text);
    }
}
