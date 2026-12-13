#nullable enable
using System;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Runs the four deployment shots against the narration clock and one guarded handoff.</summary>
    internal sealed class FrontEndDeployment : MonoBehaviour
    {
        private const float Duration = 40;
        private static readonly (float Start, float End, string Text)[] Cues =
        {
            (1, 9.5f, "Beyond the neon, the city waits. Every rooftop is watched. Every signal is traced."),
            (11, 19.5f, "But one operative moves beyond their reach. Cyber Shogun. Your deployment begins tonight."),
            (21, 31, "Follow the rooftops. Keep your blade ready. Somewhere beneath these lights, the resistance is still alive."),
            (33, 39, "This is AXIOM-7. Secure channel established. Stand by for your mission briefing.")
        };
        private static readonly string[] Shots =
        {
            "01  /  OCCUPIED CITY", "02  /  CYBER SHOGUN", "03  /  DEPLOYMENT", "04  /  SECURE TRANSMISSION"
        };
        private FrontEndScreen _screen = null!;
        private FrontEndDeploymentStage _stage = null!;
        private AxAudioStreamPlayer _voice = null!;
        private Action? _finished;
        private float _elapsed;
        private float _lastAudio = -1;
        private float _stalled;
        private bool _assetsLoaded;
        private string? _scoreCue;

        /// <summary>Starts the narration if the shipped stage layers are present and binds all skip routes.</summary>
        internal static void Bind(FrontEndScreen screen, Action finished, bool playNarration = true, int scoreMission = 1)
        {
            FrontEndCinematicScope.Acquire(screen, false, "deployment_skip");
            var deployment = screen.gameObject.AddComponent<FrontEndDeployment>();
            deployment._screen = screen;
            deployment._finished = finished;
            deployment._voice = screen.gameObject.AddComponent<AxAudioStreamPlayer>();
            deployment._stage = screen.gameObject.AddComponent<FrontEndDeploymentStage>();
            deployment._assetsLoaded = deployment._stage.Build(screen);
            screen.Back = deployment.Finish;
            screen.CancelAction = "deployment_skip";
            var skip = screen.Node("UI/Skip")?.GetComponent<Button>();
            skip?.onClick.AddListener(deployment.Finish);
            screen.Focus(skip);
            if (InputPromptService.Instance is { } prompts) prompts.PromptsChanged += deployment.RefreshPrompt;
            deployment.RefreshPrompt();
            if (deployment._assetsLoaded && playNarration) deployment._scoreCue = WardlineScore.Cinematic(scoreMission);
            deployment.Seek(0);
            if (!deployment._assetsLoaded || !playNarration) return;
            VoiceGain.Configure(deployment._voice, SpeechPaths.DeploymentNarration);
            if (deployment._voice.Stream != null) deployment._voice.Play();
        }

        /// <summary>Finds a subtitle using the reference's half-open cue intervals.</summary>
        internal static string SubtitleAt(float time)
        {
            foreach (var cue in Cues)
                if (time >= cue.Start && time < cue.End)
                    return LocaleService.Instance?.Translate(cue.Text) ?? cue.Text;
            return "";
        }

        /// <summary>Samples the stage and score at the given time while narration retains its own playhead.</summary>
        internal void Seek(float time)
        {
            _elapsed = Mathf.Clamp(time, 0, Duration);
            if (_scoreCue != null && _elapsed < Duration) WardlineScore.SeekCinematic(this, _scoreCue, _elapsed);
            if (_assetsLoaded) _stage.Sample(_elapsed);
            string text = SubtitleAt(_elapsed);
            if (_screen.Label("UI/SubtitlePanel/Subtitle") is { } subtitle) subtitle.text = text;
            _screen.Node("UI/SubtitlePanel")?.gameObject.SetActive(text.Length > 0);
            if (_screen.Label("UI/ShotLabel") is { } shot)
                shot.text = Shots[_elapsed < 10 ? 0 : _elapsed < 20 ? 1 : _elapsed < 32 ? 2 : 3];
            if (_screen.Node("UI/Fade")?.GetComponent<Graphic>() is { } fade)
            {
                fade.raycastTarget = false;
                var alpha = Mathf.Max(1 - Ease(0, .8f, _elapsed), Ease(39, 40, _elapsed));
                fade.color = new Color(0, 0, 0, alpha);
            }
        }

        /// <summary>Evaluates the original's edge-based smoothstep.</summary>
        internal static float Ease(float start, float end, float value) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, value));

        /// <summary>Follows playing narration and falls back to elapsed time if it ends or stalls.</summary>
        private void Update()
        {
            if (_finished == null) return;
            if (!_assetsLoaded) { Finish(); return; }
            float delta = Time.unscaledDeltaTime;
            float next = _elapsed + delta;
            if (_voice.Playing)
            {
                float position = _voice.GetPlaybackPosition();
                _stalled = position <= _lastAudio ? _stalled + delta : 0;
                _lastAudio = position;
                if (_stalled < .5f) next = Mathf.Max(_elapsed, position);
            }
            Seek(next);
            if (_elapsed >= Duration) Finish();
        }

        /// <summary>Refreshes the Skip shortcut for the active keyboard or controller.</summary>
        private void RefreshPrompt()
        {
            var caption = _screen.Label("UI/Skip");
            if (caption == null) return;
            caption.textWrappingMode = TMPro.TextWrappingModes.Normal;
            FrontEndCinematicPrompt.Set(caption, "Skip", "deployment_skip");
            var rect = (RectTransform)_screen.Node("UI/Skip");
            float height = caption.GetPreferredValues(caption.text, 252, 0).y + 10;
            rect.offsetMin = new Vector2(rect.offsetMin.x, rect.offsetMax.y - Mathf.Max(57, Mathf.Ceil(height)));
        }

        /// <summary>Stops the audio before handing control to the briefing or destination.</summary>
        private void Finish()
        {
            var action = _finished;
            _finished = null;
            _voice.Stop();
            WardlineScore.Release(this);
            action?.Invoke();
        }

        /// <summary>Releases narration and prompt updates when the screen is replaced.</summary>
        private void OnDisable()
        {
            WardlineScore.Release(this);
            if (_voice != null) _voice.Stop();
            if (InputPromptService.Instance is { } prompts) prompts.PromptsChanged -= RefreshPrompt;
        }
    }
}
