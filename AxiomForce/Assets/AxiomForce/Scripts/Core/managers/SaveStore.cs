using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

/// <summary>One campaign save slot as the API returns it (2026-11-18: saves belong to accounts).</summary>
public sealed record SaveSlot(int Id, string Character, int CurrentLevel, long TotalScore, int Collectables,
    string CreatedAt, string LastPlayed, long Revision);

/// <summary>One stored document of a slot: its schema version and JSON text.</summary>
public sealed record SlotDoc(int SchemaVersion, string Json);

/// <summary>A slot with every document it holds (keys <c>world</c>, <c>world:&lt;city&gt;</c>, <c>progression</c>).</summary>
public sealed record SlotSnapshot(SaveSlot Slot, IReadOnlyDictionary<string, SlotDoc> Docs)
{
    /// <summary>The JSON of one document, or null when the slot has none under that key.</summary>
    public string? Json(string key) => Docs.TryGetValue(key, out var doc) ? doc.Json : null;
}

/// <summary>One document to write in a commit.</summary>
public sealed record SlotDocWrite(string Key, string Json, int SchemaVersion = 1);

/// <summary>
/// One all-or-nothing write to a slot. <see cref="ExpectRevision"/> is the revision that was read;
/// a <see cref="Token"/> with its receipt makes the commit safe to retry (see <c>backend/src/lib/gameSaves.js</c>).
/// </summary>
public sealed record SlotCommit(long ExpectRevision, string? Token = null, string? ReceiptKind = null, string? ReceiptJson = null,
    string? Character = null, int? LevelAtLeast = null, long? ScoreAdd = null, int? CollectablesAdd = null,
    IReadOnlyList<SlotDocWrite>? Docs = null);

/// <summary>What happened to a commit.</summary>
public enum CommitOutcome { Committed, AlreadyCommitted, RevisionConflict, ReceiptMismatch, SchemaNewer, NotFound, NotSignedIn, Failed }

/// <summary>A commit's outcome and, where the server sent one, the slot as it now stands.</summary>
public sealed record CommitResult(CommitOutcome Outcome, SlotSnapshot? Snapshot = null, string Error = "");

/// <summary>Raised when the save service cannot be reached or refuses a read, so callers can show Retry.</summary>
public sealed class SaveStoreException : Exception
{
    /// <summary>True when the player is not signed in (or the session ended).</summary>
    public bool NotSignedIn { get; }
    /// <summary>Creates the exception with a player-safe message.</summary>
    public SaveStoreException(string message, bool notSignedIn = false) : base(message) { NotSignedIn = notSignedIn; }
}

/// <summary>
/// Per-account save storage. The game calculates rewards and world state; the store keeps them per
/// account with all-or-nothing commits, retry-safe receipts and revision conflicts. Reads throw
/// <see cref="SaveStoreException"/> on failure; commits report failure through <see cref="CommitResult"/>.
/// </summary>
public interface ISaveStore
{
    /// <summary>The signed-in player's slots, most recently played first.</summary>
    Task<IReadOnlyList<SaveSlot>> ListSlotsAsync();
    /// <summary>Creates a slot starting with the given operative.</summary>
    Task<SaveSlot> CreateSlotAsync(string character);
    /// <summary>A slot with its documents, or null when it does not exist for this player.</summary>
    Task<SlotSnapshot?> GetSlotAsync(int slotId);
    /// <summary>Applies one all-or-nothing commit.</summary>
    Task<CommitResult> CommitAsync(int slotId, SlotCommit commit);
    /// <summary>Deletes one slot; false when it did not exist.</summary>
    Task<bool> DeleteSlotAsync(int slotId);
    /// <summary>Deletes all of the player's slots and returns how many.</summary>
    Task<int> DeleteAllSlotsAsync();
    /// <summary>The player's account documents (settings, key bindings, prompt style, operative progression) as key to JSON.</summary>
    Task<Dictionary<string, string>> GetAccountDocsAsync();
    /// <summary>Replaces one account document.</summary>
    Task PutAccountDocAsync(string key, string json);
}

