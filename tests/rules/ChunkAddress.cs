namespace Wardline;

/// <summary>The old tests' chunk address (column, row, layer); the game now passes a Vector3I.</summary>
public readonly record struct ChunkAddress(int X, int Y, int Layer = 0)
{
    /// <summary>Converts to the address the world generator takes.</summary>
    public static implicit operator Godot.Vector3I(ChunkAddress address) => new(address.X, address.Y, address.Layer);
}
