using Godot;

namespace Wardline;

/// <summary>What kind of input just happened.</summary>
public enum TouchInputKind { None, Touch, KeyOrPadOrMouse }

/// <summary>
/// Show/hide rule of the on-screen controls: visible from the start on iOS and Android, a touch shows
/// them, a deliberate key, pad or real mouse press hides them.
/// </summary>
public static class TouchVisibility
{
    /// <summary>Initial visibility.</summary>
    public static bool Initial(bool mobile) => mobile;

    /// <summary>Visibility after an input.</summary>
    public static bool Next(bool visible, TouchInputKind kind) => kind switch
    {
        TouchInputKind.Touch => true,
        TouchInputKind.KeyOrPadOrMouse => false,
        _ => visible,
    };

    /// <summary>Classifies a live input, ignoring emulated mouse events, resting sticks and jitter.</summary>
    public static TouchInputKind Classify(InputEvent input) =>
        input is InputEventScreenTouch { Pressed: true } ? TouchInputKind.Touch
        : InputPromptBinding.DeliberateNonTouch(input) ? TouchInputKind.KeyOrPadOrMouse : TouchInputKind.None;

    /// <summary>True on iOS and Android.</summary>
    public static bool IsMobileBuild => OS.HasFeature("android") || OS.HasFeature("ios");
}
