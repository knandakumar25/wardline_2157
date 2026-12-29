using Godot;

namespace Wardline;

/// <summary>The 2D title artwork.</summary>
public static class TitleLogo
{
	/// <summary>
	/// The title artwork path. The file may not exist while the titles await SpriteCook regeneration
	/// (docs/ART_REGENERATION.md), so callers must check it before loading.
	/// </summary>
	public static string GetTitle2DPath() => "res://assets/images/axiom_force_title_2d.png";
}
