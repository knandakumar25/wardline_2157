using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static AxiomForce.FrontEndMenuWidgets;

namespace AxiomForce
{
    /// <summary>Owns the menu's new-game, save history and confirmation dialogs, and the retry shown when saves cannot be read.</summary>
    public sealed class FrontEndMenuAccount : MonoBehaviour
    {
        private enum Operation { Continue, DeleteOne, DeleteAll }
        private sealed record Pending(long Generation, string Panel);
        private const string NewGame = "NewGamePopup";
        private const string History = "ContinuePopup";
        private const string Confirm = "ConfirmPopup";
        private const string Box = FrontEndMainMenu.Box;
        private const string Actions = FrontEndMainMenu.Actions;
        private const string Failed = "The campaign could not be saved. Retry.";
        private FrontEndMainMenu _menu;
        private SessionManager _sessions;
        private Pending _pending;
        private Transform _rows;
        private Button _play, _historyBack, _confirm, _decline, _newBack, _retry;
        private TMP_Text _message, _newMessage, _status;
        // The menu's converted QuitButton, cloned for every code-built the original CyberButton.
        private Button _cyberSource;
        private string _confirmationCopy;
        private string _newCampaignCopy;
        private bool _retrying;
        private Operation _selection;
        private int _slot;

        /// <summary>True while a confirmation or list read is running for the visible account.</summary>
        internal bool ActionBusy => _pending != null;

        /// <summary>Wires authored panels and creates the retry control.</summary>
        internal void Initialize(FrontEndMainMenu menu)
        {
            _menu = menu;
            _sessions = SessionManager.Instance;
            _rows = menu.Node(History + Box + "ScrollContainer/SessionsContainer");
            _message = menu.GetText(Confirm + Box + "ConfirmLabel");
            _newMessage = menu.GetText(NewGame + Box + "Message");
            _newCampaignCopy = _newMessage?.text ?? "Start a new game?";
            _play = menu.Wire(NewGame + Actions + "ConfirmButton", CreateCampaign);
            _newBack = menu.Wire(NewGame + Actions + "CancelButton", CancelNewGame);
            _historyBack = menu.Wire(History + Box + "BackButton", menu.Close);
            _confirm = menu.Wire(Confirm + Actions + "YesButton", ConfirmSelection);
            _decline = menu.Wire(Confirm + Actions + "NoButton", CancelConfirmation);
            _cyberSource = menu.GetButton("ButtonContainer/QuitButton");
            var parent = menu.Node("ProfileContainer") ?? transform;
            _status = Label(parent, "SaveStatus", "", 16, Color.white);
            Place(_status.rectTransform, 0, 136, 320, 44);
            _retry = Button(parent, "RetrySaveLoad", Translate("Retry"), RetrySaves, 148);
            Place((RectTransform)_retry.transform, 0, 188, 148, 42);
            RefreshRetry();
        }

        /// <summary>Positions one runtime-built widget in the original top-left pixels.</summary>
        private static void Place(RectTransform rect, float x, float y, float width, float height) =>
            Bounds(rect, Vector2.up, Vector2.up, x, y, x + width, y + height);

        /// <summary>Creates an original box or margin container with the given separation and the original alignment (0 begin, 1 center).</summary>
        private static AxControlContainer Container(Transform parent, string name, AxControlContainer.Kind kind, int gap,
            int alignment = 0)
        {
            var box = Rect(parent, name).gameObject.AddComponent<AxControlContainer>();
            box.Arrangement = kind;
            box.HorizontalGap = box.VerticalGap = gap;
            box.Alignment = alignment;
            return box;
        }

        /// <summary>
        /// Gives a control its original custom minimum size and size flags (the original values: 0 shrink begin, 1 fill,
        /// 3 expand fill, 4 shrink center), adding the layout element if needed.
        /// </summary>
        private static AxControlLayout Sized(Component control, float width, float height, int horizontal, int vertical)
        {
            if (!control.TryGetComponent<AxControlLayout>(out var layout))
                layout = control.gameObject.AddComponent<AxControlLayout>();
            layout.MinimumSize = new Vector2(width, height);
            layout.SizeFlags = new Vector2Int(horizontal, vertical);
            return layout;
        }

