using System;
using System.Collections;
using System.Linq;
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
    /// <summary>Exercises real main-menu controls with an isolated saved-game fixture.</summary>
    public sealed class Phase8MenuTests
    {
        private const string Actions = "/VBoxContainer/ButtonContainer/";
        private const string Settings = "SettingsPopup/VBoxContainer/AudioOptions/VBoxContainer/";
        private const string Profile = "ProfileContainer/";
        private GameObject _fixture;
        private SessionManager _sessions;
        private InMemorySaveStore _store;
        private ISaveStore _previousStore;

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
            _sessions = _fixture.AddComponent<SessionManager>();
            _sessions.Initialize();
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

        /// <summary>Destroys the menu and restores the workspace store before the next test.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (FrontEndHost.Instance != null) Object.Destroy(FrontEndHost.Instance.gameObject);
            if (_fixture != null) Object.Destroy(_fixture);
            yield return null;
            SaveStore.Current = _previousStore;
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

        /// <summary>With no sign-in at all, loading the saves is the only thing Play waits for.</summary>
        [UnityTest]
        public IEnumerator PlayIsAvailableWithoutSigningIn()
        {
            yield return Load();
            Assert.That(FindButton("ButtonContainer/Play").interactable, Is.True);
            Assert.That(FindButton("ButtonContainer/Roster").interactable, Is.True);
            Assert.That(Screen().Node("ButtonContainer/LoadingHint").gameObject.activeSelf, Is.False);
            Assert.That(Object.FindObjectsByType<Button>(FindObjectsInactive.Include)
                .Any(b => b.name.StartsWith("AUTH_") || b.name is "Logout" or "DeleteAccountButton"), Is.False);
        }

        /// <summary>A failure to read the saves keeps Play closed and offers Retry, which recovers.</summary>
        [UnityTest]
        public IEnumerator SaveLoadFailureOffersRetry()
        {
            yield return Await(_store.CreateSlotAsync(OperativeRoster.Starter));
            _store.Offline = true;
            _sessions.Connect(null);
            yield return Until(() => Screen().Node(Profile + "RetrySaveLoad").gameObject.activeSelf);
            Assert.That(FindButton("ButtonContainer/Play").interactable, Is.False);
            _store.Offline = false;
            Click(Profile + "RetrySaveLoad");
            yield return Until(() => _sessions.AccountReady);
            yield return null;
            Assert.That(FindButton("ButtonContainer/Play").interactable, Is.True);
            Assert.That(FindButton("ButtonContainer/ContinueButton").gameObject.activeSelf, Is.True);
        }

        /// <summary>Before the saves have loaded, New Game is disabled, Continue hidden and Play opens nothing.</summary>
        [UnityTest]
        public IEnumerator MainMenuWaitsForSaves()
        {
            Assert.That(_sessions.AccountReady, Is.False);
            Assert.That(FindButton("ButtonContainer/Play").interactable, Is.False);
            Assert.That(FindButton("ButtonContainer/ContinueButton").gameObject.activeSelf, Is.False);
            Assert.That(Screen().Node("ButtonContainer/LoadingHint").gameObject.activeSelf, Is.True);
            Assert.That(Text("ButtonContainer/LoadingHint"), Is.Not.Empty);
            FindButton("ButtonContainer/Play").onClick.Invoke();
            yield return null;
            Assert.That(Screen().Node("NewGamePopup").gameObject.activeSelf, Is.False);
        }

        /// <summary>Checks that real menu input visibly selects both unavailable rows while submit remains gated.</summary>
        [UnityTest]
        public IEnumerator GamepadFocusIsVisibleOnRosterAndPlayWhileLoading()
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

        /// <summary>Queues one press and release on separate frames so the menu host consumes both states.</summary>
        private static IEnumerator TapGamepad(Gamepad pad, GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState(button));
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
        }

        /// <summary>Loads the fixture's saves as boot does and waits until the menu may use them.</summary>
        private IEnumerator Load()
        {
            _sessions.Connect(null);
            yield return Until(() => _sessions.AccountReady);
            yield return null;
        }

        /// <summary>Port of the original's empty-history focus test: deleting the last save closes the popups, hides Continue and focuses Play.</summary>
        [UnityTest]
        public IEnumerator DeletingTheLastSaveReturnsFocusToPlay()
        {
            yield return Await(_store.CreateSlotAsync(OperativeRoster.Starter));
            yield return Load();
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
            yield return Load();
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

        /// <summary>Port of the original's settings guard: nothing is written while no saves are open.</summary>
        [UnityTest]
        public IEnumerator SettingsAreNotSavedBeforeSavesLoad()
        {
            Assert.That(_sessions.AccountReady, Is.False);
            Assert.That(_sessions.WriteStateJson("user_settings", "{\"display_mode\":\"windowed\"}"), Is.False);
            yield return null;
        }

        /// <summary>Verifies failed creation and purge keep their confirmation open and that purge can be retried.</summary>
        [UnityTest]
        public IEnumerator FailedSaveConfirmationsAreRecoverable()
        {
            yield return Await(_store.CreateSlotAsync(OperativeRoster.Starter));
            yield return Load();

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
        public IEnumerator LanguageAndDisplayDropdownsOpen()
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
