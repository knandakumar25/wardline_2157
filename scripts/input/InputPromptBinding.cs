using System;
using Godot;

namespace Wardline;

/// <summary>
/// Owns a prompt subscription for exactly as long as its control lives. Add one as a child of the
/// control with <see cref="Track"/>; freeing the control disconnects its callback.
/// </summary>
public partial class InputPromptBinding : Node
{
    private Action _refresh;
    private string _cinematicAction = "";
    private string _previousContext;
    private Godot.Collections.Array<string> _previousActions;

    /// <summary>Creates an owner-scoped listener.</summary>
    public static void Track(Node owner, Action refresh) => owner.AddChild(new InputPromptBinding { _refresh = refresh });

    /// <summary>Captures cinematic context when needed, subscribes, and fills the initial label.</summary>
    public override void _Ready()
    {
        InputPromptService service = InputPromptService.Instance;
        if (service == null)
        {
            Refresh();
            return;
        }
        if (_cinematicAction.Length > 0)
        {
            _previousContext = service.Context;
            _previousActions = service.ContextActions;
            service.SetContext("cinematic", new Godot.Collections.Array<string> { _cinematicAction });
        }
        service.PromptsChanged += Refresh;
        Refresh();
    }

    /// <summary>Refreshes retained text when translations change in place.</summary>
    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged && IsInsideTree())
            Refresh();
    }

    /// <summary>Invokes the display callback owned by this listener.</summary>
    private void Refresh() => _refresh?.Invoke();

    /// <summary>Disconnects, then restores a cinematic's previous prompt context.</summary>
    public override void _ExitTree()
    {
        InputPromptService service = InputPromptService.Instance;
        if (service != null)
        {
            service.PromptsChanged -= Refresh;
            if (_previousContext != null && service.Context == "cinematic" && service.ContextActions.Contains(_cinematicAction))
                service.SetContext(_previousContext, _previousActions);
        }
        _refresh = null;
    }

    /// <summary>The active presentation's bindings, or the localized "Unbound".</summary>
    public static string BindingText(string action) => InputPromptService.Instance?.Binding(action) is { Length: > 0 } text
        ? text : TranslationServer.Translate("Unbound").ToString();

    /// <summary>Pairs a translated action title with the current bindings.</summary>
    public static string Text(string action, string label) => $"{BindingText(action)}: {TranslationServer.Translate(label)}";

    /// <summary>Like <see cref="BindingText"/>, with button-image markers.</summary>
    public static string MarkedBinding(string action) => InputPromptService.Instance?.MarkedBinding(action) is { Length: > 0 } text
        ? text : TranslationServer.Translate("Unbound").ToString();

    /// <summary>Like <see cref="Text"/>, with button-image markers.</summary>
    public static string Marked(string action, string label) => $"{MarkedBinding(action)}: {TranslationServer.Translate(label)}";

    /// <summary>
    /// True for a deliberate desktop or controller event, so touch instructions stay until then. Mouse
    /// events Godot copies from touches are not deliberate.
    /// </summary>
    public static bool DeliberateNonTouch(InputEvent input) => input switch
    {
        InputEventMouse mouse when mouse.Device == (int)InputEvent.DeviceIdEmulation => false,
        InputEventKey key => key.Pressed && !key.Echo,
        InputEventMouseButton button => button.Pressed,
        InputEventJoypadButton button => button.Pressed,
        InputEventMouseMotion motion => motion.Relative.LengthSquared() >= 16.0f,
        InputEventJoypadMotion motion => motion.Axis is JoyAxis.TriggerLeft or JoyAxis.TriggerRight
            ? motion.AxisValue > 0.5f : Mathf.Abs(motion.AxisValue) > 0.5f,
        _ => false,
    };

    /// <summary>Labels a cinematic's skip button; playback and skip handling are unchanged.</summary>
    public static void Cinematic(Button button, bool allowBack)
    {
        button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        button.AutoTranslateMode = AutoTranslateModeEnum.Disabled;
        button.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        button.OffsetLeft = -420;
        button.OffsetRight = -24;
        button.OffsetTop = 24;
        button.OffsetBottom = 104;
        string action = allowBack ? "cinematic_skip_back" : "cinematic_skip";
        button.AddChild(new InputPromptBinding
        {
            _cinematicAction = action,
            _refresh = () => InputGlyphText.SetButton(button, Marked(action, "Skip")),
        });
    }
}
