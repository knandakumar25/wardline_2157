using Godot;

namespace Wardline;

/// <summary>
/// FallingTurtle is a specialized version of FallingCharacter.
/// It is used specifically for the "Cyber Shogun" character sprites in the background.
///
/// </summary>
public partial class FallingTurtle : FallingCharacter
{
	/// <summary>
	/// Constructor sets the default character name to "Cyber Shogun".
	/// </summary>
	public FallingTurtle()
	{
		CharacterName = "Cyber Shogun";
	}

	public override void _Ready()
	{
		base._Ready();
	}
}
