#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using SQLite;

/// <summary>
/// The SQLite home of the save documents: the same document rules as a folder of files (current copy plus
/// backup), saves that survive a restart, a one-time import of older JSON saves, refusal of a newer game's
/// database, a fallback to files when SQLite is unusable, and cloud sync running on top of it.
/// Each test uses its own temporary folder, as <c>LocalSaveStoreTests</c> does.
/// </summary>
public sealed class SqliteSaveFilesTests
{
    /// <summary>Cloud files in memory, as in <c>CloudSaveSyncTests</c>.</summary>
    private sealed class FakeCloud : ICloudFiles
    {
        public readonly Dictionary<string, string> Files = new();

        public Task<IReadOnlyList<string>?> ListAsync() => Task.FromResult<IReadOnlyList<string>?>(Files.Keys.ToArray());

        public Task<(bool Ok, string? Text)> ReadAsync(string name) =>
            Task.FromResult<(bool, string?)>((true, Files.GetValueOrDefault(name)));

        public Task<bool> WriteAsync(string name, string text)
        {
            Files[name] = text;
            return Task.FromResult(true);
        }

        public Task<bool> DeleteAsync(string name)
        {
            Files.Remove(name);
            return Task.FromResult(true);
        }
    }

    private string folder = "";
    /// <summary>Every database a test opened, closed at the end so the folder can be deleted.</summary>
    private readonly List<ISaveFiles> opened = new();

    /// <summary>A fresh, not yet created folder for the player's saves.</summary>
    [SetUp]
    public void CreateFolder() => folder = Path.Combine(Path.GetTempPath(), "axiom-sqlite-saves-" + Guid.NewGuid());

    /// <summary>Closes every database the test opened, then removes the folder with its database and WAL files.</summary>
    [TearDown]
    public void DeleteFolder()
    {
        foreach (var files in opened) Close(files);
        opened.Clear();
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }

    private string DatabasePath => Path.Combine(folder, SqliteSaveFiles.DatabaseFileName);

    /// <summary>Opens the player's database, as the game does after a restart.</summary>
    private ISaveFiles Open(string? import = null, Action<string>? log = null)
    {
        var files = SqliteSaveFiles.Open(DatabasePath, import, log);
        opened.Add(files);
        return files;
    }

    private static void Close(ISaveFiles files) => (files as IDisposable)?.Dispose();

    /// <summary>Commits one level of progress and returns the result.</summary>
    private static CommitResult Advance(ISaveStore store, int id, long revision, int level) =>
        store.CommitAsync(id, new SlotCommit(revision, LevelAtLeast: level, ScoreAdd: 100,
            Docs: new[] { new SlotDocWrite("world", "{\"at\":" + level + "}", 2) })).Result;

    /// <summary>A write keeps the copy it replaces as the backup, and a delete removes both.</summary>
    [Test]
    public void AWriteKeepsTheEarlierCopyAsTheBackupAndADeleteRemovesBoth()
    {
        var files = Open();
        files.Write("slot_1.json", "first");
        Assert.That(files.Read("slot_1.json", backup: true), Is.Null, "nothing to back up yet");
        files.Write("slot_1.json", "second");
        Assert.That(files.Read("slot_1.json"), Is.EqualTo("second"));
        Assert.That(files.Read("slot_1.json", backup: true), Is.EqualTo("first"));
        Assert.That(files.Names(), Is.EqualTo(new[] { "slot_1.json" }));

        files.Delete("slot_1.json");
        Assert.That(files.Names(), Is.Empty);
        Assert.That(files.Read("slot_1.json"), Is.Null);
        Assert.That(files.Read("slot_1.json", backup: true), Is.Null);
        Close(files);
    }

    /// <summary>Progress, receipts and account settings are all still there after the database is closed and reopened.</summary>
    [Test]
    public void ProgressSurvivesARestart()
    {
        var store = new LocalSaveStore(Open());
        var slot = store.CreateSlotAsync("cyber_shogun").Result;
        Assert.That(Advance(store, slot.Id, 0, 2).Outcome, Is.EqualTo(CommitOutcome.Committed));
        store.PutAccountDocAsync("user_settings", "{\"volume\":3}").Wait();

        var again = new LocalSaveStore(Open());
        var snapshot = again.GetSlotAsync(slot.Id).Result!;
        Assert.That((snapshot.Slot.CurrentLevel, snapshot.Slot.TotalScore, snapshot.Slot.Revision), Is.EqualTo((2, 100L, 1L)));
        Assert.That(snapshot.Docs["world"], Is.EqualTo(new SlotDoc(2, "{\"at\":2}")));
        Assert.That(again.GetAccountDocsAsync().Result["user_settings"], Is.EqualTo("{\"volume\":3}"));
    }

