#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// A player's saves on this computer, copied to their cloud. Every read and write uses the local documents,
/// so the game works without a connection.
/// <para>
/// While the cloud is reachable, changes are sent after each write. When it is not (offline at the start, or
/// a send fails), the store marks the saves as <i>pending</i> in the <c>pending.json</c> document. Pending saves
/// are never sent without the player's permission: when the cloud comes back, at the next start or through
/// <see cref="ConnectAsync"/> during play, the player is shown what would be sent and chooses
/// <see cref="UploadDecision.Upload"/>, <see cref="UploadDecision.NotNow"/> or <see cref="UploadDecision.Discard"/>.
/// Without an <see cref="IUploadConsent"/> the answer is "not now". While undecided, nothing is sent and no
/// score is submitted. Create it on the thread the cloud must be called from.
/// </para>
/// </summary>
public sealed class SyncedSaveStore : ISaveStore, IDisposable
{
    /// <summary>Document that exists while saves made without the cloud have not been sent or discarded.</summary>
    private const string PendingName = "pending.json";

    private readonly Func<ISaveFiles> openFiles;
    private readonly IUploadConsent? consent;
    private readonly SynchronizationContext? context = SynchronizationContext.Current;
    private ISaveFiles? files;
    private ICloudFiles? cloud;
    private Func<long, Task<bool>>? submitScore;
    private CloudSaveSync? sync;
    private Task<LocalSaveStore>? opening;
    private Task sending = Task.CompletedTask;
    private bool upload;
    private bool again;
    /// <summary>True while the player has not allowed pending saves to be sent; nothing goes to the cloud.</summary>
    private bool held;
    /// <summary>True while a <c>pending.json</c> document exists.</summary>
    private bool pendingMarked;
    private long best;
    private long sentScore;

    /// <param name="folder">A folder holding only this player's saves.</param>
    /// <param name="cloud">The player's cloud files, or null when offline.</param>
    /// <param name="submitScore">Sends the best campaign score to the leaderboard; null when offline.</param>
    /// <param name="consent">Asks the player before pending saves are sent; null means never send them.</param>
    public SyncedSaveStore(string folder, ICloudFiles? cloud, Func<long, Task<bool>>? submitScore = null,
        IUploadConsent? consent = null)
        : this(() => new FolderSaveFiles(folder), cloud, submitScore, consent)
    {
    }

    /// <param name="openFiles">Opens this player's save documents; called again after a failed opening.</param>
    /// <param name="cloud">The player's cloud files, or null when offline.</param>
    /// <param name="submitScore">Sends the best campaign score to the leaderboard; null when offline.</param>
    /// <param name="consent">Asks the player before pending saves are sent; null means never send them.</param>
    public SyncedSaveStore(Func<ISaveFiles> openFiles, ICloudFiles? cloud, Func<long, Task<bool>>? submitScore = null,
        IUploadConsent? consent = null)
    {
        this.openFiles = openFiles;
        this.cloud = cloud;
        this.submitScore = submitScore;
        this.consent = consent;
    }

    /// <summary>Completes when everything queued for the cloud has been tried.</summary>
    public Task Settled => sending;

    /// <summary>True when saves made without the cloud are waiting for the player's decision.</summary>
    public bool HasPendingUpload => pendingMarked;

    /// <summary>
    /// Releases the local documents when they hold a resource, such as a database connection, so the
    /// player's data can be deleted. The store cannot be used afterwards.
    /// </summary>
    public void Dispose() => (files as IDisposable)?.Dispose();

    public async Task<IReadOnlyList<SaveSlot>> ListSlotsAsync() => await (await Open()).ListSlotsAsync();

    public async Task<SlotSnapshot?> GetSlotAsync(int slotId) => await (await Open()).GetSlotAsync(slotId);

    public async Task<Dictionary<string, string>> GetAccountDocsAsync() => await (await Open()).GetAccountDocsAsync();

    public async Task<SaveSlot> CreateSlotAsync(string character)
    {
        var slot = await (await Open()).CreateSlotAsync(character);
        Changed();
        return slot;
    }

    public async Task<CommitResult> CommitAsync(int slotId, SlotCommit commit)
    {
        LocalSaveStore local;
        try { local = await Open(); }
        catch (SaveStoreException error) { return new CommitResult(CommitOutcome.Failed, null, error.Message); }
        var result = await local.CommitAsync(slotId, commit);
        if (result.Outcome != CommitOutcome.Committed) return result;
        if (result.Snapshot != null) best = Math.Max(best, result.Snapshot.Slot.TotalScore);
        Changed();
        return result;
    }

    public async Task<bool> DeleteSlotAsync(int slotId)
    {
        bool deleted = await (await Open()).DeleteSlotAsync(slotId);
        Changed();
        return deleted;
    }

    public async Task<int> DeleteAllSlotsAsync()
    {
        int deleted = await (await Open()).DeleteAllSlotsAsync();
        Changed();
        return deleted;
    }

    public async Task PutAccountDocAsync(string key, string json)
    {
        await (await Open()).PutAccountDocAsync(key, json);
        Changed();
    }

