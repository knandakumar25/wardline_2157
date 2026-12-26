using System.Linq;
using Godot;

namespace Wardline;

/// <summary>
/// A round on-screen button that holds an InputMap action while a finger is on it. It tracks its own
/// touch index, so several fingers work at once. The action is released when hidden or freed.
/// </summary>
public partial class TouchActionButton : Control
{
    private const int NoPointer = -1, MousePointer = -2;
    private static readonly Color Ring = new("00f0ff");
    private static readonly Color Fill = new(0.02f, 0.05f, 0.09f, 0.55f);
    private static readonly Color HeldFill = new(0f, 0.94f, 1f, 0.45f);
    private static Font _font;
    private int _pointer = NoPointer;

    /// <summary>The InputMap action pressed.</summary>
    public string Action { get; set; } = "";

    /// <summary>Label source text, translated when drawn.</summary>
    public string Label { get; set; } = "";

    /// <summary>True while held.</summary>
    public bool IsHeld => _pointer != NoPointer;

    /// <summary>A button for an action with a translation key.</summary>
    public static TouchActionButton Create(string action, string label) => new()
    {
        Action = action, Label = label, Name = "Touch_" + action, MouseFilter = MouseFilterEnum.Stop,
        // A physical place on the screen, so right-to-left languages do not mirror it.
        LayoutDirection = LayoutDirectionEnum.Ltr,
    };

    /// <summary>Redraws on translation changes and releases when hidden or removed.</summary>
    public override void _Notification(int what)
    {
        if (what == NotificationTranslationChanged)
            QueueRedraw();
        else if ((what == NotificationVisibilityChanged && !IsVisibleInTree()) || what == NotificationExitTree)
            Release();
    }

    /// <summary>Holds by touch index or the left mouse button; emulated mouse copies are swallowed.</summary>
    public override void _GuiInput(InputEvent input)
    {
        if (input is InputEventScreenTouch touch)
        {
            if (touch.Pressed && _pointer == NoPointer)
            {
                Press(touch.Index);
                AcceptEvent();
            }
            else if (!touch.Pressed && touch.Index == _pointer)
            {
                Release();
                AcceptEvent();
            }
        }
        else if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } mouse)
        {
            if (mouse.Device != (int)InputEvent.DeviceIdEmulation)
            {
                if (mouse.Pressed && _pointer == NoPointer)
                    Press(MousePointer);
                else if (!mouse.Pressed && _pointer == MousePointer)
                    Release();
            }
            AcceptEvent();
        }
    }

    /// <summary>Presses once and remembers the owning pointer.</summary>
    private void Press(int pointer)
    {
        _pointer = pointer;
        Send(true);
        QueueRedraw();
    }

    /// <summary>Releases if held; safe to repeat.</summary>
    public void Release()
    {
        if (_pointer == NoPointer)
            return;
        _pointer = NoPointer;
        Send(false);
        if (IsInsideTree())
            QueueRedraw();
    }

    /// <summary>Sends the action through the normal input pipeline.</summary>
    private void Send(bool pressed)
    {
        if (Action.Length > 0 && InputMap.HasAction(Action))
            Input.ParseInputEvent(new InputEventAction { Action = Action, Pressed = pressed, Strength = pressed ? 1f : 0f });
    }

    /// <summary>A circle with a ring and the translated label, brighter while held.</summary>
    public override void _Draw()
    {
        float radius = Mathf.Min(Size.X, Size.Y) * 0.5f - 2f;
        Vector2 centre = Size * 0.5f;
        DrawCircle(centre, radius, IsHeld ? HeldFill : Fill);
        DrawArc(centre, radius, 0f, Mathf.Tau, 48, Ring, IsHeld ? 4f : 2.5f, true);
        _font ??= GD.Load<Font>("res://assets/fonts/Orbitron-VariableFont.ttf") ?? ThemeDB.FallbackFont;
        string translated = Tr(Label);
        // Non-Latin labels use the theme font, which has the locale's glyphs.
        Font font = translated.All(c => c < 128) ? _font : GetThemeFont("font");
        string text = translated.ToUpper();
        int fontSize = Mathf.Clamp(Mathf.RoundToInt(radius * 0.38f), 10, 22);
        Vector2 extent = font.GetStringSize(text, HorizontalAlignment.Center, -1, fontSize);
        if (extent.X > radius * 1.7f && extent.X > 0f)
        {
            fontSize = Mathf.Max(8, Mathf.FloorToInt(fontSize * radius * 1.7f / extent.X));
            extent = font.GetStringSize(text, HorizontalAlignment.Center, -1, fontSize);
        }
        var origin = new Vector2(centre.X - extent.X * 0.5f, centre.Y + font.GetAscent(fontSize) * 0.5f - font.GetDescent(fontSize) * 0.5f);
        DrawString(font, origin, text, HorizontalAlignment.Left, -1, fontSize, IsHeld ? Colors.White : Ring);
    }

    /// <summary>A round hit area, so diagonal neighbours do not overlap.</summary>
    public override bool _HasPoint(Vector2 point) => point.DistanceTo(Size * 0.5f) <= Mathf.Min(Size.X, Size.Y) * 0.5f;
}
