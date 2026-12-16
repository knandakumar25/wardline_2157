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
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// One player's saves as documents in an <see cref="ISaveFiles"/> store: <c>slot_&lt;id&gt;.json</c> per
/// campaign and <c>account.json</c> for the account documents. It works with no connection. The commit
/// rules are <see cref="InMemorySaveStore"/>'s; this class only loads and writes. A change counts only
/// once it is stored, and each write keeps the document before it as its backup. Each document is signed
/// (HMAC with a key shipped in the game), which shows accidental damage and casual edits, not a determined cheat.
/// </summary>
public sealed class LocalSaveStore : ISaveStore, IDisposable
{
    /// <summary>Closes the underlying files when they hold something open, such as a database.</summary>
    public void Dispose() => (files as IDisposable)?.Dispose();

    /// <summary>Format of both file kinds; a higher number was written by a newer game.</summary>
    internal const int SignedFileVersion = 2;
    private const int FileVersion = SignedFileVersion;
    private const string NewerGame = "This save was made by a newer game version.";
    private static readonly byte[] IntegrityKey = Encoding.UTF8.GetBytes("wardline-2157-local-save-integrity-v2");

    private readonly ISaveFiles files;
    private readonly InMemorySaveStore rules = new();
    private readonly Dictionary<string, string> account = new();
    private readonly SemaphoreSlim gate = new(1, 1);

    /// <summary>Loads the saves in a folder of files, creating the folder when missing.</summary>
    /// <param name="folder">A folder holding only this player's saves.</param>
    /// <exception cref="SaveStoreException">The folder cannot be used, or holds a newer game's save.</exception>
    public LocalSaveStore(string folder) : this(new FolderSaveFiles(folder))
    {
    }

    /// <summary>Loads every save document from <paramref name="files"/>.</summary>
    /// <param name="files">Holds only this player's documents.</param>
    /// <exception cref="SaveStoreException">The documents cannot be read, or include a newer game's save.</exception>
    public LocalSaveStore(ISaveFiles files)
    {
        this.files = files;
        try
        {
            Load();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new SaveStoreException("The saves on this computer could not be read.");
        }
    }

    public Task<IReadOnlyList<SaveSlot>> ListSlotsAsync() => rules.ListSlotsAsync();

    public Task<SlotSnapshot?> GetSlotAsync(int slotId) => rules.GetSlotAsync(slotId);

    public Task<Dictionary<string, string>> GetAccountDocsAsync()
    {
        lock (account) return Task.FromResult(new Dictionary<string, string>(account));
    }

    public Task<SaveSlot> CreateSlotAsync(string character) => Locked(async () =>
    {
        var slot = await rules.CreateSlotAsync(character).ConfigureAwait(false);
        try
        {
            // The account file goes first: a number that was handed out is never handed out again.
            WriteAccount();
            WriteSlot(slot.Id);
        }
        catch (SaveStoreException)
        {
            rules.Restore(slot.Id, null);
            throw;
        }
        return slot;
    });

    public Task<CommitResult> CommitAsync(int slotId, SlotCommit commit) => Locked(async () =>
    {
        var before = rules.Capture(slotId);
        var result = await rules.CommitAsync(slotId, commit).ConfigureAwait(false);
        if (result.Outcome != CommitOutcome.Committed) return result;
        try { WriteSlot(slotId); }
        catch (SaveStoreException error)
        {
            rules.Restore(slotId, before);
            return new CommitResult(CommitOutcome.Failed, null, error.Message);
        }
        return result;
    });

    public Task<bool> DeleteSlotAsync(int slotId) => Locked(() => Task.FromResult(Delete(slotId)));

    public Task<int> DeleteAllSlotsAsync() => Locked(() => Task.FromResult(rules.SlotIds.Count(Delete)));

    public Task PutAccountDocAsync(string key, string json) => Locked(() =>
    {
        lock (account)
        {
            bool had = account.TryGetValue(key, out var before);
            account[key] = json;
            try { WriteAccount(); }
            catch (SaveStoreException)
            {
                if (had) account[key] = before!;
                else account.Remove(key);
                throw;
            }
        }
        return Task.FromResult(true);
    });

