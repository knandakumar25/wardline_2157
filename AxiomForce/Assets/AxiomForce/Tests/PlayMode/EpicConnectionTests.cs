using System;
using System.Collections;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// Checks when the optional Epic sign-in starts and that no outcome of it affects the local saves. Every test
    /// supplies its own sign-in function, so none of them contacts Epic.
    /// </summary>
    public sealed class EpicConnectionTests
    {
        private static readonly TimeSpan Long = TimeSpan.FromSeconds(10);
        private GameObject _fixture;
        private ISaveStore _previousStore;
        private SessionManager _session;
        private int _calls;

        /// <summary>Starts a real session manager with no saves open yet.</summary>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _previousStore = SaveStore.Current;
            if (ManagerRoot.Instance != null)
            {
                Object.Destroy(ManagerRoot.Instance.gameObject);
                yield return null;
            }

            _calls = 0;
            _fixture = new GameObject("Epic connection test");
            _session = _fixture.AddComponent<SessionManager>();
            _session.Initialize();
        }

        /// <summary>Removes the session manager and restores the project's store.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(_fixture);
            yield return null;
            SaveStore.Current = _previousStore;
        }

        /// <summary>Opens in-memory saves and waits until they have loaded.</summary>
        private IEnumerator OpenSaves()
        {
            SaveStore.Current = new InMemorySaveStore();
            _session.Connect(null);
            var load = _session.LoadAccountAsync();
            float expires = Time.realtimeSinceStartup + 10;
            while (!load.IsCompleted && Time.realtimeSinceStartup < expires) yield return null;
            Assert.That(_session.AccountReady, Is.True);
        }

        /// <summary>Lets posted continuations run for a short real-time window.</summary>
        private static IEnumerator Settle(float seconds = 0.3f)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        /// <summary>Proves the local saves still accept a new campaign.</summary>
        private IEnumerator AssertSavesWork()
        {
            var create = _session.CreateNewSessionAsync("cyber_shogun");
            float expires = Time.realtimeSinceStartup + 10;
            while (!create.IsCompleted && Time.realtimeSinceStartup < expires) yield return null;
            Assert.That(create.IsCompleted && create.Result > 0, Is.True);
        }

        /// <summary>A sign-in that succeeds at once and counts its calls.</summary>
        private Task<bool> Succeed()
        {
            _calls++;
            return Task.FromResult(true);
        }

        /// <summary>Nothing contacts Epic until the saves are loaded.</summary>
        [UnityTest]
        public IEnumerator WaitsForTheSaves()
        {
            EpicConnection.StartAfterSaves(_session, Succeed, Long);
            yield return Settle();
            Assert.That(_calls, Is.Zero);
            yield return OpenSaves();
            yield return Settle();
            Assert.That(_calls, Is.EqualTo(1));
        }

        /// <summary>Saves that were already loaded when the connection was requested still start it.</summary>
        [UnityTest]
        public IEnumerator StartsWhenTheSavesAreAlreadyLoaded()
        {
            yield return OpenSaves();
            EpicConnection.StartAfterSaves(_session, Succeed, Long);
            yield return Settle();
            Assert.That(_calls, Is.EqualTo(1));
        }

        /// <summary>Later reloads of the saves do not sign in again.</summary>
        [UnityTest]
        public IEnumerator SignsInOnlyOnce()
        {
            EpicConnection.StartAfterSaves(_session, Succeed, Long);
            yield return OpenSaves();
            yield return Settle();
            yield return OpenSaves();
            yield return Settle();
            Assert.That(_calls, Is.EqualTo(1));
        }

        /// <summary>A run with no sign-in (no plugin, a test, a headless run) keeps working.</summary>
        [UnityTest]
        public IEnumerator NoConnectorLeavesSavesWorking()
        {
            EpicConnection.StartAfterSaves(_session, null, Long);
            yield return OpenSaves();
            yield return AssertSavesWork();
        }

        /// <summary>A refused sign-in is logged and the saves keep working.</summary>
        [UnityTest]
        public IEnumerator RefusedSignInLeavesSavesWorking()
        {
            LogAssert.Expect(LogType.Log, new Regex("Epic services are unavailable"));
            EpicConnection.StartAfterSaves(_session, () => Task.FromResult(false), Long);
            yield return OpenSaves();
            yield return Settle();
            yield return AssertSavesWork();
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>A sign-in that throws, such as a missing native library, is logged and contained.</summary>
        [UnityTest]
        public IEnumerator ThrowingSignInLeavesSavesWorking()
        {
            LogAssert.Expect(LogType.Log, new Regex("Epic services are unavailable.*no native library"));
            EpicConnection.StartAfterSaves(_session,
                () => throw new DllNotFoundException("no native library"), Long);
            yield return OpenSaves();
            yield return Settle();
            yield return AssertSavesWork();
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>A sign-in that never answers is given up on, and the saves work while it is pending.</summary>
        [UnityTest]
        public IEnumerator SilentSignInTimesOut()
        {
            LogAssert.Expect(LogType.Log, new Regex("Epic services are unavailable.*no answer"));
            var never = new TaskCompletionSource<bool>();
            EpicConnection.StartAfterSaves(_session, () => never.Task, TimeSpan.FromMilliseconds(500));
            yield return OpenSaves();
            yield return AssertSavesWork();
            yield return Settle(1.5f);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
