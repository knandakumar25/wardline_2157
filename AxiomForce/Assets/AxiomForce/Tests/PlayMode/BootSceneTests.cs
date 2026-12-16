using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Loads the Boot scene in Play Mode and checks its camera shows exactly 1080 the original px of height
    /// on a black background, as the parity contract requires.
    /// </summary>
    public class BootSceneTests
    {
        /// <summary>Normal Boot displays the title and a fresh key opens the main menu.</summary>
        [UnityTest]
        public IEnumerator BootRoutesToTitleAndAcceptsKeyboardInput()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
                Assert.That(FrontEndHost.Instance?.CurrentScreenId, Is.EqualTo("game_home"));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F));
                yield return AwaitMainMenu();
            }
            finally { InputSystem.RemoveDevice(keyboard); }
        }

        /// <summary>The same title accepts controller and touch input without changing route ownership.</summary>
        [UnityTest]
        public IEnumerator BootTitleAcceptsControllerAndTouch()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            var touch = InputSystem.AddDevice<Touchscreen>();
            try
            {
                yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
                Assert.That(FrontEndHost.Instance?.CurrentScreenId, Is.EqualTo("game_home"));
                InputSystem.QueueStateEvent(gamepad, new GamepadState().WithButton(GamepadButton.South));
                yield return AwaitMainMenu();
                InputSystem.QueueStateEvent(gamepad, new GamepadState());

                yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
                Assert.That(FrontEndHost.Instance?.CurrentScreenId, Is.EqualTo("game_home"));
                InputSystem.QueueStateEvent(touch, new TouchState { touchId = 1, phase = TouchPhase.Began,
                    position = new Vector2(320, 220) });
                yield return AwaitMainMenu();
            }
            finally
            {
                InputSystem.RemoveDevice(gamepad);
                InputSystem.RemoveDevice(touch);
            }
        }

        /// <summary>Waits through the real title fade before checking the production menu route.</summary>
        private static IEnumerator AwaitMainMenu()
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (FrontEndHost.Instance.CurrentScreenId != "main_menu" && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(FrontEndHost.Instance.CurrentScreenId, Is.EqualTo("main_menu"));
        }

        /// <summary>The Boot camera is orthographic, size 5.4 (10.8 units = 1080 px tall), clearing to black.</summary>
        [UnityTest]
        public IEnumerator BootCameraShows1080PixelsOnBlack()
        {
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            Camera camera = Camera.main;
            Assert.That(camera, Is.Not.Null, "Boot scene has no MainCamera");
            Assert.That(camera.orthographic, Is.True);
            Assert.That(camera.orthographicSize, Is.EqualTo(5.4f).Within(1e-5f));
            Assert.That(camera.clearFlags, Is.EqualTo(CameraClearFlags.SolidColor));
            Assert.That(camera.backgroundColor, Is.EqualTo(Color.black));
        }

        /// <summary>Matches the original's runtime autoload sequence and keeps the same instances across scene loads.</summary>
        [UnityTest]
        public IEnumerator BootRegistersAndKeepsExactlyOneOfEveryManager()
        {
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            var root = ManagerRoot.Instance;
            Assert.That(root, Is.Not.Null);
            CollectionAssert.AreEqual(new[]
            {
                "GameManager", "LocaleService", "InputPromptService", "Global", "SessionManager",
                "NarrativeManager", "UISoundManager", "CharacterProgressionManager",
                "PhantomCameraManager",
            }, root.StartupOrder);
            var original = root.GetComponents<MonoBehaviour>();
            Assert.That(original.Length, Is.EqualTo(11));
            Assert.That(LocalPlayerSaves.ForThisRun(), Is.Null, "tests must never open the player's real saves");

            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            yield return null; // The duplicate root is destroyed at the end of its first frame.
            Assert.That(ManagerRoot.Instance, Is.SameAs(root));
            Assert.That(Object.FindObjectsByType<ManagerRoot>().Length, Is.EqualTo(1));
            CollectionAssert.AreEqual(original, root.GetComponents<MonoBehaviour>());
        }

        /// <summary>Exercises teardown and a second Boot to check singleton ownership and save cleanup.</summary>
        [UnityTest]
        public IEnumerator BootRebuildsTheServicesAfterTeardown()
        {
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            var before = ManagerRoot.Instance;
            Object.Destroy(before.gameObject);
            yield return null;
            Assert.That(ManagerRoot.Instance, Is.Null);
            Assert.That(SaveStore.Local, Is.Null);
            Assert.That(AccountDocs.Loaded, Is.False);

            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            Assert.That(ManagerRoot.Instance, Is.Not.Null);
            Assert.That(ManagerRoot.Instance, Is.Not.SameAs(before));
            Assert.That(Object.FindObjectsByType<ManagerRoot>().Length, Is.EqualTo(1));
        }
    }
}