    /// <summary>
    /// Holds back every other change until the returned object is disposed. Cloud work that may replace
    /// documents runs inside the hold, so no commit can be overwritten or lost. It resumes on the caller's thread.
    /// </summary>
    internal async Task<IDisposable> HoldAsync()
    {
        await gate.WaitAsync();
        return new Hold(gate);
    }

    /// <summary>Releases the change gate once.</summary>
    private sealed class Hold : IDisposable
    {
        private SemaphoreSlim? held;

        public Hold(SemaphoreSlim held) => this.held = held;

        public void Dispose() => Interlocked.Exchange(ref held, null)?.Release();
    }

    /// <summary>
    /// Re-reads every document, as after the cloud replaced some. Call while holding <see cref="HoldAsync"/>. If the
    /// documents cannot be read, the earlier contents stay in memory and the error is thrown.
    /// </summary>
    internal void Reload()
    {
        var slotsBefore = rules.SlotIds.ToDictionary(id => id, id => rules.Capture(id)!);
        int nextBefore = rules.NextId;
        Dictionary<string, string> accountBefore;
        lock (account) accountBefore = new Dictionary<string, string>(account);
        try
        {
            foreach (int id in slotsBefore.Keys) rules.Restore(id, null);
            lock (account) account.Clear();
            Load();
        }
        catch (Exception error) when (error is SaveStoreException or IOException or UnauthorizedAccessException)
        {
            foreach (var (id, state) in slotsBefore) rules.Restore(id, state);
            rules.NextId = nextBefore;
            lock (account)
            {
                account.Clear();
                foreach (var (key, json) in accountBefore) account[key] = json;
            }
            throw;
        }
    }

    /// <summary>Runs one change at a time.</summary>
    private async Task<T> Locked<T>(Func<Task<T>> change)
    {
        await gate.WaitAsync().ConfigureAwait(false);
        try { return await change().ConfigureAwait(false); }
        finally { gate.Release(); }
    }

    private static string SlotName(int id) => $"slot_{id}.json";

    private const string AccountName = "account.json";

    /// <summary>Removes a slot's documents and memory. The backup goes first, so it cannot bring the slot back.</summary>
    private bool Delete(int slotId)
    {
        if (rules.Capture(slotId) == null) return false;
        try
        {
            files.Delete(SlotName(slotId));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new SaveStoreException("The campaign could not be deleted. Retry.");
        }
        rules.Restore(slotId, null);
        return true;
    }

