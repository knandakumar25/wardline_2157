using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Manages the campaign selection and cached settings documents of the saves on this computer.</summary>
    /// <remarks>Call from the Unity thread. Operations resume on that thread before publishing state.</remarks>
    public sealed class SessionManager : MonoBehaviour
    {
        /// <summary>The session service on the persistent Boot root.</summary>
        public static SessionManager Instance { get; private set; }
        /// <summary>Raised when account data is available or when the prior account is cleared.</summary>
        public event Action<bool> AccountLoaded;
        /// <summary>Most recent player-safe storage failure, cleared on success or account change.</summary>
        public string LastStorageError { get; private set; } = "";
        /// <summary>Selected campaign slot, or -1 when no campaign is selected.</summary>
        public int CurrentSessionId { get; set; } = -1;
        /// <summary>Selected slot in the original menu's summary format.</summary>
        public Dictionary<string, object> CurrentSessionData { get; set; } = new();
        /// <summary>True once the current account's documents and campaigns have loaded.</summary>
        public bool AccountReady => _account != null && IsCurrent(_account) && AccountDocs.Loaded;
        /// <summary>Identity stamp for consumers that also cache account data.</summary>
        public long AccountGeneration => _generation;
        /// <summary>Capture once for a transaction so a later request cannot reach a replacement account.</summary>
        public ISaveStore ActiveStore => _account?.Store ?? SaveStore.Current;

        /// <summary>Owns one identity's store and operation order, including writes to the same document.</summary>
        private sealed class Account
        {
            public readonly long Generation;
            public readonly ISaveStore Store;
            public readonly SemaphoreSlim Queue = new(1, 1);
            public readonly Dictionary<string, PendingDoc> PendingDocs = new();
            public Task<bool> Loading;
            public List<SaveSlot> Slots = new();

            /// <summary>Captures the signed-in generation and its store at registration.</summary>
            public Account(long generation, ISaveStore store) { Generation = generation; Store = store; }
        }

        /// <summary>Identifies the latest in-flight write of one account document even when two values are equal.</summary>
        private sealed class PendingDoc
        {
            public readonly string Json;

            /// <summary>Captures the JSON payload until its queued request finishes.</summary>
            public PendingDoc(string json) => Json = json;
        }

        private Func<ISaveStore> _open;
        private long _generation = -1;
        private Account _account;
        private bool _alive;

        /// <summary>Registers the singleton before any saves are opened.</summary>
        public void Initialize()
        {
            Instance = this;
            _alive = true;
            AccountDocs.Clear();
        }

        /// <summary>
        /// Opens the saves and starts loading them, replacing any that were open. A store already set as
        /// <see cref="SaveStore.Current"/> (a test's) is used as is; otherwise <paramref name="open"/> supplies one.
        /// </summary>
        /// <param name="open">Opens the player's saves, or null when this run must not touch them.</param>
        public void Connect(Func<ISaveStore> open)
        {
            _open = open;
            Close();
            ISaveStore store = SaveStore.Current;
            if (store is UnavailableSaveStore)
            {
                if (open == null) return;
                // World and campaign rules reach the store through SaveStore.Current.
                try { store = SaveStore.Local = open(); }
                catch (SaveStoreException error)
                {
                    LastStorageError = error.Message;
                    return;
                }
            }
            _account = new Account(++_generation, store);
            _ = LoadAccountAsync();
        }

        /// <summary>Closes the open saves and clears everything read from them.</summary>
        internal void Close()
        {
            bool hadAccount = _account != null;
            _account = null;
            _generation++;
            (SaveStore.Local as IDisposable)?.Dispose();
            SaveStore.Local = null;
            AccountDocs.Clear();
            ClearSelection();
            LastStorageError = "";
            if (hadAccount) AccountLoaded?.Invoke(false);
        }

        /// <summary>Invalidates any outstanding storage work and closes the saves as Play Mode exits.</summary>
        private void OnDestroy()
        {
            _alive = false;
            if (!ReferenceEquals(Instance, this)) return;
            Instance = null;
            (SaveStore.Local as IDisposable)?.Dispose();
            SaveStore.Local = null;
            AccountDocs.Clear();
        }

        /// <summary>Checks that an operation still belongs to the saves that are open.</summary>
        private bool IsCurrent(Account account) =>
            _alive && ReferenceEquals(_account, account) && account.Generation == AccountGeneration;

        /// <summary>Runs one account operation in order and publishes its result only on the same identity.</summary>
        private async Task<T> RunAsync<T>(T fallback, Func<Account, Task<T>> operation)
        {
            var account = _account;
            if (account == null || !IsCurrent(account))
            {
                LastStorageError = "The saves on this computer could not be read.";
                return fallback;
            }

            await account.Queue.WaitAsync();
            try
            {
                return IsCurrent(account) ? await operation(account) : fallback;
            }
            catch (SaveStoreException error)
            {
                if (IsCurrent(account)) LastStorageError = error.Message;
                return fallback;
            }
            catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException or OverflowException or NullReferenceException)
            {
                if (IsCurrent(account)) LastStorageError = "The save service sent an unreadable answer.";
                return fallback;
            }
            finally { account.Queue.Release(); }
        }

        /// <summary>Loads documents and slots together, sharing the request with simultaneous callers.</summary>
        public Task<bool> LoadAccountAsync()
        {
            // Retry after the saves could not be opened at all.
            if (_account == null && _open != null)
            {
                Connect(_open);
                return _account?.Loading ?? Task.FromResult(false);
            }
            var active = _account;
            if (active == null || !IsCurrent(active)) return Task.FromResult(false);
            if (active.Loading is { IsCompleted: false } pendingLoad) return pendingLoad;
            // Publish the shared task before a synchronous fixture can raise AccountLoaded.
            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            active.Loading = completion.Task;
            _ = CompleteAccountLoadAsync(completion);
            return completion.Task;
        }

        /// <summary>Settles the account-owned task when the serialized load completes.</summary>
        private async Task CompleteAccountLoadAsync(TaskCompletionSource<bool> completion)
        {
            try { completion.SetResult(await RunAsync(false, LoadDocumentsAsync)); }
            catch (Exception error) { completion.SetException(error); }
        }

        /// <summary>Publishes documents and slots together after checking account identity.</summary>
        private async Task<bool> LoadDocumentsAsync(Account account)
        {
            var docs = await account.Store.GetAccountDocsAsync();
            if (!IsCurrent(account)) return false;
            var slots = await account.Store.ListSlotsAsync();
            if (!IsCurrent(account)) return false;
            // An optimistic write queued behind this reload must stay visible until its own request succeeds.
            foreach (var (key, pending) in account.PendingDocs) docs[key] = pending.Json;
            AccountDocs.ReplaceAll(docs);
            account.Slots = slots.ToList();
            LastStorageError = "";
            AccountLoaded?.Invoke(true);
            return IsCurrent(account);
        }

        /// <summary>Creates and selects a campaign, or returns -1 if the request cannot complete.</summary>
        public Task<int> CreateNewSessionAsync(string characterName) => RunAsync(-1, async account =>
        {
            var slot = await account.Store.CreateSlotAsync(characterName);
            if (!IsCurrent(account)) return -1;
            account.Slots.Insert(0, slot);
            Select(slot);
            LastStorageError = "";
            return slot.Id;
        });

        /// <summary>Refreshes the menu's campaign rows in most-recently-played order.</summary>
        public Task<IReadOnlyList<Dictionary<string, object>>> GetAllSessionsAsync() =>
            RunAsync<IReadOnlyList<Dictionary<string, object>>>(Array.Empty<Dictionary<string, object>>(), async account =>
            {
                var slots = await account.Store.ListSlotsAsync();
                if (!IsCurrent(account)) return Array.Empty<Dictionary<string, object>>();
                account.Slots = slots.ToList();
                LastStorageError = "";
                return slots.Select(RowOf).ToArray();
            });

        /// <summary>Reads one campaign summary without changing which campaign is selected.</summary>
        public Task<Dictionary<string, object>> GetSessionAsync(int sessionId) =>
            RunAsync(new Dictionary<string, object>(), async account =>
            {
                var snapshot = await account.Store.GetSlotAsync(sessionId);
                if (!IsCurrent(account)) return new Dictionary<string, object>();
                LastStorageError = "";
                return snapshot == null ? new Dictionary<string, object>() : RowOf(snapshot.Slot);
            });

        /// <summary>Selects a campaign. Its last-played time is updated by its next commit.</summary>
        public Task<bool> LoadSessionAsync(int sessionId) => RunAsync(false, async account =>
        {
            var snapshot = await account.Store.GetSlotAsync(sessionId);
            if (!IsCurrent(account)) return false;
            LastStorageError = "";
            if (snapshot == null) return false;
            Select(snapshot.Slot);
            return true;
        });

        /// <summary>Advances a mission and adds score and collectibles under the existing revision rules.</summary>
        public Task UpdateSessionAsync(int sessionId, int level, int scoreIncrement, int collectablesIncrement) =>
            RunAsync(false, async account =>
            {
                var result = await SlotTransaction.RunAsync(account.Store, sessionId, snapshot => new SlotCommit(
                    snapshot.Slot.Revision, LevelAtLeast: Math.Clamp(level, 1, 99),
                    ScoreAdd: Math.Max(0, scoreIncrement), CollectablesAdd: Math.Max(0, collectablesIncrement)));
                if (!IsCurrent(account)) return false;
                if (result.Outcome is not (CommitOutcome.Committed or CommitOutcome.AlreadyCommitted))
                {
                    LastStorageError = string.IsNullOrEmpty(result.Error) ? "The campaign could not be saved. Retry." : result.Error;
                    return false;
                }
                LastStorageError = "";
                if (result.Snapshot != null)
                {
                    var slot = result.Snapshot.Slot;
                    account.Slots.RemoveAll(s => s.Id == slot.Id);
                    account.Slots.Insert(0, slot);
                    if (CurrentSessionId == slot.Id) Select(slot);
                }
                return true;
            });

        /// <summary>Retained for callers that previously wrote last-played separately from a commit.</summary>
        public Task UpdateLastPlayedAsync(int sessionId) => Task.CompletedTask;

        /// <summary>Deletes one account campaign and clears the selection if it was selected.</summary>
        public Task<bool> DeleteSessionAsync(int sessionId) => RunAsync(false, async account =>
        {
            await account.Store.DeleteSlotAsync(sessionId);
            if (!IsCurrent(account)) return false;
            account.Slots.RemoveAll(slot => slot.Id == sessionId);
            if (CurrentSessionId == sessionId) ClearSelection();
            LastStorageError = "";
            return true;
        });

        /// <summary>Deletes all campaigns belonging to the active account.</summary>
        public Task<bool> DeleteAllSessionsAsync() => RunAsync(false, async account =>
        {
            await account.Store.DeleteAllSlotsAsync();
            if (!IsCurrent(account)) return false;
            account.Slots.Clear();
            ClearSelection();
            LastStorageError = "";
            return true;
        });

        /// <summary>Checks the cache for campaigns without making a server request.</summary>
        public bool HasSessions() => AccountReady && _account.Slots.Count > 0;

        /// <summary>Formats the API's timestamp to the minute for display in the campaign menu.</summary>
        public string FormatDatetime(string value)
        {
            if (string.IsNullOrEmpty(value)) return "Unknown";
            var parts = value.Replace('T', ' ').Split(':');
            return parts.Length >= 2 ? parts[0] + ":" + parts[1] : parts[0];
        }

        /// <summary>Reads a cached settings object or returns an empty object when absent or invalid.</summary>
        public JsonObject ReadState(string key)
        {
            try { return JsonNode.Parse(ReadStateJson(key)) as JsonObject ?? new JsonObject(); }
            catch (JsonException) { return new JsonObject(); }
        }

        /// <summary>Returns the signed-in account's cached JSON, or an empty object if unavailable.</summary>
        public string ReadStateJson(string key) => AccountReady ? AccountDocs.Get(key) ?? "{}" : "{}";

        /// <summary>Serializes an account settings object and schedules it for upload.</summary>
        public bool WriteState(string key, JsonObject value) => WriteStateJson(key, value.ToJsonString());

        /// <summary>Updates account settings in memory immediately and queues their replacement on the server.</summary>
        public bool WriteStateJson(string key, string json)
        {
            if (!AccountReady) return false;
            if (!IsAccountDocument(key, json))
            {
                LastStorageError = "The account setting is invalid.";
                return false;
            }
            AccountDocs.Set(key, json);
            var pending = new PendingDoc(json);
            _account.PendingDocs[key] = pending;
            _ = RunAsync(false, async account =>
            {
                try
                {
                    await account.Store.PutAccountDocAsync(key, json);
                    if (!IsCurrent(account)) return false;
                    LastStorageError = "";
                    return true;
                }
                finally
                {
                    if (account.PendingDocs.TryGetValue(key, out var latest) && ReferenceEquals(latest, pending))
                        account.PendingDocs.Remove(key);
                }
            });
            return true;
        }

        /// <summary>Checks the backend's account document keys and requires an object payload before caching.</summary>
        private static bool IsAccountDocument(string key, string json)
        {
            if (key is not ("user_settings" or "user_keybindings" or "input_prompt_settings" or "operative_progression") ||
                string.IsNullOrWhiteSpace(json)) return false;
            try { return JsonNode.Parse(json) is JsonObject; }
            catch (JsonException) { return false; }
        }

        /// <summary>Applies the selected slot to the synchronous menu state.</summary>
        private void Select(SaveSlot slot)
        {
            CurrentSessionId = slot.Id;
            CurrentSessionData = RowOf(slot);
        }

        /// <summary>Returns to direct-scene state with no campaign selected.</summary>
        private void ClearSelection()
        {
            CurrentSessionId = -1;
            CurrentSessionData = new Dictionary<string, object>();
        }

        /// <summary>Preserves the original original keys and the integer score clamp in menu summaries.</summary>
        private static Dictionary<string, object> RowOf(SaveSlot slot) => new()
        {
            ["id"] = slot.Id, ["character"] = slot.Character, ["current_level"] = slot.CurrentLevel,
            ["total_score"] = (int)Math.Min(int.MaxValue, slot.TotalScore), ["collectables"] = slot.Collectables,
            ["created_at"] = slot.CreatedAt, ["last_played"] = slot.LastPlayed,
        };
    }
}