    /// <summary>
    /// Connects a store that was opened offline once the cloud answers during play. Pending saves are shown to
    /// the player first; with nothing pending, the two sides are merged without asking. Does nothing when the
    /// store already has a cloud.
    /// </summary>
    /// <param name="connectedCloud">The player's cloud files.</param>
    /// <param name="connectedScore">Sends the best campaign score to the leaderboard.</param>
    /// <returns>True when the saves are now being kept in step with the cloud.</returns>
    public async Task<bool> ConnectAsync(ICloudFiles connectedCloud, Func<long, Task<bool>>? connectedScore)
    {
        var local = await Open();
        if (cloud != null) return upload;
        cloud = connectedCloud;
        submitScore = connectedScore;
        try { upload = await ReconcileAsync(local); }
        catch
        {
            // A failed attempt leaves the store offline, so a later attempt can start again.
            cloud = null;
            submitScore = null;
            sync = null;
            throw;
        }
        Queue();
        return upload;
    }

    /// <summary>The loaded documents; a failed opening is tried again by the next call.</summary>
    private Task<LocalSaveStore> Open()
    {
        if (opening is { IsFaulted: true }) opening = null;
        return opening ??= OpenAsync();
    }

    private async Task<LocalSaveStore> OpenAsync()
    {
        files ??= openFiles();
        pendingMarked = files.Read(PendingName) != null;
        if (cloud != null)
        {
            try { upload = await ReconcileAsync(null); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // The files still load below; the merge is tried again at the next start.
                upload = false;
            }
        }
        var local = new LocalSaveStore(files);
        var slots = await local.ListSlotsAsync();
        best = slots.Select(slot => slot.TotalScore).DefaultIfEmpty(0).Max();
        Queue();
        return local;
    }

    /// <summary>
    /// Brings the cloud and this computer together, asking the player first when saves are pending.
    /// </summary>
    /// <param name="loaded">The store already in use, whose commits are held back and whose contents are re-read; null before loading.</param>
    /// <returns>True when the cloud was fully reached and the sides agree, so sending may begin.</returns>
    private async Task<bool> ReconcileAsync(LocalSaveStore? loaded)
    {
        sync = new CloudSaveSync(files!, cloud!);
        held = false;
        var decision = UploadDecision.Upload;
        if (pendingMarked)
        {
            var changes = await sync.PreviewAsync();
            // Not reachable after all: nothing is sent or changed, and a later start or connection asks again.
            if (changes == null) return false;
            if (changes.Count > 0)
            {
                decision = consent == null
                    ? UploadDecision.NotNow
                    : await consent.AskAsync(new UploadSummary(changes.Select(change => change.Label).ToList()));
            }
        }
        if (decision == UploadDecision.NotNow)
        {
            held = true;
            return false;
        }

        // Commits wait here, so a new save cannot be overwritten by what the cloud replaces.
        using var hold = loaded == null ? null : await loaded.HoldAsync();
        bool ok = decision == UploadDecision.Discard ? await sync.DiscardLocalAsync() && await sync.PullAsync() : await sync.PullAsync();
        if (ok) ClearPending();
        loaded?.Reload();
        return ok;
    }

    /// <summary>Notes that saves were made without the cloud, then queues a send (which waits while undecided).</summary>
    private void Changed()
    {
        if ((cloud == null || !upload) && !pendingMarked) MarkPending();
        Queue();
    }

    /// <summary>
    /// Writes the pending marker. If it cannot be written, nothing is sent this session, so a save made without
    /// the cloud is never sent without being offered first.
    /// </summary>
    private void MarkPending()
    {
        try
        {
            files!.Write(PendingName, "{\"since\":\"" + DateTime.UtcNow.ToString("O") + "\"}");
            pendingMarked = true;
        }
        catch (SaveStoreException)
        {
            held = true;
        }
    }

    /// <summary>Removes the pending marker. A failure only means the player may be asked once more.</summary>
    private void ClearPending()
    {
        if (!pendingMarked) return;
        try
        {
            files!.Delete(PendingName);
            pendingMarked = false;
        }
        catch (IOException)
        {
        }
    }

    /// <summary>Queues a send on the creating thread; a commit may finish on another.</summary>
    private void Queue()
    {
        if (cloud == null && submitScore == null) return;
        if (context != null && SynchronizationContext.Current != context) context.Post(_ => Send(), null);
        else Send();
    }

    private void Send()
    {
        again = true;
        if (sending.IsCompleted) sending = SendAsync();
    }

    /// <summary>Sends until nothing new arrived meanwhile. What fails is sent after the next change or start.</summary>
    private async Task SendAsync()
    {
        while (again)
        {
            again = false;
            // Saves waiting for the player's decision, and the score they carry, stay on this computer.
            if (held) continue;
            try
            {
                if (upload && sync != null)
                {
                    if (await sync.PushAsync()) ClearPending();
                    else if (!pendingMarked) MarkPending();
                }
                long score = best;
                if (!held && submitScore != null && ScoreGuard.IsPlausibleCampaignScore(score)
                    && score > sentScore && await submitScore(score))
                    sentScore = score;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException
                or SaveStoreException)
            {
            }
        }
    }
}
