#nullable enable
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>
    /// Act III title screen. Port of the <c>ActIIIStartScreen</c>: it builds the same node tree
    /// (RootControl / ContentMargin / MainVBox with the act title, subtitle, scope tag, briefing panel, a row of
    /// six operative badges and the button row) and raises the same two events. Each visit raises at most one event.
    /// With <see cref="AutoNavigate"/> on it also opens the Stratos Docks intro or the mission-select screen.
    /// </summary>
    public sealed class ActIIIStartScreen : MonoBehaviour
    {
        /// <summary>Raised when the operation is launched.</summary>
        public event Action? OperationStarted;
        /// <summary>Raised when mission selection is requested.</summary>
        public event Action? MissionSelectRequested;

        /// <summary>Scene opened by the start button (the Pre-Level 8 prologue).</summary>
        public string StratosDocksIntroScenePath = "app://scenes/cutscenes/stratos_docks_intro.scene";
        /// <summary>Whether the buttons also navigate; tests turn this off.</summary>
        public bool AutoNavigate = true;

        private bool _navigating;
        private bool _built;

        /// <summary>Builds the title card and starts the act-card score.</summary>
        private void Start()
        {
            EnsureBuilt();
            WardlineScore.Play(WardlineScore.ActCard, this);
        }

        /// <summary>Releases the score when leaving the title-card scene.</summary>
        private void OnDestroy() => WardlineScore.Release(this);

        /// <summary>Builds the UI once. Public so the parity harness, which ticks without Unity frames, can build it directly.</summary>
        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            ActScreenBuilder.AddCanvas(gameObject, 36);
            RectTransform root = ActScreenBuilder.Child(transform, "RootControl");
            ActScreenBuilder.Child(root, "Background").gameObject.AddComponent<Image>().color = new Color(0.01f, 0.015f, 0.035f, 0.98f);

            RectTransform vbox = ActScreenBuilder.MarginWithVBox(root, "ContentMargin", "MainVBox", 0.08f, 0.92f, 0.08f, 0.92f, 20f, TextAnchor.MiddleCenter);
            Color cyan = ActScreenBuilder.Hex("00f0ff");
            ActScreenBuilder.Label(vbox, "ActTitle", "ACT III", 54f, cyan, TextAlignmentOptions.Center);
            ActScreenBuilder.Label(vbox, "ActSubtitle", "THE CITADEL SPIRE & FINAL LIBERATION", 22f, ActScreenBuilder.Hex("ffaa00"), TextAlignmentOptions.Center);
            ActScreenBuilder.Label(vbox, "ScopeTag", "CAMPAIGN MISSIONS 08 – 12 // FINAL THEATER OF WAR", 13f, new Color(0.6f, 0.75f, 0.9f), TextAlignmentOptions.Center);
            ActScreenBuilder.Divider(vbox, "Divider", cyan, 2f);

            RectTransform brief = ActScreenBuilder.Panel(vbox, "BriefingPanel", new Color(0.02f, 0.04f, 0.08f, 0.92f), 110f, 16, ActScreenBuilder.Hex("00f0ff"), 1f);
            ActScreenBuilder.Label(brief, "BriefingText",
                "The planetary sky-shield has fallen. Neo-Los Angeles is waking up.\n" +
                "High Command has locked down the Citadel Spire and scrambled interceptor drone wings across all sectors.\n" +
                "With ground and subterranean transit sealed, the only insertion vector upward is through the clouds.\n" +
                "Infiltrate Stratos Docks, commandeer a heavy military VTOL gunship, and scale the Spire.",
                13f, new Color(0.85f, 0.92f, 1f), TextAlignmentOptions.Center);

            RectTransform squad = ActScreenBuilder.Row(vbox, "SquadRow", 12f, expandWidth: false);
            AddBadge(squad, "CYBER SHOGUN", "Parry", cyan);
            AddBadge(squad, "SURYA PRIME", "Bulwark", ActScreenBuilder.Hex("ffaa00"));
            AddBadge(squad, "OCEANUS", "Douse", ActScreenBuilder.Hex("00d4ff"));
            AddBadge(squad, "MIRAGE BLADE", "Phase", ActScreenBuilder.Hex("aa44ff"));
            AddBadge(squad, "APEX TITAN", "Slam", ActScreenBuilder.Hex("ffcc00"));
            AddBadge(squad, "AURA PHOENICIA", "Resonate", ActScreenBuilder.Hex("ff00aa"));

            RectTransform buttons = ActScreenBuilder.Row(vbox, "ButtonRow", 24f, expandWidth: false);
            ActScreenBuilder.Button(buttons, "StartButton", "BEGIN OPERATION // INFILTRATE STRATOS DOCKS  ▶", 340f, 52f, new Color(0.05f, 0.2f, 0.35f, 0.95f), cyan, 14f, OnStartOperation);
            ActScreenBuilder.Button(buttons, "SelectButton", "MISSION SELECT", 160f, 52f, new Color(0.02f, 0.05f, 0.1f, 0.8f), new Color(0.5f, 0.6f, 0.7f), 12f, OnSelectMission);
        }

        /// <summary>Adds one compact badge: operative name, ability and a green "DEPLOYED" tag.</summary>
        private static void AddBadge(Transform parent, string operative, string ability, Color accent)
        {
            RectTransform badge = ActScreenBuilder.Panel(parent, "Badge_" + operative.Replace(" ", "_"), new Color(0.015f, 0.03f, 0.06f, 0.85f), 54f, 6, accent, 1f);
            badge.parent.GetComponent<LayoutElement>().preferredWidth = 120f; // the panel's outer node carries the layout element
            ActScreenBuilder.Label(badge, "", operative, 9f, accent, TextAlignmentOptions.Center);
            ActScreenBuilder.Label(badge, "", ability.ToUpperInvariant(), 11f, Color.white, TextAlignmentOptions.Center);
            ActScreenBuilder.Label(badge, "", "DEPLOYED", 8f, new Color(0.3f, 1f, 0.5f), TextAlignmentOptions.Center);
        }

        /// <summary>Handles the start button: raises the event once, then optionally opens the Stratos Docks intro.</summary>
        public void OnStartOperation()
        {
            if (_navigating) return;
            _navigating = true;
            OperationStarted?.Invoke();
            if (AutoNavigate) FrontEndHost.Open(StratosDocksIntroScenePath);
        }

        /// <summary>Handles the mission-select button.</summary>
        public void OnSelectMission()
        {
            if (_navigating) return;
            _navigating = true;
            MissionSelectRequested?.Invoke();
            if (AutoNavigate) FrontEndHost.Open("app://scenes/main_menu/level_selection.scene");
        }
    }
}