    /// <summary>Reads every file. An unreadable file falls back to its backup, else is left untouched and skipped.</summary>
    private void Load()
    {
        var saved = Read(AccountName);
        if (saved?["docs"] is JsonObject docs)
            foreach (var (key, value) in docs)
                account[key] = value!.GetValue<string>();

        int highest = 0;
        // A slot whose main file is gone or damaged may still have its backup.
        var ids = files.Names().Where(name => name.StartsWith("slot_", StringComparison.Ordinal))
            .Select(name => name.Split('.')[0].Substring("slot_".Length))
            .Select(text => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int id) ? id : 0)
            .Where(id => id > 0).Distinct();
        foreach (int id in ids)
        {
            highest = Math.Max(highest, id);
            var file = Read(SlotName(id));
            if (file != null && SlotFrom(id, file) is { } state)
                rules.Restore(id, state);
        }
        rules.NextId = Math.Max(highest + 1, saved?["nextId"]?.GetValue<int>() ?? 1);
    }

    /// <summary>The first of the document and its backup that holds a readable save, or null.</summary>
    private JsonObject? Read(string name)
    {
        foreach (bool backup in new[] { false, true })
        {
            string? text = files.Read(name, backup);
            if (text == null) continue;
            try
            {
                if (JsonNode.Parse(text) is not JsonObject file ||
                    file["version"] is not { } version) continue;
                int fileVersion = version.GetValue<int>();
                // Loading it as it stands, or the backup, would later overwrite newer progress.
                if (fileVersion > FileVersion) throw new SaveStoreException(NewerGame);
                if (fileVersion >= SignedFileVersion && !HasValidSignature(file)) continue;
                return file;
            }
            catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException) { }
        }
        return null;
    }

    /// <summary>A slot's contents from its file, or null when fields are missing or of the wrong kind.</summary>
    private static InMemorySaveStore.SlotState? SlotFrom(int id, JsonObject file)
    {
        try
        {
            var row = file["slot"]!;
            var slot = new SaveSlot(id, row["character"]!.GetValue<string>(), row["level"]!.GetValue<int>(),
                row["score"]!.GetValue<long>(), row["collectables"]!.GetValue<int>(),
                row["created"]!.GetValue<string>(), row["played"]!.GetValue<string>(), row["revision"]!.GetValue<long>());
            var docs = file["docs"]!.AsObject().ToDictionary(pair => pair.Key,
                pair => new SlotDoc(pair.Value!["schema"]!.GetValue<int>(), pair.Value["json"]!.GetValue<string>()));
            var receipts = file["receipts"]!.AsObject().ToDictionary(pair => pair.Key,
                pair => (pair.Value!["kind"]!.GetValue<string>(), pair.Value["json"]!.GetValue<string>()));
            return new InMemorySaveStore.SlotState(slot, docs, receipts);
        }
        catch (Exception error) when (error is InvalidOperationException or FormatException or NullReferenceException)
        {
            return null;
        }
    }

    /// <summary>Writes one slot's file. Documents are kept as text so they return exactly as given.</summary>
    private void WriteSlot(int id)
    {
        var state = rules.Capture(id)!;
        var row = state.Row;
        var docs = new JsonObject();
        foreach (var (key, doc) in state.Docs)
            docs[key] = new JsonObject { ["schema"] = doc.SchemaVersion, ["json"] = doc.Json };
        var receipts = new JsonObject();
        foreach (var (token, receipt) in state.Receipts)
            receipts[token] = new JsonObject { ["kind"] = receipt.Kind, ["json"] = receipt.Json };
        Write(SlotName(id), new JsonObject
        {
            ["version"] = FileVersion,
            ["slot"] = new JsonObject
            {
                ["character"] = row.Character, ["level"] = row.CurrentLevel, ["score"] = row.TotalScore,
                ["collectables"] = row.Collectables, ["created"] = row.CreatedAt, ["played"] = row.LastPlayed,
                ["revision"] = row.Revision,
            },
            ["docs"] = docs,
            ["receipts"] = receipts,
        });
    }

    private void WriteAccount()
    {
        var docs = new JsonObject();
        lock (account)
            foreach (var (key, json) in account)
                docs[key] = json;
        Write(AccountName, new JsonObject
        {
            ["version"] = FileVersion, ["nextId"] = rules.NextId,
            // When this file was last written; kept in the format that earlier builds read.
            ["saved"] = DateTime.UtcNow.ToString("O"), ["docs"] = docs,
        });
    }

    private void Write(string name, JsonObject content)
    {
        content["hmac"] = ComputeHmac(content.ToJsonString());
        files.Write(name, content.ToJsonString());
    }

    internal static bool HasValidSignature(JsonObject file)
    {
        if (file["hmac"] is not JsonValue hmacNode || !hmacNode.TryGetValue(out string? expected)
            || string.IsNullOrEmpty(expected))
            return false;
        var unsigned = JsonNode.Parse(file.ToJsonString())!.AsObject();
        unsigned.Remove("hmac");
        string actual = ComputeHmac(unsigned.ToJsonString());
        return FixedTimeEquals(actual, expected);
    }

    private static string ComputeHmac(string payload)
    {
        using var hmac = new HMACSHA256(IntegrityKey);
        return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload)));
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        if (a.Length != b.Length) return false;
        int diff = 0;
        for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
        return diff == 0;
    }
}
