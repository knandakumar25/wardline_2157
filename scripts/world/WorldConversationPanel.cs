using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// The conversation box: lines one at a time, then optional choices, all focusable buttons. Nothing is
/// saved here; the owner applies the result, and cancelling changes nothing.
/// </summary>
public partial class WorldConversationPanel : PanelContainer
{
    private Label _speaker, _text;
    private HBoxContainer _actions;
    private IReadOnlyList<string> _lines = Array.Empty<string>();
    private IReadOnlyList<QuestBranchChoice> _choices = Array.Empty<QuestBranchChoice>();
    private Action<string> _finished;
    private Action _cancelled, _extraAction;
    private string _extraLabel = "";
    private int _line;

    /// <summary>True while on screen; the world pauses then.</summary>
    public bool IsOpen => Visible;

    /// <summary>Builds the controls, hidden.</summary>
    public override void _Ready()
    {
        Name = "WorldConversationPanel";
        Visible = false;
        SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        OffsetLeft = 120;
        OffsetRight = -120;
        OffsetTop = -250;
        OffsetBottom = -24;
        AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.09f, 0.15f, 0.95f),
            ContentMarginLeft = 20, ContentMarginRight = 20, ContentMarginTop = 16, ContentMarginBottom = 16,
        });
        var box = new VBoxContainer();
        AddChild(box);
        _speaker = new Label { Modulate = new Color("ffea75") };
        _speaker.AddThemeFontSizeOverride("font_size", 20);
        box.AddChild(_speaker);
        _text = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsVertical = SizeFlags.ExpandFill };
        box.AddChild(_text);
        _actions = new HBoxContainer { Name = "Actions" };
        box.AddChild(_actions);
    }

    /// <summary>
    /// Opens a conversation. finished gets the chosen branch id, or null. extraLabel adds a second action,
    /// so a resident at a door does not hide the building.
    /// </summary>
    public void Open(string speaker, IReadOnlyList<string> lines, IReadOnlyList<QuestBranchChoice> choices,
        Action<string> finished, Action cancelled = null, string extraLabel = "", Action extraAction = null)
    {
        _lines = lines;
        _choices = choices ?? Array.Empty<QuestBranchChoice>();
        _finished = finished;
        _cancelled = cancelled;
        _extraLabel = extraLabel;
        _extraAction = extraAction;
        _line = 0;
        _speaker.Text = WorldText.GetText(speaker);
        Visible = true;
        ShowLine();
    }

    /// <summary>Closes without applying anything.</summary>
    public void Cancel()
    {
        if (!Visible)
            return;
        Action callback = _cancelled;
        Close();
        callback?.Invoke();
    }

    /// <summary>The current line and its buttons.</summary>
    private void ShowLine()
    {
        ClearActions();
        _text.Text = _lines.Count > 0 ? WorldText.GetText(_lines[Math.Min(_line, _lines.Count - 1)]) : "";
        bool last = _line >= _lines.Count - 1;
        if (!last)
            AddAction("ConversationContinue", "Continue", () => { _line++; ShowLine(); });
        else if (_choices.Count > 0)
            AddAction("ConversationContinue", "Decide", ShowChoices);
        else
            AddAction("ConversationContinue", "Continue", () => Finish(null));
        if (last && _extraLabel.Length > 0 && _extraAction != null)
        {
            Action extra = _extraAction;
            AddAction("ConversationExtra", _extraLabel, () => { Close(); extra(); });
        }
        AddAction("ConversationCancel", "Leave", Cancel);
        FocusFirst();
    }

    /// <summary>Each option with its consequence.</summary>
    private void ShowChoices()
    {
        ClearActions();
        var parts = new List<string>();
        foreach (QuestBranchChoice choice in _choices)
        {
            parts.Add($"{WorldText.GetText(choice.Title)}: {WorldText.GetText(choice.Description)} {WorldText.GetText(choice.ConsequenceSummary)}");
            string id = choice.ChoiceId;
            AddAction("Choice_" + id, choice.Title, () => Finish(id));
        }
        _text.Text = string.Join("\n", parts);
        AddAction("ConversationCancel", "Leave", Cancel);
        FocusFirst();
    }

    /// <summary>Closes, then reports, so the callback may open another panel.</summary>
    private void Finish(string choice)
    {
        Action<string> callback = _finished;
        Close();
        callback?.Invoke(choice);
    }

    /// <summary>Hides and drops callbacks so they cannot fire twice.</summary>
    private void Close()
    {
        Visible = false;
        _finished = null;
        _cancelled = null;
        _extraAction = null;
        ClearActions();
    }

    /// <summary>Queued, because the pressed button may be one of them.</summary>
    private void ClearActions()
    {
        foreach (Node child in _actions.GetChildren())
        {
            child.Name = $"Old{child.GetInstanceId()}";
            child.QueueFree();
        }
    }

    /// <summary>A localized button with a stable name for tests.</summary>
    private void AddAction(string name, string label, Action action)
    {
        var button = new Button { Name = name, Text = WorldText.GetText(label) };
        button.Pressed += action;
        _actions.AddChild(button);
    }

    /// <summary>Focuses the newest primary action.</summary>
    private void FocusFirst()
    {
        if (IsInsideTree())
            _actions.GetChildren().OfType<Button>().FirstOrDefault(b => !b.IsQueuedForDeletion())?.GrabFocus();
    }
}
