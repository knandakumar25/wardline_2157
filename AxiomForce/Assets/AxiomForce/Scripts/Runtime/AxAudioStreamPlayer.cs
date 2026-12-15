using System;
using System.Collections.Generic;
using AxiomForce.Compat;
using AxiomForce.Compat.Physics;
using AxiomForce.Parity;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// What the original's <c>AudioStreamPlayer</c> and <c>AudioStreamPlayer2D</c> share in Unity: the original API
    /// (<see cref="Play"/>, <see cref="Stop"/>, <see cref="Playing"/>, <see cref="GetPlaybackPosition"/>,
    /// <see cref="Finished"/>, ...), backed by a <see cref="AxAudioPlayerState"/> for timing, plus the Unity
    /// <see cref="AudioSource"/>s that make the sound.
    /// </summary>
    /// <remarks>
    /// <para>Configure the player (stream, volume, bus, autoplay) before its GameObject is active, as the original code sets
    /// properties before <c>add_child</c>: <c>OnEnable</c> is the original's enter-tree, which autoplays.</para>
    /// <para>Timing (<see cref="Playing"/>, the position, <see cref="Finished"/>) comes only from the model, which
    /// <see cref="AxAudio"/> advances, so it is the same on every machine and matches the original recordings. The
    /// Unity sources follow the model once per mix: each playback gets a source started at the stream's first sample
    /// plus the start position (the MP3 gapless trim included), scheduled to end where the original's stream ends, paused and
    /// stopped when the model says so.</para>
    /// <para>Each voice has two Unity sources (lanes). A looping stream is played gaplessly: the next pass is scheduled
    /// with <see cref="AudioSource.PlayScheduled"/> on the second lane at the exact DSP time the first lane reaches
    /// The original's loop end (<see cref="AudioSource.SetScheduledEndTime"/>), so neither the MP3 padding nor a frame of
    /// silence plays between passes. A stopped or paused sound fades out over <see cref="AxAudioServer.BufferSize"/>
    /// output frames, as the original's fade-out mix step does, before its source stops or pauses.</para>
    /// <para>Known difference: the limiter runs per voice rather than on the summed bus. Only the Voice bus has one,
    /// and the game plays one voice line at a time (<c>MissionSpeechQueue</c>; the cutscene narrators never overlap a
    /// mission), so the output is the same.</para>
    /// </remarks>
    public abstract class AxAudioStreamPlayerBase : MonoBehaviour
    {
        /// <summary>One Unity source with its gain filter (a child GameObject).</summary>
        private sealed class Lane
        {
            public AudioSource Source = null!;
            public AxAudioVoiceFilter Filter = null!;
        }

        /// <summary>A Unity voice: the lane playing now (<see cref="A"/>), the lane for a looping stream's next pass (<see cref="B"/>), and what they play.</summary>
        private sealed class Voice
        {
            public Lane A = null!, B = null!;
            public AxAudioPlayback? Playback;
            public AxAudioStream? Stream;
            public bool Paused;
            /// <summary>Pausing: fading out; the sources pause when the fade is done.</summary>
            public bool PausePending;
            /// <summary>Stopped: fading out; the voice is reused only when the fade is done.</summary>
            public bool Fading;
            /// <summary>Real time when the fade started, to force the stop if a filter never reports the end (no audio device: DSP time stands still).</summary>
            public double FadeStartReal;
            public float Pitch;
            /// <summary>Looping streams: the DSP time when lane A's pass ends and lane B's begins.</summary>
            public double PassEndDsp;
        }

        private AxAudioPlayerState? _state;
        private AxAudioStream? _stream;
        private readonly List<Voice> _voices = new();

        /// <summary>True for the 2D player.</summary>
        protected abstract bool Physical { get; }

        /// <summary>The timing logic (created on first use, so a player can be configured before it is enabled).</summary>
        public AxAudioPlayerState State
        {
            get
            {
                if (_state != null) return _state;
                _state = new AxAudioPlayerState(AxAudio.Server, Physical);
                _state.Finished += () => Finished?.Invoke();
                return _state;
            }
        }

        /// <summary>The original's <c>finished</c> signal: a sound ended by itself (not raised by <see cref="Stop"/>).</summary>
        public event Action? Finished;

        /// <summary><c>stream</c>. Setting it stops the player.</summary>
        public AxAudioStream? Stream
        {
            get => _stream;
            set
            {
                _stream = value;
                State.Stream = value?.Info;
            }
        }

        /// <summary><c>volume_db</c>.</summary>
        public float VolumeDb { get => State.VolumeDb; set => State.VolumeDb = value; }

        /// <summary><c>pitch_scale</c> (speed and pitch together, as in the original).</summary>
        public float PitchScale { get => State.PitchScale; set => State.PitchScale = value; }

        /// <summary><c>bus</c> name (Master, SFX, Music or Voice).</summary>
        public string Bus { get => State.Bus; set => State.Bus = value; }

        /// <summary><c>autoplay</c>: play when the player enters the tree (is enabled).</summary>
        public bool Autoplay { get => State.Autoplay; set => State.Autoplay = value; }

        /// <summary><c>max_polyphony</c>.</summary>
        public int MaxPolyphony { get => State.MaxPolyphony; set => State.MaxPolyphony = value; }

        /// <summary><c>stream_paused</c>.</summary>
        public bool StreamPaused { get => State.StreamPaused; set => State.StreamPaused = value; }

        /// <summary><c>playing</c> (<c>is_playing()</c>).</summary>
        public bool Playing => State.IsPlaying;

        /// <summary><c>play(from_position)</c>.</summary>
        public void Play(float fromPosition = 0f) => State.Play(fromPosition);

        /// <summary><c>stop()</c>.</summary>
        public void Stop() => State.Stop();

        /// <summary><c>seek(to_position)</c>.</summary>
        public void Seek(float toPosition) => State.Seek(toPosition);

        /// <summary><c>get_playback_position()</c> in seconds (not counting output latency, as in the original).</summary>
        public float GetPlaybackPosition() => State.GetPlaybackPosition();

        /// <summary>The original's enter-tree: registers with <see cref="AxAudio"/>, autoplays, resumes paused sounds.</summary>
        protected virtual void OnEnable()
        {
            AxAudio.Register(this);
            State.EnterTree();
        }

        /// <summary>The original's exit-tree: pauses the sounds and stops being processed.</summary>
        protected virtual void OnDisable()
        {
            State.ExitTree();
            AxAudio.Unregister(this);
        }

        /// <summary>The original frees the player: every sound stops; the voices go with the GameObject.</summary>
        protected virtual void OnDestroy()
        {
            _state?.Stop();
            AxAudio.Unregister(this);
        }

        /// <summary>The physics-step work (2D players override it; plain players do nothing there).</summary>
        internal virtual void PhysicsProcess() { }

        /// <summary>Left and right gain from the player itself: its volume, and for 2D players distance and pan.</summary>
        protected virtual (float left, float right) PlayerGains()
        {
            float g = AxDb.ToLinear(VolumeDb);
            return (g, g);
        }

        /// <summary>Starts, pauses, re-seeks and stops the Unity sources to match the timing model (after each mix).</summary>
        internal void SyncVoices()
        {
            var server = AxAudio.Server;
            var (left, right) = PlayerGains();
            float post = AxAudio.Buses.ChainGain(Bus);

            double now = AudioSettings.dspTime;

            // Voices already playing a playback: follow its state.
            foreach (var v in _voices)
            {
                if (v.Fading)
                {
                    if (FadeDone(v)) { StopLanes(v); v.Fading = false; }
                    continue;
                }
                if (v.Playback == null) continue;
                AdvanceLoop(v, now);
                var st = server.GetState(v.Playback);
                if (st == null || st == AxAudioServer.PlaybackState.FadeOutToDeletion || st == AxAudioServer.PlaybackState.AwaitingDeletion)
                {
                    // Stopped or ended. A sound still sounding fades out over one mix step, as the original's does.
                    v.Playback = null;
                    v.Stream = null;
                    if (!v.Paused && v.A.Source.isPlaying)
                    {
                        if (now < v.PassEndDsp) v.B.Source.Stop();   // the next pass has not started: nothing to fade
                        v.A.Filter.FadeOut();
                        v.B.Filter.FadeOut();
                        v.Fading = true;
                        v.FadeStartReal = Time.realtimeSinceStartupAsDouble;
                    }
                    else StopLanes(v);
                    continue;
                }
                bool paused = st == AxAudioServer.PlaybackState.Paused || st == AxAudioServer.PlaybackState.FadeOutToPause;
                if (paused && !v.Paused)
                {
                    v.Paused = true;
                    v.PausePending = true;
                    v.FadeStartReal = Time.realtimeSinceStartupAsDouble;
                    v.B.Source.Stop();   // a scheduled next pass is rescheduled on resume
                    v.A.Filter.FadeOut();
                }
                if (v.PausePending && FadeDone(v))
                {
                    v.A.Source.Pause();
                    v.PausePending = false;
                }
                else if (!paused && v.Paused)
                {
                    if (!v.PausePending) v.A.Source.UnPause();
                    v.PausePending = false;
                    v.Paused = false;
                    v.A.Filter.ResetFade();
                    Reschedule(v);
                }
                if (v.Pitch != PitchScale)
                {
                    v.Pitch = PitchScale;
                    v.A.Source.pitch = PitchScale;
                    if (!v.Paused) Reschedule(v);
                }
                v.A.Filter.SetGains(left, right, post);
                v.B.Filter.SetGains(left, right, post);
            }

            // Playbacks the model has started that have no voice yet.
            foreach (var pb in State.Playbacks)
            {
                if (_stream?.Clip == null || server.GetState(pb) != AxAudioServer.PlaybackState.Playing || HasVoice(pb)) continue;
                var v = FreeVoice();
                v.Playback = pb;
                v.Stream = _stream;
                v.Paused = false;
                v.PausePending = false;
                v.Pitch = PitchScale;
                v.PassEndDsp = double.MaxValue;
                Prepare(v, v.A, Mathf.Clamp(_stream.ClipStartSample + (int)pb.StartFrame, 0, Math.Max(0, _stream.Clip.samples - 1)));
                v.A.Filter.SetGains(left, right, post);
                v.B.Filter.SetGains(left, right, post);
                v.A.Source.PlayScheduled(AudioSettings.dspTime);
                Reschedule(v);
            }
        }

        /// <summary>Sets a lane up to play the voice's stream from <paramref name="timeSamples"/> (not started).</summary>
        private void Prepare(Voice v, Lane lane, int timeSamples)
        {
            lane.Source.Stop();
            lane.Source.clip = v.Stream!.Clip;
            lane.Source.pitch = v.Pitch;
            lane.Source.loop = false;
            lane.Source.timeSamples = timeSamples;
            lane.Filter.ResetFade();
            float? ceiling = AxAudio.Buses.LimiterOnChain(Bus);
            // One limiter per lane: the two lanes run as separate filters on the audio thread, so they cannot share state.
            lane.Filter.SetLimiter(ceiling is float c ? new AxHardLimiter(AudioSettings.outputSampleRate, c) : null);
        }

        /// <summary>
        /// Schedules where lane A stops: the original's stream end for a one-shot sound; for a looping stream, the original's loop end,
        /// with lane B scheduled to start the next pass from the loop point at that same DSP time.
        /// </summary>
        private void Reschedule(Voice v)
        {
            if (v.Stream == null || v.Paused) return;
            double now = AudioSettings.dspTime;
            long played = v.A.Source.timeSamples - v.Stream.ClipStartSample;
            long left = Math.Max(0, v.Stream.Info.LengthFrames - played);
            double end = now + left / FramesPerSecond(v);
            v.A.Source.SetScheduledEndTime(end);
            if (!v.Stream.Loop || LoopFrames(v.Stream) <= 0) { v.PassEndDsp = double.MaxValue; return; }
            v.PassEndDsp = end;
            Prepare(v, v.B, v.Stream.ClipStartSample + (int)LoopStartFrame(v.Stream));
            v.B.Source.PlayScheduled(end);
        }

        /// <summary>Once lane A's pass has ended, swaps the lanes and schedules the pass after the next.</summary>
        private void AdvanceLoop(Voice v, double now)
        {
            if (v.Stream == null || v.Paused) return;
            double pass = LoopFrames(v.Stream) / FramesPerSecond(v);
            while (now >= v.PassEndDsp)
            {
                (v.A, v.B) = (v.B, v.A);
                v.PassEndDsp += pass;
                v.A.Source.SetScheduledEndTime(v.PassEndDsp);
                Prepare(v, v.B, v.Stream.ClipStartSample + (int)LoopStartFrame(v.Stream));
                v.B.Source.PlayScheduled(v.PassEndDsp);
            }
        }

        /// <summary>Source frames played per second of DSP time (the stream's rate times the pitch scale).</summary>
        private static double FramesPerSecond(Voice v) => v.Stream!.Info.SampleRate * (double)Math.Max(0.0001f, v.Pitch);

        /// <summary>Frames in one loop pass: from the loop point to the original's stream end.</summary>
        private static long LoopFrames(AxAudioStream s) => s.Info.LengthFrames - LoopStartFrame(s);

        /// <summary>
        /// Whether a voice's fade-out is over: both filters report the ramp done, or a lane is silent anyway, or the fade
        /// has run 0.1 s of real time (a filter that is not called again would otherwise hold the voice forever).
        /// </summary>
        private static bool FadeDone(Voice v) =>
            Time.realtimeSinceStartupAsDouble - v.FadeStartReal > 0.1
            || ((v.A.Filter.FadeDone || !v.A.Source.isPlaying) && (v.B.Filter.FadeDone || !v.B.Source.isPlaying));

        /// <summary>Stops both lanes and clears their fades, leaving the voice free.</summary>
        private static void StopLanes(Voice v)
        {
            v.A.Source.Stop();
            v.B.Source.Stop();
            v.A.Filter.ResetFade();
            v.B.Filter.ResetFade();
            v.PassEndDsp = double.MaxValue;
        }

        /// <summary>Where a loop restarts, in source frames (the original's seek: offsets past the end go to 0).</summary>
        private static long LoopStartFrame(AxAudioStream s) =>
            s.LoopOffset >= s.GetLength() ? 0 : (uint)(s.Info.SampleRate * s.LoopOffset);

        private bool HasVoice(AxAudioPlayback pb)
        {
            foreach (var v in _voices) if (ReferenceEquals(v.Playback, pb)) return true;
            return false;
        }

        /// <summary>A voice with no playback that is not fading out, or a new one (two lanes).</summary>
        private Voice FreeVoice()
        {
            foreach (var v in _voices) if (v.Playback == null && !v.Fading) return v;
            var voice = new Voice { A = NewLane(_voices.Count, "A"), B = NewLane(_voices.Count, "B"), PassEndDsp = double.MaxValue };
            _voices.Add(voice);
            return voice;
        }

        /// <summary>A child GameObject with a 2D AudioSource at volume 1 and the gain filter.</summary>
        private Lane NewLane(int index, string name)
        {
            var go = new GameObject("Voice" + index + name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 1f;
            src.dopplerLevel = 0f;
            return new Lane { Source = src, Filter = go.AddComponent<AxAudioVoiceFilter>() };
        }
    }

    /// <summary>
    /// The Unity twin of the original's <c>AudioStreamPlayer</c>: a non-positional sound (music, UI, voice lines). Its end
    /// check runs in the idle step, so <see cref="AxAudioStreamPlayerBase.Finished"/> comes in the frame after the
    /// mix that ended the sound.
    /// </summary>
    [AddComponentMenu("Wardline 2157/the original Audio Stream Player")]
    public sealed class AxAudioStreamPlayer : AxAudioStreamPlayerBase
    {
        /// <inheritdoc />
        protected override bool Physical => false;
    }

    /// <summary>
    /// The Unity twin of the original's <c>AudioStreamPlayer2D</c>: a sound at a place in the level, quieter with distance
    /// from the screen centre and panned by its screen position (the game has no <c>AudioListener2D</c>).
    /// </summary>
    /// <remarks>
    /// <see cref="AxAudioStreamPlayerBase.Play"/> only records the request: the sound starts in the player's next
    /// physics step, and until then <see cref="AxAudioStreamPlayerBase.Playing"/> is true and the position is the
    /// requested start, as in the original. The position is the GameObject's world position in game pixels
    /// (<see cref="PixelSpace"/>); <see cref="GlobalPositionSource"/> overrides it.
    /// </remarks>
    [AddComponentMenu("Wardline 2157/the original Audio Stream Player 2D")]
    public sealed class AxAudioStreamPlayer2D : AxAudioStreamPlayerBase
    {
        /// <summary><c>max_distance</c> in pixels (the original's default 2000).</summary>
        public float MaxDistance = 2000f;

        /// <summary><c>attenuation</c> exponent (the original's default 1).</summary>
        public float Attenuation = 1f;

        /// <summary><c>panning_strength</c> (the original's default 1).</summary>
        public float PanningStrength = 1f;

        /// <summary>Optional source of the global position in game pixels, for players on objects not placed by Unity transforms.</summary>
        public Func<Vector2>? GlobalPositionSource;

        /// <inheritdoc />
        protected override bool Physical => true;

        /// <summary>The player's global position in game pixels.</summary>
        public Vector2 AxGlobalPosition
        {
            get
            {
                if (GlobalPositionSource != null) return GlobalPositionSource();
                Vector3 p = transform.position;
                var g = PixelSpace.PointToPixels(p.x, p.y);
                return new Vector2(g.X, g.Y);
            }
        }

        /// <inheritdoc />
        internal override void PhysicsProcess() => State.InternalPhysicsProcess2D();

        /// <summary>The original's <c>_update_panning</c> against the main viewport's canvas transform and visible size.</summary>
        protected override (float left, float right) PlayerGains()
        {
            var vp = AxViewport.Main;
            var size = vp.VisibleSize;
            var canvas = vp.CanvasTransform;
            Vector2 g = AxGlobalPosition;
            var listener = canvas.AffineInverse().Xform(new GVector2(size.X * 0.5f, size.Y * 0.5f));
            var onScreen = canvas.Xform(new GVector2(g.x, g.y));
            return AxAudioPanning2D.Gains(g.x, g.y, listener.X, listener.Y, onScreen.X - size.X * 0.5f, size.X,
                MaxDistance, Attenuation, VolumeDb, PanningStrength);
        }
    }
}
