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
    /// <summary>
    /// Where the signed-in account buttons sit on the real main menu for an Epic player: all three must be on screen
    /// and clear of the menu's own buttons. It also saves a screenshot for a person to look at.
    /// </summary>
    public sealed class AccountLayoutTests
    {
        /// <summary>An Epic that is always reachable and signs in as a guest.</summary>
        private sealed class ReachableEpic : IPlatformServices
        {
            private static readonly PlatformPlayer Guest = new("abc123", "Guest", true);
            public PlatformPlayer Player { get; private set; }
            public PlatformPlayer Remembered => null;
            public Task<bool> SignInAsync(PlatformSignIn how) { Player = Guest; return Task.FromResult(true); }
            public Task SignOutAsync() { Player = null; return Task.CompletedTask; }
            public Task<bool> DeleteDataAsync() => Task.FromResult(true);
            public Task<IReadOnlyList<string>> ListAsync() => Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
            public Task<(bool Ok, string Text)> ReadAsync(string name) => Task.FromResult((true, (string)null));
            public Task<bool> WriteAsync(string name, string text) => Task.FromResult(true);
            public Task<bool> DeleteAsync(string name) => Task.FromResult(true);
            public Task<bool> SubmitScoreAsync(long score) => Task.FromResult(true);
            public Task<IReadOnlyList<FrontEndLeaderboard.Entry>> QueryBoardAsync() =>
                Task.FromResult<IReadOnlyList<FrontEndLeaderboard.Entry>>(Array.Empty<FrontEndLeaderboard.Entry>());
            public void SetPresence(string templateId, IReadOnlyDictionary<string, string> parameters = null) { }
        }

        private GameObject _fixture;
        private ISaveStore _previousStore;
        private HttpClient _http;
        private string _folder;

        /// <summary>Starts the managers with the stand-in Epic and opens the main menu.</summary>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            if (FrontEndHost.Instance != null) Object.Destroy(FrontEndHost.Instance.gameObject);
            yield return null;
            _previousStore = SaveStore.Current;
            _folder = Path.Combine(Path.GetTempPath(), "axiom-layout-" + Guid.NewGuid());
            _fixture = new GameObject("Account layout fixture");
            _http = new HttpClient();
            var sessions = _fixture.AddComponent<SessionManager>();
            sessions.Initialize();
            var auth = _fixture.AddComponent<AuthManager>();
            auth.Initialize(new AccountAuthentication("http://localhost/api", _http, null, _ => true,
                (_, _) => Task.CompletedTask), new ReachableEpic());
            auth.SavesRoot = _folder;
            sessions.Connect(auth);
            _fixture.AddComponent<LocaleService>().Initialize();
            var global = _fixture.AddComponent<Global>();
            global.Initialize();
            global.Connect(sessions);
            var prompts = _fixture.AddComponent<InputPromptService>();
            prompts.Initialize();
            prompts.Connect(global, sessions, LocaleService.Instance);
            FrontEndHost.Open("main_menu");
            yield return null;
            var signIn = auth.SignInAsync(PlatformSignIn.Guest);
            while (!signIn.IsCompleted) yield return null;
            var load = sessions.LoadAccountAsync();
            while (!load.IsCompleted) yield return null;
            for (int i = 0; i < 10; i++) yield return null;
        }

        /// <summary>Closes the menu and removes the temporary save folder.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (FrontEndHost.Instance != null) Object.Destroy(FrontEndHost.Instance.gameObject);
            Object.Destroy(_fixture);
            yield return null;
            _http.Dispose();
            SaveStore.Current = _previousStore;
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        /// <summary>A named rectangle's world-space bounds, or null when there is no such object.</summary>
        private static Rect? Bounds(string name)
        {
            RectTransform rect = FrontEndHost.Instance.GetComponentsInChildren<RectTransform>(false)
                .FirstOrDefault(r => r.name == name);
            if (rect == null) return null;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        /// <summary>The three account buttons are visible, on the canvas and not on top of the menu's own buttons.</summary>
        [UnityTest]
        public IEnumerator TheThreeAccountButtonsFitBesideTheMenu()
        {
            string shot = Path.Combine(Application.temporaryCachePath, "account-layout.png");
            if (File.Exists(shot)) File.Delete(shot);
            ScreenCapture.CaptureScreenshot(shot);
            yield return new WaitForEndOfFrame();
            yield return null;

            Canvas canvas = FrontEndHost.Instance.GetComponentInParent<Canvas>() ?? FrontEndHost.Instance.GetComponentInChildren<Canvas>();
            Rect screen = ((RectTransform)canvas.rootCanvas.transform).rect;
            var corners = new Vector3[4];
            ((RectTransform)canvas.rootCanvas.transform).GetWorldCorners(corners);
            screen = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);

            Rect? logout = Bounds("Logout"), deleteAccount = Bounds("DeleteAccountButton"), deleteLocal = Bounds("DeleteLocalButton");
            Rect? frame = Bounds("ProfileFrame"), menu = Bounds("ButtonContainer");
            string report = $"screen {screen}; frame {frame}; logout {logout}; deleteAccount {deleteAccount}; deleteLocal {deleteLocal}; menu {menu}; screenshot {shot}";
            Debug.Log("Account layout: " + report);

            Assert.That(logout, Is.Not.Null, report);
            Assert.That(deleteAccount, Is.Not.Null, report);
            Assert.That(deleteLocal, Is.Not.Null, report);
            foreach (Rect? button in new[] { logout, deleteAccount, deleteLocal })
            {
                Assert.That(button.Value.xMin, Is.GreaterThanOrEqualTo(screen.xMin - 1f), "left edge on screen: " + report);
                Assert.That(button.Value.xMax, Is.LessThanOrEqualTo(screen.xMax + 1f), "right edge on screen: " + report);
                Assert.That(button.Value.yMin, Is.GreaterThanOrEqualTo(screen.yMin - 1f), "bottom edge on screen: " + report);
                Assert.That(button.Value.yMax, Is.LessThanOrEqualTo(screen.yMax + 1f), "top edge on screen: " + report);
            }
            Assert.That(deleteLocal.Value.Overlaps(logout.Value), Is.False, "overlaps Logout: " + report);
            Assert.That(deleteLocal.Value.Overlaps(deleteAccount.Value), Is.False, "overlaps Delete Account: " + report);
            if (menu != null)
                Assert.That(frame.Value.Overlaps(menu.Value), Is.False, "the account frame covers the menu buttons: " + report);
        }
    }
}
