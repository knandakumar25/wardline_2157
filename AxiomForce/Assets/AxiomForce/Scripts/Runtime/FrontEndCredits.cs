#nullable enable
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Presents campaign credits and returns through the front-end loader when the ending cue finishes or is skipped.</summary>
    internal sealed class FrontEndCredits : MonoBehaviour
    {
        internal const string Route = "campaign_credits";
        private const string Cue = WardlineScore.Credits;
        private const string SkipAction = "cinematic_skip";
        private const string MainMenu = "app://scenes/main_menu/main_menu.scene";
        private const double MissingCueDuration = 45;
        private static readonly Color Ink = new(.86f, .96f, 1f);
        private static readonly (string Role, string Name)[] Attributions =
        {
            ("Game development", "Karthik Nandakumar"),
            ("Pixel art tools", "SpriteCook"),
            ("Voice synthesis", "ElevenLabs"),
            ("Soundtrack generation", "ACE-Step"),
            ("Controller prompt artwork", "Kenney · Input Prompts 1.5A"),
        };

        private FrontEndScreen _screen = null!;
        private LocaleService? _locale;
        private InputPromptService? _prompts;
        private TMP_Text _heading = null!;
        private TMP_Text? _skipCaption;
        private readonly TMP_Text[] _roles = new TMP_Text[Attributions.Length];
        private double? _silentFinishAt;
        private bool _finished;

        /// <summary>Creates a full-canvas background that blocks pointer events from reaching the completed mission.</summary>
        internal static GameObject CreateLayoutRoot(Transform parent)
        {
            var root = FrontEndMenuWidgets.Rect(parent, "CampaignCredits");
            FrontEndMenuWidgets.Bounds(root, Vector2.zero, Vector2.one, 0, 0, 0, 0);
            root.gameObject.AddComponent<Image>().color = new Color(.025f, .045f, .075f, 1f);
            return root.gameObject;
        }

        /// <summary>Builds the localized card, takes cinematic input, and starts the unscaled end timer.</summary>
        internal static void Bind(FrontEndScreen screen)
        {
            FrontEndCinematicScope.Acquire(screen, true, SkipAction);
            var credits = screen.gameObject.AddComponent<FrontEndCredits>();
            credits._screen = screen;
            credits.BuildLayout();
            credits._locale = LocaleService.Instance;
            credits._prompts = InputPromptService.Instance;
            if (credits._locale != null) credits._locale.LanguageChanged += credits.RefreshLanguage;
            if (credits._prompts != null) credits._prompts.PromptsChanged += credits.RefreshPrompt;
            credits.RefreshLanguage("");

            WardlineScore.Play(Cue, credits);
            if (WardlineScore.LengthSeconds(Cue) <= 0)
                credits._silentFinishAt = Time.unscaledTimeAsDouble + MissingCueDuration;
        }

        /// <summary>Uses the shared menu labels and Skip button with the normal keyboard and controller navigation.</summary>
        private void BuildLayout()
        {
            CenteredLabel("Title", "Wardline 2157", 66, Ink, .84f, 0, 84);
            _heading = CenteredLabel("Credits", "", 36, FrontEndMenuWidgets.Cyan, .75f, 0, 50);
            for (int i = 0; i < Attributions.Length; i++)
            {
                float offset = 168 - i * 86;
                _roles[i] = CenteredLabel("Role" + i, "", 23, FrontEndMenuWidgets.Cyan, .5f, offset, 30);
                CenteredLabel("Name" + i, Attributions[i].Name, 31, Ink, .5f, offset - 36, 42);
            }

            var skip = FrontEndMenuWidgets.Button(transform, "SkipButton", "", Finish, 450, 60);
            var anchor = new Vector2(.5f, .09f);
            FrontEndMenuWidgets.Bounds((RectTransform)skip.transform, anchor, anchor, -225, -30, 225, 30);
            _skipCaption = skip.GetComponentInChildren<TMP_Text>();
            if (_skipCaption != null) _skipCaption.fontSize = 25;
            _screen.CancelAction = SkipAction;
            _screen.Back = Finish;
            _screen.Focus(skip);
        }

        /// <summary>Places each centered line against the full viewport width while keeping its reference height.</summary>
        private TMP_Text CenteredLabel(string name, string value, float size, Color tint, float anchorY, float offset, float height)
        {
            var label = FrontEndMenuWidgets.Label(transform, name, value, size, tint, TextAlignmentOptions.Midline);
            FrontEndMenuWidgets.Bounds(label.rectTransform, new Vector2(.08f, anchorY), new Vector2(.92f, anchorY),
                0, -offset - height / 2, 0, -offset + height / 2);
            return label;
        }

        /// <summary>Updates translated role labels and the controller or keyboard shortcut in place.</summary>
        private void RefreshLanguage(string _)
        {
            _heading.text = FrontEndMenuWidgets.Translate("Credits");
            for (int i = 0; i < _roles.Length; i++)
                _roles[i].text = FrontEndMenuWidgets.Translate(Attributions[i].Role);
            RefreshPrompt();
        }

        /// <summary>Formats the active Skip binding with the cinematic glyph widget.</summary>
        private void RefreshPrompt() => FrontEndCinematicPrompt.Set(_skipCaption, "Skip", SkipAction);

        /// <summary>Waits for the full cue or gives the silent card a reading window if audio is missing.</summary>
        private void Update()
        {
            if (_finished) return;
            bool complete = _silentFinishAt is double deadline ? Time.unscaledTimeAsDouble >= deadline : !WardlineScore.IsPlaying(Cue);
            if (complete) Finish();
        }

        /// <summary>Stops the ending cue once and loads Boot in single-scene mode before opening Main Menu.</summary>
        private void Finish()
        {
            if (_finished) return;
            _finished = true;
            WardlineScore.Release(this);
            _screen.Host.Load(MainMenu);
        }

        /// <summary>Releases cue ownership and event subscriptions if the front end changes screens.</summary>
        private void OnDisable()
        {
            WardlineScore.Release(this);
            if (_locale != null) _locale.LanguageChanged -= RefreshLanguage;
            if (_prompts != null) _prompts.PromptsChanged -= RefreshPrompt;
        }
    }
}
