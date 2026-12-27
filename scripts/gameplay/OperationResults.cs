using System;
using Godot;

namespace Wardline;

/// <summary>
/// The panel that ends a city operation, 2D or 3D. It stores the reward on the account's save slot and returns
/// the player to the world scene, which reopens the city they left. Campaign progress is never touched.
/// </summary>
public partial class OperationResults : CanvasLayer
{
    /// <summary>ID of the finished operation; set before the panel enters the tree.</summary>
    public string OperationId;

    private Label _text = null!;
    private Button _continue = null!;
    // One token for the whole finish, so pressing Retry can never pay the reward twice.
    private readonly string _token = Guid.NewGuid().ToString();
    private bool _saved;

    /// <summary>
    /// Builds a centred panel and stores the reward. Its one button is Retry after a failed save and Return
    /// after success. It keeps running while the mission behind it is frozen or paused.
    /// </summary>
    public override void _Ready()
    {
        Name = "OperationResults";
        Layer = 40;
        ProcessMode = ProcessModeEnum.Always;
        var panel = new PanelContainer { Name = "ResultsPanel" };
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
        panel.OffsetLeft = -320; panel.OffsetRight = 320; panel.OffsetTop = -110; panel.OffsetBottom = 110;
        AddChild(panel);
        var box = new VBoxContainer();
        panel.AddChild(box);
        _text = new Label { HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        box.AddChild(_text);
        _continue = new Button { Name = "OperationContinue", Disabled = true };
        _continue.Pressed += OnContinue;
        box.AddChild(_continue);
        SaveReward();
    }

    /// <summary>Stores the clear. With no active campaign (a direct scene preview) nothing is written.</summary>
    private void SaveReward()
    {
        _continue.Disabled = true;
        _continue.Text = WorldText.GetText("Saving campaign…");
        _text.Text = WorldText.GetText("Operation complete");
        int session = SessionManager.Instance?.CurrentSessionId ?? -1;
        bool ok = session <= 0;
        if (!ok)
        {
            // A database outage throws before the service can return a receipt; it must still end on Retry.
            try
            {
                var receipt = WorldTransactionService.CompleteOperation(session, OperationId, _token, OperativeRoster.Current.Active);
                ok = receipt.Status is TransactionStatus.Success or TransactionStatus.AlreadyCommitted;
            }
            catch (Exception) { ok = false; }
            if (!GodotObject.IsInstanceValid(this) || !IsInsideTree()) return;
        }
        _saved = ok;
        _continue.Disabled = false;
        _continue.Text = WorldText.GetText(ok ? "Continue" : "Retry Save");
        if (!ok) _text.Text = WorldText.GetText("Save failed. Retry to continue.");
        _continue.GrabFocus();
    }

    /// <summary>Returns to the city once saved, otherwise repeats the save with the same token.</summary>
    private void OnContinue()
    {
        if (!_saved) { SaveReward(); return; }
        LoadingScreen.LoadScene(GetTree(), WorldCatalog.Scene);
    }
}
