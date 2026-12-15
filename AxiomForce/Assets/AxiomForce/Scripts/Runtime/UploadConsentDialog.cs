#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// The window that asks the player whether to upload the progress saved while Epic could not be reached.
    /// It lists what would be sent and offers Upload, Not now and Discard. Discard needs a second confirmation,
    /// because it replaces this computer's offline progress with the cloud's copy. The window is built in code
    /// on its own overlay canvas, pauses game time while open, and starts on "Not now" so a stray button press
    /// never sends or deletes anything. Only one window is open at a time.
    /// </summary>
    internal sealed class UploadConsentDialog : MonoBehaviour, IUploadConsent
    {
        private const int MaxLines = 8;
        private static readonly Color Dim = new(0f, 0f, 0f, 0.78f);
        private static readonly Color PanelColor = new(0.04f, 0.07f, 0.11f, 1f);
        private static readonly Color Accent = new(0.2f, 0.9f, 1f, 1f);
        private static readonly Color ButtonColor = new(0.1f, 0.18f, 0.26f, 1f);

        private TaskCompletionSource<UploadDecision>? _answer;
        private GameObject? _canvas;
        private float _timeScaleBefore = 1f;
        private UploadSummary? _summary;

        /// <summary>The buttons currently shown, in order, for tests and for keyboard or controller focus.</summary>
        internal IReadOnlyList<Button> Buttons => _canvas == null
            ? new List<Button>()
            : _canvas.GetComponentsInChildren<Button>(true).ToList();

        /// <summary>The text currently shown (title, body and button labels), for tests.</summary>
        internal string ShownText => _canvas == null ? "" : string.Join("\n",
            _canvas.GetComponentsInChildren<TMP_Text>(true).Select(label => label.text));

        /// <summary>Opens the window and completes with the player's choice. A second call while open returns the same answer.</summary>
        public Task<UploadDecision> AskAsync(UploadSummary summary)
        {
            if (_answer != null) return _answer.Task;
            _answer = new TaskCompletionSource<UploadDecision>(TaskCreationOptions.RunContinuationsAsynchronously);
            _summary = summary;
            _timeScaleBefore = Time.timeScale;
            Time.timeScale = 0f;
            ShowChoice();
            return _answer.Task;
        }

        /// <summary>Shows the list of saves with the three choices.</summary>
        private void ShowChoice()
        {
            var lines = _summary!.Lines;
            var body = new StringBuilder(T("Wardline 2157 could not reach Epic, so these changes were saved only on this computer:"));
            body.Append("\n\n");
            foreach (string line in lines.Take(MaxLines)) body.Append("• ").Append(line).Append('\n');
            if (lines.Count > MaxLines) body.Append("• ").Append(T("and")).Append(' ').Append(lines.Count - MaxLines).Append(' ').Append(T("more")).Append('\n');
            body.Append('\n').Append(T("Nothing is uploaded unless you choose Upload."));
            Build(T("Upload your offline progress?"), body.ToString(), new (string, UploadDecision?, System.Action?)[]
            {
                (T("Upload"), UploadDecision.Upload, null),
                (T("Not now"), UploadDecision.NotNow, null),
                (T("Discard"), null, ShowDiscardConfirmation),
            }, startOn: 1);
        }

        /// <summary>Asks again before the offline progress is thrown away.</summary>
        private void ShowDiscardConfirmation() => Build(T("Discard your offline progress?"),
            T("The saves listed before will be replaced on this computer by the copies in your Epic cloud. This cannot be undone."),
            new (string, UploadDecision?, System.Action?)[]
            {
                (T("Yes, discard"), UploadDecision.Discard, null),
                (T("Back"), null, ShowChoice),
            }, startOn: 1);

        /// <summary>Builds the window with a title, body text and one button per choice; <paramref name="startOn"/> is focused first.</summary>
        private void Build(string title, string body, (string Label, UploadDecision? Decision, System.Action? Then)[] choices, int startOn)
        {
            Close(restoreTime: false);
            _canvas = new GameObject("Upload consent");
            _canvas.transform.SetParent(transform, false);
            var canvas = _canvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var scaler = _canvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            _canvas.AddComponent<GraphicRaycaster>();

            var dim = Child(_canvas.transform, "Dim");
            Stretch(dim);
            dim.gameObject.AddComponent<Image>().color = Dim;

            var panel = Child(dim, "Panel");
            panel.sizeDelta = new Vector2(1180f, 0f);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            panel.gameObject.AddComponent<Image>().color = PanelColor;
            var column = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(48, 48, 40, 40);
            column.spacing = 28f;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Label(panel, "Title", title, 46f, Accent, FontStyles.Bold);
            Label(panel, "Body", body, 30f, Color.white, FontStyles.Normal);

            var row = Child(panel, "Buttons");
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 24f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            Button? first = null;
            for (int i = 0; i < choices.Length; i++)
            {
                var (text, decision, then) = choices[i];
                var button = MakeButton(row, text);
                button.onClick.AddListener(() =>
                {
                    if (decision.HasValue) Finish(decision.Value);
                    else then?.Invoke();
                });
                if (i == startOn) first = button;
            }
            if (first != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(first.gameObject);
        }

        /// <summary>Closes the window and returns the player's choice to the waiting store.</summary>
        private void Finish(UploadDecision decision)
        {
            Close(restoreTime: true);
            var answer = _answer;
            _answer = null;
            answer?.TrySetResult(decision);
        }

        /// <summary>Removes the window, and gives game time back when the dialog is over.</summary>
        private void Close(bool restoreTime)
        {
            if (_canvas != null) Destroy(_canvas);
            _canvas = null;
            if (restoreTime) Time.timeScale = _timeScaleBefore;
        }

        /// <summary>Gives game time back if the window is destroyed while open, and answers "not now".</summary>
        private void OnDestroy()
        {
            if (_answer == null) return;
            Time.timeScale = _timeScaleBefore;
            _answer.TrySetResult(UploadDecision.NotNow);
            _answer = null;
        }

        private static string T(string text) => LocaleService.Instance?.Translate(text) ?? text;

        private static RectTransform Child(Transform parent, string name)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent, false);
            return (RectTransform)child.transform;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Label(Transform parent, string name, string text, float size, Color color, FontStyles style)
        {
            var label = Child(parent, name).gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.fontStyle = style;
            label.richText = false; // saved names come from files, so they are shown as plain text
            label.textWrappingMode = TextWrappingModes.Normal;
        }

        private static Button MakeButton(Transform parent, string text)
        {
            var rect = Child(parent, text);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = ButtonColor;
            var button = rect.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.6f, 0.95f, 1f);
            colors.selectedColor = new Color(0.6f, 0.95f, 1f);
            colors.pressedColor = new Color(0.4f, 0.8f, 0.9f);
            button.colors = colors;
            rect.gameObject.AddComponent<LayoutElement>().minHeight = 84f;
            var label = Child(rect, "Label").gameObject.AddComponent<TextMeshProUGUI>();
            Stretch((RectTransform)label.transform);
            label.text = text;
            label.fontSize = 34f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.raycastTarget = false;
            return button;
        }
    }
}
