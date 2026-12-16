using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>Exercises account cache state and real session operations without contacting an account.</summary>
    public sealed class SessionManagerTests
    {
        /// <summary>Models a request dispatched on a previous account before its response is released.</summary>
        private sealed class DeferredCreateStore : ISaveStore
        {
            private readonly InMemorySaveStore _store = new();
            /// <summary>The pending create that the test completes after switching accounts.</summary>
            public readonly TaskCompletionSource<SaveSlot> Pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
            /// <summary>Whether the old create reached this store before the switch.</summary>
            public bool Started { get; private set; }

            /// <inheritdoc/>
            public Task<SaveSlot> CreateSlotAsync(string character) { Started = true; return Pending.Task; }
            /// <inheritdoc/>
            public Task<IReadOnlyList<SaveSlot>> ListSlotsAsync() => _store.ListSlotsAsync();
            /// <inheritdoc/>
            public Task<SlotSnapshot> GetSlotAsync(int id) => _store.GetSlotAsync(id);
            /// <inheritdoc/>
            public Task<CommitResult> CommitAsync(int id, SlotCommit commit) => _store.CommitAsync(id, commit);
            /// <inheritdoc/>
            public Task<bool> DeleteSlotAsync(int id) => _store.DeleteSlotAsync(id);
            /// <inheritdoc/>
            public Task<int> DeleteAllSlotsAsync() => _store.DeleteAllSlotsAsync();
            /// <inheritdoc/>
            public Task<Dictionary<string, string>> GetAccountDocsAsync() => _store.GetAccountDocsAsync();
            /// <inheritdoc/>
            public Task PutAccountDocAsync(string key, string value) => _store.PutAccountDocAsync(key, value);
        }

        private GameObject _fixture;
        private ISaveStore _previousStore;
        private SessionManager _session;

        /// <summary>Starts the real session manager; each test supplies its own store.</summary>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _previousStore = SaveStore.Current;
            if (ManagerRoot.Instance != null)
            {
                Object.Destroy(ManagerRoot.Instance.gameObject);
                yield return null;
            }

            _fixture = new GameObject("Session test");
            _session = _fixture.AddComponent<SessionManager>();
            _session.Initialize();
        }

        /// <summary>Disposes the isolated managers and restores the project's store.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_fixture);
            yield return null;
            SaveStore.Current = _previousStore;
        }

        /// <summary>Runs the campaign slot lifecycle and verifies offline failures keep the cached selection.</summary>
        [UnityTest]
        public IEnumerator SlotOperationsAndOfflineErrors()
        {
            var store = new InMemorySaveStore();
            SaveStore.Current = store;
            _session.Connect(null);
            yield return Await(_session.LoadAccountAsync());
            Assert.That(_session.AccountReady, Is.True);
            var create = _session.CreateNewSessionAsync("cyber_shogun");
            yield return Await(create);
            int id = create.Result;
            Assert.That(id, Is.GreaterThan(0));
            yield return Await(_session.UpdateSessionAsync(id, 4, 120, 2));
            yield return Await(_session.UpdateSessionAsync(id, 2, 30, 1));
            Assert.That(_session.CurrentSessionData["current_level"], Is.EqualTo(4));
            Assert.That(_session.CurrentSessionData["total_score"], Is.EqualTo(150));
            Assert.That(_session.CurrentSessionData["collectables"], Is.EqualTo(3));
            Assert.That(_session.WriteStateJson("user_settings", "{\"volume\":0.5}"), Is.True);
            Assert.That(_session.WriteStateJson("user_settings", "[]"), Is.False);
            Assert.That(_session.ReadStateJson("user_settings"), Is.EqualTo("{\"volume\":0.5}"));

            store.Offline = true;
            var read = _session.GetAllSessionsAsync();
            yield return Await(read);
            Assert.That(read.Result, Is.Empty);
            Assert.That(_session.LastStorageError, Does.Contain("could not be reached"));
            Assert.That(_session.CurrentSessionId, Is.EqualTo(id));
            Assert.That(_session.HasSessions(), Is.True);

            store.Offline = false;
            yield return Await(_session.DeleteSessionAsync(id));
            Assert.That(_session.LastStorageError, Is.Empty);
            Assert.That(_session.CurrentSessionId, Is.EqualTo(-1));
            Assert.That(_session.HasSessions(), Is.False);
        }

        /// <summary>A prior account's late create and pending writes cannot repopulate the new account's state.</summary>
        [UnityTest]
        public IEnumerator AccountSwitchDiscardsOldResults()
        {
            var old = new DeferredCreateStore();
            SaveStore.Current = old;
            _session.Connect(null);
            yield return Await(_session.LoadAccountAsync());
            var create = _session.CreateNewSessionAsync("old-account");
            Assert.That(old.Started, Is.True);
            Assert.That(_session.WriteStateJson("user_settings", "{\"old\":true}"), Is.True);

            var replacement = new InMemorySaveStore();
            SaveStore.Current = replacement;
            _session.Connect(null);
            yield return Await(_session.LoadAccountAsync());
            Assert.That(_session.AccountReady, Is.True);
            old.Pending.SetResult(new SaveSlot(52, "old-account", 1, 0, 0, "", "", 0));
            yield return Await(create);
            Assert.That(create.Result, Is.EqualTo(-1));
            Assert.That(_session.CurrentSessionId, Is.EqualTo(-1));
            Assert.That(_session.ReadStateJson("user_settings"), Is.EqualTo("{}"));
            Assert.That(_session.LastStorageError, Is.Empty);
            Assert.That(old.GetAccountDocsAsync().Result, Is.Empty);
            Assert.That(replacement.GetAccountDocsAsync().Result, Is.Empty);
        }

        /// <summary>Restores saved chords and style through the real account event, then resets preferences across identities.</summary>
        [UnityTest]
        public IEnumerator InputPreferencesFollowTheAccount()
        {
            var locale = _fixture.AddComponent<LocaleService>();
            var global = _fixture.AddComponent<Global>();
            var prompts = _fixture.AddComponent<InputPromptService>();
            locale.Initialize();
            global.Initialize();
            prompts.Initialize();
            prompts.Connect(global, _session, locale);
            global.Connect(_session);

            var first = new InMemorySaveStore();
            yield return Await(first.PutAccountDocAsync("user_keybindings",
                "{\"left\":[90],\"right\":[],\"jump\":[\"invalid\"],\"escape\":[{\"physical\":4194306,\"shift\":true}]}"));
            yield return Await(first.PutAccountDocAsync("input_prompt_settings", "{\"glyph_style\":6.0}"));
            SaveStore.Current = first;
            _session.Connect(null);
            yield return Await(_session.LoadAccountAsync());
            Assert.That(prompts.Style, Is.EqualTo(ControllerGlyphStyle.XboxOne));
            Assert.That(prompts.Binding("left", false), Is.EqualTo("Z"));
            Assert.That(prompts.Binding("right", false), Is.EqualTo("Unbound"));
            Assert.That(prompts.Binding("jump", false), Is.EqualTo("Up / Space"));
            Assert.That(prompts.Binding("escape", false), Is.EqualTo("Shift+Tab"));
            Assert.That(prompts.Actions.Catalog["right"].Bindings, Has.Length.EqualTo(2));

            Assert.That(prompts.RebindKeyboard("left", true, AxInputCatalog.Keyboard(67, 0, false, true, false, false)!), Is.True);
            Assert.That(prompts.SetStyle((int)ControllerGlyphStyle.PlayStation), Is.True);
            yield return Await(_session.LoadAccountAsync());
            Assert.That(prompts.Binding("left", false), Is.EqualTo("Ctrl+C"));
            Assert.That(prompts.Style, Is.EqualTo(ControllerGlyphStyle.PlayStation));

            var second = new InMemorySaveStore();
            yield return Await(second.PutAccountDocAsync("user_keybindings", "{\"jump\":[86.0]}"));
            yield return Await(second.PutAccountDocAsync("input_prompt_settings", "{\"glyph_style\":2.5}"));
            SaveStore.Current = second;
            _session.Connect(null);
            yield return Await(_session.LoadAccountAsync());
            Assert.That(prompts.Style, Is.EqualTo(ControllerGlyphStyle.AutoDetect));
            Assert.That(prompts.Binding("left", false), Is.EqualTo("Left / A"));
            Assert.That(prompts.Binding("right", false), Is.EqualTo("Right / D"));
            Assert.That(prompts.Binding("jump", false), Is.EqualTo("V"));

            _session.Close();
            Assert.That(prompts.Binding("jump", false), Is.EqualTo("Up / Space"));
            Assert.That(prompts.Style, Is.EqualTo(ControllerGlyphStyle.AutoDetect));
        }

        /// <summary>Waits for a task with a frame-based time limit and propagates its error to NUnit.</summary>
        private static IEnumerator Await(Task task)
        {
            float expires = Time.realtimeSinceStartup + 10;
            while (!task.IsCompleted && Time.realtimeSinceStartup < expires) yield return null;
            Assert.That(task.IsCompleted, Is.True, "The session operation did not finish.");
            task.GetAwaiter().GetResult();
        }
    }
}
