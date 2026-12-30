using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Epic.OnlineServices;
using Epic.OnlineServices.Platform;
using Godot;
using Path = System.IO.Path;

namespace Wardline;

/// <summary>
/// Owns the one Epic Online Services platform handle of Epic's C# SDK: loads the native library,
/// creates the platform, ticks it and releases it. Every SDK call and callback happens on the main
/// thread. The overlay is disabled: the game does not use it.
/// </summary>
public sealed class EosPlatform
{
    private static bool _libraryLoaded;
    private static bool _initialized;

    /// <summary>The SDK handle, or null before <see cref="Create"/> and after <see cref="Release"/>.</summary>
    public PlatformInterface Handle { get; private set; }

    /// <summary>
    /// Loads Epic's library for this system (<see cref="Library.NAME"/>) from beside the game (an export),
    /// the app's Frameworks folder (iOS) or the build output (the editor, where assemblies are loaded from
    /// memory), and points Epic's bindings at what was loaded. Returns false when it cannot be found. On
    /// Android there is nothing to do: the startup plugin (addons/eos_android) loaded it before the game started.
    /// </summary>
    internal static bool LoadLibrary()
    {
        if (_libraryLoaded || OS.HasFeature("android"))
            return true;
        string beside = Path.GetDirectoryName(OS.GetExecutablePath());
        string[] folders =
        {
            AppContext.BaseDirectory,
            beside,
            beside == null ? null : Path.Combine(beside, "Frameworks"),
            ProjectSettings.GlobalizePath("res://.godot/mono/temp/bin/Debug"),
        };
        foreach (string folder in folders)
        {
            if (string.IsNullOrEmpty(folder) || !NativeLibrary.TryLoad(Path.Combine(folder, Library.NAME), out IntPtr loaded))
                continue;
            // Outside Windows, loading by full path does not make a later load by name find the same library.
            NativeLibrary.SetDllImportResolver(typeof(EosPlatform).Assembly, (name, _, _) => name == Library.NAME ? loaded : IntPtr.Zero);
            return _libraryLoaded = true;
        }
        return false;
    }

    /// <summary>
    /// Creates the platform from the values of eos_config.cfg. <paramref name="encryptionKey"/> may be
    /// empty, which turns cloud saves off. Returns false, leaving the game offline, on any failure.
    /// </summary>
    public bool Create(System.Collections.Generic.IReadOnlyDictionary<string, string> config, string encryptionKey)
    {
        if (Handle != null)
            return true;
        if (!LoadLibrary())
        {
            GD.Print("EOS: the SDK is not available here, playing offline.");
            return false;
        }
        if (!_initialized)
        {
            Result started = InitializeSdk();
            if (started is not (Result.Success or Result.AlreadyConfigured))
            {
                GD.Print($"EOS: could not start ({started}), playing offline.");
                return false;
            }
            _initialized = true;
        }
        var options = new Options
        {
            ProductId = config["product_id"],
            SandboxId = config["sandbox_id"],
            DeploymentId = config["deployment_id"],
            ClientCredentials = new ClientCredentials { ClientId = config["client_id"], ClientSecret = config["client_secret"] },
            Flags = PlatformFlags.DisableOverlay,
            CacheDirectory = ProjectSettings.GlobalizePath("user://eosg-cache"),
        };
        if (encryptionKey.Length > 0)
            options.EncryptionKey = encryptionKey;
        Handle = CreateWithVoice(options);
        if (Handle == null)
            GD.Print("EOS: the platform was not created, playing offline.");
        return Handle != null;
    }

    /// <summary>
    /// Creates the platform with Epic's voice component, which online voice needs. Windows takes its own options
    /// type and the path of the XAudio library shipped with the SDK. Phones have no voice.
    /// </summary>
    private static PlatformInterface CreateWithVoice(Options options)
    {
#if EOS_PLATFORM_WINDOWS_64
        string audio = new[] { AppContext.BaseDirectory, Path.GetDirectoryName(OS.GetExecutablePath()),
                ProjectSettings.GlobalizePath("res://.godot/mono/temp/bin/Debug") }
            .Where(folder => !string.IsNullOrEmpty(folder))
            .Select(folder => Path.Combine(folder, "xaudio2_9redist.dll"))
            .FirstOrDefault(File.Exists);
        var windows = new Epic.OnlineServices.Platform.WindowsOptions
        {
            ProductId = options.ProductId, SandboxId = options.SandboxId, DeploymentId = options.DeploymentId,
            ClientCredentials = options.ClientCredentials, Flags = options.Flags,
            CacheDirectory = options.CacheDirectory, EncryptionKey = options.EncryptionKey,
        };
        if (audio != null)
            windows.RTCOptions = new WindowsRTCOptions
            {
                PlatformSpecificOptions = new WindowsRTCOptionsPlatformSpecificOptions { XAudio29DllPath = audio },
            };
        return PlatformInterface.Create(ref windows);
#else
#if !__ANDROID__ && !__IOS__
        options.RTCOptions = new RTCOptions();
#endif
        return PlatformInterface.Create(ref options);
#endif
    }

    /// <summary>
    /// Initializes the SDK with the game's name. Android has its own options type; its directories are
    /// left to the SDK's defaults.
    /// </summary>
    private static Result InitializeSdk()
    {
#if __ANDROID__
        var options = new AndroidInitializeOptions
#else
        var options = new InitializeOptions
#endif
        {
            ProductName = ProjectSettings.GetSetting("application/config/name", "Wardline 2157").AsString(),
            ProductVersion = "1.0",
        };
        return PlatformInterface.Initialize(ref options);
    }

    /// <summary>Runs pending SDK work and callbacks; call once a frame.</summary>
    public void Tick() => Handle?.Tick();

    /// <summary>Releases the platform and shuts the SDK down. Call once, when the game closes.</summary>
    public void Release()
    {
        Handle?.Release();
        Handle = null;
        if (_initialized)
            PlatformInterface.Shutdown();
        _initialized = false;
    }

    /// <summary>
    /// Turns an SDK call with a completion callback into a task. <paramref name="start"/> receives the
    /// function that the callback calls with its result.
    /// <para>
    /// SDK callbacks run inside <see cref="Tick"/>. The awaiting code must resume after Tick has
    /// returned, never inside it: releasing the platform from inside Tick crashes the process.
    /// </para>
    /// </summary>
    public static Task<T> Await<T>(Action<Action<T>> start)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        start(value => done.TrySetResult(value));
        return done.Task;
    }
}
