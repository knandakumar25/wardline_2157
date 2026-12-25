using System.Collections.Generic;
using Godot;

namespace Wardline;

/// <summary>
/// Per-account save storage contract and the plain data types it passes around. The game calculates
/// rewards and world state; a store keeps them per account with all-or-nothing commits, retry-safe
/// receipts and revision conflicts. Every method is synchronous: the stores are local files.
/// A read that fails (only a test store set offline) returns null or an empty result and records the
/// reason in <see cref="LastError"/>; commits report failure through <see cref="CommitResult"/>.
/// </summary>
public abstract class SaveStore
{
    /// <summary>What happened to a commit.</summary>
    public enum CommitOutcome
    {
        Committed,
        AlreadyCommitted,
        RevisionConflict,
        ReceiptMismatch,
        SchemaNewer,
        NotFound,
        NotSignedIn,
        Failed,
    }

    /// <summary>One campaign save slot as it is stored.</summary>
    public sealed class SaveSlot
    {
        public int Id;
        public string Character = "";
        public int CurrentLevel = 1;
        public int TotalScore;
        public int Collectables;
        public string CreatedAt = "";
        public string LastPlayed = "";
        public int Revision;

        /// <summary>Returns an independent copy, so a snapshot never shares state with the store.</summary>
        public SaveSlot Duplicate() => (SaveSlot)MemberwiseClone();

        /// <summary>Converts to the file format (PascalCase keys).</summary>
        public Godot.Collections.Dictionary ToFile() => new()
        {
            { "Id", Id }, { "Character", Character }, { "CurrentLevel", CurrentLevel }, { "TotalScore", TotalScore },
            { "Collectables", Collectables }, { "CreatedAt", CreatedAt }, { "LastPlayed", LastPlayed }, { "Revision", Revision },
        };

        /// <summary>Builds a slot from the file format; missing fields fall back to defaults.</summary>
        public static SaveSlot FromFile(Godot.Collections.Dictionary row)
        {
            int Number(string key, int fallback) => row.TryGetValue(key, out Variant value) ? value.AsInt32() : fallback;
            string Text(string key) => row.TryGetValue(key, out Variant value) ? value.AsString() : "";
            return new SaveSlot
            {
                Id = Number("Id", 0), Character = Text("Character"), CurrentLevel = Number("CurrentLevel", 1),
                TotalScore = Number("TotalScore", 0), Collectables = Number("Collectables", 0),
                CreatedAt = Text("CreatedAt"), LastPlayed = Text("LastPlayed"), Revision = Number("Revision", 0),
            };
        }
    }

    /// <summary>One stored document of a slot: its schema version and JSON text.</summary>
    public sealed record SlotDoc(int SchemaVersion = 1, string Json = "");

    /// <summary>A slot with every document it holds (keys "world", "world:&lt;city&gt;", "progression").</summary>
    public sealed class SlotSnapshot
    {
        public SaveSlot Slot;
        public Dictionary<string, SlotDoc> Docs = new();

        /// <summary>The JSON of one document, or "" when the slot has none; see <see cref="HasDoc"/>.</summary>
        public string Json(string key) => Docs.TryGetValue(key, out SlotDoc doc) ? doc.Json : "";

        /// <summary>True when the slot holds a document under <paramref name="key"/>.</summary>
        public bool HasDoc(string key) => Docs.ContainsKey(key);
    }

    /// <summary>One document to write in a commit.</summary>
    public sealed record SlotDocWrite(string Key, string Json, int SchemaVersion = 1);

    /// <summary>
    /// One all-or-nothing write to a slot. <see cref="ExpectRevision"/> is the revision that was read; a
    /// <see cref="Token"/> with its receipt makes the commit safe to retry. Unset fields ("" or -1) are not applied.
    /// </summary>
    public sealed class SlotCommit
    {
        public int ExpectRevision;
        /// <summary>Retry token; "" for none.</summary>
        public string Token = "";
        public string ReceiptKind = "";
        /// <summary>Receipt JSON text; "" for none (stored as "null").</summary>
        public string ReceiptJson = "";
        /// <summary>New active character; "" keeps the current one.</summary>
        public string Character = "";
        /// <summary>Raises the current level to at least this value; -1 leaves it alone.</summary>
        public int LevelAtLeast = -1;
        public int ScoreAdd;
        public int CollectablesAdd;
        public List<SlotDocWrite> Docs = new();

        /// <summary>Creates a commit expecting <paramref name="expectRevision"/>.</summary>
        public SlotCommit(int expectRevision = 0) => ExpectRevision = expectRevision;
    }

    /// <summary>A commit's outcome and, where the store sent one, the slot as it now stands.</summary>
    public sealed record CommitResult(CommitOutcome Outcome = CommitOutcome.Failed, SlotSnapshot Snapshot = null, string Error = "");

    /// <summary>Why the last failed read failed ("" when none has). Set by stores that can fail.</summary>
    public string LastError = "";

    /// <summary>True when the failed read was because the player is not signed in.</summary>
    public bool LastErrorNotSignedIn;

    private static SaveStore _current;

    /// <summary>The active store: the local file store unless a test installed another. Set null to clear.</summary>
    public static SaveStore Current
    {
        get => _current ??= LocalSaveStore.OpenDefault();
        set => _current = value;
    }

    /// <summary>The player's slots, most recently played first.</summary>
    public abstract List<SaveSlot> ListSlots();

    /// <summary>Creates a slot starting with the given operative; null when it failed.</summary>
    public abstract SaveSlot CreateSlot(string character);

    /// <summary>A slot with its documents, or null when it does not exist or the read failed.</summary>
    public abstract SlotSnapshot GetSlot(int slotId);

    /// <summary>Applies one all-or-nothing commit.</summary>
    public abstract CommitResult Commit(int slotId, SlotCommit request);

    /// <summary>Deletes one slot; false when it did not exist.</summary>
    public abstract bool DeleteSlot(int slotId);

    /// <summary>Deletes all of the player's slots and returns how many.</summary>
    public abstract int DeleteAllSlots();

    /// <summary>The account documents (settings, key bindings and so on) as key to JSON text.</summary>
    public abstract Dictionary<string, string> GetAccountDocs();

    /// <summary>Replaces one account document.</summary>
    public abstract void PutAccountDoc(string key, string json);
}
