#nullable enable
using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Presents the AXIOM-7 mission briefing with one recording per translated typewriter line.</summary>
    internal sealed class FrontEndBriefing : MonoBehaviour, IPointerClickHandler
    {
        private const string Bubble = "HBoxContainer/CyberDialogueBubble/";
        private const string Content = Bubble + "ContentMargin/VBoxContainer/";
        private const float CharacterInterval = .024f;
        private FrontEndScreen _screen = null!;
        private AxAudioStreamPlayer _voice = null!;
        private AxAudioStreamPlayer _typingAudio = null!;
        private TMP_Text? _dialogue;
        private Button? _continue;
        private Transform? _advancePrompt;
        private Action? _finished;
        private Graphic? _pointer;
        private Vector2 _pointerPosition;
        private RectTransform? _avatar;
        private Graphic? _statusDot;
        private Graphic? _chevron;
        private CanvasGroup? _promptOpacity;
        private Material? _frameMaterial;
        private float _glitchUntil;
        private RectTransform[] _bars = Array.Empty<RectTransform>();
        private int _lineIndex;
        private int _visible;
        private float _typeTimer;
        private float _clock;
        private bool _typing;

        /// <summary>Binds the root and begins the first authored line.</summary>
        internal static void Bind(FrontEndScreen screen, Action finished, int scoreMission = 1)
        {
            FrontEndCinematicScope.Acquire(screen, true, "story_advance", "story_skip");
            var briefing = screen.gameObject.AddComponent<FrontEndBriefing>();
            briefing._screen = screen;
            briefing._voice = screen.gameObject.AddComponent<AxAudioStreamPlayer>();
            var click = new GameObject("TypewriterAudio");
            click.transform.SetParent(screen.transform, false);
            briefing._typingAudio = click.AddComponent<AxAudioStreamPlayer>();
            briefing._typingAudio.Stream = TypewriterClick();
            briefing._typingAudio.VolumeDb = -22;
            briefing._finished = finished;
            briefing._dialogue = screen.Label(Content + "DialogueLabel");
            briefing._continue = screen.Node("ContinueButton")?.GetComponent<Button>();
            briefing._advancePrompt = screen.Node(Content + "FooterBar/PromptIndicator");
            if (briefing._advancePrompt != null)
                briefing._promptOpacity = briefing._advancePrompt.gameObject.AddComponent<CanvasGroup>();
            briefing._continue?.onClick.AddListener(briefing.Advance);
            var skip = screen.Node("SkipButton")?.GetComponent<Button>();
            skip?.onClick.AddListener(briefing.Finish);
            if (skip != null)
            {
                var rect = (RectTransform)skip.transform;
                rect.offsetMin = new Vector2(-440, -118);
                rect.offsetMax = new Vector2(-24, -28);
                // StoryIntro.UpdateStoryPrompts: 416x90 at the top right, growing leftward. The converted layout
                // re-applies its stored offsets on every layout pass, so they change with the rect.
                if (skip.TryGetComponent<AxControlLayout>(out var layout))
                {
                    layout.OriginalMinOffset = rect.offsetMin;
                    layout.OriginalMaxOffset = rect.offsetMax;
                    layout.Grow.x = 0;
                }
                screen.Focus(skip);
            }
            screen.SubmitAction = "story_advance";
            screen.CancelAction = "story_skip";
            screen.Submit = briefing.Advance;
            screen.Back = briefing.Finish;
            briefing.BindBubble();
            if (InputPromptService.Instance is { } prompts) prompts.PromptsChanged += briefing.RefreshPrompts;
            if (LocaleService.Instance is { } locale) locale.LanguageChanged += briefing.RefreshLanguage;
            briefing.RefreshPrompts();
            WardlineScore.SeekCinematic(briefing, WardlineScore.Cinematic(scoreMission), 0);
            briefing.StartLine();
        }

        /// <summary>Loads the two original speech assets and caches the parts animated in the briefing.</summary>
        private void BindBubble()
        {
            _pointer = _screen.Node(Bubble + "HoloPointer")?.GetComponent<Graphic>();
            if (_pointer != null)
            {
                _pointerPosition = _pointer.rectTransform.anchoredPosition;
                if (_pointer is RawImage raw && AssetPaths.Load<Texture2D>("app://assets/textures/cyber_speech_pointer.png") is { } pointerTex)
                    raw.texture = pointerTex;
            }
            var frame = _screen.Node(Bubble + "FrameBackground")?.GetComponent<Graphic>();
            const string framePath = "app://assets/textures/cyber_speech_frame.png";
            if (frame != null) frame.raycastTarget = true;
            if (frame is Image image && image.sprite == null && AssetPaths.Load<Sprite>(framePath) is { } frameSprite)
                image.sprite = frameSprite;
            if (frame is RawImage rawFrame && AssetPaths.Load<Texture2D>(framePath) is { } rawFrameTex)
                rawFrame.texture = rawFrameTex;
            if (frame is AxControlStyle patch)
            {
                var skin = patch.Normal;
                skin.Texture = AssetPaths.Load<Texture2D>(framePath)!;
                patch.Normal = skin;
                if (skin.Texture != null && Resources.Load<Shader>("Shaders/CyberDialogueBubble") is { } shader)
                    patch.material = _frameMaterial = new Material(shader);
                patch.SetAllDirty();
            }
            _avatar = _screen.Node(Content + "HeaderBar/AvatarIcon") as RectTransform;
            _statusDot = _screen.Label(Content + "HeaderBar/HeaderInfoVBox/StatusLineHBox/StatusDot");
            _chevron = _screen.Label(Content + "FooterBar/PromptIndicator/PromptChevron");
            var visualizer = _screen.Node(Content + "HeaderBar/AudioVisualizer");
            if (visualizer != null)
            {
                _bars = new RectTransform[visualizer.childCount];
                for (int i = 0; i < _bars.Length; i++) _bars[i] = (RectTransform)visualizer.GetChild(i);
            }
        }

        /// <summary>Completes a line on the first shortcut and advances on the next.</summary>
        private void Advance()
        {
            if (_finished == null) return;
            if (_typing) { CompleteLine(); return; }
            _lineIndex++;
            if (_lineIndex >= SpeechPaths.BriefingLineCount) Finish();
            else StartLine();
        }

        /// <summary>Receives mouse and touch events on the speech panel.</summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            var hit = eventData.pointerPressRaycast.gameObject;
            var bubble = _screen.Node("HBoxContainer/CyberDialogueBubble");
            if (hit != null && bubble != null && hit.transform.IsChildOf(bubble)) Advance();
        }

        /// <summary>Starts the next English recording and resets the translated reveal.</summary>
        private void StartLine()
        {
            _visible = 0;
            _typeTimer = 0;
            _typing = true;
            _glitchUntil = _clock + .22f;
            SetContinueVisible(false);
            RefreshLanguage("");
            _voice.Stop();
            VoiceGain.Configure(_voice, SpeechPaths.Briefing(_lineIndex + 1));
            if (_voice.Stream != null) _voice.Play();
        }

        /// <summary>Replaces text at its existing reveal fraction without restarting the recording.</summary>
        private void RefreshLanguage(string _)
        {
            if (_screen.Label("TitleBanner") is { } title) title.text = Tr("MISSION BRIEFING TRANSMISSION");
            if (_dialogue != null)
            {
                int previousLength = Mathf.Max(1, _dialogue.textInfo.characterCount);
                float revealed = Mathf.Clamp01((float)_visible / previousLength);
                _dialogue.isRightToLeftText = LocaleService.Instance?.Language.Rtl == true;
                string raw = _lineIndex == 0
                    ? $"<align=center><color=#00FF00>{Tr("STORY_LINE_1")}</color></align>\n\n{Tr("STORY_LINE_1_INTRO")}"
                    : Tr("STORY_LINE_" + (_lineIndex + 1));
                _dialogue.text = ArabicShaper.Shape(raw, reverseArabicRuns: !_dialogue.isRightToLeftText);
                _dialogue.ForceMeshUpdate();
                _visible = Mathf.FloorToInt(_dialogue.textInfo.characterCount * revealed);
                _dialogue.maxVisibleCharacters = _typing ? _visible : int.MaxValue;
            }
            RefreshPrompts();
        }

        /// <summary>Uses the active input bindings for the two cinematic actions.</summary>
        private void RefreshPrompts()
        {
            FrontEndCinematicPrompt.Set(_screen.Label("ContinueButton"), "Continue", "story_advance", " >>>");
            FrontEndCinematicPrompt.Set(_screen.Label("SkipButton"), "Skip", "story_skip", " >>>");
        }

        /// <summary>Runs the typewriter and speech-widget motion on the unscaled presentation clock.</summary>
        private void Update()
        {
            float delta = Time.unscaledDeltaTime;
            _clock += delta;
            if (_pointer != null)
            {
                _pointer.rectTransform.anchoredPosition = _pointerPosition + Vector2.right * (Mathf.Sin(_clock * 3.5f) * 6);
                _pointer.color = new Color(1, 1, 1, .75f + Mathf.Sin(_clock * 4) * .25f);
            }
            if (_avatar != null) _avatar.localEulerAngles = new Vector3(0, 0, -Mathf.Sin(_clock * 2) * 4.5f);
            if (_statusDot != null) _statusDot.color = new Color(0, 1, .45f, _typing ? .6f + Mathf.Sin(_clock * 10) * .4f : 1);
            if (_chevron != null) _chevron.color = new Color(0, .94f, 1, .7f + Mathf.Sin(_clock * 6) * .3f);
            if (_promptOpacity != null && !_typing)
                _promptOpacity.alpha = Mathf.MoveTowards(_promptOpacity.alpha, 1, delta / .35f);
            if (_frameMaterial != null)
            {
                float pulse = _frameMaterial.GetFloat("_transmission_pulse");
                _frameMaterial.SetFloat("_transmission_pulse", Mathf.MoveTowards(pulse, _typing ? 1 : 0, delta * 4));
                float glitch = Mathf.Clamp01((_glitchUntil - _clock) / .22f);
                _frameMaterial.SetFloat("_glitch_intensity", .75f * glitch * glitch);
                AxShaderGlobals.Upload(null);
            }
            for (int i = 0; i < _bars.Length; i++)
            {
                float height = _typing ? 14 + Mathf.Sin(_clock * (8 + i * 4) + i * 1.35f) * 10 : 3;
                _bars[i].SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            }
            if (!_typing) return;
            _typeTimer += delta;
            if (_typeTimer < CharacterInterval) return;
            _typeTimer = 0;
            _visible++;
            if ((_visible & 1) == 0)
            {
                _typingAudio.PitchScale = UnityEngine.Random.Range(.95f, 1.10f);
                _typingAudio.Play();
            }
            if (_dialogue == null || _visible >= _dialogue.textInfo.characterCount) CompleteLine();
            else _dialogue.maxVisibleCharacters = _visible;
        }

        /// <summary>Reveals a line and makes the next action available without ending speech early.</summary>
        private void CompleteLine()
        {
            _typing = false;
            if (_dialogue != null) _dialogue.maxVisibleCharacters = int.MaxValue;
            SetContinueVisible(true);
            _screen.Focus(_continue);
        }

        /// <summary>Activates both Continue affordances together.</summary>
        private void SetContinueVisible(bool visible)
        {
            _continue?.gameObject.SetActive(visible);
            if (_promptOpacity != null) _promptOpacity.alpha = 0;
            _advancePrompt?.gameObject.SetActive(visible);
        }

        /// <summary>Completes the briefing exactly once even if input and the final line coincide.</summary>
        private void Finish()
        {
            var completed = _finished;
            _finished = null;
            _voice.Stop();
            WardlineScore.Release(this);
            completed?.Invoke();
        }

        /// <summary>Stops voice and detaches the two shared observers on replacement.</summary>
        private void OnDisable()
        {
            WardlineScore.Release(this);
            if (_voice != null) _voice.Stop();
            if (_typingAudio != null) _typingAudio.Stop();
            if (InputPromptService.Instance is { } prompts) prompts.PromptsChanged -= RefreshPrompts;
            if (LocaleService.Instance is { } locale) locale.LanguageChanged -= RefreshLanguage;
        }

        /// <summary>Releases the material instance and generated typing clip owned by this screen.</summary>
        private void OnDestroy()
        {
            if (_frameMaterial != null) Destroy(_frameMaterial);
            if (_typingAudio != null && _typingAudio.Stream?.Clip is { } clip) Destroy(clip);
        }

        /// <summary>Translates one authored briefing string.</summary>
        private static string Tr(string key) => LocaleService.Instance?.Translate(key) ?? key;

        /// <summary>Synthesizes the reference's 25-millisecond typing click on the Master bus.</summary>
        private static AxAudioStream TypewriterClick()
        {
            const int rate = 22050;
            int samples = (int)(rate * .025f);
            var pcm = new byte[samples * 2];
            for (int i = 0; i < samples; i++)
            {
                float time = (float)i / rate;
                float envelope = 1 - (float)i / samples;
                short value = (short)(Mathf.Sin(time * 1200 * 2 * Mathf.PI) * envelope * .35f * short.MaxValue);
                pcm[i * 2] = (byte)(value & 255);
                pcm[i * 2 + 1] = (byte)(value >> 8);
            }
            return AxAudioStream.FromPcm16(pcm, rate, false, "BriefingTypewriter");
        }
    }
}
