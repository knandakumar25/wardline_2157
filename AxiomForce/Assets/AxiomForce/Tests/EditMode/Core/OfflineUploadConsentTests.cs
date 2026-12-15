#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

/// <summary>
/// Saves made while the cloud was out of reach are never sent without the player's yes. The cloud is held in
/// memory and each folder stands for the player's computer; the player's answer is scripted.
/// </summary>
public sealed class OfflineUploadConsentTests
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

    /// <summary>Answers the question the same way every time and records what it was shown.</summary>
    private sealed class ScriptedConsent : IUploadConsent
    {
        public UploadDecision Answer = UploadDecision.Upload;
        public readonly List<UploadSummary> Asked = new();

        public Task<UploadDecision> AskAsync(UploadSummary summary)
        {
            Asked.Add(summary);
            return Task.FromResult(Answer);
        }
    }

    private string root = "";
    private FakeCloud cloud = new();
    private readonly List<long> scores = new();

    [SetUp]
    public void CreateFolders()
    {
        root = Path.Combine(Path.GetTempPath(), "axiom-consent-" + Guid.NewGuid());
        cloud = new FakeCloud();
        scores.Clear();
    }

    [TearDown]
    public void DeleteFolders()
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }

    private string Folder(string computer) => Path.Combine(root, computer);

    /// <summary>The game starting on a computer, online when <paramref name="online"/> is true.</summary>
    private SyncedSaveStore Start(string computer, bool online, IUploadConsent? consent) => new(Folder(computer),
        online ? cloud : null, online ? score => { scores.Add(score); return Task.FromResult(true); } : null, consent);

    /// <summary>Creates a campaign and advances it to the given level; the store has sent what it may by return.</summary>
    private static int Play(SyncedSaveStore store, int level)
    {
        var slot = store.CreateSlotAsync("cyber_shogun").Result;
        Advance(store, slot.Id, 0, level);
        return slot.Id;
    }

    private static void Advance(SyncedSaveStore store, int id, long revision, int level)
    {
        Assert.That(store.CommitAsync(id, new SlotCommit(revision, LevelAtLeast: level, ScoreAdd: 100)).Result.Outcome,
            Is.EqualTo(CommitOutcome.Committed));
        store.Settled.Wait();
    }

    /// <summary>With the cloud reachable and nothing saved offline, saves go up without a question.</summary>
    [Test]
    public void OnlineSavesAreSentWithoutAsking()
    {
        var consent = new ScriptedConsent();
        var store = Start("a", true, consent);
        int id = Play(store, 2);

        Assert.That(cloud.Files.Keys, Does.Contain($"slot_{id}.json"));
        Assert.That(store.HasPendingUpload, Is.False);
        Assert.That(consent.Asked, Is.Empty);
        Assert.That(scores, Is.Not.Empty);
    }

    /// <summary>Saves made offline stay on the computer, are listed in plain words, and are sent only after a yes.</summary>
    [Test]
    public void OfflineSavesAreSentOnlyAfterTheyAreAllowed()
    {
        int id = Play(Start("a", false, null), 4);
        Assert.That(cloud.Files, Is.Empty, "nothing was reachable");

        var consent = new ScriptedConsent { Answer = UploadDecision.Upload };
        var again = Start("a", true, consent);
        again.ListSlotsAsync().Wait();
        again.Settled.Wait();

        Assert.That(consent.Asked, Has.Count.EqualTo(1));
        // A new campaign also changes the account record (the next campaign number), so two lines are listed.
        Assert.That(consent.Asked[0].Lines, Does.Contain($"Campaign {id} (cyber_shogun): mission 4, score 100"));
        Assert.That(consent.Asked[0].Lines, Does.Contain("Settings and account data"));
        Assert.That(cloud.Files.Keys, Does.Contain($"slot_{id}.json"));
        Assert.That(again.HasPendingUpload, Is.False);
        Assert.That(scores, Is.Not.Empty, "the score goes up with the saves");
    }

    /// <summary>"Not now" sends nothing, not even later changes or the score, and the question comes back next start.</summary>
    [Test]
    public void NotNowKeepsEverythingOnThisComputerAndAsksAgainNextStart()
    {
        Play(Start("a", false, null), 4);
        var consent = new ScriptedConsent { Answer = UploadDecision.NotNow };
        var again = Start("a", true, consent);
        int second = Play(again, 3);

        Assert.That(cloud.Files, Is.Empty);
        Assert.That(scores, Is.Empty);
        Assert.That(again.HasPendingUpload, Is.True);
        Assert.That(again.GetSlotAsync(second).Result, Is.Not.Null, "play carries on from the local saves");

        var next = Start("a", true, consent);
        next.ListSlotsAsync().Wait();
        Assert.That(consent.Asked, Has.Count.EqualTo(2));
    }

    /// <summary>With nobody to ask, pending saves are never sent.</summary>
    [Test]
    public void WithoutAWayToAskNothingIsSent()
    {
        Play(Start("a", false, null), 4);
        var again = Start("a", true, null);
        again.ListSlotsAsync().Wait();
        again.Settled.Wait();

        Assert.That(cloud.Files, Is.Empty);
        Assert.That(scores, Is.Empty);
    }

    /// <summary>Discard drops the offline changes: the cloud's copy comes down and the cloud itself is untouched.</summary>
    [Test]
    public void DiscardReplacesTheOfflineProgressWithTheCloudsCopy()
    {
        var online = Start("a", true, null);
        int id = Play(online, 2);
        var onCloud = cloud.Files[$"slot_{id}.json"];
        // The same computer goes on playing without the cloud.
        var offline = Start("a", false, null);
        Advance(offline, id, 1, 6);
        Assert.That(offline.GetSlotAsync(id).Result!.Slot.CurrentLevel, Is.EqualTo(6));

        var consent = new ScriptedConsent { Answer = UploadDecision.Discard };
        var back = Start("a", true, consent);

        Assert.That(back.GetSlotAsync(id).Result!.Slot.CurrentLevel, Is.EqualTo(2));
        Assert.That(cloud.Files[$"slot_{id}.json"], Is.EqualTo(onCloud));
        Assert.That(back.HasPendingUpload, Is.False);
    }

    /// <summary>A send that fails counts as fallback data too: it is offered, not silently retried, at the next start.</summary>
    [Test]
    public void AFailedSendIsOfferedAtTheNextStart()
    {
        var store = Start("a", true, null);
        int id = Play(store, 2);
        cloud.Down = true;
        Advance(store, id, 1, 5);
        Assert.That(store.HasPendingUpload, Is.True);

        cloud.Down = false;
        var consent = new ScriptedConsent { Answer = UploadDecision.NotNow };
        Start("a", true, consent).ListSlotsAsync().Wait();

        Assert.That(consent.Asked, Has.Count.EqualTo(1));
        Assert.That(consent.Asked[0].Lines.Single(line => line.StartsWith("Campaign")), Does.Contain("mission 5"));
    }

    /// <summary>A send that fails once and then works clears itself, so the player is not asked about it later.</summary>
    [Test]
    public void ASendThatWorksAgainClearsThePendingMark()
    {
        var store = Start("a", true, null);
        int id = Play(store, 2);
        cloud.Down = true;
        Advance(store, id, 1, 5);
        cloud.Down = false;
        Advance(store, id, 2, 6);

        Assert.That(store.HasPendingUpload, Is.False);
        var consent = new ScriptedConsent();
        Start("a", true, consent).ListSlotsAsync().Wait();
        Assert.That(consent.Asked, Is.Empty);
    }

    /// <summary>When the cloud answers during play, the same question is asked and "Upload" sends the offline saves.</summary>
    [Test]
    public void ConnectingDuringPlayAsksThenUploads()
    {
        var consent = new ScriptedConsent { Answer = UploadDecision.Upload };
        var store = Start("a", false, consent);
        int id = Play(store, 4);

        bool connected = store.ConnectAsync(cloud, score => { scores.Add(score); return Task.FromResult(true); }).Result;
        store.Settled.Wait();

        Assert.That(connected, Is.True);
        Assert.That(consent.Asked, Has.Count.EqualTo(1));
        Assert.That(cloud.Files.Keys, Does.Contain($"slot_{id}.json"));
        Assert.That(scores, Is.Not.Empty);
        // Later saves in the same session go up as usual, with no new question.
        Advance(store, id, 1, 6);
        Assert.That(consent.Asked, Has.Count.EqualTo(1));
        Assert.That(cloud.Files[$"slot_{id}.json"], Does.Contain("\"level\":6"));
    }

    /// <summary>Saying "not now" during play leaves the game running on its local saves and sends nothing.</summary>
    [Test]
    public void ConnectingDuringPlayAndSayingNotNowSendsNothing()
    {
        var consent = new ScriptedConsent { Answer = UploadDecision.NotNow };
        var store = Start("a", false, consent);
        int id = Play(store, 4);

        bool connected = store.ConnectAsync(cloud, score => { scores.Add(score); return Task.FromResult(true); }).Result;
        Advance(store, id, 1, 5);

        Assert.That(connected, Is.False);
        Assert.That(cloud.Files, Is.Empty);
        Assert.That(scores, Is.Empty);
        Assert.That(store.HasPendingUpload, Is.True);
    }

    /// <summary>Connecting with nothing saved offline merges quietly, bringing down what another computer saved.</summary>
    [Test]
    public void ConnectingWithNothingPendingJustMerges()
    {
        int id = Play(Start("b", true, null), 7);
        var consent = new ScriptedConsent();
        var store = Start("a", false, consent);
        store.ListSlotsAsync().Wait();

        Assert.That(store.ConnectAsync(cloud, null).Result, Is.True);

        Assert.That(consent.Asked, Is.Empty);
        Assert.That(store.GetSlotAsync(id).Result!.Slot.CurrentLevel, Is.EqualTo(7), "the loaded store shows the downloaded campaign");
    }

    /// <summary>Only data that would leave this computer is listed; a campaign that only the cloud changed is not.</summary>
    [Test]
    public void OnlyWhatWouldBeSentIsListed()
    {
        // Computer a has synced once, so its account record has a known earlier state.
        Play(Start("a", true, null), 2);
        int cloudOnly = Play(Start("b", true, null), 7);
        var offline = Start("a", false, null);
        offline.ListSlotsAsync().Wait();
        offline.PutAccountDocAsync("user_settings", "{\"volume\":2}").Wait();

        var consent = new ScriptedConsent { Answer = UploadDecision.NotNow };
        Start("a", true, consent).ListSlotsAsync().Wait();

        Assert.That(consent.Asked[0].Lines.Single(), Is.EqualTo("Settings and account data"));
        Assert.That(consent.Asked[0].Lines.Any(line => line.Contains($"Campaign {cloudOnly}")), Is.False);
    }
}
