using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static AxiomForce.FrontEndMenuWidgets;

namespace AxiomForce
{
    /// <summary>Owns the menu's browser status, account profile, save history and confirmation dialogs.</summary>
    public sealed class FrontEndMenuAccount : MonoBehaviour
    {
        private enum Operation { Continue, DeleteOne, DeleteAll, DeleteData, DeleteLocal }
        private sealed record Pending(long Generation, string Panel);
        private const string NewGame = "NewGamePopup";
        private const string History = "ContinuePopup";
        private const string Confirm = "ConfirmPopup";
        private const string Box = FrontEndMainMenu.Box;
        private const string Actions = FrontEndMainMenu.Actions;
        private const string Failed = "The campaign could not be saved. Retry.";
        private FrontEndMainMenu _menu;
        private AuthManager _auth;
        private SessionManager _sessions;
        private Pending _pending;
        private Transform _rows;
        private Button _play, _historyBack, _confirm, _decline, _newBack, _retry;
        private Button _login, _signup, _reopen, _cancel, _logout, _deleteAccount, _deleteLocal;
        private TMP_Text _message, _newMessage, _status, _username, _online, _header;
        private RectTransform _profileFrame, _securityBadge, _guest, _profile, _browserActions, _waitingActions;
        private RawImage _avatar;
        // The menu's converted QuitButton, cloned for every code-built the original CyberButton.
        private Button _cyberSource;
        private Texture2D _avatarTexture;
        private string _avatarData, _browserStatus = "", _confirmationCopy;
        private string _newCampaignCopy;
        private bool _deletionPage, _checking, _retrying;
        private bool _ownsBrowserAttempt;
        private int _browserAttempt;
        private Operation _selection;
        private int _slot;

        /// <summary>True while a confirmation or list read is running for the visible account.</summary>
        internal bool ActionBusy => _pending != null;

        /// <summary>The first sign-in action, shown as Epic Account when Epic services are active.</summary>
        internal Button SignInButton => _login;

        /// <summary>Wires authored panels and creates the account frame supplied by the original reference's script.</summary>
        internal void Initialize(FrontEndMainMenu menu)
        {
            _menu = menu;
            _auth = AuthManager.Instance;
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
            BuildProfile();
            if (_auth != null) _auth.OnBrowserStatus += SetBrowserStatus;
            RefreshProfile();
        }

