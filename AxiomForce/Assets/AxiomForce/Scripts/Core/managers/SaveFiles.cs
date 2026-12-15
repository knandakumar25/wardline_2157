#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>
/// Where one player's save documents live on this computer. A document is a named block of text, such as
/// <c>slot_3.json</c>, <c>account.json</c> or <c>sync.json</c>. Each name holds a current copy and the copy
/// that was current before the last write (its backup). <see cref="LocalSaveStore"/> and
/// <see cref="CloudSaveSync"/> work only through this interface, so the documents can sit in a folder of
/// files (<see cref="FolderSaveFiles"/>) or in a database without changing the signing, merge or sync rules.
/// Implementations must be safe to call from several threads, and a write must be all-or-nothing.
/// </summary>
public interface ISaveFiles
{
    /// <summary>Every document name that has a current copy or a backup, counting names that are not saves.</summary>
    IReadOnlyList<string> Names();

    /// <summary>
    /// The current copy of a document, or its backup when <paramref name="backup"/> is true; null when there is none.
    /// </summary>
    string? Read(string name, bool backup = false);

    /// <summary>
    /// Replaces the current copy; the copy it replaces becomes the backup. After a failure the document is as it was.
    /// </summary>
    /// <exception cref="SaveStoreException">The text could not be stored.</exception>
    void Write(string name, string text);

    /// <summary>Removes both copies. The backup goes first, so it cannot bring the document back after a failure.</summary>
    /// <exception cref="IOException">The document could not be removed.</exception>
    void Delete(string name);
}

/// <summary>
/// Save documents as files in one folder: the current copy is <c>name</c>, the backup is <c>name.bak</c>.
/// A write goes to <c>name.tmp</c> first and is swapped in, so a crash cannot leave half a document.
/// </summary>
public sealed class FolderSaveFiles : ISaveFiles
{
    private const string WriteFailed = "The save could not be written to this computer. Check the free space and retry.";
    private readonly string folder;

    /// <summary>Uses the folder, creating it when missing.</summary>
    /// <exception cref="SaveStoreException">The folder cannot be created or used.</exception>
    public FolderSaveFiles(string folder)
    {
        this.folder = folder;
        try { Directory.CreateDirectory(folder); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new SaveStoreException("The saves on this computer could not be read.");
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Names() => Directory.GetFiles(folder)
        .Select(path => Path.GetFileName(path))
        .Where(name => !name.EndsWith(".tmp", StringComparison.Ordinal))
        .Select(name => name.EndsWith(".bak", StringComparison.Ordinal) ? name.Substring(0, name.Length - 4) : name)
        .Distinct().ToList();

    /// <inheritdoc />
    /// <remarks>Opened with sharing, so a cloud send can read while the store writes.</remarks>
    public string? Read(string name, bool backup = false)
    {
        string path = Path.Combine(folder, backup ? name + ".bak" : name);
        if (!File.Exists(path)) return null;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <inheritdoc />
    public void Write(string name, string text) => WriteText(Path.Combine(folder, name), text);

    /// <inheritdoc />
    public void Delete(string name)
    {
        string path = Path.Combine(folder, name);
        File.Delete(path + ".bak");
        File.Delete(path);
    }

    /// <summary>Writes beside the file, then swaps it in, keeping the file it replaces as <c>.bak</c>.</summary>
    internal static void WriteText(string path, string content)
    {
        try
        {
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, content);
            if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
            else File.Move(temporary, path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new SaveStoreException(WriteFailed);
        }
    }
}