        /// <summary>
        /// Clones the menu's converted CyberButton (nine-patch skin, index, title and subtitle captions) for a
        /// code-built CyberButton, replacing its texts and action. The clone is made before the menu wires UI sounds,
        /// so it is wired like the authored buttons.
        /// </summary>
        private static Button CyberButton(Button source, Transform parent, string name, string title, string index,
            string subtitle, Action pressed, int vertical = 4)
        {
            if (source == null) return Button(parent, name, "", pressed, 240, 68, subtitle);
            var button = Instantiate(source.gameObject, parent, false).GetComponent<Button>();
            button.name = name;
            button.interactable = true;
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => pressed());
            // CyberButton._Ready always sets a 240 x 68 minimum and ExpandFill across, whatever the creator asked.
            var layout = Sized(button, 240, 68, 3, vertical);
            layout.Anchored = false;
            Caption(button, CyberTitle(title));
            var indexCaption = button.transform.Find("__Index")?.GetComponent<TMP_Text>();
            if (indexCaption != null) indexCaption.text = index;
            var sub = button.transform.Find("__SubText")?.GetComponent<TMP_Text>();
            if (sub != null) sub.text = Translate(subtitle);
            return button;
        }

        /// <summary>Re-translates a cloned CyberButton's subtitle after a language change.</summary>
        private static void SetSubtitle(Selectable button, string subtitle)
        {
            var sub = button?.transform.Find("__SubText")?.GetComponent<TMP_Text>();
            if (sub != null) sub.text = Translate(subtitle);
        }

        /// <summary>
        /// A CyberButton title: the translated text. Despite its name, the original's <c>CyberButton.SafeToUpper</c> returns
        /// the text unchanged, so mixed-case titles such as "[01] Cyber Shogun" keep their case.
        /// </summary>
        private static string CyberTitle(string key) => Translate(key);

        /// <summary>Re-translates the retry control and any visible error.</summary>
        internal void RefreshLocale()
        {
            Caption(_retry, Translate("Retry"));
            RefreshRetry();
        }

        /// <summary>Shows Retry and the reason when the saves could not be opened or loaded.</summary>
        internal void RefreshRetry()
        {
            bool failure = !FrontEndMainMenu.AccountReady && !string.IsNullOrEmpty(_sessions?.LastStorageError);
            _retry.gameObject.SetActive(failure);
            _retry.interactable = !_retrying;
            _status.text = failure ? Translate(_sessions.LastStorageError) : "";
        }

        /// <summary>Tries once more to open and load the saves.</summary>
        private async void RetrySaves()
        {
            if (_retrying || _sessions == null) return;
            _retrying = true;
            RefreshRetry();
            await _sessions.LoadAccountAsync();
            if (this == null) return;
            _retrying = false;
            RefreshRetry();
            _menu.ApplyAccountGate();
            if (_menu.CurrentPanel == null && FrontEndMainMenu.AccountReady) _menu.FocusRoot();
        }

        /// <summary>Drops pending account work and visible rows when the identity is replaced.</summary>
        internal void InvalidateAccount()
        {
            _pending = null;
            _slot = 0;
            _confirmationCopy = "";
            if (_message != null) _message.text = "";
            if (_newMessage != null) _newMessage.text = Translate(_newCampaignCopy);
            _retrying = false;
            if (_rows != null) Clear(_rows);
            SetBusy(false);
        }

        /// <summary>Starts one account operation and prevents additional approval or cancellation during it.</summary>
        private Pending Begin(string panel)
        {
            if (!FrontEndMainMenu.AccountReady || ActionBusy || _menu.CurrentPanel != panel) return null;
            _pending = new Pending(_sessions.AccountGeneration, panel);
            SetBusy(true);
            return _pending;
        }

        /// <summary>Releases the operation only when the original menu, panel and account still own it.</summary>
        private bool Finish(Pending operation)
        {
            if (this == null || !isActiveAndEnabled || !ReferenceEquals(_pending, operation)
                || _sessions.AccountGeneration != operation.Generation) return false;
            _pending = null;
            SetBusy(false);
            return _menu.CurrentPanel == operation.Panel;
        }

