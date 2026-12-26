using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// In-memory store with the commit rules of the old server (ownership is implicit: one player). Used
/// by tests, by direct scene play, and as the engine of <see cref="LocalSaveStore"/>.
/// </summary>
public class InMemorySaveStore : SaveStore
{
    /// <summary>One campaign slot with its documents and commit receipts.</summary>
    private sealed class Slot
    {
        public SaveSlot Row;
        public readonly OrderedDictionary<string, SlotDoc> Docs = new();
        public readonly OrderedDictionary<string, (string Kind, string Json)> Receipts = new();
    }

    private OrderedDictionary<int, Slot> _slots = new();
    private OrderedDictionary<string, string> _account = new();
    private int _nextId = 1;

    /// <summary>When true every call fails as if the service were unreachable (outage tests).</summary>
    public bool Offline;

    /// <summary>Records the outage reason and returns true when the store is offline.</summary>
    private bool FailIfOffline()
    {
        if (Offline)
        {
            LastError = "The save service could not be reached.";
            LastErrorNotSignedIn = false;
        }
        return Offline;
    }

    /// <summary>A sortable UTC timestamp with millisecond precision, so commits in the same second still order.</summary>
    private static string Now()
    {
        double unix = Time.GetUnixTimeFromSystem();
        return $"{Time.GetDatetimeStringFromUnixTime((long)unix)}.{(int)(unix % 1.0 * 1000.0):D3}Z";
    }

    /// <summary>Copies a slot so callers never share state with the store.</summary>
    private static SlotSnapshot Snap(Slot slot) => new()
    {
        Slot = slot.Row.Duplicate(),
        Docs = new Dictionary<string, SlotDoc>(slot.Docs),
    };

    /// <summary>The slots, most recently played first (ties broken by newest id).</summary>
    public override List<SaveSlot> ListSlots() => FailIfOffline()
        ? new List<SaveSlot>()
        : _slots.Values.Select(slot => slot.Row.Duplicate())
            .OrderByDescending(row => row.LastPlayed, StringComparer.Ordinal)
            .ThenByDescending(row => row.Id)
            .ToList();

    /// <summary>Creates a slot starting with the given operative.</summary>
    public override SaveSlot CreateSlot(string character)
    {
        if (FailIfOffline())
            return null;
        string stamp = Now();
        var row = new SaveSlot { Id = _nextId++, Character = character, CreatedAt = stamp, LastPlayed = stamp };
        _slots[row.Id] = new Slot { Row = row };
        return row.Duplicate();
    }

    /// <summary>A slot with its documents, or null when it does not exist.</summary>
    public override SlotSnapshot GetSlot(int slotId)
    {
        if (FailIfOffline())
            return null;
        return _slots.TryGetValue(slotId, out Slot slot) ? Snap(slot) : null;
    }

    /// <summary>
    /// Applies one all-or-nothing commit using the server's rules: receipt check first, then the
    /// revision check, then the schema check, then every change at once.
    /// </summary>
    public override CommitResult Commit(int slotId, SlotCommit request)
    {
        if (Offline)
            return new CommitResult(CommitOutcome.Failed, null, "The save service could not be reached.");
        if (!_slots.TryGetValue(slotId, out Slot slot))
            return new CommitResult(CommitOutcome.NotFound);
        if (request.Token.Length > 0 && slot.Receipts.TryGetValue(request.Token, out var receipt))
        {
            if (receipt.Kind == request.ReceiptKind && JsonEqual(receipt.Json, request.ReceiptJson))
                return new CommitResult(CommitOutcome.AlreadyCommitted, Snap(slot));
            return new CommitResult(CommitOutcome.ReceiptMismatch, null, "This token was already used for a different result.");
        }
        if (slot.Row.Revision != request.ExpectRevision)
            return new CommitResult(CommitOutcome.RevisionConflict, Snap(slot));
        foreach (SlotDocWrite write in request.Docs)
        {
            if (slot.Docs.TryGetValue(write.Key, out SlotDoc stored) && stored.SchemaVersion > write.SchemaVersion)
                return new CommitResult(CommitOutcome.SchemaNewer, null, $"Document {write.Key} was saved by a newer game version.");
        }
        foreach (SlotDocWrite write in request.Docs)
            slot.Docs[write.Key] = new SlotDoc(write.SchemaVersion, write.Json);
        if (request.Character.Length > 0)
            slot.Row.Character = request.Character;
        if (request.LevelAtLeast >= 0)
            slot.Row.CurrentLevel = Math.Max(slot.Row.CurrentLevel, request.LevelAtLeast);
        slot.Row.TotalScore += request.ScoreAdd;
        slot.Row.Collectables += request.CollectablesAdd;
        slot.Row.LastPlayed = Now();
        slot.Row.Revision += 1;
        if (request.Token.Length > 0)
            slot.Receipts[request.Token] = (request.ReceiptKind, request.ReceiptJson.Length > 0 ? request.ReceiptJson : "null");
        return new CommitResult(CommitOutcome.Committed, Snap(slot));
    }

