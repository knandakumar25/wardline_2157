#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AxiomForce.Editor
{
    /// <summary>Builds Unity scenes and prefabs for Phase 14 (open world, isometric mission, and 6 city operations).</summary>
    public static class Phase14Scenes
    {
        private const string WorldFolder = "Assets/AxiomForce/Scenes/World";
        private const string GameplayFolder = "Assets/AxiomForce/Scenes/Gameplay";
        private const string PrefabFolder = "Assets/AxiomForce/Resources/Phase14";

        private static readonly (string Folder, string Name, Type ComponentType)[] Scenes =
        {
            (WorldFolder, "neo_kyoto", typeof(NeoKyotoWorld)),
            (GameplayFolder, "isometric_operative", typeof(IsometricMission)),
            (GameplayFolder, "beirut_broadcast_tower", typeof(BeirutBroadcastTowerMission)),
            (GameplayFolder, "dubai_salt_plant", typeof(DubaiSaltPlantMission)),
            (GameplayFolder, "honolulu_pumping_station", typeof(HonoluluPumpingStationMission)),
            (GameplayFolder, "kyoto_kamo_locks", typeof(KyotoKamoLocksMission)),
            (GameplayFolder, "luanda_power_station", typeof(LuandaPowerStationMission)),
            (GameplayFolder, "mumbai_viaduct_grid", typeof(MumbaiViaductGridMission)),
            (GameplayFolder, "rio_cable_station", typeof(RioCableStationMission)),
            (GameplayFolder, "reykjavik_steam_works", typeof(ReykjavikSteamWorksMission)),
            (GameplayFolder, "sydney_botany_terminal", typeof(SydneyBotanyTerminalMission)),
            (GameplayFolder, "mothership_engine_core", typeof(MothershipEngineCoreMission)),
            (GameplayFolder, "floodgate_sluice_op", typeof(ReservoirSluiceMission)),
            (GameplayFolder, "storm_observatory_op", typeof(StormObservatoryMission)),
            (GameplayFolder, "palace_vault_op", typeof(PalaceVaultMission)),
            (GameplayFolder, "solar_station_purge_op", typeof(SolarSubstationMission)),
            (GameplayFolder, "beirut_cedar_depot", typeof(BeirutCedarDepotMission)),
            (GameplayFolder, "mothership_growth_spire", typeof(MothershipGrowthSpireMission)),
        };

        [MenuItem("Wardline 2157/Phase 14/Build world and operation scenes")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(WorldFolder);
            Directory.CreateDirectory(GameplayFolder);
            Directory.CreateDirectory(PrefabFolder);

            var opGo = new GameObject("isometric_operative");
            opGo.AddComponent<IsometricOperative>();
            PrefabUtility.SaveAsPrefabAsset(opGo, $"{PrefabFolder}/isometric_operative.prefab");
            UnityEngine.Object.DestroyImmediate(opGo);

            string original = SceneManager.GetActiveScene().path;
            var paths = new List<string>();

            foreach (var (folder, name, componentType) in Scenes)
            {
                string path = $"{folder}/{name}.unity";
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camGo = new GameObject("Main Camera");
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5.4f;
                cam.backgroundColor = new Color(0.02f, 0.04f, 0.07f, 1f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                camGo.tag = "MainCamera";
                camGo.transform.position = new Vector3(0f, 0f, -10f);

                var root = new GameObject(name);
                root.AddComponent(componentType);
                EditorSceneManager.SaveScene(scene, path);
                paths.Add(path);
            }

            RegisterBuildSettings(paths);
            if (!string.IsNullOrEmpty(original) && File.Exists(original))
                EditorSceneManager.OpenScene(original, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Phase 14: Built neo_kyoto, isometric_operative, and 6 city operation scenes.");
        }

        private static void RegisterBuildSettings(IEnumerable<string> scenePaths)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (string path in scenePaths)
            {
                int idx = list.FindIndex(s => string.Equals(s.path, path, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) list[idx] = new EditorBuildSettingsScene(path, true);
                else list.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
