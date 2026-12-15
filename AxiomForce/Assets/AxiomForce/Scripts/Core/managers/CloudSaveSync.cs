#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

/// <summary>One signed-in player's files in cloud storage. A false or null answer means it could not be done now.</summary>
public interface ICloudFiles
{
    /// <summary>The names of the player's files, or null when they cannot be listed.</summary>
    Task<IReadOnlyList<string>?> ListAsync();
    /// <summary>Reads a file. A missing file is a successful read with no text.</summary>
    Task<(bool Ok, string? Text)> ReadAsync(string name);
    /// <summary>Creates or replaces a file.</summary>
    Task<bool> WriteAsync(string name, string text);
    /// <summary>Removes a file; true also when there was none.</summary>
    Task<bool> DeleteAsync(string name);
}

/// <summary>
/// Copies the save documents of a <see cref="LocalSaveStore"/> to and from the player's cloud files. The
/// documents are read and written through <see cref="ISaveFiles"/>, so they may be files or database rows.
/// It remembers (in the <c>sync.json</c> document) what each file looked like when both sides last agreed, so it can
/// tell which side changed since. When both changed, the one saved later wins and the other is kept
/// beside it as <c>.conflict</c>. Calls resume on the caller's thread, which the game's cloud needs.
/// </summary>
public sealed class CloudSaveSync
{
    private const string AccountFile = "account.json";

    private const string StateName = "sync.json";

    private readonly ISaveFiles files;
    private readonly ICloudFiles cloud;
    /// <summary>File name to the hash both sides last held.</summary>
    private readonly Dictionary<string, string> synced = new();
    /// <summary>The next campaign number that neither side uses.</summary>
    private int nextFree;

    /// <summary>Reads what was last synced for a folder of files, creating the folder when missing.</summary>
    public CloudSaveSync(string folder, ICloudFiles cloud) : this(new FolderSaveFiles(folder), cloud)
    {
    }

    /// <summary>Reads what was last synced for the documents in <paramref name="files"/>.</summary>
    public CloudSaveSync(ISaveFiles files, ICloudFiles cloud)
    {
        this.files = files;
        this.cloud = cloud;
        try
        {
            if (files.Read(StateName) is { } text && JsonNode.Parse(text) is JsonObject state)
                foreach (var (name, hash) in state)
                    synced[name] = hash!.GetValue<string>();
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            // An unreadable record only means every difference is treated as changed on both sides.
            synced.Clear();
        }
    }

    /// <summary>
    /// Brings both sides together. Call before the folder is loaded, because it may replace files.
    /// False when the cloud could not be fully reached.
    /// </summary>
    public async Task<bool> PullAsync()
    {
        var listed = await cloud.ListAsync();
        if (listed == null) return false;
        var remote = new HashSet<string>(listed.Where(IsSaveName));
        var names = remote.Union(LocalNames()).Union(synced.Keys).ToList();
        nextFree = 1 + names.Select(SlotId).DefaultIfEmpty(0).Max();
        bool complete = true;
        foreach (string name in names)
        {
            string? theirs = null;
            if (remote.Contains(name))
            {
                var read = await cloud.ReadAsync(name);
                if (!read.Ok || read.Text == null) { complete = false; continue; }
                theirs = read.Text;
            }
            complete &= await MergeAsync(name, theirs);
        }
        return complete;
    }

    /// <summary>Sends what changed on this computer since the last agreement. It never downloads.</summary>
    public async Task<bool> PushAsync()
    {
        bool complete = true;
        foreach (string name in LocalNames().Union(synced.Keys).ToList())
        {
            string? mine = ReadLocal(name);
            synced.TryGetValue(name, out var last);
            if (Hash(mine) == last || (mine != null && !IsSave(mine))) continue;
            complete &= await SendAsync(name, mine);
        }
        return complete;
    }

    /// <summary>What to do with one document that may differ between the two sides.</summary>
    private enum Plan
    {
        /// <summary>Identical: just remember that both sides agree.</summary>
        Same,
        /// <summary>Leave both sides as they are (a damaged file with nothing better to replace it).</summary>
        Skip,
        /// <summary>The cloud's copy (or its absence) replaces the local one.</summary>
        TakeCloud,
        /// <summary>The local copy (or its absence) is sent to the cloud.</summary>
        SendLocal,
        /// <summary>Two different campaigns share a number: the local one moves to a free number and is sent, the cloud's stays.</summary>
        KeepBoth,
        /// <summary>Both changed and the cloud's is later: it wins, the local copy is kept as <c>.conflict</c>.</summary>
        ConflictCloudWins,
        /// <summary>Both changed and the local one is later: it is sent, the cloud's is kept as <c>.conflict</c>.</summary>
        ConflictLocalWins,
    }