/// <summary>The store the game uses. Tests replace it with an <see cref="InMemorySaveStore"/>.</summary>
public static class SaveStore
{
    private static ISaveStore? _current;
    private static readonly UnavailableSaveStore None = new();
    /// <summary>The open saves on this computer; set by <c>SessionManager</c>.</summary>
    public static ISaveStore? Local { get; set; }
    /// <summary>The active store: a test's, else the open local saves, else one that refuses every call.</summary>
    public static ISaveStore Current
    {
        // A test that puts the earlier "nothing open" store back must not hide the local saves.
        get => _current is null or UnavailableSaveStore ? Local ?? None : _current;
        set => _current = value;
    }
}

/// <summary>
/// Stands in while no saves are open (before boot has opened them, or when they could not be read). Every call fails,
/// so progress is never accepted and then silently lost.
/// </summary>
public sealed class UnavailableSaveStore : ISaveStore
{
    private const string Message = "The saves on this computer could not be read.";
    private static SaveStoreException Error() => new(Message);
    /// <inheritdoc/>
    public Task<IReadOnlyList<SaveSlot>> ListSlotsAsync() => Task.FromException<IReadOnlyList<SaveSlot>>(Error());
    /// <inheritdoc/>
    public Task<SaveSlot> CreateSlotAsync(string character) => Task.FromException<SaveSlot>(Error());
    /// <inheritdoc/>
    public Task<SlotSnapshot?> GetSlotAsync(int slotId) => Task.FromException<SlotSnapshot?>(Error());
    /// <inheritdoc/>
    public Task<CommitResult> CommitAsync(int slotId, SlotCommit commit) => Task.FromResult(new CommitResult(CommitOutcome.Failed, null, Message));
    /// <inheritdoc/>
    public Task<bool> DeleteSlotAsync(int slotId) => Task.FromException<bool>(Error());
    /// <inheritdoc/>
    public Task<int> DeleteAllSlotsAsync() => Task.FromException<int>(Error());
    /// <inheritdoc/>
    public Task<Dictionary<string, string>> GetAccountDocsAsync() => Task.FromException<Dictionary<string, string>>(Error());
    /// <inheritdoc/>
    public Task PutAccountDocAsync(string key, string json) => Task.FromException(Error());
}

/// <summary>
/// Runs "read the slot, compute, commit" with the conflict rule: if another commit landed first,
/// the server returns the current slot and the computation runs again on it (at most 3 times).
/// </summary>
public static class SlotTransaction
{
    /// <summary>How many times a conflicted commit is recomputed before giving up.</summary>
    public const int MaxAttempts = 3;

    /// <summary>
    /// Loads <paramref name="slotId"/>, asks <paramref name="plan"/> for a commit (or a final answer
    /// without writing), commits, and repeats on a revision conflict. A missing slot returns
    /// <see cref="CommitOutcome.NotFound"/>; any other failure is returned as is.
    /// </summary>
    /// <param name="plan">Given the current slot, returns the commit to send, or null to stop without writing.</param>
    public static async Task<CommitResult> RunAsync(ISaveStore store, int slotId, Func<SlotSnapshot, SlotCommit?> plan)
    {
        SlotSnapshot? snapshot;
        try { snapshot = await store.GetSlotAsync(slotId).ConfigureAwait(false); }
        catch (SaveStoreException error) { return new CommitResult(error.NotSignedIn ? CommitOutcome.NotSignedIn : CommitOutcome.Failed, null, error.Message); }
        if (snapshot == null) return new CommitResult(CommitOutcome.NotFound, null, "The selected campaign no longer exists.");
        for (int attempt = 1; ; attempt++)
        {
            var commit = plan(snapshot);
            if (commit == null) return new CommitResult(CommitOutcome.Committed, snapshot);
            var result = await store.CommitAsync(slotId, commit).ConfigureAwait(false);
            if (result.Outcome != CommitOutcome.RevisionConflict || attempt >= MaxAttempts || result.Snapshot == null) return result;
            snapshot = result.Snapshot;
        }
    }
}

