#nullable enable
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace AxiomForce.Tests
{
    /// <summary>Exercises the score through the game’s real menu, mission, cinematic and world entry points.</summary>
    public sealed class WardlineScoreTests
    {
        private GameObject? _root;
        private Keyboard? _keyboard;

        /// <summary>Destroys route owners and restores gameplay time even if an assertion failed during pause.</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_keyboard is { added: true }) InputSystem.RemoveDevice(_keyboard);
            if (_root != null) Object.Destroy(_root);
            if (FrontEndHost.Instance != null) Object.Destroy(FrontEndHost.Instance.gameObject);
            if (Object.FindAnyObjectByType<WardlineScore>() is { } score) Object.Destroy(score.gameObject);
            yield return null;
            Time.timeScale = 1f;
            AxPhysicsWorld.Reset();
        }

        /// <summary>Verifies title and menu use one continuing cue and that it wraps after its last sample.</summary>
        [UnityTest]
        public IEnumerator MenuKeepsPlayheadAndLoops()
        {
            FrontEndHost.Open("game_home");
            yield return null;
            var player = Player();
            Assert.That(player.Stream!.Loop, Is.True);
            player.Seek(11);
            yield return null;
            FrontEndHost.Open("main_menu");
            Assert.That(Player(), Is.SameAs(player));
            Assert.That(player.GetPlaybackPosition(), Is.GreaterThan(10));
            float gain = MusicGain.GainDb(WardlineScore.PathFor(WardlineScore.Menu));
            FrontEndHost.Instance!.Load("unavailable score test destination");
            Assert.That(player.VolumeDb, Is.EqualTo(gain + WardlineScore.LoadingDb).Within(.01));
            FrontEndHost.Open("main_menu");
            Assert.That(player.VolumeDb, Is.EqualTo(gain).Within(.01));
            Assert.That(player.GetPlaybackPosition(), Is.GreaterThan(10));
            player.Seek((float)player.Stream.GetLength() - .1f);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(player.Playing, Is.True);
            Assert.That(player.GetPlaybackPosition(), Is.InRange(0f, 2f));
        }

        /// <summary>Verifies mission speech and the pause screen lower the same playing cue on the Music bus.</summary>
        [UnityTest]
        public IEnumerator MissionSpeechAndPauseDuckTheScore()
        {
            _root = new GameObject("Mission One");
            if (InputPromptService.Instance == null)
                _root.AddComponent<InputPromptService>().Initialize();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            var mission = _root.AddComponent<PalaceMission>();
            yield return null;
            yield return null;
            var player = Player();
            string cue = WardlineScore.Mission(1);
            float gain = MusicGain.GainDb(WardlineScore.PathFor(cue));
            Assert.That(WardlineScore.CurrentCue, Is.EqualTo(cue));
            Assert.That(player.Bus, Is.EqualTo(MusicGain.Bus));
            Assert.That(player.VolumeDb, Is.EqualTo(gain + WardlineScore.DialogueDb).Within(.01));
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Escape));
            yield return null;
            Assert.That(FrontEndHost.Instance?.CurrentScreenId, Is.EqualTo("pause_menu"));
            Assert.That(player.VolumeDb, Is.EqualTo(gain + WardlineScore.PauseDb).Within(.01));
            Assert.That(player.StreamPaused, Is.False);
            mission.Speech.Cancel();
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Escape));
            yield return null;
            Assert.That(FrontEndHost.Instance?.CurrentScreenId, Is.Empty);
            Assert.That(player.VolumeDb, Is.EqualTo(gain).Within(.01));
        }

        /// <summary>Verifies cinematic seeking, skip and restoring the interrupted gameplay position.</summary>
        [UnityTest]
        public IEnumerator CinematicSeekAndSkipRestoreTheMission()
        {
            _root = new GameObject("Mission Two");
            if (InputPromptService.Instance == null)
                _root.AddComponent<InputPromptService>().Initialize();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            var mission = _root.AddComponent<ConcreteWildfireMission>();
            yield return null;
            yield return null;
            var intro = _root.GetComponentInChildren<ConcreteWildfireIntro>();
            Assert.That(intro, Is.Not.Null);
            Assert.That(WardlineScore.CurrentCue, Is.EqualTo(WardlineScore.Cinematic(2)));
            intro.Seek(12);
            Assert.That(Player().GetPlaybackPosition(), Is.EqualTo(12).Within(.02));
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Escape));
            yield return null;
            Assert.That(mission.ArrivalActive, Is.False);
            Assert.That(FrontEndHost.Instance?.CurrentScreenId, Is.Not.EqualTo("pause_menu"));
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            Assert.That(WardlineScore.CurrentCue, Is.EqualTo(WardlineScore.Mission(2)));
            var player = Player();
            player.Seek(17);
            var overlay = new GameObject("Explicit cinematic").AddComponent<ActIIOpening>();
            overlay.transform.SetParent(_root.transform);
            overlay.EnterMissionOnFinish = false;
            // Check the synchronous handoff before elapsed frame time moves either playhead.
            overlay.EnsureBuilt();
            Assert.That(WardlineScore.CurrentCue, Is.EqualTo(WardlineScore.Cinematic(5)));
            overlay.Finish();
            Assert.That(WardlineScore.CurrentCue, Is.EqualTo(WardlineScore.Mission(2)));
            Assert.That(player.GetPlaybackPosition(), Is.EqualTo(17).Within(.02));
            Complete(mission);
            yield return null;
            yield return null;
            var aftermath = _root.GetComponentInChildren<WildfireAftermath>();
            Assert.That(aftermath, Is.Not.Null);
            Assert.That(aftermath.HasFinished, Is.False);
            Assert.That(WardlineScore.CurrentCue, Is.EqualTo(WardlineScore.Cinematic(2)));
            aftermath.Finish();
            Assert.That(WardlineScore.CurrentCue, Is.EqualTo(WardlineScore.Results));
        }

        /// <summary>Verifies Mission 4 switches directly from gameplay to the act results cue.</summary>
        [UnityTest]
        public IEnumerator MissionFourRoutesDirectlyToActResults()
        {
            _root = new GameObject("Mission Four");
            var mission = _root.AddComponent<ShatteredAegisMission>();
            yield return null;
            yield return null;
            _root.GetComponentInChildren<ShatteredAegisIntro>()?.Finish();
            Assert.That(WardlineScore.CurrentCue, Is.EqualTo(WardlineScore.Mission(4)));
            Complete(mission);
            Assert.That(WardlineScore.CurrentCue, Is.EqualTo(WardlineScore.ActCard));
            var scorecard = _root.GetComponentInChildren<CyberVictoryScorecard>();
            Assert.That(scorecard.transform.Find("RootPanel").gameObject.activeSelf, Is.True);
            var fanfare = scorecard.transform.Find("JinglePlayer").GetComponent<AxAudioStreamPlayer>();
            Assert.That(fanfare.Playing, Is.True);
            float gain = MusicGain.GainDb(WardlineScore.PathFor(WardlineScore.ActCard));
            Assert.That(Player().VolumeDb, Is.EqualTo(gain - 8).Within(.01));
            float until = Time.realtimeSinceStartup + 3;
            while (fanfare.Playing && Time.realtimeSinceStartup < until) yield return null;
            yield return null;
            Assert.That(fanfare.Playing, Is.False);
            Assert.That(Player().VolumeDb, Is.EqualTo(gain).Within(.01));
        }

        /// <summary>Verifies world, city operations, their separate results panel and the isometric variant.</summary>
        [UnityTest]
        public IEnumerator WorldAndOperationsTakeOwnership()
        {
            _root = new GameObject("Score ownership routes");
            var world = new GameObject("Exploration");
            world.transform.SetParent(_root.transform);
            world.AddComponent<NeoKyotoWorld>();
            Assert.That(WardlineScore.CurrentCue, Is.EqualTo(WardlineScore.Exploration));
            Object.Destroy(world);
            yield return null;
            var op = new GameObject("City operation");
            op.transform.SetParent(_root.transform);
            var mission = op.AddComponent<KyotoKamoLocksMission>();
            yield return null;
            Assert.That(WardlineScore.CurrentCue, Is.EqualTo(WardlineScore.SideOperation));
            Complete(mission);
            Assert.That(WardlineScore.CurrentCue, Is.EqualTo(WardlineScore.Results));
            var iso = new GameObject("Isometric operation");
            iso.transform.SetParent(_root.transform);
            iso.AddComponent<IsometricMission>();
            Assert.That(WardlineScore.CurrentCue, Is.EqualTo(WardlineScore.SideOperation));
            Object.Destroy(op);
            yield return null;
            Assert.That(WardlineScore.CurrentCue, Is.EqualTo(WardlineScore.SideOperation));
        }

        /// <summary>A missing cue relinquishes the old audio and identifies the missing asset.</summary>
        [UnityTest]
        public IEnumerator MissingCueIsSilentAndNamesTheAsset()
        {
            _root = new GameObject("Missing cue route");
            WardlineScore.Play(WardlineScore.Menu, _root);
            yield return null;
            const string missing = "test-missing-cue";
            LogAssert.Expect(LogType.Warning, $"Wardline score cue '{missing}' is missing at {WardlineScore.PathFor(missing)}.");
            WardlineScore.Play(missing, _root);
            Assert.That(WardlineScore.CurrentCue, Is.EqualTo(missing));
            Assert.That(Player().Stream, Is.Null);
            Assert.That(Player().Playing, Is.False);
        }

        /// <summary>Invokes the shared extraction handoff after building the actual mission in Play Mode.</summary>
        private static void Complete(CodeLevel mission) =>
            typeof(CodeLevel).GetMethod("CompleteMission", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(mission, null);

        /// <summary>Finds the streamed score player independently of dialogue and fanfare players.</summary>
        private static AxAudioStreamPlayer Player() =>
            Object.FindAnyObjectByType<WardlineScore>().GetComponent<AxAudioStreamPlayer>();
    }
}
