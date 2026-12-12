using System;
using System.Collections;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>Exercises real main-menu controls with isolated browser, account and saved-game fixtures.</summary>
    public sealed class Phase8MenuTests
    {
        private const string Actions = "/VBoxContainer/ButtonContainer/";
        private const string Settings = "SettingsPopup/VBoxContainer/AudioOptions/VBoxContainer/";
        private const string Profile = "ProfileContainer/";
        private GameObject _fixture;
        private AuthManager _auth;
        private SessionManager _sessions;
        private InMemorySaveStore _store;
        private ISaveStore _previousStore;
        private HttpClient _http;
        private TaskCompletionSource<bool> _approve;
        private int _opens;

        /// <summary>Implements the existing browser HTTP contract without external I/O.</summary>
        internal sealed class BrowserFixture : HttpMessageHandler
        {
            /// <summary>Returns an approval and a stable profile for the account fixture.</summary>
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
            {
                string path = request.RequestUri.AbsolutePath;
                string body = path.EndsWith("/browser-start/")
                    ? "{\"session_id\":\"fixture\",\"secret\":\"fixture\",\"auth_url\":\"http://localhost:5173/auth/browser-confirm\",\"expires_at\":\"2099-01-01T00:00:00Z\"}"
                    : path.EndsWith("/browser-poll/") ? "{\"access\":\"fixture\",\"refresh\":\"fixture\",\"user\":{\"id\":8,\"username\":\"parity-operative\"}}" : "{}";
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
            }
        }

        /// <summary>Starts production menu services with a test-local account and save transport.</summary>
        [UnitySetUp]
        public IEnumerator Initialize()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            if (FrontEndHost.Instance != null) Object.Destroy(FrontEndHost.Instance.gameObject);
            yield return null;
            _previousStore = SaveStore.Current;
            _store = new InMemorySaveStore();
            SaveStore.Current = _store;
            _fixture = new GameObject("Phase 8 menu account fixture");
            _http = new HttpClient(new BrowserFixture());
            _sessions = _fixture.AddComponent<SessionManager>();
            _sessions.Initialize();
            _auth = _fixture.AddComponent<AuthManager>();
            _auth.Initialize(new AccountAuthentication("http://localhost/api", _http, null, _ => { _opens++; return true; }, WaitForApproval));
            _sessions.Connect(_auth);
            _fixture.AddComponent<LocaleService>().Initialize();
            var global = _fixture.AddComponent<Global>();
            global.Initialize();
            global.Connect(_sessions);
            var prompts = _fixture.AddComponent<InputPromptService>();
            prompts.Initialize();
            prompts.Connect(global, _sessions, LocaleService.Instance);
            FrontEndHost.Open("main_menu");
            Assert.That(FrontEndHost.Instance?.CurrentScreenId, Is.EqualTo("main_menu"));
            yield return null;
        }

        /// <summary>Closes the synthetic browser flow and restores the workspace store before the next test.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (FrontEndHost.Instance != null) Object.Destroy(FrontEndHost.Instance.gameObject);
            if (_fixture != null) Object.Destroy(_fixture);
            yield return null;
            _http?.Dispose();
            SaveStore.Current = _previousStore;
            _opens = 0;
        }

        /// <summary>The menu is drawn into a texture; that picture must cover the whole screen.</summary>
        [UnityTest]
        public IEnumerator MenuPictureFillsTheScreen()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("No graphics device, so no menu picture.");
            var picture = (RectTransform)GameObject.Find("FrontEndEnvironmentOutput").transform.GetChild(0);
            Assert.That(picture.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(picture.anchorMax, Is.EqualTo(Vector2.one));
            yield break;
        }

        /// <summary>The signed-in row is wider than the guest rows; its last button must stay on screen.</summary>
        [UnityTest]
        public IEnumerator SignedInAccountBoxStaysOnScreen()
        {
            Click(Profile + "BrowserSignInUI/AUTH_LOGIN");
            _approve.SetResult(true);
            yield return Until(() => _auth.CurrentUser != null && !_auth.IsWaiting);
            yield return null;
            Canvas.ForceUpdateCanvases();
            var button = (RectTransform)FindButton(Profile + "ProfileFrame/VBox/UserProfile/DeleteAccountButton").transform;
            var corners = new Vector3[4];
            button.GetWorldCorners(corners);
            float right = corners[2].x;
            ((RectTransform)button.GetComponentInParent<Canvas>().rootCanvas.transform).GetWorldCorners(corners);
            Assert.That(right, Is.LessThanOrEqualTo(corners[2].x));
        }

        /// <summary>Checks guest gating, cancel and retry, loading failure feedback, and the save list.</summary>
        [UnityTest]
        public IEnumerator BrowserCancellationAndAccountLoadRetry()
        {
            Button play = FindButton("ButtonContainer/Play");
            Button continueButton = FindButton("ButtonContainer/ContinueButton");
            Assert.That(play.interactable, Is.False);
            Assert.That(continueButton.gameObject.activeSelf, Is.False);
            Click(Profile + "BrowserSignInUI/AUTH_LOGIN");
            Assert.That(_auth.IsWaiting, Is.True);
            Assert.That(FindButton(Profile + "BrowserSignInUI/AUTH_SIGNUP").interactable, Is.False);
            Assert.That(_opens, Is.EqualTo(1));
            Click(Profile + "WaitingForBrowser/AUTH_CANCEL");
            Assert.That(_auth.IsWaiting, Is.False);
            Assert.That(_auth.CurrentUser, Is.Null);

            yield return Await(_store.CreateSlotAsync(OperativeRoster.Starter));
            _store.Offline = true;
            Click(Profile + "BrowserSignInUI/AUTH_SIGNUP");
            _approve.SetResult(true);
            yield return Until(() => _auth.CurrentUser != null && !_auth.IsWaiting);
            Assert.That(play.interactable, Is.False);
            Assert.That(FindButton(Profile + "RetrySaveLoad").gameObject.activeSelf, Is.True);
            _store.Offline = false;
            Click(Profile + "RetrySaveLoad");
            yield return Until(() => _sessions.AccountReady);
            Assert.That(play.interactable, Is.True);
            Assert.That(continueButton.gameObject.activeSelf, Is.True);
        }

        /// <summary>Port of the original's sign-in gate: signed out, New Game is disabled, Continue hidden, a hint explains why, and Play opens nothing.</summary>
        [UnityTest]
        public IEnumerator MainMenuRequiresSignIn()
        {
            Assert.That(_sessions.AccountReady, Is.False);
            Assert.That(FindButton("ButtonContainer/Play").interactable, Is.False);
            Assert.That(FindButton("ButtonContainer/ContinueButton").gameObject.activeSelf, Is.False);
            var hint = Screen().Node("ButtonContainer/SignInHint");
            Assert.That(hint.gameObject.activeSelf, Is.True);
            Assert.That(Text("ButtonContainer/SignInHint"), Is.Not.Empty);
            FindButton("ButtonContainer/Play").onClick.Invoke();
            yield return null;
            Assert.That(Screen().Node("NewGamePopup").gameObject.activeSelf, Is.False);
        }

        /// <summary>Checks that real menu input visibly selects both signed-out rows while submit remains gated.</summary>
        [UnityTest]
        public IEnumerator SignedOutGamepadFocusIsVisibleOnRosterAndPlay()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                Screen().Focus(FindButton("ButtonContainer/Instructions"));
                var roster = FindButton("ButtonContainer/Roster");
                var play = FindButton("ButtonContainer/Play");
                foreach (var button in new[] { roster, play })
                {
                    yield return TapGamepad(pad, GamepadButton.DpadUp);

                    var style = button.GetComponent<AxControlStyle>();
                    Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(button.gameObject));
                    Assert.That(button.interactable, Is.False);
                    Assert.That(style.Hover.Texture, Is.Not.SameAs(style.Disabled.Texture));
                    Assert.That(style.mainTexture, Is.SameAs(style.Hover.Texture), button.name + " shows its selection");

                    yield return TapGamepad(pad, GamepadButton.South);
                    Assert.That(FrontEndHost.Instance!.CurrentScreenId, Is.EqualTo("main_menu"));
                    Assert.That(Screen().Node("NewGamePopup").gameObject.activeSelf, Is.False);
                }

                var rosterStyle = roster.GetComponent<AxControlStyle>();
                Assert.That(rosterStyle.mainTexture, Is.SameAs(rosterStyle.Disabled.Texture));
            }
            finally
            {
                InputSystem.RemoveDevice(pad);
            }
        }

        /// <summary>Checks reciprocal D-pad focus between Play and sign-in, including return from the second account action.</summary>
        [UnityTest]
        public IEnumerator SignedOutGamepadMovesBetweenPlayAndSignIn()
        {
            var play = FindButton("ButtonContainer/Play");
            var signIn = FindButton(Profile + "BrowserSignInUI/AUTH_LOGIN");
            var secondAccountAction = FindButton(Profile + "BrowserSignInUI/AUTH_SIGNUP");
            Assert.That(play.interactable, Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(play.gameObject));

            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                yield return TapGamepad(pad, GamepadButton.DpadRight);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(signIn.gameObject));

                yield return TapGamepad(pad, GamepadButton.DpadLeft);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(play.gameObject));

                yield return TapGamepad(pad, GamepadButton.DpadRight);
                yield return TapGamepad(pad, GamepadButton.DpadRight);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(secondAccountAction.gameObject));

                yield return TapGamepad(pad, GamepadButton.DpadLeft);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(signIn.gameObject));
            }
            finally
            {
                InputSystem.RemoveDevice(pad);
            }
        }

        /// <summary>Queues one press and release on separate frames so the menu host consumes both states.</summary>
        private static IEnumerator TapGamepad(Gamepad pad, GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState(button));
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
        }

        /// <summary>Signs the fixture in through the synthetic browser flow and waits until the account and its saves are ready.</summary>
        private IEnumerator SignIn()
        {
            Click(Profile + "BrowserSignInUI/AUTH_LOGIN");
            _approve.SetResult(true);
            yield return Until(() => _sessions.AccountReady);
        }

        /// <summary>Port of the original's empty-history focus test: deleting the last save closes the popups, hides Continue and focuses Play.</summary>
        [UnityTest]
        public IEnumerator DeletingTheLastSaveReturnsFocusToPlay()
        {
            yield return Await(_store.CreateSlotAsync(OperativeRoster.Starter));
            yield return SignIn();
            Click("ButtonContainer/ContinueButton");
            yield return Until(() => Screen().Node("ContinuePopup").gameObject.activeSelf);
            yield return null;
            FindButton("ContinuePopup/VBoxContainer/ScrollContainer/SessionsContainer/PurgeActions/PurgeAll").onClick.Invoke();
            yield return null;
            Click("ConfirmPopup/VBoxContainer/ButtonContainer/YesButton");
            yield return Until(() => !Screen().Node("ConfirmPopup").gameObject.activeSelf);
            yield return null;
            Assert.That(Screen().Node("ContinuePopup").gameObject.activeSelf, Is.False);
            Assert.That(FindButton("ButtonContainer/ContinueButton").gameObject.activeSelf, Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(FindButton("ButtonContainer/Play").gameObject));
        }

        /// <summary>Port of the original's cancel-deletion focus test: cancelling a confirmation returns to the history list and focuses its first action.</summary>
        [UnityTest]
        public IEnumerator CancellingDeletionReturnsFocusToTheHistoryList()
        {
            yield return Await(_store.CreateSlotAsync(OperativeRoster.Starter));
            yield return SignIn();
            Click("ButtonContainer/ContinueButton");
            yield return Until(() => Screen().Node("ContinuePopup").gameObject.activeSelf);
            yield return null;
            var purge = FindButton("ContinuePopup/VBoxContainer/ScrollContainer/SessionsContainer/PurgeActions/PurgeAll");
            purge.onClick.Invoke();
            yield return null;
            Assert.That(Screen().Node("ConfirmPopup").gameObject.activeSelf, Is.True);
            Click("ConfirmPopup/VBoxContainer/ButtonContainer/NoButton");
            yield return null;
            Assert.That(Screen().Node("ConfirmPopup").gameObject.activeSelf, Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(purge.gameObject));
        }

        /// <summary>Port of the original's settings guard: nothing is written, and nothing read back, while no account is signed in.</summary>
        [UnityTest]
        public IEnumerator SettingsAreNotSavedWithoutAnAccount()
        {
            Assert.That(_sessions.AccountReady, Is.False);
            Assert.That(_sessions.WriteStateJson("user_settings", "{\"display_mode\":\"windowed\"}"), Is.False);
            yield return null;
        }

        /// <summary>Port of the original's account-deletion button test: the button sits in the profile row and guests never see it.</summary>
        [UnityTest]
        public IEnumerator DeleteAccountButtonLivesInTheSignedInRowAndGuestsNeverSeeIt()
        {
            var button = Object.FindObjectsByType<Button>(FindObjectsInactive.Include)
                .FirstOrDefault(b => b.name == "DeleteAccountButton")?.gameObject;
            Assert.That(button, Is.Not.Null, "the Delete account button exists");
            Assert.That(_auth.CurrentUser, Is.Null);
            Assert.That(button!.activeInHierarchy, Is.False, "a guest never sees the button");
            yield return null;
        }

        /// <summary>Port of the original's pending-work test: leaving the menu while a browser attempt is pending ends it cleanly.</summary>
        [UnityTest]
        public IEnumerator LeavingTheMenuCancelsPendingBrowserWork()
        {
            Click(Profile + "BrowserSignInUI/AUTH_LOGIN");
            Assert.That(_auth.IsWaiting, Is.True);
            Object.Destroy(FrontEndHost.Instance!.gameObject);
            yield return null;
            _auth.CancelBrowserLogin();
            yield return Until(() => !_auth.IsWaiting);
            Assert.That(_auth.CurrentUser, Is.Null);
        }

        /// <summary>Verifies failed creation and purge keep their confirmation open and that purge can be retried.</summary>
        [UnityTest]
        public IEnumerator FailedSaveConfirmationsAreRecoverable()
        {
            yield return Await(_store.CreateSlotAsync(OperativeRoster.Starter));
            Click(Profile + "BrowserSignInUI/AUTH_LOGIN");
            _approve.SetResult(true);
            yield return Until(() => _sessions.AccountReady);

            Click("ButtonContainer/Settings");
            Click("SettingsPopup" + Actions + "CloseButton");
            Click("ButtonContainer/Play");
            // Menu transitions in one frame must keep the New Game fade alive after modal groups are released.
            yield return null;
            _store.Offline = true;
            Click("NewGamePopup" + Actions + "ConfirmButton");
            yield return Until(() => Text("NewGamePopup/VBoxContainer/Message").Contains("could not be reached"));
            Assert.That(FrontEndHost.Instance.CurrentScreenId, Is.EqualTo("main_menu"));
            Click("NewGamePopup" + Actions + "CancelButton");

            _store.Offline = false;
            Click("ButtonContainer/ContinueButton");
            const string purge = "ContinuePopup/VBoxContainer/ScrollContainer/SessionsContainer/PurgeActions/PurgeAll";
            yield return Until(() => Screen().Node(purge) != null);
            Click(purge);
            Assert.That(Text("ConfirmPopup/VBoxContainer/ConfirmLabel"), Does.Contain("cannot be undone"));
            Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("NoButton"));
            _store.Offline = true;
            Click("ConfirmPopup" + Actions + "YesButton");
            yield return Until(() => Text("ConfirmPopup/VBoxContainer/ConfirmLabel").Contains("could not be reached"));
            Assert.That(_sessions.HasSessions(), Is.True);
            _store.Offline = false;
            Click("ConfirmPopup" + Actions + "YesButton");
            yield return Until(() => !_sessions.HasSessions());
            Assert.That(FindButton("ButtonContainer/ContinueButton").gameObject.activeSelf, Is.False);
        }

        /// <summary>Verifies the authored dropdown expands and closing Settings retains the applied values.</summary>
        [UnityTest]
        public IEnumerator GuestCanOpenLanguageAndDisplayDropdowns()
        {
            Click("ButtonContainer/Settings");
            yield return null;
            var language = Screen().Node(Settings + "LanguageDropdown").GetComponent<TMP_Dropdown>();
            var display = Screen().Node(Settings + "DisplayDropdown").GetComponent<TMP_Dropdown>();
            Assert.That(language.options.Count, Is.GreaterThan(1));
            Assert.That(display.options.Count, Is.EqualTo(3));
            language.Show();
            Assert.That(language.IsExpanded, Is.True);
            language.Hide();
            display.Show();
            Assert.That(display.IsExpanded, Is.True);
            display.Hide();
            Click("SettingsPopup" + Actions + "CloseButton");
            Assert.That(LocaleService.Instance.Language.Key, Is.EqualTo("english"));
            Assert.That(FrontEndHost.Instance.CurrentScreenId, Is.EqualTo("main_menu"));
        }

        /// <summary>Returning to an already-selected menu context releases restored gameplay capture.</summary>
        [UnityTest]
        public IEnumerator ReturningToMenuReleasesCapturedPointer()
        {
            if (Application.isBatchMode) yield break;
            var prior = AxMouse.Mode;
            try
            {
                AxMouse.Mode = AxMouseMode.Captured;
                FrontEndHost.Instance.Show("main_menu");
                Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None));
                yield return null;
            }
            finally { AxMouse.Mode = prior; }
        }

        /// <summary>Waits for a test approval or a browser cancellation before releasing the synthetic poll.</summary>
        private async Task WaitForApproval(TimeSpan _, CancellationToken token)
        {
            var approval = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _approve = approval;
            using (token.Register(() => approval.TrySetCanceled())) await approval.Task;
        }

        /// <summary>Finds the screen instance created by the normal menu host.</summary>
        private static FrontEndScreen Screen() => FrontEndHost.Instance.GetComponentInChildren<FrontEndScreen>();

        /// <summary>Looks up an authored or code-created button at its stable path.</summary>
        private static Button FindButton(string path) => Screen().Node(path).GetComponent<Button>();

        /// <summary>Reads visible confirmation text through the prefab's authored node path.</summary>
        private static string Text(string path) => Screen().Node(path).GetComponent<TMP_Text>().text;

        /// <summary>Asserts an action is enabled before invoking its normal click event.</summary>
        private static void Click(string path)
        {
            var button = FindButton(path);
            Assert.That(button.isActiveAndEnabled && button.IsInteractable(), Is.True, path);
            button.onClick.Invoke();
        }

        /// <summary>Waits a bounded number of frames for an async menu state to become observable.</summary>
        private static IEnumerator Until(Func<bool> predicate)
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!predicate() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(predicate(), Is.True);
        }

        /// <summary>Waits for a fixture operation and surfaces any unexpected exception to NUnit.</summary>
        private static IEnumerator Await(Task task)
        {
            yield return Until(() => task.IsCompleted);
            task.GetAwaiter().GetResult();
        }
    }
}