        /// <summary>Creates the guest and authenticated profile panels and browser action rows.</summary>
        /// <remarks>
        /// The profile frame mirrors <c>MenuAuthUI.Initialize</c> node for node: a GoHUD panel (content margins 14 and
        /// 10) holding a 6-pixel VBox of the header row, the signed-in row and the guest rows. The frame sits at the
        /// ProfileContainer's top-right and takes its minimum size, growing left and down. The original's CyberButton
        /// sets its own 240 x 68 minimum in <c>_Ready</c>, so the signed-in row is wider than the container; unlike
        /// the reference, which let it run off a 1920-pixel screen, it extends leftward.
        /// </remarks>
        private void BuildProfile()
        {
            var parent = _menu.Node("ProfileContainer") ?? transform;
            var browserTheme = _menu.GetButton("QuitPopup" + Actions + "YesButton")?.GetComponent<AxControlStyle>();
            var cyberSource = _cyberSource = _menu.GetButton("ButtonContainer/QuitButton");

            var frameBox = Container(parent, "ProfileFrame", AxControlContainer.Kind.Margin, 0);
            frameBox.padding = new RectOffset(14, 14, 10, 10);
            var frame = _profileFrame = (RectTransform)frameBox.transform;
            // Pinned by its right edge: the signed-in row is wider than the container and would leave the screen.
            Place(frame, 320, 0, 0, 0);
            var frameLayout = Sized(frame, 320, 78, 3, 4);
            frameLayout.Anchored = true;
            frameLayout.Grow = new Vector2Int(0, 1);
            frameLayout.OriginalMinOffset = frame.offsetMin;
            frameLayout.OriginalMaxOffset = frame.offsetMax;
            var background = frame.gameObject.AddComponent<GoHudGraphic>();
            background.Widget = GoHudGraphic.Shape.Panel;
            background.raycastTarget = false;
            var root = Container(frame, "VBox", AxControlContainer.Kind.Vertical, 6).transform;
            Sized(root, 0, 0, 3, 3);

            var headerRow = Container(root, "HeaderRow", AxControlContainer.Kind.Horizontal, 4).transform;
            Sized(headerRow, 0, 0, 3, 1);
            _header = Text(headerRow, "Identification", "", 11, new Color(0f, .94f, 1f, .78f), "Orbitron-VariableFont.ttf", 3);
            var badge = Text(headerRow, "Security", "[SEC: OMEGA]", 10, new Color(1f, .16f, .58f, .85f), "Orbitron-VariableFont.ttf");
            badge.alignment = TextAlignmentOptions.TopRight;
            _securityBadge = badge.rectTransform;

            var profile = Container(root, "UserProfile", AxControlContainer.Kind.Horizontal, 10);
            _profile = (RectTransform)profile.transform;
            Sized(_profile, 0, 0, 3, 1);
            var avatarBorder = Container(_profile, "AvatarBorder", AxControlContainer.Kind.Margin, 0);
            avatarBorder.padding = new RectOffset(2, 2, 2, 2);   // StyleBoxFlat content margins default to its borders
            Sized(avatarBorder, 48, 48, 1, 4);
            var border = avatarBorder.gameObject.AddComponent<AxControlStyle>();
            border.Normal = new AxControlStyle.Skin
            {
                Background = new Color(0, 0, 0, .5f), Stroke = new Color(.96f, .08f, .56f, 1f), Border = Vector4.one * 2
            };
            border.Hover = border.Pressed = border.Disabled = border.Normal;
            border.raycastTarget = false;
            _avatar = Rect(avatarBorder.transform, "Avatar").gameObject.AddComponent<RawImage>();
            _avatar.raycastTarget = false;
            Sized(_avatar, 44, 44, 1, 4);

            var info = Container(_profile, "Info", AxControlContainer.Kind.Vertical, 4, 1).transform;
            Sized(info, 0, 0, 3, 1);
            var statusRow = Container(info, "StatusRow", AxControlContainer.Kind.Horizontal, 4).transform;
            Sized(statusRow, 0, 0, 1, 1);
            var light = Rect(statusRow, "OnlineLight").gameObject.AddComponent<Image>();
            light.color = new Color(0, 1, .5f, 1);
            light.raycastTarget = false;
            Sized(light, 8, 8, 0, 4);
            _online = Text(statusRow, "Status", "", 11, new Color(0, 1, .5f, .9f), "Rajdhani-Bold.ttf", 3);
            _username = Text(info, "Username", "", 18, new Color(0, .95f, 1f, 1f), "Rajdhani-Bold.ttf");
            _username.GetComponent<AxControlLayout>().MinimumSize = new Vector2(100, 20);
            _logout = CyberButton(cyberSource, _profile, "Logout", "LOGOUT", "00", "// TERMINATE SESSION",
                _auth == null ? () => { } : _auth.Logout);
            _deleteAccount = CyberButton(cyberSource, _profile, "DeleteAccountButton", "DELETE ACCOUNT", "01", "// OPENS WEBSITE",
                DeleteAccount);
            // Erases only this computer's copy, so it also works offline. Shown for Epic players (see RefreshProfile).
            _deleteLocal = CyberButton(cyberSource, _profile, "DeleteLocalButton", "DELETE LOCAL DATA", "02",
                "// ERASES SAVES ON THIS COMPUTER", () => OpenConfirmation(Operation.DeleteLocal, 0, null));

            var guest = Container(root, "Guest", AxControlContainer.Kind.Vertical, 2);
            _guest = (RectTransform)guest.transform;
            Sized(_guest, 0, 0, 3, 1);
            var guestRow = Container(_guest, "GuestRow", AxControlContainer.Kind.Horizontal, 8).transform;
            var pulse = Rect(guestRow, "PulseDot").gameObject.AddComponent<Image>();
            pulse.color = new Color(0f, .95f, 1f, .95f);
            pulse.raycastTarget = false;
            Sized(pulse, 8, 8, 1, 4);
            Text(guestRow, "Operative", "OPERATIVE: CITADEL-UNIT-07", 16, new Color(.92f, .98f, 1f, .95f), "Rajdhani-Bold.ttf", 3);
            Text(_guest, "LocalStatus", "STATUS: LOCAL COMMAND LINK // ACTIVE", 10, new Color(0f, .9f, .65f, .85f),
                "Orbitron-VariableFont.ttf");

            _browserActions = Rect(parent, "BrowserSignInUI");
            Place(_browserActions, 0, 90, 320, 42);
            _login = Button(_browserActions, "AUTH_LOGIN", "", () => StartSignIn("login"), 158, theme: browserTheme);
            _signup = Button(_browserActions, "AUTH_SIGNUP", "", () => StartSignIn("signup"), 158, theme: browserTheme);
            Place((RectTransform)_login.transform, 0, 0, 158, 42);
            Place((RectTransform)_signup.transform, 162, 0, 158, 42);

            _status = Label(parent, "BrowserStatus", "", 16, Color.white);
            Place(_status.rectTransform, 0, 136, 320, 44);
            _waitingActions = Rect(parent, "WaitingForBrowser");
            Place(_waitingActions, 0, 184, 320, 42);
            _reopen = Button(_waitingActions, "AUTH_REOPEN", "", () => _auth?.OpenBrowserAgain(), 158, theme: browserTheme);
            _cancel = Button(_waitingActions, "AUTH_CANCEL", "", CancelSignIn, 158, theme: browserTheme);
            Place((RectTransform)_reopen.transform, 0, 0, 158, 42);
            Place((RectTransform)_cancel.transform, 162, 0, 158, 42);

            _retry = Button(parent, "RetrySaveLoad", Translate("Retry"), RetryAccount, 148);
            Place((RectTransform)_retry.transform, 0, 188, 148, 42);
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

        /// <summary>An original Label inside a container: top-left text whose minimum size is its text size.</summary>
        private static TMP_Text Text(Transform parent, string name, string value, float size, Color tint, string font,
            int horizontal = 1)
        {
            var label = Label(parent, name, value, size, tint, TextAlignmentOptions.TopLeft, font);
            Sized(label, 0, 0, horizontal, 1).Caption = label;
            return label;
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

        /// <summary>Updates account text without acquiring account information or altering identifiers.</summary>
        internal void RefreshLocale()
        {
            _header.text = Translate("// USER IDENTIFIED");
            _online.text = OnlineText();
            Caption(_login, Translate(Epic ? "AUTH_EPIC" : "AUTH_LOGIN"));
            Caption(_signup, Translate(Epic ? "AUTH_GUEST" : "AUTH_SIGNUP"));
            Caption(_reopen, Translate("AUTH_REOPEN"));
            Caption(_cancel, Translate("AUTH_CANCEL"));
            Caption(_logout, CyberTitle("LOGOUT"));
            Caption(_deleteAccount, CyberTitle("DELETE ACCOUNT"));
            SetSubtitle(_logout, "// TERMINATE SESSION");
            SetSubtitle(_deleteAccount, DeleteSubtitle);
            Caption(_deleteLocal, CyberTitle("DELETE LOCAL DATA"));
            SetSubtitle(_deleteLocal, "// ERASES SAVES ON THIS COMPUTER");
            Caption(_retry, Translate("Retry"));
            RefreshRetry();
        }

        /// <summary>True when sign-in goes through Epic instead of the website's browser flow.</summary>
        private bool Epic => _auth?.UsesPlatform == true;

        private string DeleteSubtitle => Epic ? "// ERASES YOUR SAVES" : "// OPENS WEBSITE";

        private string OnlineText() => " " + Translate(_auth?.IsOffline == true ? "OFFLINE" : "ONLINE");

        /// <summary>Asks before erasing an Epic player's saves; website accounts are deleted on the website.</summary>
        private void DeleteAccount()
        {
            if (Epic) OpenConfirmation(Operation.DeleteData, 0, null);
            else OpenDeletionPage();
        }

        /// <summary>Updates identity display, browser control availability and existing avatar image.</summary>
        internal void RefreshProfile()
        {
            var user = _auth?.CurrentUser;
            bool waiting = _auth?.IsWaiting == true;
            // The frame resizes itself to its visible rows (AxControlLayout growth), as the original PanelContainer does.
            _profile.gameObject.SetActive(user != null);
            _guest.gameObject.SetActive(user == null);
            _waitingActions.gameObject.SetActive(waiting && user == null && _auth?.IsResuming != true);
            _browserActions.gameObject.SetActive(user == null);
            _login.interactable = _signup.interactable = _auth != null && !waiting;
            // There is no browser page to reopen for Epic's own sign-in window.
            _reopen.gameObject.SetActive(!Epic);
            _online.text = OnlineText();
            // Cloud data can only be erased while Epic is reachable.
            _deleteAccount.interactable = _auth?.IsOffline != true;
            // The local copy can be erased with or without Epic; website accounts keep saves only in the cloud.
            _deleteLocal.gameObject.SetActive(Epic);
            _username.text = user?.Username ?? "";
            SetAvatar(user?.ProfilePicture);
            RefreshRetry();
        }

        /// <summary>Shows a save account retry after a failed load and exposes its player-safe status.</summary>
        internal void RefreshRetry()
        {
            bool failure = _auth?.CurrentUser != null && !FrontEndMainMenu.AccountReady
                && !string.IsNullOrEmpty(_sessions?.LastStorageError);
            _retry.gameObject.SetActive(failure);
            _retry.interactable = !_retrying;
            _status.text = failure ? Translate(_sessions.LastStorageError) : Translate(_browserStatus);
            if (string.IsNullOrEmpty(_browserStatus) && !failure) _status.text = "";
        }

        /// <summary>Refreshes a base64 account picture once per change and releases its prior texture.</summary>
        private void SetAvatar(string data)
        {
            if (data != null && data == _avatarData) return;
            _avatarData = data;
            if (_avatarTexture != null) Destroy(_avatarTexture);
            _avatarTexture = null;
            if (!string.IsNullOrEmpty(data))
            {
                try
                {
                    // The API accepts an optional data-URL prefix or bare base64.
                    int split = data.IndexOf(',');
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    try
                    {
                        if (texture.LoadImage(Convert.FromBase64String(data[(split + 1)..]), markNonReadable: true)) _avatarTexture = texture;
                    }
                    finally { if (_avatarTexture != texture) Destroy(texture); }
                }
                catch (FormatException) { /* The authenticated profile remains usable with an empty avatar slot. */ }
            }
            _avatar.texture = _avatarTexture;
            _avatar.enabled = _avatarTexture != null;
        }

        /// <summary>Starts an existing browser flow once and ignores completion after the screen closes.</summary>
        private async void StartSignIn(string intent)
        {
            if (_auth == null || _auth.IsWaiting || _auth.CurrentUser != null) return;
            int version = ++_browserAttempt;
            _ownsBrowserAttempt = true;
            var attempt = Epic
                ? _auth.SignInAsync(intent == "login" ? PlatformSignIn.Epic : PlatformSignIn.Guest)
                : _auth.StartBrowserLoginAsync(intent, LocaleService.Instance?.Language.Iso ?? "en");
            RefreshProfile();
            if (_auth.IsWaiting) _menu.Focus(_cancel);
            bool completed = await attempt;
            if (this == null || !isActiveAndEnabled || version != _browserAttempt) return;
            _ownsBrowserAttempt = false;
            if (completed && _auth.CurrentUser != null) _browserStatus = "";
            RefreshProfile();
            if (completed && _menu.CurrentPanel == null) _menu.FocusRoot();
        }

        /// <summary>Clears the current browser attempt safely while leaving the signed-out menu available.</summary>
        internal void CancelSignIn()
        {
            _browserAttempt++;
            _ownsBrowserAttempt = false;
            _auth?.CancelBrowserLogin();
            _browserStatus = "";
            RefreshProfile();
            _menu.Focus(_login);
        }

        /// <summary>Stores only player-facing browser status keys for locale refresh.</summary>
        private void SetBrowserStatus(string status)
        {
            _browserStatus = status;
            RefreshProfile();
        }

        /// <summary>Retries the current account load once without starting another browser attempt.</summary>
        private async void RetryAccount()
        {
            if (_retrying || _auth?.CurrentUser == null || _sessions == null) return;
            long identity = _auth.AccountGeneration;
            _retrying = true;
            RefreshRetry();
            await _sessions.LoadAccountAsync();
            if (this == null || identity != _auth.AccountGeneration) return;
            _retrying = false;
            RefreshRetry();
            if (_menu.CurrentPanel == null && FrontEndMainMenu.AccountReady) _menu.FocusRoot();
        }

        /// <summary>Opens the existing localized deletion page, leaving deletion on the website.</summary>
        private void OpenDeletionPage()
        {
            if (_auth?.CurrentUser == null) return;
            string url = AccountLinks.DeleteAccountUrl(ServiceEndpoints.Website, LocaleService.Instance?.Language.Iso ?? "en");
            if (!BrowserAuthPolicy.IsSafeUrl(url)) { SetBrowserStatus("Could not open the website."); return; }
            Application.OpenURL(url);
            _deletionPage = true;
            SetBrowserStatus("Finish on the website. You will be signed out here.");
        }

        /// <summary>Rechecks the profile after returning from the website's deletion flow.</summary>
        private async void OnApplicationFocus(bool focused)
        {
            if (!focused || !_deletionPage || _checking || _auth?.CurrentUser == null) return;
            long identity = _auth.AccountGeneration;
            _checking = true;
            await _auth.GetProfileAsync();
            if (this == null || identity != _auth.AccountGeneration) return;
            _checking = false;
            RefreshProfile();
        }

        /// <summary>Drops pending account work and visible rows when the identity is replaced.</summary>
        internal void InvalidateAccount()
        {
            _pending = null;
            _slot = 0;
            _confirmationCopy = "";
            if (_message != null) _message.text = "";
            if (_newMessage != null) _newMessage.text = Translate(_newCampaignCopy);
            _deletionPage = _checking = _retrying = false;
            if (_auth?.IsWaiting != true) _browserStatus = "";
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
            if (_newMessage != null) _newMessage.text = SaveError("Your campaign could not be created. Check your connection and sign-in, then try again.");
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
            _confirmationCopy = copy ?? (selection == Operation.DeleteLocal
                ? Translate("Delete the saves on this computer?") + "\n" + Translate("Your cloud saves stay and may download again.")
                : Translate(selection == Operation.DeleteData ? "Delete your saves and cloud data?"
                    : selection == Operation.DeleteAll ? "Delete ALL saved games?" : "Delete this saved game?")
                + "\n" + Translate("This cannot be undone."));
            if (_message != null) _message.text = _confirmationCopy;
            _menu.Open(Confirm, Actions + (selection == Operation.Continue ? "YesButton" : "NoButton"), animate: true);
        }

        /// <summary>Returns to the existing history list and restores the reference's first action.</summary>
        internal void CancelConfirmation()
        {
            if (ActionBusy) return;
            if (_selection is Operation.DeleteData or Operation.DeleteLocal) { _menu.Close(); return; }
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
                    // Success signs out, which closes this panel and drops the operation.
                    case Operation.DeleteData: succeeded = await _auth.DeleteDataAsync(); break;
                    case Operation.DeleteLocal: succeeded = await _auth.DeleteLocalDataAsync(); break;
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

        /// <summary>Cancels this screen's browser attempt before the host can mount a replacement menu.</summary>
        private void OnDisable()
        {
            if (!_ownsBrowserAttempt) return;
            _browserAttempt++;
            _ownsBrowserAttempt = false;
            _auth?.CancelBrowserLogin();
        }

        /// <summary>Detaches browser observers and releases the avatar.</summary>
        private void OnDestroy()
        {
            if (_auth != null) _auth.OnBrowserStatus -= SetBrowserStatus;
            if (_avatarTexture != null) Destroy(_avatarTexture);
        }
    }
}
