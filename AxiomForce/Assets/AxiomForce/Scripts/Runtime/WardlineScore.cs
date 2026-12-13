#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Owns the streamed score across scene and screen transitions, including temporary cinematic cues.</summary>
    public sealed class WardlineScore : MonoBehaviour
    {
        public const string Menu = "menu", Exploration = "exploration", SideOperation = "side-operation",
            Results = "results", ActCard = "act-card", Credits = "credits";
        public const float PauseDb = -9f, DialogueDb = -7f, LoadingDb = -8f;

        private static WardlineScore? _instance;
        private readonly HashSet<string> _missing = new();
        private AxAudioStreamPlayer _player = null!;
        private string? _baseCue, _cinematicCue, _activeCue;
        private Object? _baseOwner, _cinematicOwner;
        private float _basePosition, _baseOffset, _gain;
        private bool _paused, _speaking;

        /// <summary>The cue selected for output, including a missing cue that is intentionally silent.</summary>
        public static string? CurrentCue => _instance == null ? null : _instance._activeCue;

        /// <summary>Returns the stable cue ID for a 1-based campaign mission.</summary>
        public static string Mission(int number) => $"mission-{number:00}";

        /// <summary>Chooses the story bed for a mission, accounting for the shorter second act.</summary>
        public static string Cinematic(int mission) => $"cinematic-act-{(mission <= 4 ? 1 : mission <= 7 ? 2 : 3)}";

        /// <summary>Enumerates the shipped cues in campaign order, followed by the supporting score.</summary>
        public static IEnumerable<string> CueIds()
        {
            foreach (var mission in LevelCatalog.All) yield return Mission(mission.Number);
            yield return Cinematic(1);
            yield return Cinematic(5);
            yield return Cinematic(8);
            yield return Menu;
            yield return Exploration;
            yield return SideOperation;
            yield return Results;
            yield return ActCard;
            yield return Credits;
        }

        /// <summary>Resolves a stable cue ID through the shared asset index.</summary>
        public static string PathFor(string id) => $"app://assets/music/wardline/{id}.ogg";

        /// <summary>Reads an indexed cue's duration in seconds, or zero if the clip is absent.</summary>
        public static float LengthSeconds(string id) => AssetPaths.Load<AudioClip>(PathFor(id))?.length ?? 0f;

        /// <summary>Whether the selected cue still has a live playback, including the last part of a one-shot.</summary>
        public static bool IsPlaying(string id) =>
            _instance != null && _instance._activeCue == id && _instance._player.Playing;

        /// <summary>
        /// Transfers score ownership. Menu and act-card screens can share a playhead while each mission starts fresh.
        /// Any temporary cinematic ends when a new primary owner takes over.
        /// </summary>
        public static void Play(string id, Object owner, float offsetDb = 0)
        {
            if (!Application.isPlaying) return;
            var score = GetOrCreate();
            bool keepPosition = score._baseCue == id &&
                (id == Menu || id == ActCard || ReferenceEquals(owner, score._baseOwner));
            if (!keepPosition) score._basePosition = 0;
            score._baseCue = id;
            score._baseOwner = owner;
            score._baseOffset = offsetDb;
            score._speaking = false;
            score._cinematicOwner = null;
            score._cinematicCue = null;
            score.Output(id, score._basePosition, !keepPosition);
        }

        /// <summary>Takes output temporarily and seeks the looping bed to the corresponding cinematic time.</summary>
        public static void SeekCinematic(Object owner, string id, double seconds)
        {
            if (!Application.isPlaying) return;
            var score = GetOrCreate();
            if (score._cinematicOwner == null && score._baseCue != null)
                score._basePosition = score._player.GetPlaybackPosition();
            bool changed = !ReferenceEquals(score._cinematicOwner, owner) || score._cinematicCue != id;
            score._cinematicOwner = owner;
            score._cinematicCue = id;
            if (changed) score.Output(id, (float)seconds, true);
            else if (score._player.Stream is { } stream)
            {
                float position = Wrap((float)seconds, stream);
                if (Mathf.Abs(score._player.GetPlaybackPosition() - position) > .18f)
                    score._player.Seek(position);
            }
        }

        /// <summary>Releases a scene or screen without disturbing a newer owner's cue.</summary>
        public static void Release(Object owner)
        {
            if (_instance == null) return;
            var score = _instance;
            if (ReferenceEquals(score._baseOwner, owner))
            {
                score._baseOwner = null;
                score._baseCue = null;
                score._basePosition = 0;
                score._speaking = false;
            }
            if (ReferenceEquals(score._cinematicOwner, owner))
            {
                score._cinematicOwner = null;
                score._cinematicCue = null;
            }
            if (score._cinematicCue == null && score._activeCue != score._baseCue)
                score.Output(score._baseCue, score._basePosition);
        }

        /// <summary>Applies pause attenuation without changing the current playhead.</summary>
        public static void SetPaused(bool paused)
        {
            if (_instance == null) return;
            _instance._paused = paused;
            _instance.ApplyGain();
        }

        /// <summary>Attenuates a mission's score during actual voiced playback.</summary>
        public static void SetDialogue(Object owner, bool speaking)
        {
            if (_instance == null || !ReferenceEquals(_instance._baseOwner, owner)) return;
            _instance._speaking = speaking;
            _instance.ApplyGain();
        }

        /// <summary>Adjusts the score below a foreground cue while the same surface owns playback.</summary>
        public static void SetOffset(Object owner, float offsetDb)
        {
            if (_instance == null || !ReferenceEquals(_instance._baseOwner, owner)) return;
            _instance._baseOffset = offsetDb;
            _instance.ApplyGain();
        }

        /// <summary>Creates one persistent music player when the first game route requests playback.</summary>
        private static WardlineScore GetOrCreate()
        {
            if (_instance != null) return _instance;
            var root = new GameObject("Wardline Score");
            DontDestroyOnLoad(root);
            // The shipped scenes calculate panning in AxAudio and supply no Unity output listener.
            // Keep the listener alive through scene loads, while honoring the Editor listening scene's own listener.
            if (FindAnyObjectByType<AudioListener>() == null) root.AddComponent<AudioListener>();
            var score = root.AddComponent<WardlineScore>();
            score._player = root.AddComponent<AxAudioStreamPlayer>();
            score._player.Bus = MusicGain.Bus;
            return _instance = score;
        }

        /// <summary>Switches output atomically and reports a missing clip once per session.</summary>
        private void Output(string? id, float seconds, bool restart = false)
        {
            if (restart || id != _activeCue)
            {
                _player.Stop();
                _player.Stream = null;
                _activeCue = id;
                _gain = 0;
                if (id != null)
                {
                    string path = PathFor(id);
                    var stream = AxAudioStream.Load(path)?.Duplicate();
                    if (stream != null)
                    {
                        stream.Loop = id != Credits;
                        _player.Stream = stream;
                        _gain = MusicGain.GainDb(path);
                        _player.Play(Wrap(seconds, stream));
                    }
                    else if (_missing.Add(id))
                        Debug.LogWarning($"Wardline score cue '{id}' is missing at {path}.");
                }
            }
            ApplyGain();
        }

        /// <summary>Maps cinematic time into one pass of a looping bed.</summary>
        private static float Wrap(float seconds, AxAudioStream stream) =>
            stream.GetLength() > 0 ? Mathf.Repeat(seconds, (float)stream.GetLength()) : 0;

        /// <summary>Keeps dialogue and pause attenuation independent of the cinematic bed.</summary>
        private void ApplyGain()
        {
            float offset = _cinematicCue == null
                ? _baseOffset + Mathf.Min(_paused ? PauseDb : 0, _speaking ? DialogueDb : 0)
                : 0;
            _player.VolumeDb = _gain + offset;
        }

        /// <summary>Clears the singleton when leaving play mode or destroying the score root.</summary>
        private void OnDestroy()
        {
            if (ReferenceEquals(_instance, this)) _instance = null;
        }
    }
}
