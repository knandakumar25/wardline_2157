#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SQLite;

/// <summary>
/// One player's save documents in a SQLite database (<c>axiom.db</c>), in place of a folder of JSON files.
/// A document is a row of <c>files(name, text, backup)</c>: <c>text</c> is the current copy and
/// <c>backup</c> the copy before the last write, the same pair a folder keeps as <c>name</c> and
/// <c>name.bak</c>. Every change is a single SQLite statement, so it is stored whole or not at all, and
/// the database runs in WAL mode with full syncing so a crash or power cut cannot corrupt earlier saves.
/// Signing, merging and cloud sync are unchanged: the text of each document is exactly what the folder held.
/// One connection is shared and every call takes a lock, so the class is safe to use from several threads.
/// </summary>
public sealed class SqliteSaveFiles : ISaveFiles, IDisposable
{
    /// <summary>File name of the database inside a player's save folder.</summary>
    public const string DatabaseFileName = "axiom.db";

    /// <summary>Version of the table layout, kept in the database's <c>user_version</c>; a higher one came from a newer game.</summary>
    private const int SchemaVersion = 1;

    private const string NewerGameMessage = "This save was made by a newer game version.";
    private const string Unreadable = "The saves on this computer could not be read.";
    private const string WriteFailed = "The save could not be written to this computer. Check the free space and retry.";
    private const string MigratedSuffix = ".migrated";

    private readonly object gate = new();
    private SQLiteConnection? db;

    /// <summary>
    /// Opens the player's save documents. The database is created if missing. When the database holds no
    /// documents yet and <paramref name="importFolder"/> has JSON saves from an older game, they are copied
    /// in one transaction, checked against the originals, and the old files are renamed to
    /// <c>*.migrated</c> (never deleted). If SQLite cannot be used, or the copy does not check out, the
    /// folder of files is returned instead, untouched, so the player keeps every save.
    /// </summary>
    /// <param name="databasePath">Full path of the database file.</param>
    /// <param name="importFolder">The folder of the older JSON saves, or null to import nothing.</param>
    /// <param name="log">Receives a one-line warning when the folder is used instead of the database.</param>
    /// <exception cref="SaveStoreException">The database was made by a newer game, so it must not be touched.</exception>
    public static ISaveFiles Open(string databasePath, string? importFolder = null, Action<string>? log = null)
    {
        SqliteSaveFiles? files = null;
        try
        {
            files = new SqliteSaveFiles(databasePath);
            if (importFolder != null) files.ImportFolder(importFolder);
            return files;
        }
        // A database from a newer game is never replaced by files, which would later overwrite newer progress.
        catch (SaveStoreException error) when (error.Message != NewerGameMessage)
        {
            files?.Dispose();
            // Nothing was lost: the old files are still where they were.
            log?.Invoke("SQLite could not be used for the saves; using the save files instead.");
            return new FolderSaveFiles(importFolder ?? Path.GetDirectoryName(databasePath)!);
        }
        catch (DllNotFoundException)
        {
            files?.Dispose();
            log?.Invoke("The SQLite library is missing on this platform; using the save files instead.");
            return new FolderSaveFiles(importFolder ?? Path.GetDirectoryName(databasePath)!);
        }
    }

