using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>
    /// The owner's listening check for the ported audio players (Phase 5 gap work, 2026-12-03). Every automated audio
    /// check compares timing against the original; this screen lets a person hear what timing cannot show. Open it from the
    /// Editor menu <c>Wardline 2157 &gt; Audio Listening Test</c>, which builds a scene with this component and enters Play
    /// Mode. Not used by the game.
    /// </summary>
    /// <remarks>
    /// Each button exercises one behaviour, and the on-screen text says what to listen for:
    /// <list type="bullet">
    /// <item>Music loop: the game's music loops from its start (<c>Global</c> sets <c>loop</c> on every MP3). "Jump
    /// near the loop" seeks to 4 s before the end, so the seam is heard at once: no gap, no click.</item>
    /// <item>Stop and pause fade: a voice line stopped or paused mid-word fades over one 512-frame mix step (about
    /// 11 ms), as in the original, rather than cutting with a click.</item>
    /// <item>Voice limiter: the same line at +12 dB (the voice gain table's cap) on the Voice bus, whose -1 dB hard
    /// limiter keeps it loud but undistorted.</item>
    /// <item>2D panning: a blade sound repeats while its player sweeps from the left edge of the screen to the right.</item>
    /// <item>Master volume: the settings menu's control (<see cref="AxAudio.SetBusVolumeDb"/> on bus 0).</item>
    /// </list>
    /// </remarks>
    [AddComponentMenu("Wardline 2157/Audio Listening Test")]
    public sealed class AudioListeningTest : MonoBehaviour
    {
        private const string Music = "app://assets/audio/Street_Level_Siege.mp3";
        private const string VoiceLine = "app://assets/audio/english/m03.fragment3.mp3";
        private const string Blade = "app://assets/audio/sfx/blade_dash.wav";

        private AxAudioStreamPlayer _music = null!, _voice = null!;
        private AxAudioStreamPlayer2D _panned = null!;
        private AxAudioStream? _musicStream;
        private bool _sweeping;
        private float _sweepTime, _nextBlade;
        private float _masterDb;
        private string _note = "Pick a test. Use headphones for the panning test.";

        /// <summary>Creates the three players (configured before they are enabled, as the original sets properties before add_child).</summary>
        private void Awake()
        {
            AxAudio.DriveFromUpdate = true;
            AxAudio.Audible = true;
            _musicStream = AxAudioStream.Load(Music);
            if (_musicStream != null) _musicStream.Loop = true;   // as Global's load_mp3_stream does
            _music = MakePlayer<AxAudioStreamPlayer>("Music", _musicStream, "Music");
            _voice = MakePlayer<AxAudioStreamPlayer>("Voice", AxAudioStream.Load(VoiceLine), "Voice");
            _panned = MakePlayer<AxAudioStreamPlayer2D>("Panned", AxAudioStream.Load(Blade), "SFX");
            _panned.GlobalPositionSource = () =>
            {
                var size = AxViewport.Main.VisibleSize;
                float t = Mathf.PingPong(_sweepTime / 3f, 1f);   // 3 s from edge to edge
                return new Vector2(t * size.X, size.Y * 0.5f);
            };
        }

        /// <summary>A disabled child with a player of type <typeparamref name="T"/>, then enabled once configured.</summary>
        private T MakePlayer<T>(string name, AxAudioStream? stream, string bus) where T : AxAudioStreamPlayerBase
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            var p = go.AddComponent<T>();
            p.Stream = stream;
            p.Bus = bus;
            go.SetActive(true);
            return p;
        }

        /// <summary>Moves the panning sweep along and repeats its sound twice a second.</summary>
        private void Update()
        {
            if (!_sweeping) return;
            _sweepTime += Time.deltaTime;
            if (Time.time >= _nextBlade)
            {
                _panned.Play();
                _nextBlade = Time.time + 0.5f;
            }
        }

        /// <summary>The buttons and what to listen for (IMGUI: a test tool, not game UI).</summary>
        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(20, 20, 640, 600), GUI.skin.box);
            GUILayout.Label("Wardline 2157 audio listening test");

            GUILayout.Label("Music loop (Street_Level_Siege, loops from its start)");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Play music")) { _music.Play(); _note = "Music plays."; }
            if (GUILayout.Button("Jump near the loop") && _musicStream != null)
            {
                if (!_music.Playing) _music.Play();
                _music.Seek((float)_musicStream.GetLength() - 4f);
                _note = "In 4 s the track wraps to its start. Listen for a gap or click at the seam: there should be none.";
            }
            if (GUILayout.Button("Stop music")) { _music.Stop(); _note = "The music should end with a very short fade, no click."; }
            GUILayout.EndHorizontal();

            GUILayout.Label("Stop and pause fade (voice line)");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Play line")) { _voice.VolumeDb = 0f; _voice.Play(); _note = "Stop or pause it mid-word."; }
            if (GUILayout.Button("Stop now")) { _voice.Stop(); _note = "The line should stop cleanly, with no click."; }
            if (GUILayout.Button(_voice.StreamPaused ? "Resume" : "Pause"))
            {
                _voice.StreamPaused = !_voice.StreamPaused;
                _note = _voice.StreamPaused ? "Paused: should fade without a click." : "Resumed from the same word.";
            }
            GUILayout.EndHorizontal();

            GUILayout.Label("Voice limiter");
            if (GUILayout.Button("Play line at +12 dB (Voice bus limiter)"))
            {
                _voice.VolumeDb = 12f;
                _voice.Play();
                _note = "Much louder than the plain line, but it should not crackle or distort.";
            }

            GUILayout.Label("2D panning (headphones)");
            if (GUILayout.Button(_sweeping ? "Stop the sweep" : "Sweep a sound left to right"))
            {
                _sweeping = !_sweeping;
                _sweepTime = 0f;
                _note = _sweeping ? "The blade sound should move smoothly between your left and right ear." : "Sweep stopped.";
            }

            GUILayout.Label($"Master volume: {_masterDb:0} dB");
            float db = GUILayout.HorizontalSlider(_masterDb, -40f, 0f);
            if (!Mathf.Approximately(db, _masterDb))
            {
                _masterDb = db;
                AxAudio.SetBusVolumeDb(0, db);
            }

            GUILayout.Space(10);
            GUILayout.Label(_note);
            GUILayout.EndArea();
        }

        /// <summary>Puts the loop flag and the master volume back (the stream is shared with any other user of the cache).</summary>
        private void OnDestroy()
        {
            if (_musicStream != null) _musicStream.Loop = false;
            AxAudio.SetBusVolumeDb(0, 0f);
        }
    }
}
