using System.Collections;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// The window that asks before offline progress is uploaded: what it shows and what each button answers.
    /// The buttons are pressed through their click events; how the window looks on screen is not checked here.
    /// </summary>
    public sealed class UploadConsentDialogTests
    {
        private static readonly UploadSummary Summary = new(new[] { "Campaign 1 (oceanus): mission 4, score 100" });
        private GameObject _host;
        private UploadConsentDialog _dialog;

        [SetUp]
        public void Create()
        {
            _host = new GameObject("Dialog test");
            _dialog = _host.AddComponent<UploadConsentDialog>();
        }

        [TearDown]
        public void Destroy()
        {
            Object.Destroy(_host);
            Time.timeScale = 1f;
        }

        private static IEnumerator Done(Task task)
        {
            float until = Time.realtimeSinceStartup + 5f;
            while (!task.IsCompleted && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(task.IsCompleted, Is.True, "The dialog never answered.");
        }

        /// <summary>The window lists what would be sent, says nothing goes up without a yes, and pauses game time while open.</summary>
        [UnityTest]
        public IEnumerator ItListsWhatWouldBeSentAndPausesTheGame()
        {
            var ask = _dialog.AskAsync(Summary);
            yield return null;

            Assert.That(_dialog.ShownText, Does.Contain("Campaign 1 (oceanus): mission 4, score 100"));
            Assert.That(_dialog.ShownText, Does.Contain("Nothing is uploaded unless you choose Upload."));
            Assert.That(_dialog.Buttons, Has.Count.EqualTo(3));
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            _dialog.Buttons[1].onClick.Invoke();
            yield return Done(ask);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "game time returns when the window closes");
        }

        /// <summary>Upload and Not now answer at once.</summary>
        [UnityTest]
        public IEnumerator UploadAndNotNowAnswerAtOnce()
        {
            var upload = _dialog.AskAsync(Summary);
            _dialog.Buttons[0].onClick.Invoke();
            yield return Done(upload);
            Assert.That(upload.Result, Is.EqualTo(UploadDecision.Upload));

            var notNow = _dialog.AskAsync(Summary);
            _dialog.Buttons[1].onClick.Invoke();
            yield return Done(notNow);
            Assert.That(notNow.Result, Is.EqualTo(UploadDecision.NotNow));
        }

        /// <summary>Discard asks a second time, Back returns to the first question, and only "Yes, discard" discards.</summary>
        [UnityTest]
        public IEnumerator DiscardNeedsASecondConfirmation()
        {
            var ask = _dialog.AskAsync(Summary);
            _dialog.Buttons[2].onClick.Invoke();
            yield return null;
            Assert.That(ask.IsCompleted, Is.False);
            Assert.That(_dialog.ShownText, Does.Contain("This cannot be undone."));

            _dialog.Buttons[1].onClick.Invoke(); // Back
            yield return null;
            Assert.That(ask.IsCompleted, Is.False);
            Assert.That(_dialog.ShownText, Does.Contain("Upload your offline progress?"));

            _dialog.Buttons[2].onClick.Invoke();
            yield return null;
            _dialog.Buttons[0].onClick.Invoke(); // Yes, discard
            yield return Done(ask);
            Assert.That(ask.Result, Is.EqualTo(UploadDecision.Discard));
        }

        /// <summary>If the window is destroyed while open (the player quits), the answer is "not now" and time resumes.</summary>
        [UnityTest]
        public IEnumerator DestroyingItWhileOpenAnswersNotNow()
        {
            var ask = _dialog.AskAsync(Summary);
            yield return null;
            Object.Destroy(_host);
            yield return Done(ask);

            Assert.That(ask.Result, Is.EqualTo(UploadDecision.NotNow));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }
    }
}
