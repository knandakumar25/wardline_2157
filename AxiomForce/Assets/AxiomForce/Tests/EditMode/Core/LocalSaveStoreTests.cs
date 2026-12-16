#nullable enable
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

/// <summary>
/// The on-disk save store: the shared commit rules, kept across restarts, without losing the last
/// good save to a failed or damaged write. Each test uses its own temporary folder.
/// </summary>
public sealed class LocalSaveStoreTests
{
    private string folder = "";

    [SetUp]
    public void CreateFolder() => folder = Path.Combine(Path.GetTempPath(), "axiom-saves-" + Guid.NewGuid());

    [TearDown]
    public void DeleteFolder()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }

    /// <summary>A new store over the same folder, as after restarting the game.</summary>
    private LocalSaveStore Open() => new(folder);

    private string SlotFile(int id) => Path.Combine(folder, $"slot_{id}.json");

    /// <summary>Commits one level of progress with a document and returns the result.</summary>
    private static CommitResult Advance(ISaveStore store, int id, long revision, int level, string? token = null) =>
        store.CommitAsync(id, new SlotCommit(revision, token, token == null ? null : "mission",
            token == null ? null : "{\"level\":" + level + "}", LevelAtLeast: level, ScoreAdd: 100,
            Docs: new[] { new SlotDocWrite("world", "{\"at\":" + level + "}", 2) })).Result;

    [Test]
    public void ProgressSurvivesARestart()
    {
        var store = Open();
        var slot = store.CreateSlotAsync("cyber_shogun").Result;
        Assert.That(Advance(store, slot.Id, 0, 2).Outcome, Is.EqualTo(CommitOutcome.Committed));
        store.PutAccountDocAsync("user_settings", "{\"volume\":3}").Wait();

        var again = Open();
        var snapshot = again.GetSlotAsync(slot.Id).Result!;
        Assert.That(again.ListSlotsAsync().Result.Select(s => s.Id), Is.EqualTo(new[] { slot.Id }));
        Assert.That((snapshot.Slot.CurrentLevel, snapshot.Slot.TotalScore, snapshot.Slot.Revision), Is.EqualTo((2, 100L, 1L)));
        Assert.That(snapshot.Docs["world"], Is.EqualTo(new SlotDoc(2, "{\"at\":2}")));
        Assert.That(again.GetAccountDocsAsync().Result["user_settings"], Is.EqualTo("{\"volume\":3}"));
    }

    [Test]
    public void ReceiptsAndRevisionsHoldAfterARestart()
    {
        var store = Open();
        var slot = store.CreateSlotAsync("cyber_shogun").Result;
        Advance(store, slot.Id, 0, 2, "run-1");

        var again = Open();
        Assert.That(Advance(again, slot.Id, 0, 2, "run-1").Outcome, Is.EqualTo(CommitOutcome.AlreadyCommitted));
        Assert.That(Advance(again, slot.Id, 0, 3).Outcome, Is.EqualTo(CommitOutcome.RevisionConflict));
        Assert.That(again.GetSlotAsync(slot.Id).Result!.Slot.TotalScore, Is.EqualTo(100));
    }

    [Test]
    public void AFailedWriteKeepsTheEarlierSave()
    {
        var store = Open();
        var slot = store.CreateSlotAsync("cyber_shogun").Result;
        // A folder where the temporary file must go makes the write fail.
        Directory.CreateDirectory(SlotFile(slot.Id) + ".tmp");

        Assert.That(Advance(store, slot.Id, 0, 2, "run-1").Outcome, Is.EqualTo(CommitOutcome.Failed));
        Assert.That(store.GetSlotAsync(slot.Id).Result!.Slot.Revision, Is.EqualTo(0));
        Directory.Delete(SlotFile(slot.Id) + ".tmp");
        Assert.That(Advance(store, slot.Id, 0, 2, "run-1").Outcome, Is.EqualTo(CommitOutcome.Committed));
    }

    [Test]
    public void ADamagedSaveFallsBackToTheOneBefore()
    {
        var store = Open();
        var slot = store.CreateSlotAsync("cyber_shogun").Result;
        Advance(store, slot.Id, 0, 2);
        Advance(store, slot.Id, 1, 3);
        File.WriteAllText(SlotFile(slot.Id), "{\"version\":1,\"slo");

        Assert.That(Open().GetSlotAsync(slot.Id).Result!.Slot.CurrentLevel, Is.EqualTo(2));
    }

    [Test]
    public void ASaveFromANewerGameIsRefusedAndLeftAlone()
    {
        var store = Open();
        var slot = store.CreateSlotAsync("cyber_shogun").Result;
        File.WriteAllText(SlotFile(slot.Id), "{\"version\":99}");

        var error = Assert.Throws<SaveStoreException>(() => Open());
        Assert.That(error!.Message, Does.Contain("newer game version"));
        Assert.That(File.ReadAllText(SlotFile(slot.Id)), Is.EqualTo("{\"version\":99}"));
    }

    [Test]
    public void ADeletedCampaignStaysDeletedAndItsNumberIsNotReused()
    {
        var store = Open();
        var first = store.CreateSlotAsync("cyber_shogun").Result;
        Advance(store, first.Id, 0, 2);
        Assert.That(store.DeleteSlotAsync(first.Id).Result, Is.True);

        var again = Open();
        Assert.That(again.ListSlotsAsync().Result, Is.Empty);
        Assert.That(again.CreateSlotAsync("oceanus").Result.Id, Is.GreaterThan(first.Id));
        Assert.That(again.DeleteAllSlotsAsync().Result, Is.EqualTo(1));
        Assert.That(Open().ListSlotsAsync().Result, Is.Empty);
    }

    [Test]
    public void ATamperedSaveFallsBackToTheBackup()
    {
        var store = Open();
        var slot = store.CreateSlotAsync("cyber_shogun").Result;
        Advance(store, slot.Id, 0, 2);
        Advance(store, slot.Id, 1, 3);

        string path = SlotFile(slot.Id);
        string raw = File.ReadAllText(path);
        File.WriteAllText(path, raw.Replace("\"score\":200", "\"score\":999999"));

        var loaded = Open().GetSlotAsync(slot.Id).Result!;
        Assert.That(loaded.Slot.TotalScore, Is.EqualTo(100));
        Assert.That(loaded.Slot.CurrentLevel, Is.EqualTo(2));
    }

    [Test]
    public void ASaveMissingHmacInVersion2IsRejected()
    {
        var store = Open();
        var slot = store.CreateSlotAsync("cyber_shogun").Result;
        Advance(store, slot.Id, 0, 2);
        Advance(store, slot.Id, 1, 3);

        string path = SlotFile(slot.Id);
        var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        json.Remove("hmac");
        File.WriteAllText(path, json.ToJsonString());

        Assert.That(Open().GetSlotAsync(slot.Id).Result!.Slot.CurrentLevel, Is.EqualTo(2));
    }

    [Test]
    public void ALegacyVersion1SaveStillLoads()
    {
        var store = Open();
        var slot = store.CreateSlotAsync("cyber_shogun").Result;
        File.WriteAllText(SlotFile(slot.Id),
            "{\"version\":1,\"slot\":{\"character\":\"cyber_shogun\",\"level\":2,\"score\":100,\"collectables\":0,\"created\":\"2026-01-01T00:00:00Z\",\"played\":\"2026-01-01T00:00:00Z\",\"revision\":1},\"docs\":{},\"receipts\":{}}");

        var loaded = Open().GetSlotAsync(slot.Id).Result!;
        Assert.That(loaded.Slot.TotalScore, Is.EqualTo(100));
        Assert.That(loaded.Slot.CurrentLevel, Is.EqualTo(2));
    }
}
