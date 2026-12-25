using Godot;

namespace Wardline;

/// <summary>
/// Optional sound and motorcycle lookups, silent or empty when the files are absent. Sources and
/// licences: docs/STAND_IN_ASSETS.md.
/// </summary>
public static class StandInAssets
{
    private const string Sounds = "res://assets/stand_in/kenney_scifi_sounds/";

    /// <summary>Top-down motorcycle facing up the image.</summary>
    public const string BikeTexture = "res://assets/stand_in/kenney_racing/motorcycle_blue.png";

    /// <summary>Sound files.</summary>
    public const string BikeEngine = Sounds + "spaceEngineLow_000.ogg", BeamShot = Sounds + "laserLarge_000.ogg",
        RoundShot = Sounds + "laserRetro_000.ogg", Strike = Sounds + "impactMetal_000.ogg",
        Explosion = Sounds + "explosionCrunch_000.ogg";

    /// <summary>The texture, or null when removed.</summary>
    public static Texture2D Texture(string path) => ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;

    /// <summary>
    /// Adds a positional SFX player under an owner, or null when the sound is removed. Looping sets the
    /// flag on the shared stream, so use one file per purpose.
    /// </summary>
    public static AudioStreamPlayer2D AddPlayer(Node owner, string path, float volumeDb, bool looped = false)
    {
        if (!ResourceLoader.Exists(path) || GD.Load<AudioStream>(path) is not AudioStream stream)
            return null;
        if (looped && stream is AudioStreamOggVorbis ogg)
            ogg.Loop = true;
        var player = new AudioStreamPlayer2D { Stream = stream, VolumeDb = volumeDb, MaxDistance = 1200f, Bus = "SFX" };
        owner.AddChild(player);
        return player;
    }

    /// <summary>Plays a player that exists and is in the tree.</summary>
    public static void Play(AudioStreamPlayer2D player)
    {
        if (player != null && player.IsInsideTree())
            player.Play();
    }

    /// <summary>
    /// A one-shot that survives its anchor. It goes on the scene root, not the anchor's parent, because
    /// encounter code treats each child there as an enemy.
    /// </summary>
    public static void PlayDetached(Node2D anchor, string path, float volumeDb)
    {
        if (!anchor.IsInsideTree() || !ResourceLoader.Exists(path) || GD.Load<AudioStream>(path) is not AudioStream stream)
            return;
        var player = new AudioStreamPlayer2D { Stream = stream, VolumeDb = volumeDb, MaxDistance = 1200f, Bus = "SFX" };
        anchor.GetTree().Root.AddChild(player);
        player.GlobalPosition = anchor.GlobalPosition;
        player.Finished += player.QueueFree;
        player.Play();
    }
}