        /// <summary>Controls confirmation and back buttons together during a request.</summary>
        private void SetBusy(bool busy)
        {
            foreach (var button in new[] { _play, _historyBack, _confirm, _decline, _newBack })
                if (button != null) button.interactable = !busy;
        }

        /// <summary>Reset the authored copy when dismissing a campaign creation failure.</summary>
        internal void CancelNewGame()
        {
            if (_newMessage != null) _newMessage.text = Translate(_newCampaignCopy);
            _menu.Close();
        }

        /// <summary>Creates a starter campaign and hands off once to the deployment coordinator.</summary>
        private async void CreateCampaign()
        {
            var operation = Begin(NewGame);
            if (operation == null) return;
            int slot = await CampaignProgress.StartNewCampaignAsync();
            if (!Finish(operation)) return;
            if (slot > 0) { _menu.DeployNewCampaign(); return; }
            if (_newMessage != null) _newMessage.text = SaveError(Failed);
            _menu.Focus(_play);
        }

        /// <summary>Opens the cached account's save history and refreshes its visible rows.</summary>
        internal async void OpenHistory()
        {
            if (ActionBusy || !FrontEndMainMenu.AccountReady || !_sessions.HasSessions()) return;
            _menu.Open(History, Box + "BackButton", animate: true);
            var operation = Begin(History);
            if (operation == null) return;
            SetHistoryMessage(Translate("Loading…"));
            var rows = await _sessions.GetAllSessionsAsync();
            if (!Finish(operation)) return;
            if (!string.IsNullOrEmpty(_sessions.LastStorageError))
            {
                SetHistoryMessage(SaveError(Failed));
                var retry = Button(_rows, "Retry", Translate("Retry"), OpenHistory);
                _menu.Focus(retry);
                return;
            }
            PopulateRows(rows);
        }

        /// <summary>Displays one save history state while keeping the converted scroll box.</summary>
        private void SetHistoryMessage(string text)
        {
            if (_rows == null) return;
            Clear(_rows);
            Label(_rows, "HistoryMessage", text, 24, new Color(.7f, .8f, .95f, .8f), TextAlignmentOptions.Midline);
        }

        /// <summary>Creates the purge action and the account's save cards in server order.</summary>
        /// <remarks>
        /// Mirrors <c>MenuSessionUI.PopulateSessions</c>: an end-aligned row with the purge CyberButton, then for each
        /// save a 12-pixel row of the save card and its delete CyberButton, each block followed by a 10-pixel spacer.
        /// Every CyberButton takes 240 x 68 and ExpandFill in its own <c>_Ready</c>, so the purge button fills its row
        /// and the save and delete buttons share theirs equally. The reference's red font color overrides do not
        /// reach CyberButton's own labels, so all titles use the normal CyberButton ink.
        /// </remarks>
        private void PopulateRows(IReadOnlyList<Dictionary<string, object>> sessions)
        {
            if (_rows == null) return;
            Clear(_rows);
            if (sessions.Count == 0)
            {
                SetHistoryMessage(Translate("No saved games found"));
                _menu.ApplyAccountGate();
                _menu.Focus(_historyBack);
                return;
            }
            var actions = Container(_rows, "PurgeActions", AxControlContainer.Kind.Horizontal, 4, 2);
            Sized(actions, 0, 0, 1, 1);
            var purge = CyberButton(_cyberSource, actions.transform, "PurgeAll", "// PURGE ALL RECORDS", "!!", "// SYSTEM PURGE",
                () => OpenConfirmation(Operation.DeleteAll, 0, null), vertical: 1);
            Spacer(_rows);
            for (int i = 0; i < sessions.Count; i++)
            {
                var record = sessions[i];
                int id = (int)record["id"];
                var row = Container(_rows, "Campaign" + id, AxControlContainer.Kind.Horizontal, 12);
                Sized(row, 0, 0, 1, 1);
                string character = Translate((string)record["character"]);
                string lastPlayed = _sessions.FormatDatetime((string)record["last_played"]);
                string detail = $"{Translate("Level")} {record["current_level"]}   |   {Translate("Score")} {record["total_score"]}   |   {lastPlayed}";
                string confirmation = $"{character}  |  {Translate("Level")} {record["current_level"]}\n{Translate("Continue this game?")}\n{Translate("Last played")}: {lastPlayed}";
                var resume = CyberButton(_cyberSource, row.transform, "Resume", $"[{i + 1:D2}] {character}", "00", "",
                    () => OpenConfirmation(Operation.Continue, id, confirmation), vertical: 1);
                SetSubtitle(resume, detail);
                CyberButton(_cyberSource, row.transform, "Delete", "✕", "!", "// DEL",
                    () => OpenConfirmation(Operation.DeleteOne, id, null), vertical: 1);
                Spacer(_rows);
            }
            // MenuSessionUI builds these after MainMenu's one AutoWireButtons pass, so they keep only CyberButton's
            // own cues: a hover on focus and a single click (the clone's copied binding is re-bound to say so).
            foreach (var button in _rows.GetComponentsInChildren<Button>(true))
            {
                if (!button.TryGetComponent<UIButtonSoundBinding>(out var binding))
                    binding = button.gameObject.AddComponent<UIButtonSoundBinding>();
                binding.Bind(button, playOnFocus: true, extraClick: false);
            }
            _menu.Focus(purge);
        }

