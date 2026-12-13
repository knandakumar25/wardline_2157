#nullable enable
using System;
using AxiomForce.Compat;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// Shared monotonic timeline overlay controller for Phase 13 cutscenes (standalone scenes and mission overlays).
    /// Handles subtitle layout, Skip button, optional speech/atmosphere audio, <see cref="CinematicOwnership"/>,
    /// deterministic <see cref="Seek"/>, and single-shot <see cref="Finish"/> handoff.
    /// </summary>
    public abstract class CutsceneOverlayBase : MonoBehaviour, IMissionOverlay
    {
        public event Action? Finished;

        public virtual string SpeechPath { get; set; } = "";
        public virtual string ArtPath { get; set; } = "";
        public virtual bool EnterMissionOnFinish { get; set; } = true;

        public abstract double TimelineDuration { get; }
        public double Elapsed { get; private set; }
        public bool HasFinished { get; private set; }

        protected virtual string SkipTranslationKey => "SKIP";
        protected virtual string DefaultSkipText => "Skip";
        protected virtual string AtmosphereFileName => "atmosphere.ogg";
        protected virtual float AtmosphereVolumeDb => -18f;
        protected virtual float SubtitleTopAnchor => 0.77f;
        protected virtual Color SubtitleBorderColor => new Color(0f, 0.941f, 1f, 1f);
        protected virtual string NextScenePath => "";

        protected CutsceneStageBase? Stage { get; private set; }
        protected TMP_Text? SubtitleLabel { get; private set; }
        protected Image? SubtitlePanelImage { get; private set; }
        protected Button? SkipButton { get; private set; }

        private CinematicOwnership? _ownership;
        private AxAudioStreamPlayer? _speech;
        private AxAudioStreamPlayer? _ambience;
        private GameObject? _uiRoot;
        private bool _built;
        private bool _navigating;
        private double _lastAudio = -1;
        private double _stalled;

        protected abstract CutsceneStageBase CreateStage(GameObject stageGo);
        protected abstract void ApplyTimeline(double seconds);

        protected virtual void Start()
        {
            EnsureBuilt();
        }

        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            _ownership = new CinematicOwnership(new UnityCinematicUiHost(gameObject));

            var stageGo = new GameObject("Stage");
            stageGo.transform.SetParent(transform, false);
            Stage = CreateStage(stageGo);
            string stageArt = Stage.ArtPath;
            Stage.ArtPath = ArtPath;
            Stage.EnsureInitialized();
            // The stage already loaded its default folder in Awake; reload when the overlay points it elsewhere.
            if (stageArt != ArtPath) Stage.Reload();

            BuildUi();

            _speech = CreateAudio("Speech", SpeechPath, 0f);
            _ambience = CreateAudio("Atmosphere", string.IsNullOrEmpty(ArtPath) ? "" : ArtPath + AtmosphereFileName, AtmosphereVolumeDb);

            Seek(0);
            if (!Stage.ResourcesAvailable) Finish();
        }

        private void BuildUi()
        {
            var canvasGo = new GameObject("UI");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 6000;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            _uiRoot = canvasGo;

            var panelGo = new GameObject("SubtitlePanel");
            panelGo.transform.SetParent(canvasGo.transform, false);
            var panelRect = panelGo.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.08f, 1f - 0.96f);
            panelRect.anchorMax = new Vector2(0.92f, 1f - SubtitleTopAnchor);
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            var panelImg = panelGo.AddComponent<Image>();
            panelImg.color = new Color(0.005f, 0.015f, 0.03f, 0.96f);
            panelImg.raycastTarget = false;
            SubtitlePanelImage = panelImg;
            var outline = panelGo.AddComponent<Outline>();
            outline.effectColor = SubtitleBorderColor;
            outline.effectDistance = new Vector2(2f, 2f);

            var textGo = new GameObject("Subtitle");
            textGo.transform.SetParent(panelGo.transform, false);
            var textRect = textGo.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(26f, 16f);
            textRect.offsetMax = new Vector2(-26f, -16f);
            var label = textGo.AddComponent<TextMeshProUGUI>();
            label.fontSize = 22f;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.raycastTarget = false;
            SubtitleLabel = label;

            var skipGo = new GameObject("Skip");
            skipGo.transform.SetParent(canvasGo.transform, false);
            var skipRect = skipGo.AddComponent<RectTransform>();
            skipRect.anchorMin = new Vector2(1f, 1f);
            skipRect.anchorMax = new Vector2(1f, 1f);
            // The original's InputPromptBinding.Cinematic: top right, 396 x 80 pixels, 24 from the edges.
            skipRect.offsetMin = new Vector2(-420f, -104f);
            skipRect.offsetMax = new Vector2(-24f, -24f);
            var skipImg = skipGo.AddComponent<Image>();
            skipImg.color = new Color(0.04f, 0.08f, 0.14f, 0.92f);
            var skipBorder = skipGo.AddComponent<Outline>();
            skipBorder.effectColor = new Color(0.86f, 0.9f, 0.95f, 1f);
            skipBorder.effectDistance = new Vector2(1.5f, 1.5f);
            var skipBtn = skipGo.AddComponent<Button>();
            skipBtn.onClick.AddListener(Finish);
            SkipButton = skipBtn;

            var skipTextGo = new GameObject("Label");
            skipTextGo.transform.SetParent(skipGo.transform, false);
            var skipTextRect = skipTextGo.AddComponent<RectTransform>();
            skipTextRect.anchorMin = Vector2.zero;
            skipTextRect.anchorMax = Vector2.one;
            skipTextRect.offsetMin = Vector2.zero;
            skipTextRect.offsetMax = Vector2.zero;
            var skipLabel = skipTextGo.AddComponent<TextMeshProUGUI>();
            skipLabel.text = LocaleService.Instance != null
                ? LocaleService.Instance.Translate(SkipTranslationKey)
                : DefaultSkipText;
            if (string.IsNullOrEmpty(skipLabel.text) || skipLabel.text == SkipTranslationKey)
                skipLabel.text = DefaultSkipText;
            // The original shows the live binding with the action: "Escape / Space / Enter: Skip" on a keyboard.
            if (InputPromptService.Instance != null)
            {
                string binding = InputGlyphText.ToPlain(InputPromptService.Instance.MarkedBinding("cinematic_skip"));
                if (!string.IsNullOrEmpty(binding)) skipLabel.text = binding + ": " + skipLabel.text;
            }
            skipLabel.fontSize = 20f;
            skipLabel.color = new Color(0.86f, 0.96f, 1f, 1f);
            skipLabel.alignment = TextAlignmentOptions.Center;
        }

        private AxAudioStreamPlayer CreateAudio(string childName, string path, float volumeDb)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var player = go.AddComponent<AxAudioStreamPlayer>();
            player.Bus = "SFX";
            player.VolumeDb = volumeDb;
            if (!string.IsNullOrEmpty(path))
            {
                var stream = AxAudioStream.Load(path);
                if (stream != null) player.Stream = stream;
            }
            return player;
        }

        /// <summary>Seeks deterministically to <paramref name="seconds"/> across stage, subtitles, and optional audio.</summary>
        public void Seek(double seconds)
        {
            if (HasFinished) return;
            EnsureBuilt();
            Elapsed = Math.Clamp(seconds, 0.0, TimelineDuration);
            if (Stage != null)
            {
                Stage.Seconds = (float)Elapsed;
                Stage.QueueRedraw();
            }
            ApplyTimeline(Elapsed);
            SyncAudio(Elapsed);
            if (Elapsed < TimelineDuration) WardlineScore.SeekCinematic(this, ScoreCue, Elapsed);
            else WardlineScore.Release(this);
        }

        /// <summary>Maps each overlay family to the act whose dialogue it accompanies.</summary>
        private string ScoreCue => this switch
        {
            ActIIOpening or NamesWithoutNumbersAftermath or CyberGraveIntro or CyberGraveAftermath
                or FoundryForgeIntro or FoundryForgeAftermath => WardlineScore.Cinematic(5),
            StratosDocksIntro or StratosDocksAftermath or SpireOuterHullIntro or SpireOuterHullAftermath
                or CyberNexusIntro or CyberNexusAftermath or ApexBastionIntro or ApexBastionAftermath
                or JudgmentDayIntro or JudgmentDayAftermath => WardlineScore.Cinematic(8),
            _ => WardlineScore.Cinematic(1),
        };

        private void SyncAudio(double seconds)
        {
            if (_speech?.Stream != null)
            {
                if (seconds < TimelineDuration)
                {
                    if (!_speech.Playing) _speech.Play((float)seconds);
                    else if (Math.Abs(_speech.GetPlaybackPosition() - seconds) > 0.25) _speech.Seek((float)seconds);
                }
                else _speech.Stop();
            }
            if (_ambience?.Stream != null && !_ambience.Playing && seconds < TimelineDuration)
                _ambience.Play((float)seconds);
            _lastAudio = _speech?.Playing == true ? _speech.GetPlaybackPosition() : -1;
            _stalled = 0;
        }

        private void Update()
        {
            if (!_built || HasFinished) return;

            // The original's cinematic_skip action: Escape, Space, Enter and the controller's south and start buttons.
            // The raw keyboard check stays as a fallback for scenes that run without the prompt service.
            var kb = UnityEngine.InputSystem.Keyboard.current;
            bool skip = InputPromptService.Instance?.Actions.WasPressed("cinematic_skip") == true
                || kb != null && (kb.escapeKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame);
            if (skip)
            {
                Finish();
                return;
            }

            if (_speech?.Playing == true)
            {
                double position = _speech.GetPlaybackPosition();
                double advanced = position - _lastAudio;
                if (advanced > 0.001)
                {
                    Elapsed = Math.Clamp(position, 0.0, TimelineDuration);
                    _lastAudio = position;
                    _stalled = 0;
                }
                else
                {
                    _stalled += Time.unscaledDeltaTime;
                    if (_stalled > 0.25) Elapsed = Math.Clamp(Elapsed + Time.unscaledDeltaTime, 0.0, TimelineDuration);
                }
            }
            else
            {
                Elapsed = Math.Clamp(Elapsed + Time.unscaledDeltaTime, 0.0, TimelineDuration);
            }

            if (Stage != null)
            {
                Stage.Seconds = (float)Elapsed;
                Stage.QueueRedraw();
            }
            ApplyTimeline(Elapsed);

            if (Elapsed >= TimelineDuration) Finish();
        }

        protected void SetSubtitleFromSchedule(double seconds, double[] starts, string[] lines, Color[]? speakerColors = null)
        {
            int index = 0;
            for (int i = 0; i < starts.Length; i++)
                if (seconds >= starts[i]) index = i;
            string line = index < lines.Length ? lines[index] : "";
            if (SubtitleLabel != null) SubtitleLabel.text = line;
            if (SubtitlePanelImage != null) SubtitlePanelImage.enabled = !string.IsNullOrEmpty(line);
        }

        /// <summary>Stops audio, restores ownership, emits <see cref="Finished"/> once, and hands off if configured.</summary>
        public void Finish()
        {
            if (HasFinished) return;
            HasFinished = true;
            WardlineScore.Release(this);
            _speech?.Stop();
            _ambience?.Stop();
            if (_uiRoot != null) _uiRoot.SetActive(false);
            if (Stage != null) Stage.gameObject.SetActive(false);
            _ownership?.Restore();
            Finished?.Invoke();
            if (EnterMissionOnFinish && !_navigating && !string.IsNullOrEmpty(NextScenePath))
            {
                _navigating = true;
                FrontEndHost.Open(NextScenePath);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        /// <summary>Releases the score when an overlay is disabled before its handoff.</summary>
        protected virtual void OnDisable() => WardlineScore.Release(this);

        /// <summary>Releases scene-lifetime audio and restores suspended gameplay when unloaded.</summary>
        protected virtual void OnDestroy()
        {
            WardlineScore.Release(this);
            _speech?.Stop();
            _ambience?.Stop();
            _ownership?.Restore();
        }
    }
}
