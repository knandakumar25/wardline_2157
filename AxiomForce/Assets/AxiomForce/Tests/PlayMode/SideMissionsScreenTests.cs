#nullable enable
using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AxiomForce.Tests
{
    /// <summary>
    /// The "Side missions" button on the mission select screen: it exists, opens the panel (with the empty-state line when
    /// there is no campaign slot, as in preview play), and closes again without breaking the screen.
    /// </summary>
    public sealed class SideMissionsScreenTests
    {
        /// <summary>Finds an active or inactive child transform by name under <paramref name="root"/>.</summary>
        private static Transform? Find(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        /// <summary>Opens the screen, presses the button, checks the panel and closes it.</summary>
        [UnityTest]
        public IEnumerator ButtonOpensAndClosesThePanel()
        {
            FrontEndHost.Open("main_menu");
            var host = FrontEndHost.Instance!;
            yield return null;
            host.Show("level_selection");
            yield return null;

            var button = Find(host.transform, "SideMissionsButton")?.GetComponent<Button>();
            Assert.That(button, Is.Not.Null, "the screen has a Side missions button");
            button!.onClick.Invoke();
            for (int i = 0; i < 30 && Find(host.transform, "SideMissionsPanel") == null; i++) yield return null;

            var panel = Find(host.transform, "SideMissionsPanel");
            Assert.That(panel, Is.Not.Null, "pressing the button opens the panel");
            Assert.That(panel!.GetComponentsInChildren<TMP_Text>(true).Any(t => t.text.Length > 0), Is.True, "the panel shows text");
            Assert.That(Find(panel, "Empty"), Is.Not.Null, "with no campaign slot the panel says there are no side missions");

            Find(panel, "Close")!.GetComponent<Button>().onClick.Invoke();
            yield return null;
            yield return null;
            Assert.That(Find(host.transform, "SideMissionsPanel"), Is.Null, "Close removes the panel");
            Assert.That(Find(host.transform, "SideMissionsButton"), Is.Not.Null, "the button is still there afterwards");

            Object.Destroy(host.gameObject);
            yield return null;
        }
    }
}
