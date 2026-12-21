using AxiomForce.Eos;

namespace AxiomForce.EosTests;

/// <summary>Proves how <see cref="EosQueue"/> holds and sends achievements and stats, using a scripted backend.</summary>
[TestFixture]
public class EosQueueTests
{
    /// <summary>A backend that records what it receives and can be told to refuse or throw.</summary>
    private sealed class FakeBackend : IEosBackend
    {
        public bool Accept = true;
        public bool Throw;
        public readonly List<string> Unlocked = new();
        public readonly Dictionary<string, int> Stats = new();

        public Task<bool> ConnectAsync() => Task.FromResult(Accept);

        public Task<bool> UnlockAchievementAsync(string achievementId)
        {
            if (Throw) throw new InvalidOperationException("outage");
            if (Accept) Unlocked.Add(achievementId);
            return Task.FromResult(Accept);
        }

        public Task<bool> IngestStatAsync(string statName, int amount)
        {
            if (Throw) throw new InvalidOperationException("outage");
            if (Accept) Stats[statName] = amount;
            return Task.FromResult(Accept);
        }
    }

    /// <summary>An achievement queued twice is sent once, and the queue is empty afterwards.</summary>
    [Test]
    public async Task AchievementIsSentOnce()
    {
        var queue = new EosQueue();
        var backend = new FakeBackend();
        queue.Unlock("first_blood");
        queue.Unlock("first_blood");
        Assert.That(await queue.FlushAsync(backend), Is.EqualTo(1));
        Assert.That(backend.Unlocked, Is.EqualTo(new[] { "first_blood" }));
        Assert.That(queue.PendingAchievements, Is.Zero);
        Assert.That(await queue.FlushAsync(backend), Is.Zero, "nothing left to send");
    }

    /// <summary>Blank ids and names are ignored instead of reaching EOS.</summary>
    [TestCase("")]
    [TestCase("  ")]
    public void BlankIdsAreIgnored(string blank)
    {
        var queue = new EosQueue();
        queue.Unlock(blank);
        queue.SetStat(blank, 5);
        Assert.That(queue.PendingAchievements + queue.PendingStats, Is.Zero);
    }

    /// <summary>Stats are running totals: only the highest value waiting is sent.</summary>
    [Test]
    public async Task StatKeepsItsHighestValue()
    {
        var queue = new EosQueue();
        var backend = new FakeBackend();
        queue.SetStat("parries_landed", 10);
        queue.SetStat("parries_landed", 7);
        queue.SetStat("parries_landed", 12);
        await queue.FlushAsync(backend);
        Assert.That(backend.Stats["parries_landed"], Is.EqualTo(12));
    }

    /// <summary>A refusing backend keeps everything queued so the next flush retries it.</summary>
    [Test]
    public async Task RefusedItemsStayQueuedAndRetry()
    {
        var queue = new EosQueue();
        var backend = new FakeBackend { Accept = false };
        queue.Unlock("open_world");
        queue.SetStat("missions_cleared", 1);
        Assert.That(await queue.FlushAsync(backend), Is.Zero);
        Assert.That(queue.PendingAchievements, Is.EqualTo(1));
        Assert.That(queue.PendingStats, Is.EqualTo(1));
        backend.Accept = true;
        Assert.That(await queue.FlushAsync(backend), Is.EqualTo(2));
        Assert.That(queue.PendingAchievements + queue.PendingStats, Is.Zero);
    }

    /// <summary>A backend that throws is treated as an outage: nothing is lost and nothing propagates.</summary>
    [Test]
    public async Task ExceptionsNeverEscapeAndNothingIsLost()
    {
        var queue = new EosQueue();
        var backend = new FakeBackend { Throw = true };
        queue.Unlock("act_1_clear");
        queue.SetStat("missions_cleared", 4);
        Assert.That(await queue.FlushAsync(backend), Is.Zero);
        Assert.That(queue.PendingAchievements, Is.EqualTo(1));
        Assert.That(queue.PendingStats, Is.EqualTo(1));
    }

    /// <summary>The offline backend (used in tests and headless runs) refuses everything, so data waits.</summary>
    [Test]
    public async Task OfflineBackendKeepsEverythingQueued()
    {
        var queue = new EosQueue();
        var offline = new OfflineEosBackend();
        Assert.That(await offline.ConnectAsync(), Is.False);
        queue.Unlock("squad_complete");
        Assert.That(await queue.FlushAsync(offline), Is.Zero);
        Assert.That(queue.PendingAchievements, Is.EqualTo(1));
    }
}
