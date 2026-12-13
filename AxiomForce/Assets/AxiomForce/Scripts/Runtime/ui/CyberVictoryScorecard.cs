using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// Post-mission tactical evaluation terminal matching the original's <c>CyberVictoryScorecard.cs</c>:
    /// computes S/A/B combat grade, displays score/combo/operative, and routes Continue/Replay/Menu actions.
    /// </summary>
    public sealed class CyberVictoryScorecard : MonoBehaviour
    {
        private GameObject? _rootPanel;
        private TMP_Text? _titleLabel;
        private TMP_Text? _rankLabel;
        private TMP_Text? _scoreLabel;
        private TMP_Text? _comboLabel;
        private TMP_Text? _operativeLabel;
        private Button? _replayBtn;
        private Button? _levelSelectBtn;
        private Button? _mainMenuBtn;
        private Button? _continueBtn;
        private Button? _previewBtn;
        private AxAudioStreamPlayer? _jinglePlayer;
        private TMP_Text? _saveLabel;
        private Button? _retrySaveBtn;
        private bool _campaignComplete;

        /// <summary>Binds the authored result controls and adds the campaign save feedback.</summary>
        private void Awake()
        {
            _rootPanel = transform.Find("RootPanel")?.gameObject;
            _titleLabel = transform.Find("RootPanel/MainVBox/TitleLabel")?.GetComponent<TMP_Text>();
            _rankLabel = transform.Find("RootPanel/MainVBox/RankPanel/RankLabel")?.GetComponent<TMP_Text>();
            _scoreLabel = transform.Find("RootPanel/MainVBox/StatsGrid/ScoreLabel")?.GetComponent<TMP_Text>();
            _comboLabel = transform.Find("RootPanel/MainVBox/StatsGrid/ComboLabel")?.GetComponent<TMP_Text>();
            _operativeLabel = transform.Find("RootPanel/MainVBox/StatsGrid/OperativeLabel")?.GetComponent<TMP_Text>();
            _replayBtn = transform.Find("RootPanel/MainVBox/ButtonsHBox/ReplayBtn")?.GetComponent<Button>();
            _levelSelectBtn = transform.Find("RootPanel/MainVBox/ButtonsHBox/LevelSelectBtn")?.GetComponent<Button>();
            _mainMenuBtn = transform.Find("RootPanel/MainVBox/ButtonsHBox/MainMenuBtn")?.GetComponent<Button>();
            _continueBtn = transform.Find("RootPanel/MainVBox/ContinueBtn")?.GetComponent<Button>();
            _previewBtn = transform.Find("RootPanel/MainVBox/PreviewBtn")?.GetComponent<Button>();
            BindFanfare();

            if (_continueBtn != null) _continueBtn.onClick.AddListener(ContinueFromResults);
            if (_replayBtn != null) _replayBtn.onClick.AddListener(() => FrontEndHost.Open("level_selection"));
            if (_levelSelectBtn != null) _levelSelectBtn.onClick.AddListener(() => FrontEndHost.Open("level_selection"));
            if (_mainMenuBtn != null) _mainMenuBtn.onClick.AddListener(() => FrontEndHost.Open("main_menu"));

            BuildSaveStatus();
            if (_rootPanel != null) _rootPanel.SetActive(false);
        }

        /// <summary>Routes the shipped victory jingle through the scorecard's authored audio node.</summary>
        private void BindFanfare()
        {
            if (transform.Find("JinglePlayer") is not { } node) return;
            _jinglePlayer = node.GetComponent<AxAudioStreamPlayer>() ?? node.gameObject.AddComponent<AxAudioStreamPlayer>();
            _jinglePlayer.Stream ??= AxAudioStream.Load("app://assets/audio/sfx/victory_jingle.wav");
            _jinglePlayer.Bus = "SFX";
            _jinglePlayer.Finished += RestoreResultsLevel;
        }

        /// <summary>Raises the bed to its normal level after the fanfare, if these results are still visible.</summary>
        private void RestoreResultsLevel() => WardlineScore.SetOffset(this, 0);

        /// <summary>Routes confirmed final results to credits and keeps the existing world route for other results.</summary>
        private void ContinueFromResults()
        {
            if (_rootPanel == null || !_rootPanel.activeInHierarchy || !CanLeaveResults) return;
            if (!_campaignComplete)
            {
                FrontEndHost.Open(WorldCatalog.Scene);
                return;
            }

            FrontEndHost.Open(FrontEndCredits.Route);
            _jinglePlayer?.Stop();
            _rootPanel.SetActive(false);
        }

        /// <summary>
        /// Creates the save-status line and the Retry Save button (the original's <c>SaveStatus</c> and <c>RetrySave</c>) under
        /// <c>MainVBox</c>; the prefab does not carry them. Both stay hidden until a completion is configured.
        /// </summary>
        private void BuildSaveStatus()
        {
            var box = transform.Find("RootPanel/MainVBox");
            if (box == null) return;
            var labelGo = new GameObject("SaveStatus", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(box, false);
            _saveLabel = labelGo.GetComponent<TextMeshProUGUI>();
            _saveLabel.fontSize = 14f;
            _saveLabel.alignment = TextAlignmentOptions.Center;
            _saveLabel.color = new Color(0.47f, 0.94f, 1f, 1f);
            _saveLabel.text = "";
            _saveLabel.raycastTarget = false;
            if (_scoreLabel != null) _saveLabel.font = _scoreLabel.font;

            var btnGo = new GameObject("RetrySave", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(box, false);
            btnGo.GetComponent<Image>().color = new Color(0.05f, 0.12f, 0.2f, 0.95f);
            _retrySaveBtn = btnGo.GetComponent<Button>();
            var textGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(btnGo.transform, false);
            var text = textGo.GetComponent<TextMeshProUGUI>();
            text.text = "RETRY SAVE";
            text.fontSize = 16f;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            if (_scoreLabel != null) text.font = _scoreLabel.font;
            var textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            var layout = btnGo.AddComponent<LayoutElement>();
            layout.minHeight = 36f;
            _retrySaveBtn.onClick.AddListener(PersistCompletion);
            btnGo.SetActive(false);
        }

        private bool _saveConfigured, _savePending;
        private CompletionSaveResult? _saveResult;
        private int _saveMission, _saveScore, _saveSession;
        private string _runToken = "";

        /// <summary>Forward navigation needs a confirmed save, or direct play with no campaign to save.</summary>
        private bool CanLeaveResults => !_saveConfigured ||
            (!_savePending && _saveResult?.Status is CompletionSaveStatus.Saved or CompletionSaveStatus.NoActiveCampaign);

        /// <summary>
        /// Settles the mission's result through the account save store. A lost response retries with the same run token so
        /// the server counts it once; an exception becomes a visible retry state instead of an unhandled error.
        /// </summary>
        private async void PersistCompletion()
        {
            if (!_saveConfigured || _savePending) return;
            _savePending = true;
            RefreshSaveStatus();
            CompletionSaveResult result;
            // Yield one frame so the pending state is visible even when the store answers at once (as the original did).
            await System.Threading.Tasks.Task.Yield();
            try { result = await CampaignProgress.CompleteMissionAsync(_saveMission, _saveScore, _runToken, _saveSession); }
            catch (Exception) { result = new(CompletionSaveStatus.Failed, Error: "Campaign save could not be confirmed. Retry Save."); }
            if (this == null) return;   // the scorecard was destroyed while the save was in flight
            _savePending = false;
            _saveResult = result;
            RefreshSaveStatus();
        }

        /// <summary>Shows the pending, saved, failed or direct-play status and gates the buttons that leave the results.</summary>
        private void RefreshSaveStatus()
        {
            if (_saveLabel != null)
                _saveLabel.text = !_saveConfigured ? "" : _savePending ? "SAVING CAMPAIGN…" : _saveResult?.Status switch
                {
                    CompletionSaveStatus.Saved => "CAMPAIGN SAVED",
                    CompletionSaveStatus.NoActiveCampaign => "DIRECT PLAY // NO ACTIVE CAMPAIGN",
                    _ => "SAVE NOT CONFIRMED // RETRY SAVE OR RETURN TO MAIN MENU",
                };
            if (_retrySaveBtn != null) _retrySaveBtn.gameObject.SetActive(!_savePending && _saveResult?.Status == CompletionSaveStatus.Failed);
            bool leave = CanLeaveResults;
            foreach (var button in new[] { _continueBtn, _replayBtn, _levelSelectBtn, _previewBtn })
                if (button != null) button.interactable = leave;
        }

        private int _missionNumber = 1;
        private string _completionId = "";
        private int _sessionId = -1;
        private int _nextMission = -1;

        /// <summary>Records completion context for the scorecard's Continue action.</summary>
        public void ConfigureCompletion(int missionNumber, int score, string completionId, int sessionId)
        {
            _missionNumber = missionNumber;
            _completionId = completionId;
            _sessionId = sessionId;
            // The original captures one immutable snapshot and starts the awaited save at once; later calls are ignored.
            if (_saveConfigured) return;
            _saveConfigured = true;
            _saveMission = missionNumber; _saveScore = score; _runToken = completionId; _saveSession = sessionId;
            PersistCompletion();
        }

        /// <summary>Displays the victory scorecard with calculated S/A/B rank.</summary>
        public void ShowScorecard(int score, int maxCombo, string operative = "KAITO KUROGANE // CYBER SHOGUN") =>
            RenderScorecard(score, maxCombo, operative);

        /// <summary>Displays the mission scorecard and configures the next mission number for Continue.</summary>
        public void ShowMissionScorecard(int score, int maxCombo, string operative, int nextMission)
        {
            _nextMission = nextMission;
            RenderScorecard(score, maxCombo, operative);
            if (_titleLabel != null) _titleLabel.text = $"MISSION {_missionNumber} COMPLETE";
        }

        /// <summary>Shows Act I complete header.</summary>
        public void ShowActScorecard(int score, int maxCombo, string operative)
        {
            RenderScorecard(score, maxCombo, operative, WardlineScore.ActCard);
            if (_titleLabel != null) _titleLabel.text = "ACT I COMPLETE";
        }

        /// <summary>Shows Act II complete header.</summary>
        public void ShowActIIScorecard(int score, int maxCombo, string operative)
        {
            RenderScorecard(score, maxCombo, operative, WardlineScore.ActCard);
            if (_titleLabel != null) _titleLabel.text = "ACT II COMPLETE";
        }

        /// <summary>Shows campaign complete header.</summary>
        public void ShowCampaignCompleteScorecard(int score, int maxCombo, string operative)
        {
            RenderScorecard(score, maxCombo, operative);
            _campaignComplete = true;
            if (_titleLabel != null) _titleLabel.text = "CAMPAIGN COMPLETE";
        }

        /// <summary>Computes the combat grade and label color matching the original's grading thresholds.</summary>
        public static (string RankText, Color RankColor) ComputeRank(int score, int maxCombo)
        {
            if (score >= 120 && maxCombo >= 3)
                return ("S RANK // FLAWLESS", new Color(1.0f, 0.85f, 0.1f, 1f));
            if (score >= 50 || maxCombo >= 2)
                return ("A RANK // VANGUARD", new Color(0f, 0.94f, 1f, 1f));
            return ("B RANK // OPERATIVE", new Color(0.9f, 0.4f, 0.9f, 1f));
        }

        /// <summary>The captured result, kept so a live language change can redraw the same numbers in the new language.</summary>
        private int _shownScore, _shownCombo;
        private string _shownOperative = "";
        private bool _hasResult;
        private LocaleService? _watchedLocale;

        /// <summary>Starts listening for language changes so the visible results retranslate in place.</summary>
        private void OnEnable()
        {
            _watchedLocale = LocaleService.Instance;
            if (_watchedLocale != null) _watchedLocale.LanguageChanged += OnLanguageChanged;
        }

        /// <summary>Stops listening for language changes and releases any cue still owned by the results.</summary>
        private void OnDisable()
        {
            if (_watchedLocale != null) _watchedLocale.LanguageChanged -= OnLanguageChanged;
            _watchedLocale = null;
            _jinglePlayer?.Stop();
            WardlineScore.Release(this);
        }

        /// <summary>Redraws the result texts only; the fanfare is not replayed and the data is not re-interpolated.</summary>
        private void OnLanguageChanged(string _)
        {
            if (_hasResult) ApplyResultTexts();
        }

        /// <summary>
        /// Translates an operative display string segment by segment (<c>"A // B"</c>) so authored names without a
        /// translation stay as written. English tactical text is upper-case; other languages keep their own case.
        /// </summary>
        private static string DisplayOperative(string operative)
        {
            var parts = operative.Split(new[] { " // " }, System.StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++)
            {
                string translated = WildfireText.Translate(parts[i]);
                parts[i] = WildfireText.EnglishUppercase(string.IsNullOrWhiteSpace(translated) ? parts[i] : translated);
            }
            return string.Join(" // ", parts);
        }

        /// <summary>Localised template lookup: the catalog entry for <paramref name="key"/>, with <c>{0}</c> filled in.</summary>
        private static string Fill(string key, string fallback, object value) =>
            WildfireText.Get(key, fallback).Replace("{0}", value.ToString());

        /// <summary>Writes the rank, score, combo and operative labels in the current language.</summary>
        private void ApplyResultTexts()
        {
            var (rankText, rankColor) = ComputeRank(_shownScore, _shownCombo);
            string rankKey = rankText.StartsWith("S") ? "UI_CYBERVICTORYSCORECARD_RENDERSCORECARD_0718920A"
                : rankText.StartsWith("A") ? "UI_CYBERVICTORYSCORECARD_RENDERSCORECARD_DC8D0FF0"
                : "UI_CYBERVICTORYSCORECARD_RENDERSCORECARD_A8AED4FC";
            if (_rankLabel != null)
            {
                _rankLabel.text = WildfireText.Get(rankKey, rankText);
                _rankLabel.color = rankColor;
            }
            if (_scoreLabel != null) _scoreLabel.text = Fill("UI_CYBERVICTORYSCORECARD_RENDERSCORECARD_EF1F4E5A", "FINAL SCORE: {0} PTS", _shownScore);
            if (_comboLabel != null) _comboLabel.text = Fill("UI_CYBERVICTORYSCORECARD_RENDERSCORECARD_D0D59A16", "PEAK COMBO: {0}x STRIKE", _shownCombo);
            // The operative text is data, so it is inserted after the template is filled and never re-interpolated.
            if (_operativeLabel != null)
                _operativeLabel.text = WildfireText.Get("UI_CYBERVICTORYSCORECARD_RENDERSCORECARD_DF6F8A63", "OPERATIVE: {0}")
                    .Replace("{0}", DisplayOperative(_shownOperative));
        }

        /// <summary>Shows and records the result, starts its bed, and layers the existing fanfare over it.</summary>
        private void RenderScorecard(int score, int maxCombo, string operative, string cue = WardlineScore.Results)
        {
            if (_rootPanel == null) return;
            _campaignComplete = false;
            if (_titleLabel != null) _titleLabel.text = "MISSION COMPLETE";
            if (_previewBtn != null) _previewBtn.gameObject.SetActive(false);
            if (_continueBtn != null) _continueBtn.gameObject.SetActive(true);
            _rootPanel.SetActive(true);

            _shownScore = score; _shownCombo = maxCombo; _shownOperative = operative; _hasResult = true;
            ApplyResultTexts();

            if (!gameObject.activeInHierarchy) return;
            bool hasFanfare = _jinglePlayer?.Stream != null;
            // The original jingle measures about −30 LUFS, so give it headroom over the −29 LUFS bed.
            WardlineScore.Play(cue, this, hasFanfare ? -8f : 0f);
            if (hasFanfare) _jinglePlayer!.Play();
        }
    }
}
