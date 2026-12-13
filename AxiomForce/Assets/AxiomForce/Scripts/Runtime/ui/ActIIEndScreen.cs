#nullable enable
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// Tactical debrief bridging Act II into Act III. Port of the <c>ActIIEndScreen</c>: it builds the same
    /// node tree (RootControl / MainMargin / VBoxMain with the header, three sector cards, the telemetry panel and
    /// the button row) and raises the same three events. Each visit raises at most one event (<c>_navigating</c>).
    /// With <see cref="AutoNavigate"/> on it also opens the next front-end screen through <see cref="FrontEndHost"/>.
    /// </summary>
    public sealed class ActIIEndScreen : MonoBehaviour
    {
        /// <summary>Raised when the player proceeds to Act III.</summary>
        public event Action? ProceedToActIII;
        /// <summary>Raised when the player asks for mission selection.</summary>
        public event Action? LevelSelectRequested;
        /// <summary>Raised when the player asks for the main menu.</summary>
        public event Action? MainMenuRequested;

        /// <summary>Whether the buttons also navigate; tests turn this off.</summary>
        public bool AutoNavigate = true;
        /// <summary>Scene opened by the proceed button.</summary>
        public string ActIIIStartScenePath = "app://scenes/ui/act_iii_start_screen.scene";

        private Button? _proceedBtn;
        private Button? _levelSelectBtn;
        private Button? _mainMenuBtn;
        private bool _navigating;
        private bool _built;

        /// <summary>Builds the debrief and starts the act-card score.</summary>
        private void Start()
        {
            EnsureBuilt();
            WardlineScore.Play(WardlineScore.ActCard, this);
        }

        /// <summary>Releases the debrief score when leaving the act-card scene.</summary>
        private void OnDestroy() => WardlineScore.Release(this);

        /// <summary>Builds the UI once. Public so the parity harness, which ticks without Unity frames, can build it directly.</summary>
        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            ActScreenBuilder.AddCanvas(gameObject, 35);
            RectTransform root = ActScreenBuilder.Child(transform, "RootControl");
            ActScreenBuilder.Child(root, "BackgroundDim").gameObject.AddComponent<Image>().color = new Color(0.01f, 0.02f, 0.05f, 0.96f);

            RectTransform vbox = ActScreenBuilder.MarginWithVBox(root, "MainMargin", "VBoxMain", 0.05f, 0.95f, 0.04f, 0.96f, 16f, TextAnchor.UpperCenter);
            Color cyan = ActScreenBuilder.Hex("00f0ff");
            ActScreenBuilder.Label(vbox, "HeaderTitle", "ACT II CONCLUDED // THE INFRASTRUCTURE COLLAPSE", 28f, cyan, TextAlignmentOptions.Center);
            ActScreenBuilder.Label(vbox, "SubheaderTitle", "ALL THREE PRIMARY OCCUPATION INFRASTRUCTURE SYSTEMS SEVERED", 14f, new Color(0.7f, 0.8f, 0.9f), TextAlignmentOptions.Center);
            ActScreenBuilder.Divider(vbox, "HeaderDivider", cyan, 2f);

            RectTransform cards = ActScreenBuilder.Row(vbox, "SectorCardsRow", 16f, expandHeight: true);
            AddSectorCard(cards, "SEC.05 // DOWNTOWN CORE", "NAMES WITHOUT NUMBERS",
                "Biometric surveillance registry breached and neutralized.\nCivilian identities decrypted and restored across all municipal terminals.", new Color(0.2f, 0.8f, 1f));
            AddSectorCard(cards, "SEC.06 // CYBER-GRAVE LABS", "SUBTERRANEAN FOUNDRY",
                "Bio-synthetic conversion tanks compromised.\n17 captive operatives and civilians rescued from cryogenic neural stasis.", new Color(0.3f, 1f, 0.5f));
            AddSectorCard(cards, "SEC.07 // THE FOUNDRY FORGE", "GEOTHERMAL CORE CRITICAL",
                "Geothermal plasma reactor overloaded.\nIGNIS-COLOSSUS guardian mech defeated. Planetary hexagonal sky-shield completely collapsed.", new Color(1f, 0.5f, 0.2f));

            RectTransform status = ActScreenBuilder.Panel(vbox, "TelemetryPanel", new Color(0.02f, 0.05f, 0.1f, 0.85f), 70f, 10, ActScreenBuilder.Hex("ffaa00"), 2f);
            Color amber = ActScreenBuilder.Hex("ffaa00");
            ActScreenBuilder.Label(status, "StatusLine1", "TACTICAL STATUS: PLANETARY SKY-SHIELD OFFLINE (0.0% INTEGRITY) // SPIRE DEFENSES EXPOSED", 13f, amber, TextAlignmentOptions.Center);
            ActScreenBuilder.Label(status, "StatusLine2", "NEXT OBJECTIVE: INFILTRATE STRATOS DOCKS // SECURE HEAVY VTOL GUNSHIP // ASCEND TO SPIRE", 12f, Color.white, TextAlignmentOptions.Center);

            RectTransform buttons = ActScreenBuilder.Row(vbox, "ButtonRow", 24f, expandWidth: false);
            _proceedBtn = ActScreenBuilder.Button(buttons, "ProceedButton", "PROCEED TO ACT III  ▶", 220f, 48f, new Color(0.04f, 0.15f, 0.28f, 0.9f), cyan, 14f, OnProceed);
            _levelSelectBtn = ActScreenBuilder.Button(buttons, "LevelSelectButton", "MISSION SELECT", 160f, 48f, new Color(0.02f, 0.05f, 0.1f, 0.8f), new Color(0.7f, 0.8f, 0.9f), 12f, OnLevelSelect);
            _mainMenuBtn = ActScreenBuilder.Button(buttons, "MainMenuButton", "MAIN MENU", 160f, 48f, new Color(0.02f, 0.05f, 0.1f, 0.8f), new Color(0.6f, 0.6f, 0.7f), 12f, OnMainMenu);
        }

        /// <summary>Adds one sector debrief card: code, name, "liberated" tag and description.</summary>
        private static void AddSectorCard(Transform parent, string code, string name, string description, Color accent)
        {
            string cardName = "Card_" + code.Replace(" ", "_").Replace(".", "_").Replace("/", "_");
            RectTransform panel = ActScreenBuilder.Panel(parent, cardName, new Color(0.015f, 0.035f, 0.08f, 0.9f), 0f, 14, accent, 1f);
            ActScreenBuilder.Label(panel, "", code, 11f, accent, TextAlignmentOptions.Left);
            ActScreenBuilder.Label(panel, "", name, 15f, Color.white, TextAlignmentOptions.Left);
            ActScreenBuilder.Label(panel, "", "✔ SECTOR LIBERATED", 11f, new Color(0.3f, 1f, 0.4f), TextAlignmentOptions.Left);
            ActScreenBuilder.Label(panel, "", description, 12f, new Color(0.75f, 0.85f, 0.95f), TextAlignmentOptions.TopLeft);
        }

        /// <summary>Handles the proceed button: raises the event once, then optionally opens Act III's start screen.</summary>
        public void OnProceed()
        {
            if (_navigating) return;
            _navigating = true;
            ProceedToActIII?.Invoke();
            if (AutoNavigate) FrontEndHost.Open(ActIIIStartScenePath);
        }

        /// <summary>Handles the mission-select button.</summary>
        public void OnLevelSelect()
        {
            if (_navigating) return;
            _navigating = true;
            LevelSelectRequested?.Invoke();
            if (AutoNavigate) FrontEndHost.Open("app://scenes/main_menu/level_selection.scene");
        }

        /// <summary>Handles the main-menu button.</summary>
        public void OnMainMenu()
        {
            if (_navigating) return;
            _navigating = true;
            MainMenuRequested?.Invoke();
            if (AutoNavigate) FrontEndHost.Open("app://scenes/main_menu/main_menu.scene");
        }
    }
}
