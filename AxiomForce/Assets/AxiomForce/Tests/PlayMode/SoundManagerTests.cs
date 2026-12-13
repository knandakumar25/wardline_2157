using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace AxiomForce.Tests
{
    /// <summary>Exercises the Phase 6 sound services through the Boot root and the Phase 5 players.</summary>
    public sealed class SoundManagerTests
    {
        /// <summary>Button focus and activation use separate lanes; rewiring the hierarchy never plays a second click.</summary>
        [UnityTest]
        public IEnumerator UiButtonsUseTheReferencePoolAndKeepOneBinding()
        {
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            var manager = UISoundManager.Instance;
            Assert.That(manager, Is.Not.Null);
            var players = Pool("UIAudioPlayer_");
            Assert.That(players.Length, Is.EqualTo(8));
            Assert.That(players.All(player => player.Bus == "Master" && player.VolumeDb == 2f), Is.True);

            var root = new GameObject("Buttons");
            try
            {
                var ordinary = MakeButton(root.transform, "Ordinary");
                var custom = MakeButton(root.transform, "Custom");
                UISoundManager.AutoWireButtons(root.transform, button => button == custom);
                UISoundManager.AutoWireButtons(root.transform, button => button == custom);

                ordinary.GetComponent<UIButtonSoundBinding>().OnSelect(null!);
                custom.GetComponent<UIButtonSoundBinding>().OnSelect(null!);
                ordinary.onClick.Invoke();
                custom.onClick.Invoke();
                Assert.That(PlayingCount(players, "Hover"), Is.EqualTo(1));
                Assert.That(PlayingCount(players, "Click"), Is.EqualTo(2));
                manager!.PlayTransitionSound();
                var transition = players.Single(player => player.Playing && player.Stream?.Clip?.name == "Transition");
                Assert.That(transition.Stream!.GetLength(), Is.EqualTo(0.14).Within(0.0001));
            }
            finally
            {
                foreach (var player in players) player.Stop();
                Object.Destroy(root);
            }
        }

        /// <summary>Combat cues start immediately, overlap in the twelve lanes, and replace only the oldest lane.</summary>
        [UnityTest]
        public IEnumerator CombatPoolWrapsWithReferenceCueLengths()
        {
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            var manager = CombatSoundManager.Instance;
            Assert.That(manager, Is.Not.Null);
            var players = Pool("CombatAudioPlayer_");
            Assert.That(players.Length, Is.EqualTo(12));
            Assert.That(players.All(player => player.Bus == "Master" && player.VolumeDb == 1f), Is.True);
            try
            {
                manager!.PlayHitSound();
                var oldest = players.Single(player => player.Playing && player.Stream?.Clip?.name == "Hit");
                Assert.That(oldest.Stream!.GetLength(), Is.EqualTo(0.08).Within(0.0001));
                for (int i = 1; i < players.Length; i++) manager.PlayAttackSound();
                Assert.That(PlayingCount(players, "Attack"), Is.EqualTo(11));
                var attack = players.First(player => player.Playing && player.Stream?.Clip?.name == "Attack");
                Assert.That(attack.Stream!.GetLength(), Is.EqualTo(0.12).Within(0.0001));
                manager.PlayDeathSound();
                Assert.That(oldest.Stream!.Clip!.name, Is.EqualTo("Death"));
                Assert.That(oldest.Stream.GetLength(), Is.EqualTo(0.4).Within(0.0001));
                Assert.That(players.Count(player => player.Playing), Is.EqualTo(12));
            }
            finally
            {
                foreach (var player in players) player.Stop();
            }
        }

        /// <summary>Checks the shipped score and speech routes and the fallback for a missing Voice bus.</summary>
        [Test]
        public void ShippedTrackAndLineUseMusicAndVoiceBuses()
        {
            string track = WardlineScore.PathFor(WardlineScore.Mission(5));
            const string line = "app://assets/audio/english/m05.fragment1.mp3";
            var root = new GameObject("Gain players");
            root.SetActive(false);
            var player = root.AddComponent<AxAudioStreamPlayer>();
            var voice = AxAudio.Buses.Buses[AxAudio.GetBusIndex(VoiceGain.VoiceBus)];
            try
            {
                MusicGain.Configure(player, track);
                Assert.That(player.Stream?.ResourcePath, Is.EqualTo(track));
                Assert.That(player.Bus, Is.EqualTo("Music"));
                Assert.That(player.VolumeDb, Is.EqualTo(MusicGain.GainDb(track)));

                VoiceGain.Configure(player, line, -2f);
                Assert.That(player.Stream?.ResourcePath, Is.EqualTo(line));
                Assert.That(player.Bus, Is.EqualTo("Voice"));
                Assert.That(player.VolumeDb, Is.EqualTo(2.3f).Within(0.001f));

                voice.Name = "Voice disabled for test";
                VoiceGain.Configure(player, line, -2f);
                Assert.That(player.Bus, Is.EqualTo("SFX"));
                Assert.That(player.VolumeDb, Is.EqualTo(-2f));
                Assert.That(VoiceGain.GainDb("app://assets/audio/aegis/crossing.ogg"), Is.EqualTo(-2.7f));
                Assert.That(VoiceGain.GainDb("app://missing.ogg"), Is.Zero);
            }
            finally
            {
                voice.Name = VoiceGain.VoiceBus;
                Object.Destroy(root);
            }
        }

        /// <summary>The slider initializes from Master. Draft changes leave the mix alone until Apply, including silence.</summary>
        [Test]
        public void MasterSliderAppliesLinearGainOnlyOnApply()
        {
            float originalDb = AxAudio.GetBusVolumeDb(0);
            AxAudio.MasterVolumeLinear = 0.5f;
            var root = new GameObject("MasterSlider", typeof(RectTransform), typeof(UnityEngine.UI.Slider));
            var slider = root.GetComponent<UnityEngine.UI.Slider>();
            var binding = root.AddComponent<MasterVolumeSlider>();
            try
            {
                Assert.That(slider.value, Is.EqualTo(0.5f).Within(0.0001f));
                slider.value = 0.25f;
                root.SetActive(false);
                root.SetActive(true);
                Assert.That(slider.value, Is.EqualTo(0.25f));
                Assert.That(AxAudio.Buses.ChainGain("Music"), Is.EqualTo(0.5f).Within(0.0001f));
                binding.Apply();
                Assert.That(AxAudio.GetBusVolumeDb(0), Is.EqualTo(-12.0412f).Within(0.0001f));
                Assert.That(AxAudio.Buses.ChainGain("Voice"), Is.EqualTo(0.25f).Within(0.0001f));
                slider.value = 0;
                binding.Apply();
                Assert.That(AxAudio.Buses.ChainGain("Voice"), Is.Zero);
            }
            finally
            {
                AxAudio.SetBusVolumeDb(0, originalDb);
                Object.Destroy(root);
            }
        }

        /// <summary>Finds one manager's registered lanes by their original node name prefix.</summary>
        private static AxAudioStreamPlayerBase[] Pool(string prefix) => AxAudio.AllPlayers
            .Where(player => player != null && player.name.StartsWith(prefix, System.StringComparison.Ordinal)).ToArray();

        /// <summary>Counts current playbacks of a generated tone in the selected pool.</summary>
        private static int PlayingCount(AxAudioStreamPlayerBase[] pool, string tone) =>
            pool.Count(player => player.Playing && player.Stream?.Clip?.name == tone);

        /// <summary>Creates a button fixture for direct focus and activation events without a rendered Canvas.</summary>
        private static UnityEngine.UI.Button MakeButton(Transform root, string name)
        {
            var child = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Button));
            child.transform.SetParent(root, false);
            return child.GetComponent<UnityEngine.UI.Button>();
        }
    }
}
