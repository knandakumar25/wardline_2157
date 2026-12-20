using Godot;

/// <summary>
/// TEMPORARY bridge (C# to GDScript conversion): lets the C# code that has not been converted yet
/// call the GDScript gain tables <c>music_gain.gd</c> and <c>voice_gain.gd</c> (class MusicGain and
/// VoiceGain). Delete this file once <c>CodeLevel</c>, <c>CampaignCredits</c>,
/// <c>MissionSpeechQueue</c> and <c>StoryIntro</c> are GDScript and call those classes directly.
/// </summary>
public static class GdGain
{
    /// <summary>Bus mission music plays on; mirrors <c>MusicGain.BUS</c> in music_gain.gd.</summary>
    public const string MusicBus = "Music";

    private static readonly GDScript MusicScript = GD.Load<GDScript>("res://scripts/managers/music_gain.gd");
    private static readonly GDScript VoiceScript = GD.Load<GDScript>("res://scripts/managers/voice_gain.gd");

    /// <summary>Gain in dB for a music resource path (0 when absent); calls <c>MusicGain.gain_db</c>.</summary>
    public static float MusicGainDb(string resPath) => (float)MusicScript.Call("gain_db", resPath).AsDouble();

    /// <summary>Gain in dB for a voice resource path (0 when absent); calls <c>VoiceGain.gain_db</c>.</summary>
    public static float VoiceGainDb(string resPath) => (float)VoiceScript.Call("gain_db", resPath).AsDouble();

    /// <summary>Bus voices should play on (Voice, or SFX when the layout lacks it); calls <c>VoiceGain.bus</c>.</summary>
    public static string VoiceBus => VoiceScript.Call("bus").AsString();
}