        /// <summary>The reference's 10-pixel <c>Control</c> spacer between session blocks.</summary>
        private static void Spacer(Transform parent) => Sized(Rect(parent, "Spacer"), 0, 10, 1, 1);

        /// <summary>Shows the action-specific confirmation, with the safe choice selected for deletion.</summary>
        private void OpenConfirmation(Operation selection, int slot, string copy)
        {
            if (ActionBusy || !FrontEndMainMenu.AccountReady) return;
            _selection = selection;
            _slot = slot;
            _confirmationCopy = copy ?? Translate(selection == Operation.DeleteAll ? "Delete ALL saved games?" : "Delete this saved game?")
                + "\n" + Translate("This cannot be undone.");
            if (_message != null) _message.text = _confirmationCopy;
            _menu.Open(Confirm, Actions + (selection == Operation.Continue ? "YesButton" : "NoButton"), animate: true);
        }

        /// <summary>Returns to the existing history list and restores the reference's first action.</summary>
        internal void CancelConfirmation()
        {
            if (ActionBusy) return;
            _menu.Open(History, Box + "ScrollContainer/SessionsContainer/PurgeActions/PurgeAll");
        }

        /// <summary>Executes the selected storage action once and retains a failed confirmation for retry.</summary>
        private async void ConfirmSelection()
        {
            var operation = Begin(Confirm);
            if (operation == null) return;
            bool succeeded;
            string destination = null;
            try
            {
                switch (_selection)
                {
                    case Operation.DeleteAll: succeeded = await _sessions.DeleteAllSessionsAsync(); break;
                    case Operation.DeleteOne: succeeded = await _sessions.DeleteSessionAsync(_slot); break;
                    default:
                        destination = await CampaignProgress.ResumeCampaignAsync(_slot);
                        succeeded = !string.IsNullOrEmpty(destination);
                        break;
                }
            }
            catch (Exception error) when (error is SaveStoreException or InvalidOperationException) { succeeded = false; }
            if (!Finish(operation)) return;
            if (!succeeded)
            {
                if (_message != null) _message.text = _confirmationCopy + "\n" + SaveError(Failed);
                _menu.Focus(_confirm);
                return;
            }
            if (destination != null) { _menu.Resume(destination); return; }
            if (_sessions.HasSessions()) OpenHistory();
            else _menu.Close();
        }

        /// <summary>Returns an existing player-safe storage error, falling back to the action's retry message.</summary>
        private string SaveError(string fallback) => Translate(string.IsNullOrEmpty(_sessions.LastStorageError) ? fallback : _sessions.LastStorageError);
    }
}
