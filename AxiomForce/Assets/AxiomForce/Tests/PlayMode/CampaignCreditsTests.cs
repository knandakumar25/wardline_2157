#nullable enable
using System;
using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>Exercises Mission 12's save gate and the real front-end loading route out of credits.</summary>
    public sealed class CampaignCreditsTests
    {
        private Scene _mission;
        private ISaveStore _previousStore = null!;
        private InMemorySaveStore _store = null!;
        private LocaleService _locale = null!;
        private CyberVictoryScorecard _scorecard = null!;
        private Button _continue = null!;
        private Keyboard? _keyboard;
        private Gamepad? _gamepad;

        /// <summary>Instantiates the real scorecard and input router in an isolated stand-in for the completed mission scene.</summary>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            if (FrontEndHost.Instance != null) Object.Destroy(FrontEndHost.Instance.gameObject);
            yield return null;

            _previousStore = SaveStore.Current;
            SaveStore.Current = _store = new InMemorySaveStore();
            _mission = SceneManager.CreateScene("Credits Test Mission");
            SceneManager.SetActiveScene(_mission);
            var services = new GameObject("Credits Test Services");
            _locale = services.AddComponent<LocaleService>();
            _locale.Initialize();
            services.AddComponent<InputPromptService>().Initialize();
            var card = Object.Instantiate(Resources.Load<GameObject>("Phase9/cyber_victory_scorecard"));
            _scorecard = card.GetComponent<CyberVictoryScorecard>();
            _continue = card.transform.Find("RootPanel/MainVBox/ContinueBtn").GetComponent<Button>();
        }

        /// <summary>Releases virtual devices, the test-local store and any persistent front end created by the loader.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_keyboard is { added: true }) InputSystem.RemoveDevice(_keyboard);
            if (_gamepad is { added: true }) InputSystem.RemoveDevice(_gamepad);
            if (FrontEndHost.Instance != null) Object.Destroy(FrontEndHost.Instance.gameObject);
            if (ManagerRoot.Instance != null) Object.Destroy(ManagerRoot.Instance.gameObject);
            if (_mission.isLoaded && SceneManager.sceneCount > 1) yield return SceneManager.UnloadSceneAsync(_mission);
            SaveStore.Current = _previousStore;
            yield return null;
        }

        /// <summary>Pending and failed saves both block Continue, and the retried save unlocks a keyboard-skippable card.</summary>
        [UnityTest]
        public IEnumerator SaveGateBlocksUntilRetryThenKeyboardSkipsToMainMenu()
        {
            var slot = _store.CreateSlotAsync(OperativeRoster.Starter).GetAwaiter().GetResult();
            _store.Offline = true;
            ShowFinalResults(slot.Id);
            Assert.That(_continue.interactable, Is.False, "Pending save");
            _continue.onClick.Invoke();
            Assert.That(FrontEndHost.Instance, Is.Null);

            var retry = _scorecard.transform.Find("RootPanel/MainVBox/RetrySave").GetComponent<Button>();
            yield return WaitFor(() => retry.gameObject.activeInHierarchy);
            Assert.That(_continue.interactable, Is.False, "Failed save");
            _continue.onClick.Invoke();
            Assert.That(FrontEndHost.Instance, Is.Null);

            _store.Offline = false;
            retry.onClick.Invoke();
            yield return WaitFor(() => _continue.interactable);
            _continue.onClick.Invoke();
            Assert.That(FrontEndHost.Instance?.CurrentScreenId, Is.EqualTo(FrontEndCredits.Route));
            Assert.That(WardlineScore.CurrentCue, Is.EqualTo(WardlineScore.Credits));
            _locale.ApplyLocale("german");
            Assert.That(GameObject.Find("CampaignCredits/Credits").GetComponent<TMP_Text>().text, Is.EqualTo("Mitwirkende"));

            _keyboard = InputSystem.AddDevice<Keyboard>();
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Escape));
            yield return AssertMenuAndMissionUnloaded();
        }

        /// <summary>The cinematic gamepad binding works in final results from direct play.</summary>
        [UnityTest]
        public IEnumerator GamepadStartSkipsToMainMenu()
        {
            yield return OpenDirectPlayCredits();
            _gamepad = InputSystem.AddDevice<Gamepad>();
            yield return null;
            InputSystem.QueueStateEvent(_gamepad, new GamepadState(GamepadButton.Start));
            yield return AssertMenuAndMissionUnloaded();
        }

        /// <summary>The non-looping ending cue drives the same loader when its last samples finish without input.</summary>
        [UnityTest]
        public IEnumerator NaturalEndLoadsMainMenu()
        {
            yield return OpenDirectPlayCredits();
            var player = Object.FindAnyObjectByType<WardlineScore>().GetComponent<AxAudioStreamPlayer>();
            Assert.That(player.Stream!.Loop, Is.False);
            Assert.That(player.Stream.GetLength(), Is.EqualTo(45).Within(.15));
            // Let the real audio player finish without waiting through the entire piece.
            player.Seek((float)player.Stream.GetLength() - .25f);
            yield return AssertMenuAndMissionUnloaded();
        }

        /// <summary>Triggers the production scorecard and async completion save using the supplied campaign slot.</summary>
        private void ShowFinalResults(int slot)
        {
            _scorecard.ConfigureCompletion(LevelCatalog.Count, 150, Guid.NewGuid().ToString(), slot);
            _scorecard.ShowCampaignCompleteScorecard(150, 4, OperativeRoster.Starter);
        }

        /// <summary>Opens credits via the existing no-active-campaign result for direct play.</summary>
        private IEnumerator OpenDirectPlayCredits()
        {
            ShowFinalResults(-1);
            yield return WaitFor(() => _continue.interactable);
            _continue.onClick.Invoke();
            Assert.That(FrontEndHost.Instance?.CurrentScreenId, Is.EqualTo(FrontEndCredits.Route));
        }

        /// <summary>Checks the credits cue is relinquished and the asynchronous loader removes the old scene.</summary>
        private IEnumerator AssertMenuAndMissionUnloaded()
        {
            yield return WaitFor(() => FrontEndHost.Instance?.CurrentScreenId == "loading_screen");
            Assert.That(WardlineScore.CurrentCue, Is.Not.EqualTo(WardlineScore.Credits));
            yield return WaitFor(() => FrontEndHost.Instance?.CurrentScreenId == "main_menu");
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Boot"));
            Assert.That(_mission.isLoaded, Is.False);
        }

        /// <summary>Bounds asynchronous save and load checks so a routing regression fails promptly.</summary>
        private static IEnumerator WaitFor(Func<bool> ready)
        {
            float deadline = Time.realtimeSinceStartup + 10;
            while (!ready() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(ready(), Is.True, "Expected route or save state was never reached.");
        }
    }
}
