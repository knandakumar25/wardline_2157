using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Godot;
using Path = System.IO.Path;

namespace Wardline;

/// <summary>
/// Turns a recorded clip into words on this computer (Vosk, small English model) and applies the chat rules,
/// so no other service receives it for checking. It is a filter, not a guarantee: it mishears, it only knows
/// English (other speech may come out as harmless English words) and a modified game could skip it.
/// </summary>
public static class VoiceCheck
{
    /// <summary>The model, unpacked by tools/setup_voice_model.py; not in Git.</summary>
    private const string ModelFolder = "res://thirdparty/vosk/model";

    /// <summary>The least average certainty of the words for a clip to count as understood. Not tuned on real voices.</summary>
    private const double Certainty = 0.6;

#if !__ANDROID__ && !__IOS__
    private static Vosk.Model _model;
    private static bool _resolved;
    private static readonly object Loading = new();

    /// <summary>True when speech can be checked here; loads the model the first time.</summary>
    public static bool Available()
    {
        lock (Loading)
        {
            if (_model != null)
                return true;
            string folder = ProjectSettings.GlobalizePath(ModelFolder);
            if (!Directory.Exists(Path.Combine(folder, "am")))
                return false;
            try
            {
                Resolve();
                Vosk.Vosk.SetLogLevel(-1);
                _model = new Vosk.Model(folder);
            }
            catch (Exception error) when (error is DllNotFoundException or TypeInitializationException or BadImageFormatException)
            {
                GD.PushError($"Online: speech cannot be checked here: {error.Message}");
            }
            return _model != null;
        }
    }

    /// <summary>The editor loads assemblies from memory, so the native library is found by its full path.</summary>
    private static void Resolve()
    {
        if (_resolved)
            return;
        _resolved = true;
        string file = OS.GetName() switch { "Windows" => "libvosk.dll", "macOS" => "libvosk.dylib", _ => "libvosk.so" };
        foreach (string folder in new[] { AppContext.BaseDirectory, Path.GetDirectoryName(OS.GetExecutablePath()),
            ProjectSettings.GlobalizePath("res://.godot/mono/temp/bin/Debug") })
        {
            if (string.IsNullOrEmpty(folder) || !NativeLibrary.TryLoad(Path.Combine(folder, file), out IntPtr loaded))
                continue;
            NativeLibrary.SetDllImportResolver(typeof(Vosk.Model).Assembly, (name, _, _) => name == "libvosk" ? loaded : IntPtr.Zero);
            return;
        }
    }

    /// <summary>
    /// Why a clip may not be sent, or null when it may. A clip that cannot be understood is refused, as it cannot
    /// be checked. Takes about as long as the clip, so call it off the main thread.
    /// </summary>
    public static string Refusal(short[] samples, int rate)
    {
        const string unclear = "Could not make that out, so it was not sent.";
        if (!Available())
            return "Speech cannot be checked, so it was not sent.";
        using var listener = new Vosk.VoskRecognizer(_model, rate);
        listener.SetWords(true);
        var words = new System.Collections.Generic.List<(string Word, double Sure)>();
        // Results come in pieces, one at each pause.
        void Take(string json)
        {
            using JsonDocument reply = JsonDocument.Parse(json);
            if (reply.RootElement.TryGetProperty("result", out JsonElement found))
                foreach (JsonElement word in found.EnumerateArray())
                    words.Add((word.GetProperty("word").GetString(), word.GetProperty("conf").GetDouble()));
        }
        for (int at = 0; at < samples.Length; at += rate / 4)
        {
            short[] piece = samples.AsSpan(at, Math.Min(rate / 4, samples.Length - at)).ToArray();
            if (listener.AcceptWaveform(piece, piece.Length))
                Take(listener.Result());
        }
        Take(listener.FinalResult());
        if (words.Count == 0 || words.Average(word => word.Sure) < Certainty)
            return unclear;
        return ChatRules.Broken(string.Join(' ', words.Select(word => word.Word)));
    }
#else
    /// <summary>Phones have no speech check yet, so no voice.</summary>
    public static bool Available() => false;

    /// <summary>Nothing is sent from a phone.</summary>
    public static string Refusal(short[] samples, int rate) => "Speech cannot be checked, so it was not sent.";
#endif
}
