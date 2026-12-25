using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// The account window over the settings popup: who is signed in, Google, Amazon and email sign-in,
/// sign-out. Signing in is optional. It also shows the state of cloud saves and asks which to keep when
/// the cloud and this computer differ, asks for the account to be deleted and links the privacy policy.
/// Built in code; it frees itself on Close and raises <see cref="Closed"/>.
/// </summary>
public partial class AccountPanel : ColorRect
{
    /// <summary>The window is closing.</summary>
    [Signal] public delegate void ClosedEventHandler();

    private const string PrivacyUrl = "https://wardline-2157-web.vercel.app/privacy";
    /// <summary>Where an email account asks to be deleted, and where any request is cancelled.</summary>
    private const string AccountUrl = "https://wardline-2157-web.vercel.app/account";

    private static readonly (string Id, string Name)[] Providers = { ("google", "Google"), ("amazon", "Amazon"), ("email", "Email") };

    private readonly Dictionary<string, Button> _buttons = new();
    private readonly OAuthSignIn _oauth = new();
    private Label _status;
    private Button _signOut, _keepLocal, _keepCloud, _close, _delete, _send, _cancelDelete, _privacy;
    /// <summary>True while the panel asks to confirm a deletion request.</summary>
    private bool _confirming;
    /// <summary>True while a sign-in or sign-out runs; Close then cancels the browser wait.</summary>
    private bool _busy;

