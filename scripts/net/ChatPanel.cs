using System.Collections.Generic;
using Godot;

namespace Wardline;

/// <summary>
/// The online chat box: the last few messages, and a menu of quick messages, typing and safety controls. T or the
/// right stick button opens the menu, Enter opens typing, Escape or pad B closes, and a button serves touch.
/// </summary>
public partial class ChatPanel : CanvasLayer
{
    /// <summary>The page the report button opens.</summary>
    private const string ReportPage = "https://wardline-2157-web.vercel.app/support";

    private const int Lines = 5;
    private const double ShownSeconds = 12;

    private readonly NetPlay _net;
    private readonly Queue<string> _log = new();
    private Label _messages;
    private VBoxContainer _menu;
    private double _quiet;

    private Button _talk;

    /// <summary>The box for typing, or null while the menu is closed or this player may not chat.</summary>
    public LineEdit Entry { get; private set; }

    /// <summary>True when the partner's messages are not shown here.</summary>
    public bool Muted;

    /// <summary>True while the menu is up, when it has the controls.</summary>
    public bool Open => _menu?.Visible == true;

    /// <summary>The messages on screen.</summary>
    public string Text => _messages.Text;

    /// <summary>A chat box for this game's connection.</summary>
    public ChatPanel(NetPlay net)
    {
        _net = net;
        Layer = 97;
    }

    /// <summary>Builds the message list, the touch button and the hidden menu.</summary>
    public override void _Ready()
    {
        var column = new VBoxContainer { Position = new Vector2(24, 180), CustomMinimumSize = new Vector2(420, 0) };
        AddChild(column);
        var open = new Button { Text = "Chat (T)", FocusMode = Control.FocusModeEnum.None, SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin };
        open.Pressed += () => Show(!Open);
        column.AddChild(open);
        _messages = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _messages.AddThemeColorOverride("font_outline_color", Colors.Black);
        _messages.AddThemeConstantOverride("outline_size", 6);
        column.AddChild(_messages);
        _talk = new Button { Text = "Hold to talk (V)", Visible = false, SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin };
        _talk.ButtonDown += () => _net.Voice.StartTalking();
        _talk.ButtonUp += () => _net.Voice.StopTalking();
        column.AddChild(_talk);
        _menu = new VBoxContainer { Visible = false };
        column.AddChild(_menu);
    }

    /// <summary>Opens or closes the menu, built afresh each time so it matches the current choices.</summary>
    public void Show(bool open)
    {
        foreach (Node child in _menu.GetChildren())
        {
            _menu.RemoveChild(child);
            child.QueueFree();
        }
        Entry = null;
        _menu.Visible = open;
        if (!open)
            return;
        ChatSettings chat = _net.Chat;
        if (!chat.On)
        {
            Choice("Turn chat on", () => SetOn(true)).GrabFocus();
            Choice("Close", () => Show(false));
            return;
        }
        if (!chat.MayChat)
        {
            if (chat.BirthYear == 0)
                AskBirthYear();
            else
                _menu.AddChild(new Label { Text = "Chat is not available." });
            Choice("Close", () => Show(false)).GrabFocus();
            return;
        }
        var quick = new GridContainer { Columns = 2 };
        _menu.AddChild(quick);
        for (int i = 0; i < ChatRules.Presets.Length; i++)
        {
            int preset = i;
            var button = new Button { Text = ChatRules.Presets[i] };
            button.Pressed += () =>
            {
                _net.SendPreset(preset);
                Show(false);
            };
            quick.AddChild(button);
        }
        quick.GetChild<Button>(0).GrabFocus();
        Entry = new LineEdit { PlaceholderText = "Type a message, then press Enter", MaxLength = ChatRules.MaxLength };
        Entry.TextSubmitted += text =>
        {
            if (!string.IsNullOrWhiteSpace(text))
                _net.SendTyped(text);
            Show(false);
        };
        _menu.AddChild(Entry);
        Choice(Muted ? "Unmute partner" : "Mute partner", () =>
        {
            Muted = !Muted;
            _net.Voice.Room.SetPartnerMuted(Muted);
            Show(true);
        });
        Choice(chat.Voice ? "Turn voice off" : "Turn voice on (checked here, carried by Epic)", () =>
        {
            chat.Voice = !chat.Voice;
            if (chat.Voice && _net.VoiceRoom == null && !VoiceCheck.Available())
            {
                chat.Voice = false;
                Add("", "Voice is not available: speech cannot be checked on this computer.");
            }
            _net.Chat.Save();
            _net.DeclareChat();
            if (!chat.Voice)
                _net.Voice.Leave();
            Show(false);
        });
        Choice("Block partner", () =>
        {
            _net.BlockPartner();
            Show(false);
        });
        Choice("Report a problem (opens the website)", () =>
        {
            OS.ShellOpen(ReportPage);
            Add("", "Tell us what happened. The game keeps no record of chat.");
            Show(false);
        });
        Choice("Turn all chat off", () => SetOn(false));
        Choice("Close", () => Show(false));
    }

