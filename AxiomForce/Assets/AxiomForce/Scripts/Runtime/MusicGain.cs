using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Score level matching using the measured gains and the existing Music bus.</summary>
    public static class MusicGain
    {
        /// <summary>The table of decoded loudness and gain for the shipped score.</summary>
        public const string TablePath = "app://assets/audio/music_gain.json";

        /// <summary>The bus that routes mission music into Master.</summary>
        public const string Bus = "Music";

        /// <summary>Maximum music gain magnitude in dB, matching the generator.</summary>
        public const float MaxGainDb = GainTable.MaxGainDb;

        private static readonly GainTable Table = new(TablePath, MaxGainDb);

        /// <summary>Parses the generated table with the music gain limits.</summary>
        public static Dictionary<string, float> Parse(string json) => GainTable.Parse(json, MaxGainDb);

        /// <summary>Looks up a track gain. Unlisted tracks play at their raw level and log a warning.</summary>
        public static float GainDb(string resPath)
        {
            if (!Table.Contains(resPath))
                Debug.LogWarning($"MusicGain: no gain for {resPath}; run tools/assets/music_gain.py");
            return Table.GainDb(resPath);
        }

        /// <summary>Assigns a mission track, its Music route, and measured gain before the caller starts playback.</summary>
        public static void Configure(AxAudioStreamPlayerBase player, string resPath)
        {
            player.Stream = AxAudioStream.Load(resPath);
            player.Bus = Bus;
            player.VolumeDb = GainDb(resPath);
        }
    }
}