    /// <summary>Builds the window and reads the current account.</summary>
    public override void _Ready()
    {
        Color = new Color(0, 0, 0, 0.75f);
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ZIndex = 102;
        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(center);
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(620, 0) };
        panel.AddThemeStyleboxOverride("panel", MenuSettingsManager.PanelStyle());
        center.AddChild(panel);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 16);
        panel.AddChild(column);
        _status = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center,
            CustomMinimumSize = new Vector2(560, 90),
        };
        _status.AddThemeFontSizeOverride("font_size", 22);
        column.AddChild(_status);
        foreach (var (id, name) in Providers)
            _buttons[id] = AddButton(column, Tr($"Sign in with {name}"), () => SignIn(id));
        _keepLocal = AddButton(column, Tr("Keep this computer's saves"), () => Choose(false));
        _keepCloud = AddButton(column, Tr("Use the cloud saves"), () => Choose(true));
        _keepLocal.Visible = false;
        _keepCloud.Visible = false;
        _signOut = AddButton(column, Tr("Sign out"), OnSignOut);
        _delete = AddButton(column, Tr("Delete account"), ShowConfirmation);
        _send = AddButton(column, Tr("Send deletion request"), RequestDeletion);
        _cancelDelete = AddButton(column, Tr("Cancel"), () => LeaveConfirmation());
        _privacy = AddButton(column, Tr("Privacy policy"), () => OS.ShellOpen(PrivacyUrl));
        foreach (Button button in new[] { _delete, _send, _cancelDelete })
            button.Visible = false;
        _close = AddButton(column, Tr("Close"), OnClose);
        _close.GrabFocus();
        Refresh();
    }

    /// <summary>Escape or the controller's cancel closes the window and goes no further.</summary>
    public override void _Input(InputEvent input)
    {
        if (!input.IsActionPressed("ui_cancel"))
            return;
        GetViewport().SetInputAsHandled();
        OnClose();
    }

    /// <summary>One styled button.</summary>
    private static Button AddButton(Node parent, string text, Action pressed)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(0, 56) };
        MenuSettingsManager.StyleCyberButton(button, GD.Load<Font>("res://assets/fonts/Orbitron-VariableFont.ttf"), new Color(0f, 0.94f, 1f, 0.85f));
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;
    }

    /// <summary>Shows the signed-in accounts and which actions apply; a message replaces the status line.</summary>
    private async void Refresh(string message = "")
    {
        GameAchievements services = GameAchievements.Instance;
        bool online = services?.Online ?? false;
        List<string> linked = services != null ? await services.LinkedProvidersAsync() : new List<string>();
        if (!IsInstanceValid(this) || !IsInsideTree())
            return;
        foreach (var (id, button) in _buttons)
        {
            button.Visible = !linked.Contains(id);
            button.Disabled = !online || OAuthSignIn.ReadClient(id).Count == 0;
        }
        _signOut.Visible = linked.Count > 0;
        _delete.Visible = linked.Count > 0;
        if (message.Length > 0)
            _status.Text = message;
        else if (!online)
            _status.Text = Tr("Online services are not available.");
        else if (linked.Count == 0)
            _status.Text = Tr("Playing as a guest.");
        else
            _status.Text = Tr("Signed in with: %s").Replace("%s", string.Join(", ", linked.Select(NameOf)));
        if (message.Length == 0 && linked.Count > 0)
        {
            ShowCloud();
        }
        else
        {
            _keepLocal.Visible = false;
            _keepCloud.Visible = false;
        }
    }

    /// <summary>A provider's display name.</summary>
    private static string NameOf(string provider) => Providers.FirstOrDefault(p => p.Id == provider).Name ?? provider;

    /// <summary>Syncs, then adds the cloud line under the account line, with the choice when there is one.</summary>
    private async void ShowCloud()
    {
        CloudSync.Result? result = await GameAchievements.Instance.SyncCloudAsync();
        if (!IsInstanceValid(this) || !IsInsideTree())
            return;
        CloudSync.Choice asked = GameAchievements.Instance.Conflict;
        _keepLocal.Visible = asked != null;
        _keepCloud.Visible = asked != null;
        if (asked != null)
        {
            _status.Text += "\n\n" + Tr("The cloud and this computer have different saves. Which do you want to keep?")
                + "\n" + Describe(Tr("This computer: %d campaigns, last played %s"), asked.Local)
                + "\n" + Describe(Tr("Cloud: %d campaigns, last played %s"), asked.Cloud);
        }
        else if (result == CloudSync.Result.Failed)
        {
            _status.Text += "\n" + Tr("Cloud saves could not be reached.");
        }
        else if (result != null && result != CloudSync.Result.Waiting)
        {
            _status.Text += "\n" + Tr("Cloud saves are up to date.");
        }
    }

    /// <summary>Asks before sending a request. Only Cancel has the focus, so one press cannot delete.</summary>
    private void ShowConfirmation()
    {
        _confirming = true;
        foreach (Button button in _buttons.Values.Concat(new[] { _signOut, _delete, _keepLocal, _keepCloud, _privacy, _close }))
            button.Visible = false;
        _send.Visible = true;
        _cancelDelete.Visible = true;
        _status.Text = Tr("Ask for your account to be deleted? Nothing is deleted now. We delete your account and game data within 30 days, and you can cancel until then on the website.");
        _cancelDelete.GrabFocus();
    }

    /// <summary>Back to the account view; a message replaces the status line.</summary>
    private void LeaveConfirmation(string message = "")
    {
        _confirming = false;
        _send.Visible = false;
        _cancelDelete.Visible = false;
        _privacy.Visible = true;
        _close.Visible = true;
        _close.GrabFocus();
        Refresh(message);
    }

    /// <summary>
    /// Has each Google or Amazon account sign in again and sends its request. Every sign-in comes first,
    /// so that cancelling one sends nothing. Email accounts are left to the website. False when a request
    /// was not sent.
    /// </summary>
    private async System.Threading.Tasks.Task<bool> AskDeletion(List<string> linked, string player)
    {
        var tokens = new Dictionary<string, string>();
        foreach (string provider in linked.Where(p => p != "email"))
        {
            _status.Text = Tr("Sign in to %s again, with the account you use here, so that we know it is you.").Replace("%s", NameOf(provider));
            string token = await _oauth.RequestTokenAsync(provider, this);
            if (string.IsNullOrEmpty(token) || !IsInsideTree())
                return false;
            tokens[provider] = token;
        }
        foreach (var (provider, token) in tokens)
        {
            if (!await _oauth.AskDeletionAsync(provider, token, player, this) || !IsInsideTree())
                return false;
        }
        return true;
    }

    /// <summary>Sends the deletion request. Nothing is deleted and the player stays signed in.</summary>
    private async void RequestDeletion()
    {
        SetBusy(true);
        // While the browser is waited for, Close is the way to cancel.
        _send.Visible = false;
        _cancelDelete.Visible = false;
        _close.Visible = true;
        _close.GrabFocus();
        List<string> linked = await GameAchievements.Instance.LinkedProvidersAsync();
        bool sent = IsInstanceValid(this) && IsInsideTree() && await AskDeletion(linked, GameAchievements.Instance.PlayerId);
        if (!IsInstanceValid(this) || !IsInsideTree())
            return;
        SetBusy(false);
        if (!sent)
        {
            LeaveConfirmation(Tr("The request was not sent. Try again."));
            return;
        }
        string message = "";
        if (linked.Any(p => p != "email"))
            message = Tr("Your deletion request is sent. We will delete your account within 30 days. To cancel it, sign in on the website's Account page.");
        if (linked.Contains("email"))
        {
            message += (message.Length > 0 ? "\n\n" : "") + Tr("To finish, sign in on the Account page that opens and use \"Delete account\".");
            OS.ShellOpen(AccountUrl);
        }
        LeaveConfirmation(message);
    }

    /// <summary>One side of the choice, with the time to the minute.</summary>
    private static string Describe(string template, CloudSync.Summary side)
    {
        string played = side.LastPlayed[..Math.Min(16, side.LastPlayed.Length)].Replace("T", " ");
        int at = template.IndexOf("%d", StringComparison.Ordinal);
        if (at >= 0)
            template = template[..at] + side.Campaigns + template[(at + 2)..];
        return template.Replace("%s", played.Length > 0 ? played : "-");
    }

    /// <summary>Applies the player's choice.</summary>
    private async void Choose(bool keepCloud)
    {
        SetBusy(true);
        _close.GrabFocus();
        CloudSync.Result result = await GameAchievements.Instance.ResolveConflictAsync(keepCloud);
        if (!IsInstanceValid(this) || !IsInsideTree())
            return;
        SetBusy(false);
        Refresh(result == CloudSync.Result.Failed ? Tr("Cloud saves could not be reached.") : "");
    }

    /// <summary>Locks or unlocks the actions while one is running.</summary>
    private void SetBusy(bool busy)
    {
        _busy = busy;
        foreach (Button button in _buttons.Values.Concat(new[] { _signOut, _keepLocal, _keepCloud, _delete, _send, _cancelDelete }))
            button.Disabled = busy;
    }

    /// <summary>Browser sign-in, then EOS.</summary>
    private async void SignIn(string provider)
    {
        SetBusy(true);
        _status.Text = Tr("Finish signing in in your browser.");
        _close.GrabFocus();
        string token = await _oauth.RequestTokenAsync(provider, this);
        string message = Tr("Sign-in did not finish. Try again.");
        if (!string.IsNullOrEmpty(token) && await _oauth.ReportAsync(provider, token, this))
        {
            EosBackend.SignIn outcome = await GameAchievements.Instance.SignInAsync(provider, token);
            if (outcome == EosBackend.SignIn.OtherPlayer)
                message = Tr("That account belongs to another player. Sign out first.");
            else if (outcome != EosBackend.SignIn.Failed)
                message = "";
        }
        if (!IsInstanceValid(this) || !IsInsideTree())
            return;
        SetBusy(false);
        Refresh(message);
    }

    /// <summary>Signs out to a new guest.</summary>
    private async void OnSignOut()
    {
        SetBusy(true);
        _close.GrabFocus();
        bool worked = await GameAchievements.Instance.SignOutAsync();
        if (!IsInstanceValid(this) || !IsInsideTree())
            return;
        SetBusy(false);
        Refresh(worked ? "" : Tr("Online services are not available."));
    }

    /// <summary>Cancels a browser wait, or closes the window when nothing is running.</summary>
    private void OnClose()
    {
        if (_busy)
        {
            _oauth.Cancel();
            return;
        }
        if (_confirming)
        {
            LeaveConfirmation();
            return;
        }
        EmitSignal(SignalName.Closed);
        QueueFree();
    }
}
