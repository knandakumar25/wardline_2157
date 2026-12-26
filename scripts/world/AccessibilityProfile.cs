using System;

namespace Wardline;

/// <summary>Level of puzzle assistance.</summary>
public enum PuzzleAssistance { Standard, ExtendedClues, AutoSolveAllowed }

/// <summary>Accessibility and assist settings for exploration and combat.</summary>
public sealed class AccessibilityProfile
{
    private double _parryScale = 1.0;
    private double _shakeScale = 1.0;

    /// <summary>Bright outlines on attack telegraphs and hazards.</summary>
    public bool HighContrastTelegraphs;

    /// <summary>Puzzle assistance.</summary>
    public PuzzleAssistance PuzzleAssist = PuzzleAssistance.Standard;

    /// <summary>Preferred controller prompt style.</summary>
    public PromptTypes.GlyphStyle GlyphStyle = PromptTypes.GlyphStyle.AutoDetect;

    /// <summary>Longer invulnerability after recovering.</summary>
    public bool ExtendedRecoveryInvulnerability;

    /// <summary>Parry and dodge window multiplier, 1.0 to 2.5.</summary>
    public double ParryTimingWindowScale
    {
        get => _parryScale;
        set => _parryScale = Math.Clamp(value, 1.0, 2.5);
    }

    /// <summary>Screen shake multiplier, 0 (off) to 1.</summary>
    public double ScreenShakeScale
    {
        get => _shakeScale;
        set => _shakeScale = Math.Clamp(value, 0.0, 1.0);
    }

    /// <summary>The effective parry window in seconds.</summary>
    public double CalculateParryWindow(double baseSeconds) => Math.Max(0.05, baseSeconds * ParryTimingWindowScale);

    /// <summary>The effective shake intensity.</summary>
    public double CalculateScreenShake(double baseIntensity) => Math.Max(0.0, baseIntensity * ScreenShakeScale);
}
