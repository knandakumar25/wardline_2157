#nullable enable
using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace AxiomForce.Tests
{
    public sealed class Phase12SceneTests
    {
        [TestCase("Gameplay", "level5")]
        [TestCase("Gameplay", "level6")]
        [TestCase("Gameplay", "level7")]
        [TestCase("Gameplay", "level8")]
        [TestCase("Gameplay", "level9")]
        [TestCase("Gameplay", "level10")]
        [TestCase("Gameplay", "level11")]
        [TestCase("Gameplay", "level12")]
        [TestCase("UI", "act_ii_end_screen")]
        [TestCase("UI", "act_iii_start_screen")]
        public void Phase12SceneExistsAndIsEnabledInBuildSettings(string subfolder, string sceneName)
        {
            string expectedPath = $"Assets/AxiomForce/Scenes/{subfolder}/{sceneName}.unity";
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(expectedPath), Is.Not.Null,
                $"Missing scene {expectedPath}. Run Wardline 2157 > Phase 12 > Build mission scenes.");
            bool enabled = EditorBuildSettings.scenes.Any(s =>
                s.enabled && string.Equals(s.path, expectedPath, StringComparison.OrdinalIgnoreCase));
            Assert.That(enabled, Is.True, $"Scene {expectedPath} is not enabled in EditorBuildSettings.");
        }
    }
}
