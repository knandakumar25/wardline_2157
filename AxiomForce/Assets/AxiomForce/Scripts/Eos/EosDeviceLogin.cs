#nullable disable
using System.IO;
using System.Threading.Tasks;
using Epic.OnlineServices;
using Epic.OnlineServices.Connect;
using PlayEveryWare.EpicOnlineServices;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AxiomForce
{
    /// <summary>
    /// Signs in to EOS Connect with an anonymous id tied to this device, with no screen and no Epic account. This is
    /// the game's only use of EOS: it reads and writes no saves, files, stats or presence. The assembly exists only
    /// when the EOS plugin is installed and not switched off. Call on Unity's thread.
    /// </summary>
    internal static class EosDeviceLogin
    {
        /// <summary>The plugin's settings file for the system the game runs on.</summary>
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
        private const string ConfigFile = "eos_macos_config.json";
#elif UNITY_EDITOR_LINUX || UNITY_STANDALONE_LINUX
        private const string ConfigFile = "eos_linux_config.json";
#elif UNITY_IOS && !UNITY_EDITOR
        private const string ConfigFile = "eos_ios_config.json";
#elif UNITY_ANDROID && !UNITY_EDITOR
        private const string ConfigFile = "eos_android_config.json";
#else
        private const string ConfigFile = "eos_windows_config.json";
#endif

        /// <summary>
        /// EOS requires a device description when it creates the id. A fixed word is sent so that the real hardware
        /// model is not.
        /// </summary>
        private const string DeviceModel = "Device";

        /// <summary>Offers this sign-in to the game before the first scene loads, when the settings were shipped.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => EpicConnection.Connector = Configured() ? SignInAsync : null;

        /// <summary>Whether the settings file exists. Only its presence is checked; it is never read here.</summary>
        private static bool Configured()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            // StreamingAssets sit inside the Android package, where File cannot look. A missing
            // settings file then shows up as a failed sign-in.
            return true;
#else
            return File.Exists(Path.Combine(Application.streamingAssetsPath, "EOS", ConfigFile));
#endif
        }

        /// <summary>
        /// Starts the SDK and signs in with this device's id, creating the id and its game user the first time. The
        /// plugin's manager ticks the SDK and shuts it down when the game quits. The caller applies the timeout.
        /// </summary>
        /// <returns>True when EOS accepted the sign-in.</returns>
        private static async Task<bool> SignInAsync()
        {
            if (Object.FindAnyObjectByType<EOSManager>() == null)
                new GameObject("EOS").AddComponent<EOSManager>();

            var made = new TaskCompletionSource<Result>();
            var device = new CreateDeviceIdOptions { DeviceModel = DeviceModel };
            EOSManager.Instance.GetEOSPlatformInterface().GetConnectInterface().CreateDeviceId(ref device, null,
                (ref CreateDeviceIdCallbackInfo info) => made.TrySetResult(info.ResultCode));
            Result result = await made.Task;
            // This device already having an id is the normal case after the first time.
            if (result != Result.Success && result != Result.DuplicateNotAllowed)
                return false;

            var signedIn = new TaskCompletionSource<bool>();
            var login = new LoginOptions
            {
                Credentials = new Credentials { Type = ExternalCredentialType.DeviceidAccessToken },
                UserLoginInfo = new UserLoginInfo { DisplayName = "Player" }
            };
            EOSManager.Instance.StartConnectLoginWithOptions(login, info =>
            {
                if (info.ResultCode == Result.InvalidUser)
                    EOSManager.Instance.CreateConnectUserWithContinuanceToken(info.ContinuanceToken,
                        created => signedIn.TrySetResult(created.ResultCode == Result.Success));
                else
                    signedIn.TrySetResult(info.ResultCode == Result.Success);
            });
            return await signedIn.Task;
        }
    }
}
