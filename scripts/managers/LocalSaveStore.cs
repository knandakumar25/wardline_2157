using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// The game's save store since 2026-12-16: every campaign slot and account document lives in one JSON file on this
/// computer (<c>user://saves/local/saves.json</c>). There is no sign-in, no network and no cloud copy.
/// <para>
/// It applies the same commit rules as the old server by delegating to an <see cref="InMemorySaveStore"/>, then writes the
/// whole state to disk after every change that succeeds. The file is written to a temporary name and moved over the old
/// one, so a crash during a write leaves the previous file intact. If the file cannot be read at start-up it is renamed
/// to <c>saves.json.corrupt</c> (never deleted) and the game starts with an empty store.
/// </para>
/// <para>
/// The file is signed with an HMAC (key shipped in the game), which shows accidental damage and casual edits, not a
/// determined cheat. Each write keeps the file before it as <c>saves.json.bak</c>; when the main file is unreadable or
/// its signature does not match, the backup is tried before the game gives up and starts empty.
/// </para>
/// </summary>
public sealed class LocalSaveStore : ISaveStore
{
    private readonly InMemorySaveStore _inner = new();
    private readonly string _path;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly Action<string> _log;

    /// <summary>Opens the store at <paramref name="path"/>, loading it if the file exists.</summary>
    /// <param name="path">Full operating-system path of the save file.</param>
    /// <param name="log">Where problems are reported; defaults to the Godot error log. Tests pass their own because the Godot log needs a running engine.</param>
    public LocalSaveStore(string path, Action<string>? log = null)
    {
        _path = path;
        _log = log ?? GD.PrintErr;
        Load();
    }

    /// <summary>Opens the store in the player's Godot user-data folder.</summary>
    /// <returns>The store at <c>user://saves/local/saves.json</c>.</returns>
    public static LocalSaveStore OpenDefault() =>
        new(ProjectSettings.GlobalizePath("user://saves/local/saves.json"));

    /// <summary>
    /// Reads the file into memory. A missing file means a new player. A file that cannot be read or whose signature is
    /// wrong is set aside as <c>.corrupt</c>, and the backup from the previous write is tried instead.
    /// </summary>
    private void Load()
    {
        if (!File.Exists(_path) && !File.Exists(_path + ".bak")) return;
        if (TryRead(_path)) return;
        if (File.Exists(_path))
        {
            _log($"LocalSaveStore: {_path} is damaged or was edited; keeping it as .corrupt and trying the backup.");
            try { File.Move(_path, _path + ".corrupt", overwrite: true); } catch (IOException) { /* leave it where it is */ }
        }
        if (!TryRead(_path + ".bak")) _log("LocalSaveStore: no usable backup; starting with an empty store.");
    }

    /// <summary>Reads and checks one signed file into the in-memory store; false when missing, unreadable or the signature is wrong.</summary>
    /// <param name="file">Full path of the file to read.</param>
    private bool TryRead(string file)
    {
        try
        {
            if (!File.Exists(file)) return false;
            var wrapper = JsonNode.Parse(File.ReadAllText(file))?.AsObject();
            string? data = wrapper?["data"]?.GetValue<string>();
            string? signature = wrapper?["hmac"]?.GetValue<string>();
            if (data == null || signature == null || !SignaturesMatch(Sign(data), signature)) return false;
            _inner.ImportJson(data);
            return true;
        }
        catch (Exception error) when (error is IOException or JsonException or InvalidOperationException or FormatException)
        {
            return false;
        }
    }

    /// <summary>HMAC-SHA256 of the saved text, base64. The key ships with the game, so this only reveals damage and casual edits.</summary>
    /// <param name="data">The exact text that is stored under <c>data</c>.</param>
    internal static string Sign(string data)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes("wardline-2157-local-saves-v1"));
        return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(data)));
    }

    /// <summary>Compares two signatures in constant time.</summary>
    private static bool SignaturesMatch(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));

    /// <summary>Writes the current state to disk through a temporary file. Failures are logged, never thrown into gameplay.</summary>
    private async Task SaveAsync()
    {
        await _writeLock.WaitAsync().ConfigureAwait(false);
        try
        {
            string data = _inner.ExportJson();
            string json = new JsonObject { ["hmac"] = Sign(data), ["data"] = data }.ToJsonString();
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            string temp = _path + ".tmp";
            await File.WriteAllTextAsync(temp, json).ConfigureAwait(false);
            // The file before this write becomes the backup; the new file replaces it.
            if (File.Exists(_path)) File.Copy(_path, _path + ".bak", overwrite: true);
            File.Move(temp, _path, overwrite: true);
        }
        catch (Exception error)
        {
            _log($"LocalSaveStore: could not write {_path} ({error.GetType().Name}).");
        }
        finally { _writeLock.Release(); }
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<SaveSlot>> ListSlotsAsync() => _inner.ListSlotsAsync();

    /// <inheritdoc/>
    public async Task<SaveSlot> CreateSlotAsync(string character)
    {
        var slot = await _inner.CreateSlotAsync(character).ConfigureAwait(false);
        await SaveAsync().ConfigureAwait(false);
        return slot;
    }

    /// <inheritdoc/>
    public Task<SlotSnapshot?> GetSlotAsync(int slotId) => _inner.GetSlotAsync(slotId);

    /// <inheritdoc/>
    public async Task<CommitResult> CommitAsync(int slotId, SlotCommit commit)
    {
        var result = await _inner.CommitAsync(slotId, commit).ConfigureAwait(false);
        if (result.Outcome == CommitOutcome.Committed) await SaveAsync().ConfigureAwait(false);
        return result;
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteSlotAsync(int slotId)
    {
        bool removed = await _inner.DeleteSlotAsync(slotId).ConfigureAwait(false);
        if (removed) await SaveAsync().ConfigureAwait(false);
        return removed;
    }

    /// <inheritdoc/>
    public async Task<int> DeleteAllSlotsAsync()
    {
        int count = await _inner.DeleteAllSlotsAsync().ConfigureAwait(false);
        if (count > 0) await SaveAsync().ConfigureAwait(false);
        return count;
    }

    /// <inheritdoc/>
    public Task<Dictionary<string, string>> GetAccountDocsAsync() => _inner.GetAccountDocsAsync();

    /// <inheritdoc/>
    public async Task PutAccountDocAsync(string key, string json)
    {
        await _inner.PutAccountDocAsync(key, json).ConfigureAwait(false);
        await SaveAsync().ConfigureAwait(false);
    }
}