    /// <summary>Opens or creates the database and its table.</summary>
    /// <exception cref="SaveStoreException">The database cannot be opened, or is from a newer game.</exception>
    public SqliteSaveFiles(string databasePath)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
            db = new SQLiteConnection(databasePath);
            db.ExecuteScalar<string>("PRAGMA journal_mode=WAL");
            // FULL makes a finished write survive a power cut, which matters more than speed for a few KB of save.
            db.Execute("PRAGMA synchronous=FULL");
            int version = db.ExecuteScalar<int>("PRAGMA user_version");
            if (version > SchemaVersion)
            {
                throw new SaveStoreException(NewerGameMessage);
            }
            db.Execute("CREATE TABLE IF NOT EXISTS files (name TEXT NOT NULL PRIMARY KEY, text TEXT, backup TEXT) WITHOUT ROWID");
            db.Execute("PRAGMA user_version=" + SchemaVersion);
        }
        catch (Exception error) when (error is SQLiteException or IOException or UnauthorizedAccessException)
        {
            db?.Dispose();
            db = null;
            throw new SaveStoreException(Unreadable);
        }
        catch (SaveStoreException)
        {
            db?.Dispose();
            db = null;
            throw;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Names() => Run(connection =>
        connection.QueryScalars<string>("SELECT name FROM files WHERE text IS NOT NULL OR backup IS NOT NULL"));

    /// <inheritdoc />
    public string? Read(string name, bool backup = false) => Run(connection =>
        connection.ExecuteScalar<string?>(backup ? "SELECT backup FROM files WHERE name = ?" : "SELECT text FROM files WHERE name = ?", name));

    /// <inheritdoc />
    /// <remarks>
    /// The old current copy moves to <c>backup</c> only when there was one, as a folder does: a document that
    /// has only a backup keeps it until a new current copy exists.
    /// </remarks>
    public void Write(string name, string text)
    {
        try
        {
            Run(connection => connection.Execute(
                "INSERT INTO files (name, text, backup) VALUES (?, ?, NULL) " +
                "ON CONFLICT(name) DO UPDATE SET backup = COALESCE(files.text, files.backup), text = excluded.text",
                name, text));
        }
        catch (SQLiteException)
        {
            throw new SaveStoreException(WriteFailed);
        }
    }

    /// <inheritdoc />
    public void Delete(string name)
    {
        try { Run(connection => connection.Execute("DELETE FROM files WHERE name = ?", name)); }
        catch (SQLiteException error) { throw new IOException(error.Message, error); }
    }

    /// <summary>Closes the database so its file, and the <c>-wal</c> and <c>-shm</c> files beside it, can be removed.</summary>
    public void Dispose()
    {
        lock (gate)
        {
            db?.Dispose();
            db = null;
        }
    }

    /// <summary>Runs one database call under the lock; fails clearly once the database is closed.</summary>
    private T Run<T>(Func<SQLiteConnection, T> call)
    {
        lock (gate)
        {
            if (db == null) throw new ObjectDisposedException(nameof(SqliteSaveFiles));
            return call(db);
        }
    }

    /// <summary>
    /// Copies an older folder of JSON save documents (current copy, backup and <c>.conflict</c> files) into
    /// an empty database. Does nothing when the database already has documents or the folder has none.
    /// </summary>
    /// <exception cref="SaveStoreException">The copy could not be stored or did not match the originals; the database is emptied again.</exception>
    private void ImportFolder(string folder)
    {
        if (!Directory.Exists(folder) || Names().Count > 0) return;
        var source = new FolderSaveFiles(folder);
        var names = source.Names()
            .Where(name => name.EndsWith(".json", StringComparison.Ordinal) ||
                           name.EndsWith(".json.conflict", StringComparison.Ordinal))
            .ToList();
        if (names.Count == 0) return;

        var copies = names.ToDictionary(name => name, name => (Text: source.Read(name), Backup: source.Read(name, true)));
        try
        {
            Run(connection =>
            {
                connection.RunInTransaction(() =>
                {
                    foreach (var (name, copy) in copies)
                        connection.Execute("INSERT INTO files (name, text, backup) VALUES (?, ?, ?)", name, copy.Text, copy.Backup);
                });
                return 0;
            });
            // Read everything back: the originals are only set aside once the copy is proven.
            foreach (var (name, copy) in copies)
                if (Read(name) != copy.Text || Read(name, true) != copy.Backup)
                    throw new SaveStoreException(Unreadable);
        }
        catch (Exception error) when (error is SQLiteException or SaveStoreException)
        {
            Run(connection => connection.Execute("DELETE FROM files"));
            throw error as SaveStoreException ?? new SaveStoreException(Unreadable);
        }

        foreach (string name in names)
            foreach (string suffix in new[] { "", ".bak" })
                SetAside(Path.Combine(folder, name + suffix));
    }

    /// <summary>Renames an imported file to <c>*.migrated</c>. A failure is harmless: the database already holds the data.</summary>
    private static void SetAside(string path)
    {
        try
        {
            if (!File.Exists(path)) return;
            string target = path + MigratedSuffix;
            if (File.Exists(target)) File.Delete(target);
            File.Move(path, target);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }
}
