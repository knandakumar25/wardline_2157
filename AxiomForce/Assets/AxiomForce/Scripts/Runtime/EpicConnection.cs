#nullable enable
using System;
using System.Threading.Tasks;

namespace AxiomForce
{
    /// <summary>
    /// Starts the optional, silent connection to Epic Online Services once the local saves have loaded. The connection
    /// carries no save data and nothing in the game waits for it. This class has no reference to the EOS plugin, so it
    /// compiles when the plugin is absent.
    /// </summary>
    internal static class EpicConnection
    {
        /// <summary>
        /// Signs in to Epic and answers whether it worked. Set by the optional <c>AxiomForce.Eos</c> assembly, and left
        /// null when that assembly is not compiled.
        /// </summary>
        internal static Func<Task<bool>>? Connector { get; set; }

        /// <summary>
        /// Arranges for <paramref name="connect"/> to run once, after <paramref name="session"/> first has its saves.
        /// </summary>
        /// <param name="session">The session whose saves must be loaded first.</param>
        /// <param name="connect">The sign-in to run, or null when this run must not contact Epic.</param>
        /// <param name="timeout">How long to wait for an answer before treating the attempt as failed.</param>
        internal static void StartAfterSaves(SessionManager session, Func<Task<bool>>? connect, TimeSpan timeout)
        {
            if (connect == null) return;
            if (session.AccountReady)
            {
                _ = ConnectAsync(connect, timeout);
                return;
            }

            // Unsubscribes on the first successful load, so later reloads of the saves do not sign in again.
            void OnLoaded(bool loaded)
            {
                if (!loaded) return;
                session.AccountLoaded -= OnLoaded;
                _ = ConnectAsync(connect, timeout);
            }
            session.AccountLoaded += OnLoaded;
        }

        /// <summary>
        /// Runs one sign-in attempt. Every failure ends here as a log line: being offline is normal for this game, so
        /// it is not reported as a warning or an error.
        /// </summary>
        private static async Task ConnectAsync(Func<Task<bool>> connect, TimeSpan timeout)
        {
            // Return to the caller first, so SDK start-up does not run inside the save-loaded event.
            await Task.Yield();
            string problem;
            try
            {
                Task<bool> attempt = connect();
                if (await Task.WhenAny(attempt, Task.Delay(timeout)) != attempt) problem = "no answer";
                else if (await attempt) return;
                else problem = "sign-in failed";
            }
            catch (Exception error)
            {
                problem = error.Message;
            }
            UnityEngine.Debug.Log("Epic services are unavailable (" + problem + "). The game continues with local saves.");
        }
    }
}
