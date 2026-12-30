using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Wardline;

/// <summary>
/// Push-to-talk voice: records while the player holds the button, checks the clip on this computer and only
/// then sends it to the partner through the voice room. Three refused clips turn voice off for this game.
/// </summary>
public partial class VoiceChat : Node
{
    private const string Bus = "VoiceCapture";
    private const double LongestSeconds = 8;
    private const int Frame = 480;
    private const int Strikes = 3;

    /// <summary>The room clips are sent through.</summary>
    public IVoiceRoom Room;

    /// <summary>Why a clip may not be sent, or null; runs off the main thread.</summary>
    public Func<short[], int, string> Check = VoiceCheck.Refusal;

    /// <summary>Shows a notice to the player.</summary>
    public Action<string> Say = _ => { };

    /// <summary>True while in a room with the partner.</summary>
    public bool Active { get; private set; }

    /// <summary>True while the talk button is held.</summary>
    public bool Talking => _microphone != null;

    private readonly Queue<short[]> _outgoing = new();
    private readonly List<Vector2> _recorded = new();
    private AudioStreamPlayer _microphone;
    private AudioEffectCapture _capture;
    private double _owed;
    private int _round, _refused;
    private bool _checking;

    /// <summary>
    /// Makes a room (null id) or joins the partner's. Returns the new room's id for the partner, or null.
    /// </summary>
    public async Task<string> Enter(string id)
    {
        Leave();
        int round = _round;
        string made = id == null ? await Room.HostAsync() : null;
        bool entered = id == null ? made != null : await Room.JoinAsync(id);
        if (round != _round || !IsInsideTree())
        {
            // Voice was stopped while this was under way.
            if (entered)
                Room.Leave();
            return null;
        }
        Active = entered;
        Say(entered ? "Voice is on. Hold V or the talk button to speak." : "Voice could not connect.");
        return made;
    }

    /// <summary>Leaves the room and drops anything not yet sent.</summary>
    public void Leave()
    {
        _round++;
        StopRecording();
        _outgoing.Clear();
        if (Active)
            Room.Leave();
        Active = false;
    }

    /// <summary>Starts recording from the microphone.</summary>
    public void StartTalking()
    {
        if (!Active || Talking || _checking || _refused >= Strikes)
            return;
        int bus = AudioServer.GetBusIndex(Bus);
        if (bus < 0)
        {
            AudioServer.AddBus();
            bus = AudioServer.BusCount - 1;
            AudioServer.SetBusName(bus, Bus);
            // Silent rather than muted, so the capture still gets the sound.
            AudioServer.SetBusVolumeDb(bus, -80);
            AudioServer.AddBusEffect(bus, new AudioEffectCapture { BufferLength = 0.5f });
        }
        _capture = (AudioEffectCapture)AudioServer.GetBusEffect(bus, 0);
        _capture.ClearBuffer();
        _recorded.Clear();
        _microphone = new AudioStreamPlayer { Stream = new AudioStreamMicrophone(), Bus = Bus };
        AddChild(_microphone);
        _microphone.Play();
    }

    /// <summary>Ends the recording and checks it.</summary>
    public void StopTalking()
    {
        if (!Talking)
            return;
        Collect();
        StopRecording();
        var samples = new short[_recorded.Count];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = (short)(Mathf.Clamp((_recorded[i].X + _recorded[i].Y) / 2, -1, 1) * short.MaxValue);
        _ = Submit(samples, (int)AudioServer.GetMixRate());
    }

    /// <summary>Checks a clip and, if it passes and voice is still on, queues it for the partner.</summary>
    public async Task Submit(short[] samples, int rate)
    {
        if (!Active || _checking || _refused >= Strikes || samples.Length < rate / 4)
            return;
        _checking = true;
        int round = _round;
        Say("Checking...");
        string refusal = await Task.Run(() => Check(samples, rate));
        _checking = false;
        if (!IsInstanceValid(this) || !IsInsideTree() || round != _round)
            return;
        if (refusal != null)
        {
            Say(++_refused >= Strikes ? refusal + " Your voice is now off for this game." : refusal);
            return;
        }
        short[] resampled = Resample(samples, rate);
        for (int at = 0; at < resampled.Length; at += Frame)
        {
            var frame = new short[Frame];
            Array.Copy(resampled, at, frame, 0, Math.Min(Frame, resampled.Length - at));
            _outgoing.Enqueue(frame);
        }
        Say("Voice message sent.");
    }

    /// <summary>The clip at 48 kHz, which the room takes.</summary>
    private static short[] Resample(short[] samples, int rate)
    {
        if (rate == 48000)
            return samples;
        var result = new short[(int)((long)samples.Length * 48000 / rate)];
        for (int i = 0; i < result.Length; i++)
        {
            double at = (double)i * rate / 48000;
            int first = (int)at, next = Math.Min(first + 1, samples.Length - 1);
            result[i] = (short)(samples[first] + (samples[next] - samples[first]) * (at - first));
        }
        return result;
    }

    /// <summary>Takes what the microphone has delivered, up to the longest clip.</summary>
    private void Collect()
    {
        int waiting = _capture.GetFramesAvailable();
        if (waiting > 0 && _recorded.Count < LongestSeconds * AudioServer.GetMixRate())
            _recorded.AddRange(_capture.GetBuffer(waiting));
    }

    /// <summary>Closes the microphone.</summary>
    private void StopRecording()
    {
        _microphone?.QueueFree();
        _microphone = null;
    }

    /// <summary>Records while talking, and sends queued sound at the speed it plays.</summary>
    public override void _Process(double delta)
    {
        if (Talking)
            Collect();
        if (_outgoing.Count == 0)
        {
            _owed = 0;
            return;
        }
        for (_owed += delta / 0.01; _owed >= 1 && _outgoing.Count > 0; _owed--)
            if (Room.Send(_outgoing.Peek()))
                _outgoing.Dequeue();
            else
                break;
        _owed = Math.Min(_owed, 5);
    }

    /// <summary>Leaves the room with the game.</summary>
    public override void _ExitTree() => Leave();
}
