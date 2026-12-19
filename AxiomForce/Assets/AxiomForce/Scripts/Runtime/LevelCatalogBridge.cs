using System;
using System.Threading.Tasks;

namespace AxiomForce
{
    /// <summary>Mission selection and saved world entrance routing for the Unity front end.</summary>
    public sealed class LevelCatalogBridge
    {
        private bool _entranceSelectionPending;

        /// <summary>Number of playable missions.</summary>
        public int Count() => LevelCatalog.Count;

        /// <summary>Game scene for a clamped mission number.</summary>
        public string ScenePath(int number) => LevelCatalog.ScenePath(number);

        /// <summary>Display title for a clamped mission number.</summary>
        public string Title(int number) => LevelCatalog.Get(number).Title;

        /// <summary>Rebuilds the squad for a mission and syncs Unity's global state.</summary>
        public void PrepareMission(int number) => CampaignProgress.PrepareMission(number);

        /// <summary>Adds the operative to the live squad and returns whether it was newly granted.</summary>
        public bool UnlockOperative(string name) => OperativeRoster.Current.Unlock(name);

        /// <summary>Reports whether the operative has joined the live squad.</summary>
        public bool IsOperativeUnlocked(string name) => OperativeRoster.Current.IsUnlocked(name);

        /// <summary>Returns the active operative's display name.</summary>
        public string ActiveOperative() => OperativeRoster.Current.Active;

        /// <summary>Returns the number of operatives currently unlocked.</summary>
        public int UnlockedCount() => OperativeRoster.Current.Unlocked.Count;

        /// <summary>
        /// Resolves an unlocked mission card to its entry scene or saves its world waypoint before returning the world scene.
        /// A null path means no transition. A store exception lets the owning menu present a retry.
        /// </summary>
        public async Task<string?> SelectEntranceAsync(int mission)
        {
            int progress = Global.Instance?.UnlockedLevels ?? 1;
            if (_entranceSelectionPending || mission < 1 || mission > progress || mission > LevelCatalog.Count)
                return null;
            if (progress == 1 && mission == 1)
            {
                PrepareMission(1);
                return WorldMissionRouting.LaunchPath(1);
            }

            var sessions = SessionManager.Instance;
            long? account = sessions?.AccountGeneration;
            int slot = sessions?.CurrentSessionId ?? -1;
            if (sessions == null || slot <= 0) return WorldCatalog.Scene;
            var store = sessions.ActiveStore;
            _entranceSelectionPending = true;
            try
            {
                await WorldStorage.SaveMissionEntranceAsync(slot, mission, progress, store);
                return IsSelectionCurrent() ? WorldCatalog.Scene : null;
            }
            catch (Exception error) when ((error is SaveStoreException or InvalidOperationException) && !IsSelectionCurrent())
            {
                return null;
            }
            finally
            {
                _entranceSelectionPending = false;
            }

            // The selected slot and identity must both still match before a transition or save.
            bool IsSelectionCurrent() => !account.HasValue || (sessions != null &&
                sessions.AccountGeneration == account.Value && sessions.CurrentSessionId == slot);
        }

        /// <summary>
        /// The side missions the "Side missions" list should offer for the selected campaign slot, or an empty list
        /// when there is no campaign (preview play) or no Los Angeles record yet. A store exception lets the menu present a retry.
        /// </summary>
        public async Task<System.Collections.Generic.IReadOnlyList<SideMissionEntry>> LoadSideMissionsAsync()
        {
            var sessions = SessionManager.Instance;
            int slot = sessions?.CurrentSessionId ?? -1;
            if (sessions == null || slot <= 0) return System.Array.Empty<SideMissionEntry>();
            var (home, records) = await WorldStorage.LoadAllRecordsAsync(slot, sessions.ActiveStore);
            return SideMissionList.Entries(home, name => OperativeRoster.Current.IsUnlocked(name), city => records.TryGetValue(city, out var record) ? record : null);
        }

        /// <summary>
        /// Prepares a side mission launched from the list: saves which city the world resumes in, then returns the
        /// operation's scene. A null path means no transition (the selection went stale). Rebuilds the squad for the
        /// player's progress so the operation starts with the right operatives.
        /// </summary>
        public async Task<string?> SelectSideMissionAsync(SideMissionEntry entry)
        {
            var sessions = SessionManager.Instance;
            long? account = sessions?.AccountGeneration;
            int slot = sessions?.CurrentSessionId ?? -1;
            if (sessions == null || slot <= 0) return null;
            await WorldStorage.SelectCityForOperationAsync(slot, entry.City, sessions.ActiveStore);
            if (account.HasValue && (sessions.AccountGeneration != account.Value || sessions.CurrentSessionId != slot)) return null;
            PrepareMission(System.Math.Max(1, Global.Instance?.UnlockedLevels ?? 1));
            return entry.Operation.ScenePath;
        }
    }
}