/// <summary>
/// In-memory store with the same commit rules as the server (ownership is implicit: one player).
/// Used by tests and by direct scene play in the editor. Thread-safe; commits run one at a time,
/// like the server's slot row lock.
/// </summary>
public sealed class InMemorySaveStore : ISaveStore
{
    private sealed class Slot
    {
        public SaveSlot Row = null!;
        public Dictionary<string, SlotDoc> Docs = new();
        public Dictionary<string, (string Kind, string Json)> Receipts = new();
    }
    private readonly Dictionary<int, Slot> _slots = new();
    private readonly Dictionary<string, string> _account = new();
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _nextId = 1;
    /// <summary>When true every call fails as if the service were unreachable (outage tests).</summary>
    public bool Offline { get; set; }

    private void ThrowIfOffline() { if (Offline) throw new SaveStoreException("The save service could not be reached."); }
    private static string Now() => DateTime.UtcNow.ToString("O");

    /// <summary>Everything one slot holds, so a persisting store can write it out and put it back.</summary>
    internal sealed record SlotState(SaveSlot Row, Dictionary<string, SlotDoc> Docs,
        Dictionary<string, (string Kind, string Json)> Receipts);

    /// <summary>The number the next new slot gets.</summary>
    internal int NextId { get { lock (_slots) return _nextId; } set { lock (_slots) _nextId = value; } }

    /// <summary>The ids of every slot held.</summary>
    internal int[] SlotIds { get { lock (_slots) return _slots.Keys.ToArray(); } }

    /// <summary>A copy of a slot's contents, or null when there is no such slot.</summary>
    internal SlotState? Capture(int slotId)
    {
        lock (_slots)
            return _slots.TryGetValue(slotId, out var s) ? new SlotState(s.Row, new(s.Docs), new(s.Receipts)) : null;
    }

    /// <summary>Puts a slot back as it was captured; null removes it.</summary>
    internal void Restore(int slotId, SlotState? state)
    {
        lock (_slots)
        {
            if (state == null) _slots.Remove(slotId);
            else _slots[slotId] = new Slot { Row = state.Row, Docs = new(state.Docs), Receipts = new(state.Receipts) };
        }
    }
    private static SlotSnapshot Snap(Slot s) => new(s.Row, new Dictionary<string, SlotDoc>(s.Docs));

    /// <inheritdoc/>
    public Task<IReadOnlyList<SaveSlot>> ListSlotsAsync()
    {
        ThrowIfOffline();
        lock (_slots) return Task.FromResult<IReadOnlyList<SaveSlot>>(_slots.Values.Select(s => s.Row).OrderByDescending(r => r.LastPlayed).ThenByDescending(r => r.Id).ToList());
    }

    /// <inheritdoc/>
    public Task<SaveSlot> CreateSlotAsync(string character)
    {
        ThrowIfOffline();
        lock (_slots)
        {
            var row = new SaveSlot(_nextId++, character, 1, 0, 0, Now(), Now(), 0);
            _slots[row.Id] = new Slot { Row = row };
            return Task.FromResult(row);
        }
    }

    /// <inheritdoc/>
    public Task<SlotSnapshot?> GetSlotAsync(int slotId)
    {
        ThrowIfOffline();
        lock (_slots) return Task.FromResult(_slots.TryGetValue(slotId, out var s) ? Snap(s) : null);
    }

