class_name AccessibilityProfile
extends RefCounted
## User accessibility and gameplay assist configuration for exploration and combat. Provides motor,
## visual and cognitive assists while preserving challenge integrity. The controller glyph style is
## [enum PromptTypes.GlyphStyle] (the saved numbers never change).

## Level of puzzle assistance available for environmental and operative exploration puzzles.
enum PuzzleAssistance { STANDARD, EXTENDED_CLUES, AUTO_SOLVE_ALLOWED }

## When true, renders high-contrast bright outlines on enemy attack telegraphs and hazards.
var high_contrast_telegraphs: bool = false
## Level of puzzle assistance enabled for exploration challenges and traversal gates.
var puzzle_assist: PuzzleAssistance = PuzzleAssistance.STANDARD
## Preferred controller glyph prompt presentation.
var glyph_style: PromptTypes.GlyphStyle = PromptTypes.GlyphStyle.AUTO_DETECT
## Grants extended invulnerability frames following operative recovery from knockdown or heavy hit.
var extended_recovery_invulnerability: bool = false

## Scaling multiplier for defensive parry and dodge success windows (clamped between 1.0 and 2.5).
var parry_timing_window_scale: float = 1.0:
	set(value):
		parry_timing_window_scale = clampf(value, 1.0, 2.5)

## Scaling multiplier for screen shake intensity (clamped between 0.0 and 1.0). 0.0 disables screen
## shake entirely for photosensitive or motion-sensitive players.
var screen_shake_scale: float = 1.0:
	set(value):
		screen_shake_scale = clampf(value, 0.0, 1.0)


## Calculates the effective parry window in seconds given a base window duration.
func calculate_parry_window(base_window_seconds: float) -> float:
	return maxf(0.05, base_window_seconds * parry_timing_window_scale)


## Calculates the effective screen shake intensity given a base intensity value.
func calculate_screen_shake(base_intensity: float) -> float:
	return maxf(0.0, base_intensity * screen_shake_scale)


## Creates a default baseline accessibility profile.
static func default_profile() -> AccessibilityProfile:
	return AccessibilityProfile.new()
