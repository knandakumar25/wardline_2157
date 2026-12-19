#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// The "Side missions" list on the mission select screen. A button in the screen's lower-right corner opens a panel
    /// listing every optional operation the player can start (see <see cref="SideMissionList"/>). Choosing a row saves
    /// which city the world resumes in, then loads the operation's level; finishing it returns to the open world.
    /// Built in code, like the screen's other dialogs, so the authored mission prefab stays unchanged.
    /// </summary>
    internal static class FrontEndSideMissions
    {
        /// <summary>
        /// Adds the opener button to the mission select screen.
        /// </summary>
        /// <param name="screen">The mission select screen that owns the button and the panel.</param>
        /// <param name="catalog">Loads the list and prepares the chosen launch.</param>
        /// <param name="isBusy">True while a mission card is being launched; the opener then does nothing.</param>
        internal static void Bind(FrontEndScreen screen, LevelCatalogBridge catalog, Func<bool> isBusy)
        {
            var open = FrontEndMenuWidgets.Button(screen.transform, "SideMissionsButton", FrontEndSelectors.Text("Side missions"),
                () => { if (!isBusy()) Open(screen, catalog); }, 280, 52);
            var rect = (RectTransform)open.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1, 0);
            rect.pivot = new Vector2(1, 0);
            rect.anchoredPosition = new Vector2(-40, 40);
            rect.sizeDelta = new Vector2(280, 52);
            UISoundManager.AutoWireButtons(open.transform);
        }

        /// <summary>
        /// Loads the list asynchronously and shows it as a modal panel. A save-read failure shows the panel with a
        /// retry message instead of leaving the screen unresponsive.
        /// </summary>
        private static async void Open(FrontEndScreen screen, LevelCatalogBridge catalog)
        {
            IReadOnlyList<SideMissionEntry> entries;
            string? error = null;
            try { entries = await catalog.LoadSideMissionsAsync(); }
            catch (Exception failure) when (failure is SaveStoreException or InvalidOperationException)
            {
                entries = Array.Empty<SideMissionEntry>();
                error = "Save failed. Retry to continue.";
            }
            if (screen == null || !screen.gameObject.activeInHierarchy) return;
            Show(screen, catalog, entries, error);
        }

        /// <summary>Builds the modal panel: a title, one button row per mission (or an empty-state line) and Close.</summary>
        private static void Show(FrontEndScreen screen, LevelCatalogBridge catalog, IReadOnlyList<SideMissionEntry> entries, string? error)
        {
            // Remembered first so Close can restore the screen's own Back route.
            var previousBack = screen.Back;
            var overlay = FrontEndMenuWidgets.Rect(screen.transform, "SideMissionsPanel");
            FrontEndSelectors.TopRect(overlay, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            overlay.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .6f);

            var panel = FrontEndMenuWidgets.Rect(overlay, "Panel");
            var centre = Vector2.one * .5f;
            FrontEndSelectors.TopRect(panel, centre, centre, new Vector2(-520, -400), new Vector2(520, 400));
            panel.gameObject.AddComponent<Image>().color = new Color(.12f, .13f, .16f, .96f);

            var title = FrontEndMenuWidgets.Label(panel, "Title", FrontEndSelectors.Text("Side missions"), 34, FrontEndMenuWidgets.Cyan,
                TextAlignmentOptions.Center);
            FrontEndSelectors.TopRect(title.rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(20, -70), new Vector2(-20, -14));

            var list = FrontEndMenuWidgets.Rect(panel, "Rows");
            FrontEndSelectors.TopRect(list, Vector2.zero, Vector2.one, new Vector2(24, 84), new Vector2(-24, -84));
            var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            Button? first = null;
            bool launching = false;
            if (error != null || entries.Count == 0)
            {
                string message = error ?? "No side missions yet. Finish Mission 1 and visit the open world.";
                var empty = FrontEndMenuWidgets.Label(list, "Empty", FrontEndSelectors.Text(message), 24, Color.white, TextAlignmentOptions.Center);
                empty.gameObject.AddComponent<LayoutElement>().minHeight = 80;
            }
            foreach (var entry in entries)
            {
                var item = entry;
                string state = item.Clears > 0 ? $"{FrontEndSelectors.Text("Cleared")} x{item.Clears}"
                    : $"{FrontEndSelectors.Text("New")}  +{item.Operation.FirstClearSparks} {FrontEndSelectors.Text("Sparks")}";
                string text = $"{FrontEndSelectors.Text(item.Operation.Name)}  -  {FrontEndSelectors.Text(item.City.DisplayName)}   [{state}]";
                var row = FrontEndMenuWidgets.Button(list, "Row_" + item.Operation.Id, text, () => Launch(item), 0, 38);
                first ??= row;
            }

            var close = FrontEndMenuWidgets.Button(panel, "Close", FrontEndSelectors.Text("Close"), Close, 160, 44);
            FrontEndSelectors.TopRect((RectTransform)close.transform, new Vector2(.5f, 0), new Vector2(.5f, 0),
                new Vector2(-80, 20), new Vector2(80, 64));
            UISoundManager.AutoWireButtons(panel);

            screen.Back = Close;
            screen.SetModal(overlay, first ?? close);

            // Closes the panel and gives the screen its normal Back route again.
            void Close()
            {
                if (launching) return;
                screen.DismissModal();
                screen.Back = previousBack;
                UnityEngine.Object.Destroy(overlay.gameObject);
            }

            // Saves the chosen city, then loads the operation. One launch at a time; a failure shows the retry line.
            async void Launch(SideMissionEntry chosen)
            {
                if (launching) return;
                launching = true;
                try
                {
                    string? path = await catalog.SelectSideMissionAsync(chosen);
                    if (screen != null && screen.gameObject.activeInHierarchy && path != null) screen.Host.Load(path);
                }
                catch (Exception failure) when (failure is SaveStoreException or InvalidOperationException)
                {
                    if (screen == null || !screen.gameObject.activeInHierarchy) return;
                    launching = false;
                    Close();
                    Show(screen, catalog, entries, "Save failed. Retry to continue.");
                    return;
                }
                launching = false;
            }
        }
    }
}
