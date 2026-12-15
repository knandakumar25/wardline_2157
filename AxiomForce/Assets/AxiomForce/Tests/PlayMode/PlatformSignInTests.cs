using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>Epic sign-in through the real managers, with a stand-in for Epic and a temporary save folder.</summary>
    public sealed class PlatformSignInTests
    {
        /// <summary>Stands in for Epic. <see cref="Reachable"/> false makes every sign-in fail.</summary>
        private sealed class FakeEpic : IPlatformServices
        {
            private static readonly PlatformPlayer Guest = new("abc123", "Guest", true);
            public readonly Dictionary<string, string> Files = new();
            public bool Reachable = true;

            public PlatformPlayer Player { get; private set; }
            public PlatformPlayer Remembered { get; private set; }
            public string LastPresenceTemplate { get; private set; }
            public IReadOnlyDictionary<string, string> LastPresenceParameters { get; private set; }

            public Task<bool> SignInAsync(PlatformSignIn how)
            {
                if (!Reachable || (how == PlatformSignIn.Remembered && Remembered == null)) return Task.FromResult(false);
                Player = Remembered = Guest;
                return Task.FromResult(true);
            }

            /// <summary>The game closing: signed out of this run, still remembered.</summary>
            public void Restart() => Player = null;

            public Task SignOutAsync()
            {
                Player = Remembered = null;
                return Task.CompletedTask;
            }

            public Task<bool> DeleteDataAsync()
            {
                Files.Clear();
                Player = Remembered = null;
                return Task.FromResult(true);
            }

            public Task<IReadOnlyList<string>> ListAsync() => Task.FromResult<IReadOnlyList<string>>(Files.Keys.ToArray());
            public Task<(bool Ok, string Text)> ReadAsync(string name) => Task.FromResult((true, Files.GetValueOrDefault(name)));
            public Task<bool> WriteAsync(string name, string text) { Files[name] = text; return Task.FromResult(true); }
            public Task<bool> DeleteAsync(string name) { Files.Remove(name); return Task.FromResult(true); }
            public Task<bool> SubmitScoreAsync(long score) => Task.FromResult(true);
            public Task<IReadOnlyList<FrontEndLeaderboard.Entry>> QueryBoardAsync() =>
                Task.FromResult<IReadOnlyList<FrontEndLeaderboard.Entry>>(Array.Empty<FrontEndLeaderboard.Entry>());
            public void SetPresence(string templateId, IReadOnlyDictionary<string, string> parameters = null)
            {
                LastPresenceTemplate = templateId;
                LastPresenceParameters = parameters;
            }
        }

        /// <summary>Answers the upload question the same way every time and records what it was shown.</summary>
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

        private readonly FakeEpic _epic = new();
        private GameObject _fixture;
        private ISaveStore _previousStore;
        private AuthManager _auth;
        private SessionManager _session;
        private HttpClient _http;
        private string _folder;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _previousStore = SaveStore.Current;
            if (ManagerRoot.Instance != null)
            {
                Object.Destroy(ManagerRoot.Instance.gameObject);
                yield return null;
            }
            // NUnit reuses one fixture object, so the stand-in is reset for each test.
            _epic.Files.Clear();
            _epic.Reachable = true;
            _ = _epic.SignOutAsync();
            _folder = Path.Combine(Path.GetTempPath(), "axiom-epic-" + Guid.NewGuid());
            // Offline play retries Epic quickly here, and the machine's own network does not matter.
            AuthManager.ReconnectDelays = new[] { 0.05f };
            AuthManager.NetworkLooksReachable = () => true;
            Start();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_fixture);
            yield return null;
            _http.Dispose();
            AuthManager.ReconnectDelays = new[] { 15f, 30f, 60f, 120f, 300f };
            AuthManager.NetworkLooksReachable = () => Application.internetReachability != NetworkReachability.NotReachable;
            SaveStore.Current = _previousStore;
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>Builds the managers as at game start.</summary>
        private void Start()
        {
            _fixture = new GameObject("Epic test");
            _session = _fixture.AddComponent<SessionManager>();
            _auth = _fixture.AddComponent<AuthManager>();
            _http = new HttpClient();
            _session.Initialize();
            _auth.Initialize(new AccountAuthentication("http://localhost/api", _http, null, _ => true,
                (_, _) => Task.CompletedTask), _epic);
            _auth.SavesRoot = _folder;
            _session.Connect(_auth);
        }

        private IEnumerator Restart()
        {
            Object.Destroy(_fixture);
            yield return null;
            _http.Dispose();
            _epic.Restart();
            Start();
        }

        /// <summary>Waits for <paramref name="done"/> to become true, failing the test after ten seconds.</summary>
        private static IEnumerator Until(Func<bool> done, string what)
        {
            float until = Time.realtimeSinceStartup + 10f;
            while (!done() && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(done(), Is.True, "Timed out waiting for: " + what);
        }

        /// <summary>Signs in, plays one campaign online, loses Epic, restarts offline and starts a second campaign.</summary>
        private IEnumerator PlayOfflineAfterAnOnlineStart()
        {
            yield return SignInAsGuestAndCreateACampaign();
            _epic.Reachable = false;
            yield return Restart();
            yield return Await(_auth.TryResumeAsync());
            yield return Await(_session.LoadAccountAsync());
            Assert.That(_auth.IsOffline, Is.True);
            var create = _session.CreateNewSessionAsync("oceanus");
            yield return Await(create);
            Assert.That(create.Result, Is.GreaterThan(0), _session.LastStorageError);
            Assert.That(_epic.Files.Keys, Does.Not.Contain($"slot_{create.Result}.json"));
        }

        private static IEnumerator Await(Task task)
        {
            float until = Time.realtimeSinceStartup + 10f;
            while (!task.IsCompleted && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(task.IsCompletedSuccessfully, Is.True, task.Exception?.ToString() ?? "Timed out.");
        }

        private IEnumerator SignInAsGuestAndCreateACampaign()
        {
            yield return Await(_auth.SignInAsync(PlatformSignIn.Guest));
            yield return Await(_session.LoadAccountAsync());
            Assert.That(_session.AccountReady, Is.True, _session.LastStorageError);
            var create = _session.CreateNewSessionAsync("cyber_shogun");
            yield return Await(create);
            Assert.That(create.Result, Is.GreaterThan(0), _session.LastStorageError);
        }

        [UnityTest]
        public IEnumerator AGuestSavesHereAndInTheCloud()
        {
            yield return SignInAsGuestAndCreateACampaign();

            Assert.That(_auth.CurrentUser.Username, Is.EqualTo("Guest"));
            Assert.That(_auth.IsOffline, Is.False);
            // The saves live in the player's SQLite database, not in JSON files.
            Assert.That(File.Exists(Path.Combine(_folder, "abc123", SqliteSaveFiles.DatabaseFileName)), Is.True);
            Assert.That(File.Exists(Path.Combine(_folder, "abc123", "slot_1.json")), Is.False);
            Assert.That(_epic.Files.Keys, Does.Contain("slot_1.json"));
            Assert.That(SaveStore.SignedIn, Is.SameAs(_session.ActiveStore));
        }

        [UnityTest]
        public IEnumerator ARememberedPlayerKeepsPlayingWhileEpicIsUnreachable()
        {
            yield return SignInAsGuestAndCreateACampaign();
            _epic.Reachable = false;
            yield return Restart();

            var resume = _auth.TryResumeAsync();
            yield return Await(resume);
            yield return Await(_session.LoadAccountAsync());

            Assert.That(resume.Result, Is.True);
            Assert.That(_auth.IsOffline, Is.True);
            Assert.That(_session.AccountReady, Is.True, _session.LastStorageError);
            Assert.That(_session.HasSessions(), Is.True);
        }

        /// <summary>When Epic answers again during play, the player is asked, and "Upload" sends the offline campaign.</summary>
        [UnityTest]
        public IEnumerator OfflineProgressIsOfferedWhenEpicComesBackAndSentOnAYes()
        {
            var consent = new ScriptedConsent { Answer = UploadDecision.Upload };
            _auth.UploadConsent = consent;
            yield return PlayOfflineAfterAnOnlineStart();
            _auth.UploadConsent = consent;

            _epic.Reachable = true;
            yield return Until(() => _epic.Files.Keys.Contains("slot_2.json"), "the offline campaign reaching the cloud");

            Assert.That(_auth.IsOffline, Is.False);
            Assert.That(consent.Asked, Has.Count.EqualTo(1));
            Assert.That(consent.Asked[0].Lines.Any(line => line.StartsWith("Campaign 2 (oceanus)")), Is.True);
        }

        /// <summary>"Not now" during play leaves the offline campaign on this computer only.</summary>
        [UnityTest]
        public IEnumerator SayingNotNowKeepsTheOfflineProgressOffTheCloud()
        {
            var consent = new ScriptedConsent { Answer = UploadDecision.NotNow };
            yield return PlayOfflineAfterAnOnlineStart();
            _auth.UploadConsent = consent;

            _epic.Reachable = true;
            yield return Until(() => consent.Asked.Count == 1, "the upload question");
            // Give anything wrongly queued time to arrive.
            float until = Time.realtimeSinceStartup + 0.5f;
            while (Time.realtimeSinceStartup < until) yield return null;

            Assert.That(_epic.Files.Keys, Does.Not.Contain("slot_2.json"));
            Assert.That(_session.HasSessions(), Is.True);
        }

        [UnityTest]
        public IEnumerator SomeoneWhoNeverSignedInHereCannotPlayOffline()
        {
            _epic.Reachable = false;
            var resume = _auth.TryResumeAsync();
            yield return Await(resume);
            var guest = _auth.SignInAsync(PlatformSignIn.Guest);
            yield return Await(guest);

            Assert.That(resume.Result || guest.Result, Is.False);
            Assert.That(_auth.CurrentUser, Is.Null);
            Assert.That(_session.AccountReady, Is.False);
        }

        [UnityTest]
        public IEnumerator SigningOutEndsOfflinePlay()
        {
            yield return SignInAsGuestAndCreateACampaign();
            _auth.Logout();
            Assert.That(_auth.CurrentUser, Is.Null);
            Assert.That(SaveStore.SignedIn, Is.Null);

            _epic.Reachable = false;
            var resume = _auth.TryResumeAsync();
            yield return Await(resume);
            Assert.That(resume.Result, Is.False);
        }

        [UnityTest]
        public IEnumerator DeletingDataRemovesBothCopiesAndSignsOut()
        {
            yield return SignInAsGuestAndCreateACampaign();
            var delete = _auth.DeleteDataAsync();
            yield return Await(delete);

            Assert.That(delete.Result, Is.True);
            Assert.That(_epic.Files, Is.Empty);
            Assert.That(Directory.Exists(Path.Combine(_folder, "abc123")), Is.False);
            Assert.That(_auth.CurrentUser, Is.Null);
        }

        /// <summary>Deleting local data online removes this computer's copy only: the cloud copy stays and the player stays signed in.</summary>
        [UnityTest]
        public IEnumerator DeletingLocalDataKeepsTheCloudCopyAndTheSignIn()
        {
            yield return SignInAsGuestAndCreateACampaign();
            Assert.That(_epic.Files.Keys, Does.Contain("slot_1.json"));

            var delete = _auth.DeleteLocalDataAsync();
            yield return Await(delete);

            Assert.That(delete.Result, Is.True);
            Assert.That(_epic.Files.Keys, Does.Contain("slot_1.json"));
            Assert.That(_auth.CurrentUser, Is.Not.Null);
        }

        /// <summary>A file that cannot be removed leaves the player signed in, returns false and shows a message.</summary>
        [UnityTest]
        public IEnumerator ALockedFileMakesDeletingLocalDataReportFailure()
        {
            yield return SignInAsGuestAndCreateACampaign();
            var statuses = new List<string>();
            _auth.OnBrowserStatus += statuses.Add;
            // Another program holding a file open stops Windows removing the folder.
            using var held = File.Open(Path.Combine(_folder, "abc123", "held.lock"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);

            var delete = _auth.DeleteLocalDataAsync();
            yield return Await(delete);

            Assert.That(delete.Result, Is.False);
            Assert.That(_auth.CurrentUser, Is.Not.Null);
            Assert.That(statuses.Last(), Is.EqualTo(AuthManager.LocalDeleteFailedStatus));
            _auth.OnBrowserStatus -= statuses.Add;
        }

        /// <summary>Deleting local data offline works without Epic and leaves an empty store; the player stays signed in.</summary>
        [UnityTest]
        public IEnumerator DeletingLocalDataWorksOffline()
        {
            yield return PlayOfflineAfterAnOnlineStart();
            Assert.That(_session.HasSessions(), Is.True);

            var delete = _auth.DeleteLocalDataAsync();
            yield return Await(delete);
            yield return Await(_session.LoadAccountAsync());

            Assert.That(delete.Result, Is.True);
            Assert.That(_auth.CurrentUser, Is.Not.Null);
            Assert.That(_auth.IsOffline, Is.True);
            Assert.That(_session.HasSessions(), Is.False);
            Assert.That(_epic.Files.Keys, Does.Not.Contain("slot_2.json"), "nothing was sent anywhere");
        }

        [UnityTest]
        public IEnumerator PresenceTemplateIsAppliedAndReplayedAfterSignIn()
        {
            _auth.SetPresence("main_menu");
            Assert.That(_epic.LastPresenceTemplate, Is.Null);

            yield return Await(_auth.SignInAsync(PlatformSignIn.Guest));
            Assert.That(_epic.LastPresenceTemplate, Is.EqualTo("main_menu"));

            _auth.SetPresence("campaign_mission", new Dictionary<string, string> { ["mission"] = "mission_1" });
            Assert.That(_epic.LastPresenceTemplate, Is.EqualTo("campaign_mission"));
            Assert.That(_epic.LastPresenceParameters["mission"], Is.EqualTo("mission_1"));
        }
    }
}
