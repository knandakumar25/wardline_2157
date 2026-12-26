using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Godot;
using FileAccess = Godot.FileAccess;

namespace Wardline;

/// <summary>
/// The game's save store: every campaign slot and account document in one JSON file on this computer
/// (user://saves/local/saves.json). It applies the commit rules of <see cref="InMemorySaveStore"/> and
/// writes the whole state after every change that succeeds, through a temporary file, keeping the
/// previous write as .bak. A file that cannot be read is renamed to .corrupt, never deleted.
/// The file is <c>{"hmac": base64, "data": text}</c>, signed with a key shipped in the game, which shows
/// damage and casual edits, not a determined cheat.
/// </summary>
public sealed class LocalSaveStore : SaveStore
{
    private const string SigningKey = "wardline-2157-local-saves-v1";

    private InMemorySaveStore _inner = new();
    private readonly string _path;
    private readonly Action<string> _log;

    /// <summary>
    /// Opens the store at <paramref name="path"/> (an OS or user:// path), loading it if the file exists.
    /// <paramref name="log"/> receives problem messages; it defaults to the engine error log.
    /// </summary>
    public LocalSaveStore(string path = "", Action<string> log = null)
    {
        _path = path;
        _log = log ?? (message => GD.PushError(message));
        if (path.Length > 0)
            Load();
    }

    /// <summary>Opens the store in the player's Godot user-data folder.</summary>
    public static LocalSaveStore OpenDefault() => new(ProjectSettings.GlobalizePath("user://saves/local/saves.json"));

    /// <summary>
    /// Reads the file into memory. A missing file means a new player. A damaged file is set aside as
    /// .corrupt and the backup from the previous write is tried instead.
    /// </summary>
    private void Load()
    {
        if (!FileAccess.FileExists(_path) && !FileAccess.FileExists(_path + ".bak"))
            return;
        if (TryRead(_path))
            return;
        if (FileAccess.FileExists(_path))
        {
            _log($"LocalSaveStore: {_path} is damaged or was edited; keeping it as .corrupt and trying the backup.");
            // Replaces an existing .corrupt; on failure the file stays where it is.
            DirAccess.RenameAbsolute(_path, _path + ".corrupt");
        }
        if (!TryRead(_path + ".bak"))
            _log("LocalSaveStore: no usable backup; starting with an empty store.");
    }

    /// <summary>Reads and checks one signed file; false when missing, unreadable or wrongly signed.</summary>
    private bool TryRead(string file)
    {
        if (!FileAccess.FileExists(file))
            return false;
        var parser = new Json();
        if (parser.Parse(FileAccess.GetFileAsString(file)) != Error.Ok || parser.Data.VariantType != Variant.Type.Dictionary)
            return false;
        var wrapper = parser.Data.AsGodotDictionary();
        if (!wrapper.TryGetValue("data", out Variant data) || data.VariantType != Variant.Type.String
            || !wrapper.TryGetValue("hmac", out Variant hmac) || hmac.VariantType != Variant.Type.String)
            return false;
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(SignData(data.AsString())), Encoding.UTF8.GetBytes(hmac.AsString())))
            return false;
        return _inner.ImportJson(data.AsString());
    }

    /// <summary>HMAC-SHA256 of the saved text, base64.</summary>
    public static string SignData(string data) =>
        Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(SigningKey), Encoding.UTF8.GetBytes(data)));

    /// <summary>Writes the current state through a temporary file. Failures are logged, never thrown into gameplay.</summary>
    private void Save()
    {
        string data = _inner.ExportJson();
        string json = Json.Stringify(new Godot.Collections.Dictionary { { "hmac", SignData(data) }, { "data", data } });
        string directory = _path.GetBaseDir();
        if (DirAccess.MakeDirRecursiveAbsolute(directory) != Error.Ok && !DirAccess.DirExistsAbsolute(directory))
        {
            _log($"LocalSaveStore: could not write {_path} (no folder).");
            return;
        }
        string temp = _path + ".tmp";
        using (FileAccess handle = FileAccess.Open(temp, FileAccess.ModeFlags.Write))
        {
            if (handle == null)
            {
                _log($"LocalSaveStore: could not write {_path} ({FileAccess.GetOpenError()}).");
                return;
            }
            handle.StoreString(json);
        }
        // The file before this write becomes the backup; the new file replaces it.
        if (FileAccess.FileExists(_path))
            DirAccess.CopyAbsolute(_path, _path + ".bak");
        if (DirAccess.RenameAbsolute(temp, _path) != Error.Ok)
            _log($"LocalSaveStore: could not replace {_path}.");
    }

    /// <summary>The whole store as text, which is what cloud saves hold.</summary>
    public string ExportData() => _inner.ExportJson();

    /// <summary>
    /// Replaces everything with <paramref name="data"/> (a cloud copy) and saves, keeping the old file as
    /// .before-cloud. Returns false, changing nothing, when the text is not a save.
    /// </summary>
    public bool ReplaceData(string data)
    {
        if (!new InMemorySaveStore().ImportJson(data))
            return false;
        if (FileAccess.FileExists(_path))
            DirAccess.CopyAbsolute(_path, _path + ".before-cloud");
        _inner.ImportJson(data);
        Save();
        return true;
    }

    /// <summary>Erases every save on this computer, with all the copies beside it (account deletion).</summary>
    public void Wipe()
    {
        _inner = new InMemorySaveStore();
        foreach (string suffix in new[] { "", ".bak", ".tmp", ".corrupt", ".before-cloud", ".before-cloud-test" })
        {
            if (FileAccess.FileExists(_path + suffix))
                DirAccess.RemoveAbsolute(_path + suffix);
        }
    }

    /// <summary>The slots, most recently played first.</summary>
    public override List<SaveSlot> ListSlots() => _inner.ListSlots();

    /// <summary>Creates a slot and saves.</summary>
    public override SaveSlot CreateSlot(string character)
    {
        SaveSlot slot = _inner.CreateSlot(character);
        Save();
        return slot;
    }

    /// <summary>A slot with its documents, or null.</summary>
    public override SlotSnapshot GetSlot(int slotId) => _inner.GetSlot(slotId);

    /// <summary>Applies a commit and saves when it was applied.</summary>
    public override CommitResult Commit(int slotId, SlotCommit request)
    {
        CommitResult result = _inner.Commit(slotId, request);
        if (result.Outcome == CommitOutcome.Committed)
            Save();
        return result;
    }

    /// <summary>Deletes one slot and saves; false when it did not exist.</summary>
    public override bool DeleteSlot(int slotId)
    {
        bool removed = _inner.DeleteSlot(slotId);
        if (removed)
            Save();
        return removed;
    }

    /// <summary>Deletes every slot and saves; returns how many were deleted.</summary>
    public override int DeleteAllSlots()
    {
        int count = _inner.DeleteAllSlots();
        if (count > 0)
            Save();
        return count;
    }

    /// <summary>The account documents as key to JSON text.</summary>
    public override Dictionary<string, string> GetAccountDocs() => _inner.GetAccountDocs();

    /// <summary>Replaces one account document and saves.</summary>
    public override void PutAccountDoc(string key, string json)
    {
        _inner.PutAccountDoc(key, json);
        Save();
    }
}