    /// <summary>
    /// Serialises every slot, receipt and account document to one JSON text. It goes through Godot's
    /// JSON writer, so the text matches what the GDScript version wrote and existing signatures hold.
    /// </summary>
    public string ExportJson()
    {
        var slots = new Godot.Collections.Array();
        foreach (Slot slot in _slots.Values)
        {
            var docs = new Godot.Collections.Dictionary();
            foreach (var (key, doc) in slot.Docs)
                docs[key] = new Godot.Collections.Dictionary { { "SchemaVersion", doc.SchemaVersion }, { "Json", doc.Json } };
            var receipts = new Godot.Collections.Dictionary();
            foreach (var (token, value) in slot.Receipts)
                receipts[token] = new Godot.Collections.Array { value.Kind, value.Json };
            slots.Add(new Godot.Collections.Dictionary { { "Row", slot.Row.ToFile() }, { "Docs", docs }, { "Receipts", receipts } });
        }
        var account = new Godot.Collections.Dictionary();
        foreach (var (key, json) in _account)
            account[key] = json;
        return Godot.Json.Stringify(new Godot.Collections.Dictionary { { "NextId", _nextId }, { "Slots", slots }, { "Account", account } });
    }

    /// <summary>
    /// Replaces the store's contents with a text made by <see cref="ExportJson"/>. Returns false, leaving
    /// the store unchanged, when the text is not valid.
    /// </summary>
    public bool ImportJson(string json)
    {
        var parser = new Godot.Json();
        if (parser.Parse(json) != Error.Ok || parser.Data.VariantType != Variant.Type.Dictionary)
            return false;
        var file = parser.Data.AsGodotDictionary();
        var slots = new OrderedDictionary<int, Slot>();
        int nextId = file.TryGetValue("NextId", out Variant next) ? Math.Max(1, next.AsInt32()) : 1;
        if (file.TryGetValue("Slots", out Variant list))
        {
            foreach (Variant item in list.AsGodotArray())
            {
                if (item.VariantType != Variant.Type.Dictionary)
                    return false;
                var entry = item.AsGodotDictionary();
                if (!entry.TryGetValue("Row", out Variant row) || row.VariantType != Variant.Type.Dictionary)
                    return false;
                var slot = new Slot { Row = SaveSlot.FromFile(row.AsGodotDictionary()) };
                if (entry.TryGetValue("Docs", out Variant docs))
                {
                    foreach (var (key, value) in docs.AsGodotDictionary())
                    {
                        var doc = value.AsGodotDictionary();
                        slot.Docs[key.AsString()] = new SlotDoc(
                            doc.TryGetValue("SchemaVersion", out Variant version) ? version.AsInt32() : 1,
                            doc.TryGetValue("Json", out Variant text) ? text.AsString() : "");
                    }
                }
                if (entry.TryGetValue("Receipts", out Variant receipts))
                {
                    foreach (var (token, value) in receipts.AsGodotDictionary())
                    {
                        var pair = value.AsGodotArray();
                        if (pair.Count < 2)
                            return false;
                        slot.Receipts[token.AsString()] = (pair[0].AsString(), pair[1].AsString());
                    }
                }
                slots[slot.Row.Id] = slot;
                nextId = Math.Max(nextId, slot.Row.Id + 1);
            }
        }
        _slots = slots;
        _nextId = nextId;
        _account = new OrderedDictionary<string, string>();
        if (file.TryGetValue("Account", out Variant account))
        {
            foreach (var (key, value) in account.AsGodotDictionary())
                _account[key.AsString()] = value.AsString();
        }
        return true;
    }

    /// <summary>JSON equality by content: property order and spacing are ignored.</summary>
    private static bool JsonEqual(string a, string b) => Canonical(a) == Canonical(b);

    /// <summary>Rewrites JSON text with sorted keys; invalid or empty text becomes "null".</summary>
    private static string Canonical(string text)
    {
        var parser = new Godot.Json();
        return text.Length > 0 && parser.Parse(text) == Error.Ok ? Godot.Json.Stringify(parser.Data) : "null";
    }

    /// <summary>Deletes one slot; false when it did not exist.</summary>
    public override bool DeleteSlot(int slotId) => !FailIfOffline() && _slots.Remove(slotId);

    /// <summary>Deletes all of the player's slots and returns how many.</summary>
    public override int DeleteAllSlots()
    {
        if (FailIfOffline())
            return 0;
        int count = _slots.Count;
        _slots.Clear();
        return count;
    }

    /// <summary>The account documents as key to JSON text.</summary>
    public override Dictionary<string, string> GetAccountDocs() =>
        FailIfOffline() ? new Dictionary<string, string>() : new Dictionary<string, string>(_account);

    /// <summary>Replaces one account document.</summary>
    public override void PutAccountDoc(string key, string json)
    {
        if (!FailIfOffline())
            _account[key] = json;
    }
}
