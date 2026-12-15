#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

/// <summary>
/// Saves kept on the computer and copied to the cloud, against a cloud held in memory. Two folders
/// stand for two computers. The fake answers at once, so the tasks are read directly.
/// </summary>
public sealed class CloudSaveSyncTests
{
    /// <summary>Cloud files in memory; <see cref="Down"/> makes every call fail.</summary>
    private sealed class FakeCloud : ICloudFiles
    {
        public readonly Dictionary<string, string> Files = new();
        public bool Down;

        public Task<IReadOnlyList<string>?> ListAsync() =>
            Task.FromResult<IReadOnlyList<string>?>(Down ? null : Files.Keys.ToArray());

        public Task<(bool Ok, string? Text)> ReadAsync(string name) =>
            Task.FromResult<(bool, string?)>((!Down, Down ? null : Files.GetValueOrDefault(name)));

        public Task<bool> WriteAsync(string name, string text)
        {
            if (!Down) Files[name] = text;
            return Task.FromResult(!Down);
        }

        public Task<bool> DeleteAsync(string name)
        {
            if (!Down) Files.Remove(name);
            return Task.FromResult(!Down);
        }
    }

    /// <summary>
    /// Always allows the upload of saves made offline. These tests are about how two sides merge; whether the
    /// player is asked first is covered by <c>OfflineUploadConsentTests</c>.
    /// </summary>
    private sealed class AlwaysUpload : IUploadConsent
    {
        public Task<UploadDecision> AskAsync(UploadSummary summary) => Task.FromResult(UploadDecision.Upload);
    }

    private string root = "";
    private FakeCloud cloud = new();

    [SetUp]
    public void CreateFolders()
    {
        root = Path.Combine(Path.GetTempPath(), "axiom-sync-" + Guid.NewGuid());
        cloud = new FakeCloud();
    }

    [TearDown]
    public void DeleteFolders()
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    private string Folder(string computer) => Path.Combine(root, computer);

    /// <summary>The game starting on one computer.</summary>
    private SyncedSaveStore Start(string computer) => new(Folder(computer), cloud, null, new AlwaysUpload());

    private static T Now<T>(Task<T> task) => task.GetAwaiter().GetResult();

    private static int Create(ISaveStore store, string character = "cyber_shogun") =>
        Now(store.CreateSlotAsync(character)).Id;

    /// <summary>Advances a campaign by one commit.</summary>
    private static void Advance(ISaveStore store, int id, int level, long score = 0)
    {
        var slot = Now(store.GetSlotAsync(id))!.Slot;
        var result = Now(store.CommitAsync(id, new SlotCommit(slot.Revision, LevelAtLeast: level, ScoreAdd: score)));
        Assert.That(result.Outcome, Is.EqualTo(CommitOutcome.Committed));
    }

    private static int Level(ISaveStore store, int id) => Now(store.GetSlotAsync(id))!.Slot.CurrentLevel;

    [Test]
    public void ProgressFollowsThePlayerToAnotherComputer()
    {
        var first = Start("a");
        int id = Create(first);
        Advance(first, id, 3);
        first.PutAccountDocAsync("user_settings", "{\"volume\":1}").GetAwaiter().GetResult();

        var second = Start("b");
        Assert.That(Level(second, id), Is.EqualTo(3));
        Assert.That(Now(second.GetAccountDocsAsync())["user_settings"], Is.EqualTo("{\"volume\":1}"));
        Advance(second, id, 5);

        Assert.That(Level(Start("a"), id), Is.EqualTo(5));
    }

    [Test]
    public void WorkDoneWithoutAConnectionIsSentAtALaterStart()
    {
        cloud.Down = true;
        var offline = Start("a");
        int id = Create(offline);
        cloud.Down = false;
        Advance(offline, id, 2);
        Assert.That(cloud.Files, Is.Empty, "A start that never merged must not overwrite the cloud.");

        Now(Start("a").ListSlotsAsync());
        Assert.That(cloud.Files.Keys, Does.Contain($"slot_{id}.json"));
        Assert.That(Level(Start("b"), id), Is.EqualTo(2));
    }

    [Test]
    public void ADeletedCampaignStaysDeleted()
    {
        var first = Start("a");
        int id = Create(first);
        Now(Start("b").ListSlotsAsync());
        Assert.That(Now(first.DeleteSlotAsync(id)), Is.True);

        Assert.That(cloud.Files.Keys, Has.No.Member($"slot_{id}.json"));
        Assert.That(Now(Start("b").ListSlotsAsync()), Is.Empty);
        Assert.That(Now(Start("a").ListSlotsAsync()), Is.Empty);
    }

    [Test]
    public void WhenBothSidesChangedTheLaterOneWinsAndTheOtherIsKept()
    {
        var first = Start("a");
        int id = Create(first);
        // Computer b has the campaign, then plays on without a connection.
        Now(Start("b").ListSlotsAsync());
        cloud.Down = true;
        var away = Start("b");
        Advance(away, id, 2);
        System.Threading.Thread.Sleep(20);
        cloud.Down = false;
        Advance(first, id, 4);

        Assert.That(Level(Start("b"), id), Is.EqualTo(4));
        string kept = File.ReadAllText(Path.Combine(Folder("b"), $"slot_{id}.json.conflict"));
        Assert.That(kept, Does.Contain("\"level\":2"));
    }

    [Test]
    public void TwoCampaignsGivenTheSameNumberAreBothKept()
    {
        Create(Start("a"), "cyber_shogun");
        cloud.Down = true;
        Create(Start("b"), "oceanus");
        cloud.Down = false;

        var characters = Now(Start("b").ListSlotsAsync()).Select(slot => slot.Character);
        Assert.That(characters, Is.EquivalentTo(new[] { "cyber_shogun", "oceanus" }));
        Assert.That(Now(Start("a").ListSlotsAsync()).Count, Is.EqualTo(2));
    }

    [Test]
    public void ADamagedFileIsRepairedFromTheCloudAndNeverSentThere()
    {
        var first = Start("a");
        int id = Create(first);
        string name = $"slot_{id}.json";
        string good = cloud.Files[name];
        File.WriteAllText(Path.Combine(Folder("a"), name), "{ half");
        File.Delete(Path.Combine(Folder("a"), name + ".bak"));

        Assert.That(Now(Start("a").ListSlotsAsync()).Count, Is.EqualTo(1));
        Assert.That(cloud.Files[name], Is.EqualTo(good));
    }

    [Test]
    public void TheBestCampaignScoreIsSubmitted()
    {
        var sent = new List<long>();
        var store = new SyncedSaveStore(Folder("a"), cloud, score =>
        {
            sent.Add(score);
            return Task.FromResult(true);
        });
        int low = Create(store);
        int high = Create(store);
        Advance(store, high, 2, 500);
        Advance(store, low, 2, 100);

        Assert.That(sent, Is.EqualTo(new long[] { 500 }));
    }
}
