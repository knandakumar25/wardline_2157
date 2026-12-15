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
    /// <summary>Builds Unity scenes for Act I Missions 1-4 and registers them in EditorBuildSettings.</summary>
    public static class Phase11Scenes
    {
        private const string Folder = "Assets/AxiomForce/Scenes/Gameplay";

        private static readonly (string Name, Type MissionType)[] Missions =
        {
            ("level1", typeof(PalaceMission)),
            ("level2", typeof(ConcreteWildfireMission)),
            ("level3", typeof(NeonRustMission)),
            ("level4", typeof(ShatteredAegisMission)),
        };

        [MenuItem("Wardline 2157/Phase 11/Build mission scenes")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(Folder);
            string original = SceneManager.GetActiveScene().path;
            var paths = new List<string>();

            foreach (var (name, missionType) in Missions)
            {
                string path = $"{Folder}/{name}.unity";
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var root = new GameObject(name);
                root.AddComponent(missionType);
                EditorSceneManager.SaveScene(scene, path);
                paths.Add(path);
            }

            RegisterBuildSettings(paths);
            if (!string.IsNullOrEmpty(original) && File.Exists(original))
                EditorSceneManager.OpenScene(original, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Phase 11: Built and registered level1-level4 scenes.");
        }

        private static void RegisterBuildSettings(IEnumerable<string> missionPaths)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (string path in missionPaths)
            {
                int existing = list.FindIndex(s => string.Equals(s.path, path, StringComparison.OrdinalIgnoreCase));
                if (existing >= 0)
                    list[existing] = new EditorBuildSettingsScene(path, true);
                else
                    list.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
