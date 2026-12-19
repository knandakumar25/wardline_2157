#nullable enable
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Connects the shared front-end host to authored mission, roster, and augmentation views.</summary>
    internal static class FrontEndSelectors
    {
        private const string MainMenu = "app://scenes/main_menu/main_menu.scene";

        /// <summary>Attaches one matching controller to the already-instantiated authored hierarchy.</summary>
        internal static void Bind(FrontEndScreen screen, string id)
        {
            Global.Instance?.StopMenuMusic();
            InputPromptService.Instance?.SetContext("menu", "ui_up", "ui_down", "ui_accept", "ui_cancel");
            foreach (var label in screen.GetComponentsInChildren<TMP_Text>(true))
                label.text = Text(label.text);
            switch (id)
            {
                case "level_selection":
                    BindMissions(screen);
                    break;
                case "character_selection":
                    screen.gameObject.AddComponent<FrontEndRoster>().Bind(screen);
                    break;
                case "operative_upgrade_screen":
                    var upgrades = new FrontEndUpgrades(screen.transform, () => screen.Host.Show("character_selection"), () => { });
                    screen.Back = () => screen.Host.Show("character_selection");
                    screen.AllowDisabledFocus(upgrades.FirstTrack);
                    screen.Focus(upgrades.Refresh(Global.Instance?.SelectedCharacter ?? OperativeRoster.Starter));
                    break;
            }
        }

        /// <summary>Applies mission progress gating and resolves card selection through the existing world entrance service.</summary>
        private static void BindMissions(FrontEndScreen screen)
        {
            var catalog = new LevelCatalogBridge();
            var grid = screen.Node("MainLayout/SectorGrid");
            var back = Button(screen.transform, "MainLayout/CenterContainer/BackButton");
            var buttons = new Button[catalog.Count()];
            var tints = new CanvasGroup[buttons.Length];
            bool pending = false;
            // Account readiness and the pending write both affect every mission button.
            void Refresh()
            {
                int progress = Global.Instance?.UnlockedLevels ?? 1;
                for (int i = 0; i < buttons.Length; i++)
                {
                    bool unlocked = i < progress && SessionManager.Instance != null && SessionManager.Instance.AccountReady;
                    buttons[i].interactable = unlocked && !pending;
                    // level_selection: modulate (.5, .5, .5, .6) on a locked card. Modulate multiplies the card and
                    // its children, so the alpha goes on the CanvasGroup and the grey on every renderer's own tint.
                    tints[i].alpha = unlocked ? 1 : .6f;
                    var tint = unlocked ? Color.white : new Color(.5f, .5f, .5f, 1f);
                    foreach (var graphic in buttons[i].GetComponentsInChildren<Graphic>(true))
                        graphic.canvasRenderer.SetColor(tint);
                }
            }

            for (int i = 0; i < buttons.Length; i++)
            {
                int mission = i + 1;
                buttons[i] = Button(grid, $"Sector{mission}/VBox/Level{mission}");
                tints[i] = buttons[i].gameObject.AddComponent<CanvasGroup>();
                buttons[i].onClick.AddListener(() => Select(mission));
            }
            Refresh();
            FrontEndSideMissions.Bind(screen, catalog, () => pending);
            screen.Back = GoBack;
            back.onClick.AddListener(() => screen.Back?.Invoke());
            screen.Focus(Array.Find(buttons, button => button.interactable) ?? back);

            // Applies the reference menu state before returning through the loader.
            void GoBack()
            {
                GameManager.Instance?.SetGameState(GameManager.State.MainMenu);
                if (Global.Instance is { } global) global.ReachedFinish = false;
                Return(screen);
            }

            // One card operation can run at a time. The bridge separately checks account and slot generations.
            async void Select(int mission)
            {
                if (pending || !buttons[mission - 1].interactable) return;
                if (SessionManager.Instance == null || !SessionManager.Instance.AccountReady)
                {
                    Refresh();
                    screen.Focus(back);
                    return;
                }
                pending = true;
                Refresh();
                try
                {
                    string? path = await catalog.SelectEntranceAsync(mission);
                    if (screen != null && screen.gameObject.activeInHierarchy && path != null)
                        screen.Host.Load(path);
                }
                catch (Exception error) when (error is SaveStoreException or InvalidOperationException)
                {
                    if (screen == null || !screen.gameObject.activeInHierarchy) return;
                    ShowEntranceError(screen, GoBack, buttons[mission - 1]);
                }
                finally
                {
                    if (screen != null && screen.gameObject.activeInHierarchy)
                    {
                        pending = false;
                        Refresh();
                        if (buttons[mission - 1].interactable) screen.Focus(buttons[mission - 1]);
                    }
                }
            }
        }

        /// <summary>Shows the reference's dismissible save error and returns focus to the card for a retry.</summary>
        private static void ShowEntranceError(FrontEndScreen screen, Action goBack, Button retry)
        {
            var overlay = FrontEndMenuWidgets.Rect(screen.transform, "MissionSaveError");
            TopRect(overlay, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var shade = overlay.gameObject.AddComponent<Image>();
            shade.color = new Color(0, 0, 0, .42f);

            var panel = FrontEndMenuWidgets.Rect(overlay, "Panel");
            var centre = Vector2.one * .5f;
            TopRect(panel, centre, centre, new Vector2(-240, -80), new Vector2(240, 80));
            panel.gameObject.AddComponent<Image>().color = new Color(.12f, .13f, .16f);
            var label = MakeLabel(panel, "Message", 22);
            label.text = Text("Save failed. Retry to continue.");
            TopRect(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(12, 64), new Vector2(-12, -12));

            var confirm = FrontEndMenuWidgets.Button(panel, "OK", Text("OK"), Close, 110, 38);
            TopRect((RectTransform)confirm.transform, new Vector2(.5f, 0), new Vector2(.5f, 0),
                new Vector2(-55, 12), new Vector2(55, 50));
            UISoundManager.AutoWireButtons(panel);
            screen.Back = Close;
            screen.SetModal(overlay);
            screen.Focus(confirm);

            // Restores the route and retries the selection only on a new card activation.
            void Close()
            {
                overlay.gameObject.SetActive(false);
                screen.DismissModal();
                screen.Back = goBack;
                screen.Focus(retry);
                UnityEngine.Object.Destroy(overlay.gameObject);
            }
        }

        /// <summary>Returns to the main menu through the reference transition.</summary>
        internal static void Return(FrontEndScreen screen) => screen.Host.Load(MainMenu);

        /// <summary>Reads the project's localized display string while preserving its English fallback.</summary>
        internal static string Text(string source) => FrontEndMenuWidgets.Translate(source);

        /// <summary>Locates a button by its authored the original hierarchy path.</summary>
        internal static Button Button(Transform root, string path) => root.Find(path).GetComponent<Button>();

        /// <summary>Locates a label or button caption through the converter's attached TMP child.</summary>
        internal static TMP_Text Label(Transform root, string path) => root.Find(path).GetComponentInChildren<TMP_Text>(true);

        /// <summary>Updates an authored button caption without replacing its graphic or layout.</summary>
        internal static void Caption(Button button, string text) => button.GetComponentInChildren<TMP_Text>(true).text = text;

        /// <summary>Creates a dynamic non-interactive text row using the project's UI font.</summary>
        internal static TextMeshProUGUI MakeLabel(Transform parent, string name, int size,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var label = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            var font = LocaleService.Instance?.ThemeDefaultFont ??
                AssetPaths.LoadTmpFont("app://assets/fonts/Rajdhani-Medium.ttf");
            if (font != null) label.font = font;
            label.fontSize = size;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.richText = false;
            label.gameObject.AddComponent<AxControlLayout>().Caption = label;
            return label;
        }

        /// <summary>Positions a rectangle by the original's top-left anchored offset convention.</summary>
        internal static void TopRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 min, Vector2 max)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = min;
            rect.offsetMax = max;
        }
    }
}
