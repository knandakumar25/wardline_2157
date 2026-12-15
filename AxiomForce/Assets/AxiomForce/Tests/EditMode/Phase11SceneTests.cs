#nullable enable
using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace AxiomForce.Tests
{
    public sealed class Phase11SceneTests
    {
        [TestCase("level1")]
        [TestCase("level2")]
        [TestCase("level3")]
        [TestCase("level4")]
        public void MissionSceneExistsAndIsEnabledInBuildSettings(string levelName)
        {
            string expectedPath = $"Assets/AxiomForce/Scenes/Gameplay/{levelName}.unity";
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(expectedPath), Is.Not.Null,
                $"Missing scene {expectedPath}. Run Wardline 2157 > Phase 11 > Build mission scenes.");
            bool enabled = EditorBuildSettings.scenes.Any(s =>
                s.enabled && string.Equals(s.path, expectedPath, StringComparison.OrdinalIgnoreCase));
            Assert.That(enabled, Is.True, $"Scene {expectedPath} is not enabled in EditorBuildSettings.");
        }
    }
}