    /// <summary>
    /// Decides what one document needs. It changes nothing, so a preview and the real merge always agree.
    /// </summary>
    private Plan Decide(string name, string? mine, string? theirs)
    {
        if (mine == theirs) return Plan.Same;
        synced.TryGetValue(name, out var last);
        if (mine != null && !IsSave(mine))
        {
            // A damaged file here is repaired from the cloud, never sent to it.
            return theirs == null || !IsSave(theirs) ? Plan.Skip : Plan.TakeCloud;
        }
        if (theirs != null && !IsSave(theirs)) return mine == null ? Plan.Skip : Plan.SendLocal;
        if (Hash(mine) == last) return Plan.TakeCloud;
        if (Hash(theirs) == last) return Plan.SendLocal;
        // Deleted on one side and changed on the other: keep the progress.
        if (mine == null) return Plan.TakeCloud;
        if (theirs == null) return Plan.SendLocal;
        // Two different campaigns were given the same number while apart: keep both.
        if (SlotId(name) > 0 && last == null && Field(mine, "created") != Field(theirs, "created")) return Plan.KeepBoth;
        // Account settings never synced from this computer are new defaults, so the cloud's stand.
        bool cloudWins = (name == AccountFile && last == null) ||
            string.CompareOrdinal(Field(theirs, "played"), Field(mine, "played")) > 0;
        return cloudWins ? Plan.ConflictCloudWins : Plan.ConflictLocalWins;
    }

    /// <summary>True for plans that send local data to the cloud, which the player must allow after an offline spell.</summary>
    private static bool SendsData(Plan plan) => plan is Plan.SendLocal or Plan.KeepBoth or Plan.ConflictLocalWins;

    /// <summary>Settles one file that may differ between the two sides.</summary>
    private async Task<bool> MergeAsync(string name, string? theirs)
    {
        string? mine = ReadLocal(name);
        var plan = Decide(name, mine, theirs);
        if (plan == Plan.Same) { Remember(name, mine); return true; }
        if (plan == Plan.Skip) return true;
        bool complete = true;
        if (plan == Plan.KeepBoth)
        {
            string moved = $"slot_{nextFree++}.json";
            files.Write(moved, mine!);
            complete = await SendAsync(moved, mine);
        }
        else if (plan is Plan.ConflictCloudWins or Plan.ConflictLocalWins)
            files.Write(name + ".conflict", (plan == Plan.ConflictCloudWins ? mine : theirs)!);

        if (plan is Plan.SendLocal or Plan.ConflictLocalWins) return await SendAsync(name, mine) && complete;
        ApplyCloud(name, theirs);
        return complete;
    }

    /// <summary>Makes the local document match the cloud's, or removes it when the cloud has none, and remembers the agreement.</summary>
    private void ApplyCloud(string name, string? theirs)
    {
        // Deleting removes the backup first, so it cannot bring the document back.
        if (theirs == null) files.Delete(name);
        else files.Write(name, theirs);
        Remember(name, theirs);
    }

    /// <summary>
    /// Lists what this computer would send to the cloud, without sending or changing anything. Documents that
    /// only receive the cloud's copy are not listed, since nothing leaves this computer for them.
    /// </summary>
    /// <returns>The changes, or null when the cloud could not be fully read.</returns>
    public async Task<IReadOnlyList<PendingChange>?> PreviewAsync()
    {
        var listed = await cloud.ListAsync();
        if (listed == null) return null;
        var remote = new HashSet<string>(listed.Where(IsSaveName));
        var changes = new List<PendingChange>();
        foreach (string name in remote.Union(LocalNames()).Union(synced.Keys).OrderBy(n => n, StringComparer.Ordinal))
        {
            string? theirs = null;
            if (remote.Contains(name))
            {
                var read = await cloud.ReadAsync(name);
                if (!read.Ok || read.Text == null) return null;
                theirs = read.Text;
            }
            string? mine = ReadLocal(name);
            if (SendsData(Decide(name, mine, theirs))) changes.Add(new PendingChange(name, Describe(name, mine)));
        }
        return changes;
    }

