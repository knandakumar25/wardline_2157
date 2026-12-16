using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>Verifies the checked-in Phase 8 prefabs and the original container rounding independently of screen services.</summary>
    public sealed class Phase8PrefabTests
    {
        /// <summary>All requested prefabs are accessible from the runtime Resources entry point.</summary>
        [TestCase("game_home")]
        [TestCase("main_menu")]
        [TestCase("level_selection")]
        [TestCase("character_selection")]
        [TestCase("operative_upgrade_screen")]
        [TestCase("loading_screen")]
        [TestCase("deployment_cutscene")]
        [TestCase("falling_character")]
        [TestCase("story_intro")]
        [TestCase("pause_menu")]
        public void PrefabContainsUniqueAuthoredNodeIdentities(string name)
        {
            var prefab = Resources.Load<GameObject>($"FrontEnd/{name}");
            Assert.That(prefab, Is.Not.Null);
            var authored = prefab.GetComponentsInChildren<AxControlLayout>(true);
            Assert.That(authored.Length, Is.Positive);
            Assert.That(authored.Select(node => node.SourceIdentity), Is.Unique);
        }

        /// <summary>Checks the original anchors, local caption resources, and authored visibility at real bind points.</summary>
        [Test]
        public void MainMenuKeepsAuthoredPathsAndAnchors()
        {
            var prefab = Resources.Load<GameObject>("FrontEnd/main_menu");
            var buttonColumn = (RectTransform)prefab.transform.Find("ButtonContainer");
            Assert.That(buttonColumn.anchorMin.x, Is.EqualTo(.04f));
            Assert.That(buttonColumn.anchorMin.y, Is.EqualTo(.12f).Within(1e-6));
            Assert.That(buttonColumn.anchorMax, Is.EqualTo(new Vector2(.36f, .75f)));
            Assert.That(buttonColumn.GetComponent<AxControlContainer>().VerticalGap, Is.EqualTo(16));
            Assert.That(buttonColumn.Find("ContinueButton").gameObject.activeSelf, Is.False);
            var play = buttonColumn.Find("Play");
            Assert.That(play.GetComponent<Button>(), Is.Not.Null);
            Assert.That(play.Find("__Caption").GetComponent<TMP_Text>().text, Is.EqualTo("PLAY"));
            Assert.That(play.GetComponent<AxControlStyle>().Normal.Texture, Is.Not.Null);
            var dropdown = prefab.transform.Find("SettingsPopup/VBoxContainer/AudioOptions/VBoxContainer/LanguageDropdown")
                .GetComponent<TMP_Dropdown>();
            Assert.That(dropdown.template.gameObject.activeSelf, Is.False);
            Assert.That(dropdown.itemText.font, Is.Not.Null);
        }

        /// <summary>Checks that packed-scene controls remain addressable through their original parent paths.</summary>
        [Test]
        public void NestedScenesAreExpanded()
        {
            var roster = Resources.Load<GameObject>("FrontEnd/character_selection");
            Assert.That(roster.transform.Find("OperativeUpgradeScreen"), Is.Not.Null);
            var briefing = Resources.Load<GameObject>("FrontEnd/story_intro");
            var bubble = briefing.transform.Find("HBoxContainer/CyberDialogueBubble");
            Assert.That(bubble.Find("FrameBackground").GetComponent<AxControlStyle>(), Is.Not.Null);
            Assert.That(bubble.Find("ContentMargin/VBoxContainer/DialogueLabel").GetComponent<TMP_Text>(), Is.Not.Null);
        }

        /// <summary>Checks ceiling minimum, constrained stretch, hidden-child exclusion and cross-axis truncation.</summary>
        [Test]
        public void BoxUsesReferenceStretchAndPixelRounding()
        {
            var root = new GameObject("HBox", typeof(RectTransform));
            try
            {
                var rect = (RectTransform)root.transform;
                rect.sizeDelta = new Vector2(150.9f, 50.9f);
                var group = root.AddComponent<AxControlContainer>();
                group.Arrangement = AxControlContainer.Kind.Horizontal;
                group.HorizontalGap = 3;
                var fixedChild = Child(rect, 20.25f, 1);
                var constrained = Child(rect, 80, 3);
                var hidden = Child(rect, 999, 3);
                hidden.gameObject.SetActive(false);
                var flexible = Child(rect, 1, 3);
                LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                Assert.That(fixedChild.rect.width, Is.EqualTo(21));
                Assert.That(constrained.rect.width, Is.EqualTo(80));
                Assert.That(flexible.rect.width, Is.EqualTo(43));
                Assert.That(flexible.anchoredPosition.x, Is.EqualTo(107));
                Assert.That(flexible.rect.height, Is.EqualTo(50));
            }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>Checks that the grid gives leftover pixels to earlier expanded tracks.</summary>
        [Test]
        public void GridAllocatesRemainderFromTheFirstColumn()
        {
            var root = new GameObject("Grid", typeof(RectTransform));
            try
            {
                var rect = (RectTransform)root.transform;
                rect.sizeDelta = new Vector2(103, 40);
                var group = root.AddComponent<AxControlContainer>();
                group.Arrangement = AxControlContainer.Kind.Grid;
                group.Columns = 3;
                group.HorizontalGap = 1;
                var children = new[] { Child(rect, 10, 3), Child(rect, 10, 3), Child(rect, 10, 3) };
                LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                Assert.That(children.Select(child => child.rect.width), Is.EqualTo(new[] { 34, 34, 33 }));
                Assert.That(children[2].anchoredPosition.x, Is.EqualTo(70));
            }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>Checks that margin insets and per-axis shrink alignment are applied in game pixel coordinates.</summary>
        [Test]
        public void MarginPlacesShrunkChildInsideAuthoredInsets()
        {
            var root = new GameObject("Margin", typeof(RectTransform));
            try
            {
                var rect = (RectTransform)root.transform;
                rect.sizeDelta = new Vector2(101, 50);
                var group = root.AddComponent<AxControlContainer>();
                group.Arrangement = AxControlContainer.Kind.Margin;
                group.padding = new RectOffset(7, 11, 5, 13);
                var child = Child(rect, 20, 4);
                child.GetComponent<AxControlLayout>().SizeFlags = new Vector2Int(4, 8);
                LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                Assert.That(child.rect.size, Is.EqualTo(new Vector2(20, 5)));
                Assert.That(child.anchoredPosition, Is.EqualTo(new Vector2(38, -32)));
            }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>Creates one ordinary the original Control layout cell under the test container.</summary>
        private static RectTransform Child(RectTransform parent, float minWidth, int flags)
        {
            var node = new GameObject("Child", typeof(RectTransform));
            var rect = (RectTransform)node.transform;
            rect.SetParent(parent, false);
            rect.pivot = new Vector2(0, 1);
            var layout = node.AddComponent<AxControlLayout>();
            layout.MinimumSize = new Vector2(minWidth, 5);
            layout.SizeFlags = new Vector2Int(flags, 1);
            return rect;
        }
    }
}
