#nullable enable
using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace AxiomForce.Tests
{
    public sealed class Phase13SceneTests
    {
        [TestCase("act_ii_opening")]
        [TestCase("cyber_grave_intro")]
        [TestCase("cyber_grave_aftermath")]
        [TestCase("foundry_forge_intro")]
        [TestCase("foundry_forge_aftermath")]
        [TestCase("stratos_docks_intro")]
        [TestCase("stratos_docks_aftermath")]
        [TestCase("spire_outer_hull_intro")]
        [TestCase("spire_outer_hull_aftermath")]
        [TestCase("cyber_nexus_intro")]
        [TestCase("cyber_nexus_aftermath")]
        [TestCase("apex_bastion_intro")]
        [TestCase("apex_bastion_aftermath")]
        [TestCase("judgment_day_intro")]
        [TestCase("judgment_day_aftermath")]
        public void Phase13CutsceneSceneExistsAndIsEnabledInBuildSettings(string sceneName)
        {
            string expectedPath = $"Assets/AxiomForce/Scenes/Cutscenes/{sceneName}.unity";
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(expectedPath), Is.Not.Null,
                $"Missing scene {expectedPath}. Run Wardline 2157 > Phase 13 > Build cutscene scenes.");
            bool enabled = EditorBuildSettings.scenes.Any(s =>
                s.enabled && string.Equals(s.path, expectedPath, StringComparison.OrdinalIgnoreCase));
            Assert.That(enabled, Is.True, $"Scene {expectedPath} is not enabled in EditorBuildSettings.");
        }
    }
}
