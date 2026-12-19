#nullable enable
using System;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace AxiomForce.Tests
{
    public sealed class Phase14SceneTests
    {
        [TestCase("World", "neo_kyoto")]
        [TestCase("Gameplay", "isometric_operative")]
        [TestCase("Gameplay", "beirut_broadcast_tower")]
        [TestCase("Gameplay", "dubai_salt_plant")]
        [TestCase("Gameplay", "honolulu_pumping_station")]
        [TestCase("Gameplay", "kyoto_kamo_locks")]
        [TestCase("Gameplay", "luanda_power_station")]
        [TestCase("Gameplay", "mumbai_viaduct_grid")]
        [TestCase("Gameplay", "rio_cable_station")]
        [TestCase("Gameplay", "reykjavik_steam_works")]
        [TestCase("Gameplay", "sydney_botany_terminal")]
        [TestCase("Gameplay", "mothership_engine_core")]
        [TestCase("Gameplay", "floodgate_sluice_op")]
        [TestCase("Gameplay", "storm_observatory_op")]
        [TestCase("Gameplay", "palace_vault_op")]
        [TestCase("Gameplay", "solar_station_purge_op")]
        [TestCase("Gameplay", "beirut_cedar_depot")]
        [TestCase("Gameplay", "mothership_growth_spire")]
        public void Phase14SceneExistsAndIsEnabledInBuildSettings(string subfolder, string sceneName)
        {
            string expectedPath = $"Assets/AxiomForce/Scenes/{subfolder}/{sceneName}.unity";
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(expectedPath), Is.Not.Null,
                $"Missing scene {expectedPath}. Run Wardline 2157 > Phase 14 > Build world and operation scenes.");
            bool enabled = EditorBuildSettings.scenes.Any(s =>
                s.enabled && string.Equals(s.path, expectedPath, StringComparison.OrdinalIgnoreCase));
            Assert.That(enabled, Is.True, $"Scene {expectedPath} is not enabled in EditorBuildSettings.");
        }

        [Test]
        public void Phase14IsometricOperativePrefabExists()
        {
            Assert.That(Resources.Load<GameObject>("Phase14/isometric_operative"), Is.Not.Null);
        }

        /// <summary>Restored deferred Phase 3 test: 48-minute deterministic regional weather cycle.</summary>
        [Test]
        public void WeatherState_CyclesPredictablyAcrossFortyEightMinutePeriod()
        {
            Assert.That(NeoKyotoWorld.GetWeatherForTime(0), Is.EqualTo(NeoKyotoWorld.WeatherState.Clear));
            Assert.That(NeoKyotoWorld.GetWeatherForTime(12), Is.EqualTo(NeoKyotoWorld.WeatherState.Clear));
            Assert.That(NeoKyotoWorld.GetWeatherForTime(24), Is.EqualTo(NeoKyotoWorld.WeatherState.Rain));
            Assert.That(NeoKyotoWorld.GetWeatherForTime(30), Is.EqualTo(NeoKyotoWorld.WeatherState.Rain));
            Assert.That(NeoKyotoWorld.GetWeatherForTime(32), Is.EqualTo(NeoKyotoWorld.WeatherState.Fog));
            Assert.That(NeoKyotoWorld.GetWeatherForTime(38), Is.EqualTo(NeoKyotoWorld.WeatherState.Fog));
            Assert.That(NeoKyotoWorld.GetWeatherForTime(40), Is.EqualTo(NeoKyotoWorld.WeatherState.RegionalStorm));
            Assert.That(NeoKyotoWorld.GetWeatherForTime(46), Is.EqualTo(NeoKyotoWorld.WeatherState.RegionalStorm));
            Assert.That(NeoKyotoWorld.GetWeatherForTime(48), Is.EqualTo(NeoKyotoWorld.WeatherState.Clear));
        }
    }
}