    /// <inheritdoc/>
    public async Task<CommitResult> CommitAsync(int slotId, SlotCommit commit)
    {
        if (Offline) return new CommitResult(CommitOutcome.Failed, null, "The save service could not be reached.");
        await _lock.WaitAsync().ConfigureAwait(false);
        try
        {
            Slot? s;
            lock (_slots) _slots.TryGetValue(slotId, out s);
            if (s == null) return new CommitResult(CommitOutcome.NotFound);
            // Receipts are checked before the revision, as on the server.
            if (commit.Token != null && s.Receipts.TryGetValue(commit.Token, out var receipt))
                return receipt.Kind == commit.ReceiptKind && JsonEqual(receipt.Json, commit.ReceiptJson)
                    ? new CommitResult(CommitOutcome.AlreadyCommitted, Snap(s))
                    : new CommitResult(CommitOutcome.ReceiptMismatch, null, "This token was already used for a different result.");
            if (s.Row.Revision != commit.ExpectRevision) return new CommitResult(CommitOutcome.RevisionConflict, Snap(s));
            foreach (var doc in commit.Docs ?? Array.Empty<SlotDocWrite>())
                if (s.Docs.TryGetValue(doc.Key, out var old) && old.SchemaVersion > doc.SchemaVersion)
                    return new CommitResult(CommitOutcome.SchemaNewer, null, $"Document {doc.Key} was saved by a newer game version.");
            foreach (var doc in commit.Docs ?? Array.Empty<SlotDocWrite>()) s.Docs[doc.Key] = new SlotDoc(doc.SchemaVersion, doc.Json);
            s.Row = s.Row with
            {
                Character = commit.Character ?? s.Row.Character,
                CurrentLevel = Math.Max(s.Row.CurrentLevel, commit.LevelAtLeast ?? s.Row.CurrentLevel),
                TotalScore = s.Row.TotalScore + (commit.ScoreAdd ?? 0),
                Collectables = s.Row.Collectables + (commit.CollectablesAdd ?? 0),
                LastPlayed = Now(), Revision = s.Row.Revision + 1,
            };
            if (commit.Token != null) s.Receipts[commit.Token] = (commit.ReceiptKind ?? "", commit.ReceiptJson ?? "null");
            return new CommitResult(CommitOutcome.Committed, Snap(s));
        }
        finally { _lock.Release(); }
    }

    /// <summary>JSON equality by content (property order and spacing ignored), like PostgreSQL jsonb.</summary>
    private static bool JsonEqual(string? a, string? b) =>
        JsonNode.DeepEquals(JsonNode.Parse(a ?? "null"), JsonNode.Parse(b ?? "null"));

    /// <inheritdoc/>
    public Task<bool> DeleteSlotAsync(int slotId) { ThrowIfOffline(); lock (_slots) return Task.FromResult(_slots.Remove(slotId)); }

    /// <inheritdoc/>
    public Task<int> DeleteAllSlotsAsync() { ThrowIfOffline(); lock (_slots) { int n = _slots.Count; _slots.Clear(); return Task.FromResult(n); } }

    /// <inheritdoc/>
    public Task<Dictionary<string, string>> GetAccountDocsAsync() { ThrowIfOffline(); lock (_account) return Task.FromResult(new Dictionary<string, string>(_account)); }

    /// <inheritdoc/>
    public Task PutAccountDocAsync(string key, string json) { ThrowIfOffline(); lock (_account) _account[key] = json; return Task.CompletedTask; }
}

/// <summary>
/// The signed-in account's documents (settings, key bindings, prompt style, operative progression),
/// cached in memory after sign-in so synchronous callers can read them. Engine-free, so tests can
/// fill it directly. The runtime session manager loads and saves it through the store.
/// </summary>
public static class AccountDocs
{
    private static readonly Dictionary<string, string> Docs = new();
    /// <summary>True once the signed-in account's documents have been loaded.</summary>
    public static bool Loaded { get; private set; }

    /// <summary>The JSON of one document, or null when the account has none.</summary>
    public static string? Get(string key) { lock (Docs) return Docs.TryGetValue(key, out var json) ? json : null; }

    /// <summary>Stores one document in the cache (the caller sends it to the store).</summary>
    public static void Set(string key, string json) { lock (Docs) Docs[key] = json; }

    /// <summary>Replaces the whole cache with a freshly loaded account and marks it loaded.</summary>
    public static void ReplaceAll(IDictionary<string, string> docs)
    {
        lock (Docs) { Docs.Clear(); foreach (var (k, v) in docs) Docs[k] = v; Loaded = true; }
    }

    /// <summary>Forgets everything (sign-out).</summary>
    public static void Clear() { lock (Docs) { Docs.Clear(); Loaded = false; } }
}
