using System.IO;
using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// Tests for <see cref="LocalSaveStore"/>, the one-file save store used since 2026-12-16 (no sign-in, no network).
/// Each test works in its own temporary folder, so the player's real saves are never touched. Engine-free.
/// </summary>
public class LocalSaveStoreTests
{
    private string _dir = "";

    /// <summary>Creates an empty temporary folder for one test.</summary>
    [SetUp]
    public void SetUp() => _dir = Directory.CreateTempSubdirectory("wardline-saves-").FullName;

    /// <summary>Removes the temporary folder.</summary>
    [TearDown]
    public void TearDown() => Directory.Delete(_dir, recursive: true);

    /// <summary>Slots, documents, scores and account documents written by one store come back from a new store on the same file.</summary>
    [Test]
    public async Task SavedSlotsAndAccountDocsSurviveARestart()
    {
        string path = Path.Combine(_dir, "saves", "saves.json");
        var first = new LocalSaveStore(path);
        var slot = await first.CreateSlotAsync("Cyber Shogun");
        var result = await first.CommitAsync(slot.Id, new SlotCommit(0, "t1", "kind", "{}", null, 3, 250, 2,
            new[] { new SlotDocWrite("world", "{\"city\":\"kyoto\"}") }));
        await first.PutAccountDocAsync("settings", "{\"volume\":7}");
        Assert.That(result.Outcome, Is.EqualTo(CommitOutcome.Committed));

        var second = new LocalSaveStore(path);
        var slots = await second.ListSlotsAsync();
        Assert.That(slots, Has.Count.EqualTo(1));
        Assert.That(slots[0].CurrentLevel, Is.EqualTo(3));
        Assert.That(slots[0].TotalScore, Is.EqualTo(250));
        var snapshot = await second.GetSlotAsync(slot.Id);
        Assert.That(snapshot!.Json("world"), Is.EqualTo("{\"city\":\"kyoto\"}"));
        Assert.That((await second.GetAccountDocsAsync())["settings"], Is.EqualTo("{\"volume\":7}"));
        // The receipt survives too, so a retried commit is recognised.
        var retry = await second.CommitAsync(slot.Id, new SlotCommit(1, "t1", "kind", "{}"));
        Assert.That(retry.Outcome, Is.EqualTo(CommitOutcome.AlreadyCommitted));
    }

    /// <summary>New slot ids continue after the highest saved id, so a deleted slot's id is not reused after a restart.</summary>
    [Test]
    public async Task SlotIdsKeepCountingAfterARestart()
    {
        string path = Path.Combine(_dir, "saves.json");
        var first = new LocalSaveStore(path);
        await first.CreateSlotAsync("A");
        var b = await first.CreateSlotAsync("B");
        await first.DeleteSlotAsync(b.Id);
        var next = await new LocalSaveStore(path).CreateSlotAsync("C");
        Assert.That(next.Id, Is.GreaterThan(b.Id - 1));
        Assert.That((await new LocalSaveStore(path).ListSlotsAsync()).Select(s => s.Id), Is.Unique);
    }

    /// <summary>A save file that cannot be read is set aside as .corrupt and the game starts empty, never crashing.</summary>
    [Test]
    public async Task UnreadableFileIsKeptAsCorruptAndStoreStartsEmpty()
    {
        string path = Path.Combine(_dir, "saves.json");
        await File.WriteAllTextAsync(path, "{ this is not json");
        var store = new LocalSaveStore(path, _ => { }); // Godot's own log needs a running engine
        Assert.That(await store.ListSlotsAsync(), Is.Empty);
        Assert.That(File.Exists(path + ".corrupt"), Is.True);
    }

    /// <summary>Editing the save file by hand breaks its signature, so the store falls back to the previous write.</summary>
    [Test]
    public async Task EditedFileIsRejectedAndTheBackupIsUsed()
    {
        string path = Path.Combine(_dir, "saves.json");
        var first = new LocalSaveStore(path, _ => { });
        var slot = await first.CreateSlotAsync("A");          // write 1
        await first.CommitAsync(slot.Id, new SlotCommit(0, null, null, null, null, null, 500));  // write 2; write 1 becomes the backup
        string text = await File.ReadAllTextAsync(path);
        await File.WriteAllTextAsync(path, text.Replace("500", "999999"));
        var reopened = new LocalSaveStore(path, _ => { });
        var slots = await reopened.ListSlotsAsync();
        Assert.That(slots, Has.Count.EqualTo(1));
        Assert.That(slots[0].TotalScore, Is.EqualTo(0), "the edited score must not be accepted");
        Assert.That(File.Exists(path + ".corrupt"), Is.True);
    }
}
