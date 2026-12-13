#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>One mission owns one FIFO speech player; completion, pause and cancellation share the mission lifecycle.</summary>
    public sealed class MissionSpeechQueue : MonoBehaviour
    {
        public CodeLevel Mission = null!;
        public string AudioDirectoryOverride = "";
        public const float BaseVolumeDb = -2f;

        private readonly Queue<EnglishSpeechCatalog.Cue> _pending = new Queue<EnglishSpeechCatalog.Cue>();
        private readonly HashSet<string> _seen = new HashSet<string>(StringComparer.Ordinal);
        private AxAudioStreamPlayer? _player;
        private EnglishSpeechCatalog.Cue? _current;
        private float _fallbackRemaining;
        private bool _wasPlaying;

        public bool Busy => _current != null || _pending.Count > 0;
        public string CurrentCueId => _current?.Id ?? "";
        public int PendingCount => _pending.Count;

        private void Awake()
        {
            _player = GetComponent<AxAudioStreamPlayer>() ?? gameObject.AddComponent<AxAudioStreamPlayer>();
            _player.Bus = VoiceGain.Bus;
            _player.VolumeDb = BaseVolumeDb;
        }

        public void Enqueue(string id)
        {
            var cue = EnglishSpeechCatalog.Get(id);
            if (cue == null || cue.Classification != "speech" || !_seen.Add(id)) return;
            _pending.Enqueue(cue);
        }

        public void Forget(string id) => _seen.Remove(id);

        /// <summary>Advances speech and ducks the mission score only while audible speech is playing.</summary>
        private void Update()
        {
            Step(Time.unscaledDeltaTime);
            if (Mission != null)
                WardlineScore.SetDialogue(Mission, !Mission.SpeechSuspended && _player?.Playing == true);
        }

        public void Step(float delta)
        {
            if (_player == null || Mission == null) return;
            bool suspended = Mission.SpeechSuspended;
            _player.StreamPaused = suspended;
            if (suspended) return;

            if (_current != null)
            {
                if (_player.Stream == null)
                {
                    _fallbackRemaining -= delta;
                    if (_fallbackRemaining <= 0f) _current = null;
                }
                else if (_wasPlaying && !_player.Playing)
                {
                    _current = null;
                    _wasPlaying = false;
                }

                if (_current != null)
                {
                    float remaining = _player.Stream == null
                        ? _fallbackRemaining
                        : Mathf.Max(0.1f, (float)_player.Stream.GetLength() - _player.GetPlaybackPosition());
                    Mission.ShowSpeechSubtitle(EnglishSpeechCatalog.Subtitle(_current), remaining + 0.2f);
                    return;
                }
            }

            if (_pending.Count == 0) return;
            _current = _pending.Dequeue();
            string path = string.IsNullOrEmpty(AudioDirectoryOverride)
                ? _current.AudioPath
                : AudioDirectoryOverride.TrimEnd('/') + "/" + _current.AudioPath.Substring(_current.AudioPath.LastIndexOf('/') + 1);
            _player.Stream = AxAudioStream.Load(path);
            VoiceGain.Configure(_player, path, BaseVolumeDb);
            _fallbackRemaining = Mathf.Max(4f, _current.Text.Length / 14f);
            float duration = _player.Stream == null ? _fallbackRemaining : (float)_player.Stream.GetLength() + 0.2f;
            Mission.ShowSpeechSubtitle(EnglishSpeechCatalog.Subtitle(_current), duration);
            if (_player.Stream != null)
            {
                _player.Play();
                _wasPlaying = true;
            }
            else
            {
                _wasPlaying = false;
            }
        }

        /// <summary>Clears pending speech and immediately releases score attenuation.</summary>
        public void Cancel()
        {
            if (Mission != null) WardlineScore.SetDialogue(Mission, false);
            foreach (var cue in _pending) _seen.Remove(cue.Id);
            _pending.Clear();
            _current = null;
            _fallbackRemaining = 0f;
            _wasPlaying = false;
            _player?.Stop();
        }

        private void OnDestroy() => Cancel();
    }
}