    /// <summary>Asks for the birth year without saying what answer unlocks anything. It is asked once.</summary>
    private void AskBirthYear()
    {
        _menu.AddChild(new Label { Text = "What year were you born?" });
        var years = new OptionButton();
        years.AddItem("Choose a year", 0);
        for (int year = System.DateTime.Now.Year; year >= 1900; year--)
            years.AddItem(year.ToString(), year);
        years.ItemSelected += index =>
        {
            int year = years.GetItemId((int)index);
            if (year == 0)
                return;
            _net.Chat.BirthYear = year;
            _net.Chat.Save();
            _net.DeclareChat();
            // Deferred: the list that sent this signal is about to be rebuilt.
            Callable.From(() => Show(true)).CallDeferred();
        };
        _menu.AddChild(years);
    }

    /// <summary>Saves whether chat is on, tells the server and closes the menu.</summary>
    private void SetOn(bool on)
    {
        _net.Chat.On = on;
        _net.Chat.Save();
        _net.DeclareChat();
        if (!on)
        {
            _log.Clear();
            _messages.Text = "";
        }
        Callable.From(() => Show(false)).CallDeferred();
    }

    /// <summary>Adds a button to the menu.</summary>
    private Button Choice(string text, System.Action pressed)
    {
        var button = new Button { Text = text };
        button.Pressed += pressed;
        _menu.AddChild(button);
        return button;
    }

    /// <summary>Shows a line: the partner's, this player's ("You") or a notice with no name.</summary>
    public void Add(string from, string text)
    {
        if (Muted && from == "Partner")
            return;
        _log.Enqueue(from == "" ? text : $"{from}: {text}");
        while (_log.Count > Lines)
            _log.Dequeue();
        _messages.Text = string.Join("\n", _log);
        _quiet = 0;
    }

    /// <summary>Clears old messages off the screen.</summary>
    public override void _Process(double delta)
    {
        _talk.Visible = _net.Voice.Active;
        if (_log.Count == 0 || (_quiet += delta) < ShownSeconds)
            return;
        _log.Clear();
        _messages.Text = "";
    }

    /// <summary>Opens and closes the menu ahead of the pause menu, which shares Escape.</summary>
    public override void _Input(InputEvent input)
    {
        bool typing = Entry?.HasFocus() == true;
        if (!typing && input is InputEventKey { Keycode: Key.V, Echo: false } talk && _net.Voice.Active)
        {
            if (talk.Pressed)
                _net.Voice.StartTalking();
            else
                _net.Voice.StopTalking();
            GetViewport().SetInputAsHandled();
            return;
        }
        Key key = input is InputEventKey { Pressed: true, Echo: false } pressed ? pressed.Keycode : Key.None;
        JoyButton pad = input is InputEventJoypadButton { Pressed: true } button ? button.ButtonIndex : JoyButton.Invalid;
        if (Open && (input.IsActionPressed("escape") || input.IsActionPressed("ui_cancel")))
            Show(false);
        else if (!typing && (key == Key.T || pad == JoyButton.RightStick))
            Show(!Open);
        else if (!Open && key == Key.Enter && !GetTree().Paused)
        {
            Show(true);
            Entry?.GrabFocus();
        }
        else
            return;
        GetViewport().SetInputAsHandled();
    }
}