    /// <summary>
    /// Throws away the changes this computer would send: each such document is replaced by the cloud's copy, or
    /// removed when the cloud has none. Call before the folder is loaded, or reload the store afterwards.
    /// </summary>
    /// <returns>False when the cloud could not be fully read; nothing is changed then.</returns>
    public async Task<bool> DiscardLocalAsync()
    {
        var listed = await cloud.ListAsync();
        if (listed == null) return false;
        var remote = new HashSet<string>(listed.Where(IsSaveName));
        var replace = new List<(string Name, string? Theirs)>();
        foreach (string name in remote.Union(LocalNames()).Union(synced.Keys))
        {
            string? theirs = null;
            if (remote.Contains(name))
            {
                var read = await cloud.ReadAsync(name);
                if (!read.Ok || read.Text == null) return false;
                theirs = read.Text;
            }
            if (SendsData(Decide(name, ReadLocal(name), theirs))) replace.Add((name, theirs));
        }
        foreach (var (name, theirs) in replace) ApplyCloud(name, theirs);
        return true;
    }

    /// <summary>A plain-words line for the player about one local document that would be sent.</summary>
    private static string Describe(string name, string? text)
    {
        int id = SlotId(name);
        if (text == null) return id > 0 ? $"Campaign {id}: deleted on this computer" : "Account data: removed on this computer";
        if (id == 0) return "Settings and account data";
        try
        {
            if (JsonNode.Parse(text)?["slot"] is JsonObject slot)
            {
                string character = slot["character"]?.GetValue<string>() ?? "";
                return string.Format(CultureInfo.InvariantCulture, "Campaign {0} ({1}): mission {2}, score {3:N0}",
                    id, character, slot["level"]?.GetValue<int>() ?? 0, slot["score"]?.GetValue<long>() ?? 0L);
            }
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException) { }
        return $"Campaign {id}";
    }

    /// <summary>Makes the cloud match one local file, which may be gone.</summary>
    private async Task<bool> SendAsync(string name, string? mine)
    {
        bool sent = mine == null ? await cloud.DeleteAsync(name) : await cloud.WriteAsync(name, mine);
        if (sent) Remember(name, mine);
        return sent;
    }

    /// <summary>Records that both sides now hold <paramref name="text"/> (or no file).</summary>
    private void Remember(string name, string? text)
    {
        string? hash = Hash(text);
        if (hash == null)
        {
            if (!synced.Remove(name)) return;
        }
        else
        {
            if (synced.TryGetValue(name, out var before) && before == hash) return;
            synced[name] = hash;
        }
        var state = new JsonObject();
        foreach (var (key, value) in synced) state[key] = value;
        files.Write(StateName, state.ToJsonString());
    }

    /// <summary>The save documents present here, counting one that only has its backup.</summary>
    private IEnumerable<string> LocalNames() => files.Names().Where(IsSaveName).Distinct();

    /// <summary>A document's text, from its backup when the document itself is gone. It does not block the store's writes.</summary>
    private string? ReadLocal(string name) => files.Read(name) ?? files.Read(name, true);

    private static bool IsSaveName(string name) => name == AccountFile || SlotId(name) > 0;

    /// <summary>The campaign number in <c>slot_N.json</c>, or 0.</summary>
    private static int SlotId(string name) =>
        name.StartsWith("slot_", StringComparison.Ordinal) && name.EndsWith(".json", StringComparison.Ordinal) &&
        int.TryParse(name.Substring(5, name.Length - 10), NumberStyles.None, CultureInfo.InvariantCulture, out int id)
            ? id : 0;

    /// <summary>True when the text is a readable, integrity-checked save file.</summary>
    private static bool IsSave(string text)
    {
        try
        {
            if (JsonNode.Parse(text) is not JsonObject file || file["version"] is not { } version)
                return false;
            int fileVersion = version.GetValue<int>();
            return fileVersion < LocalSaveStore.SignedFileVersion || LocalSaveStore.HasValidSignature(file);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException)
        {
            return false;
        }
    }

    /// <summary>
    /// A time field of a save: a campaign's <c>created</c> or <c>played</c>, or the account file's
    /// <c>saved</c> (read for "played"). Empty when absent.
    /// </summary>
    private static string Field(string text, string name)
    {
        var file = JsonNode.Parse(text)!;
        var node = file["slot"] is JsonObject slot ? slot[name] : name == "played" ? file["saved"] : null;
        return node is JsonValue value && value.TryGetValue(out string? found) ? found : "";
    }

    private static string? Hash(string? text)
    {
        if (text == null) return null;
        using var sha = SHA256.Create();
        return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(text)));
    }
}