    /// <summary>A current copy that is damaged is replaced in memory by the backup, not trusted.</summary>
    [Test]
    public void ADamagedSaveFallsBackToTheOneBefore()
    {
        var files = Open();
        var store = new LocalSaveStore(files);
        var slot = store.CreateSlotAsync("cyber_shogun").Result;
        Advance(store, slot.Id, 0, 2);
        Advance(store, slot.Id, 1, 3);
        files.Write($"slot_{slot.Id}.json", "{ not json");

        var again = new LocalSaveStore(files);
        Assert.That(again.GetSlotAsync(slot.Id).Result!.Slot.CurrentLevel, Is.EqualTo(3),
            "the damaged copy is skipped and the backup, the state before the damage, is read");
    }

    /// <summary>Old JSON saves are copied in once, set aside as <c>.migrated</c> and never deleted.</summary>
    [Test]
    public void OlderJsonSavesAreImportedOnceAndSetAside()
    {
        var old = new LocalSaveStore(folder);
        var slot = old.CreateSlotAsync("cyber_shogun").Result;
        Advance(old, slot.Id, 0, 4);
        old.PutAccountDocAsync("user_settings", "{\"volume\":7}").Wait();
        string slotFile = Path.Combine(folder, $"slot_{slot.Id}.json");
        string original = File.ReadAllText(slotFile);

        var files = Open(folder);
        var store = new LocalSaveStore(files);
        Assert.That(store.GetSlotAsync(slot.Id).Result!.Slot.CurrentLevel, Is.EqualTo(4));
        Assert.That(store.GetAccountDocsAsync().Result["user_settings"], Is.EqualTo("{\"volume\":7}"));
        Assert.That(files.Read($"slot_{slot.Id}.json"), Is.EqualTo(original), "the signed text is carried over unchanged");
        Assert.That(File.Exists(slotFile), Is.False);
        Assert.That(File.ReadAllText(slotFile + ".migrated"), Is.EqualTo(original));
        Close(files);

        // A file that appears later is not imported again: the database now holds the saves.
        File.WriteAllText(slotFile, "stray");
        var second = Open(folder);
        Assert.That(second.Read($"slot_{slot.Id}.json"), Is.EqualTo(original));
        Close(second);
    }

    /// <summary>A database written by a newer game is refused and is not replaced by the older files.</summary>
    [Test]
    public void ADatabaseFromANewerGameIsRefusedAndLeftAlone()
    {
        Directory.CreateDirectory(folder);
        using (var db = new SQLiteConnection(DatabasePath))
            db.Execute("PRAGMA user_version=99");
        new LocalSaveStore(folder).CreateSlotAsync("cyber_shogun").Wait();

        Assert.Throws<SaveStoreException>(() => Open(folder));
        Assert.That(File.Exists(Path.Combine(folder, "slot_1.json")), Is.True, "older files were not set aside");
    }

    /// <summary>If the database file cannot be used, the player's JSON files are used and a warning is logged.</summary>
    [Test]
    public void AnUnusableDatabaseFallsBackToTheSaveFiles()
    {
        var old = new LocalSaveStore(folder);
        var slot = old.CreateSlotAsync("cyber_shogun").Result;
        Advance(old, slot.Id, 0, 2);
        File.WriteAllText(DatabasePath, "this is not a database file at all, just text that is long enough");
        var warnings = new List<string>();

        var files = Open(folder, warnings.Add);

        Assert.That(files, Is.InstanceOf<FolderSaveFiles>());
        Assert.That(warnings, Has.Count.EqualTo(1));
        Assert.That(new LocalSaveStore(files).GetSlotAsync(slot.Id).Result!.Slot.CurrentLevel, Is.EqualTo(2));
    }

    /// <summary>Closing the database lets the player's folder be deleted, as the delete-my-data flow needs.</summary>
    [Test]
    public void ClosingTheDatabaseLetsTheFolderBeDeleted()
    {
        var files = Open();
        files.Write("account.json", "x");
        Close(files);
        Assert.DoesNotThrow(() => Directory.Delete(folder, true));
    }

    /// <summary>Cloud sync works the same on top of the database: a campaign made on one computer reaches another.</summary>
    [Test]
    public void ACampaignReachesAnotherComputerThroughTheCloud()
    {
        var cloud = new FakeCloud();
        string a = Path.Combine(folder, "a"), b = Path.Combine(folder, "b");
        var first = new SyncedSaveStore(() => SqliteSaveFiles.Open(Path.Combine(a, SqliteSaveFiles.DatabaseFileName)), cloud);
        var slot = first.CreateSlotAsync("cyber_shogun").Result;
        Advance(first, slot.Id, 0, 3);
        first.Settled.Wait();
        first.Dispose();
        Assert.That(cloud.Files.Keys, Does.Contain($"slot_{slot.Id}.json"));

        var second = new SyncedSaveStore(() => SqliteSaveFiles.Open(Path.Combine(b, SqliteSaveFiles.DatabaseFileName)), cloud);
        Assert.That(second.GetSlotAsync(slot.Id).Result!.Slot.CurrentLevel, Is.EqualTo(3));
        second.Settled.Wait();
        second.Dispose();
    }
}
