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
    /// <summary>Builds Unity scenes for Missions 5-12 and Act II/III transition screens.</summary>
    public static class Phase12Scenes
    {
        private const string GameplayFolder = "Assets/AxiomForce/Scenes/Gameplay";
        private const string UiFolder = "Assets/AxiomForce/Scenes/UI";

        private static readonly (string Folder, string Name, Type ComponentType)[] Scenes =
        {
            (GameplayFolder, "level5", typeof(NamesWithoutNumbersMission)),
            (GameplayFolder, "level6", typeof(CyberGraveMission)),
            (GameplayFolder, "level7", typeof(FoundryForgeMission)),
            (GameplayFolder, "level8", typeof(StratosDocksMission)),
            (GameplayFolder, "level9", typeof(SpireOuterHullMission)),
            (GameplayFolder, "level10", typeof(CyberNexusMission)),
            (GameplayFolder, "level11", typeof(ApexBastionMission)),
            (GameplayFolder, "level12", typeof(JudgmentDayMission)),
            (UiFolder, "act_ii_end_screen", typeof(ActIIEndScreen)),
            (UiFolder, "act_iii_start_screen", typeof(ActIIIStartScreen)),
        };

        [MenuItem("Wardline 2157/Phase 12/Build mission scenes")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(GameplayFolder);
            Directory.CreateDirectory(UiFolder);
            string original = SceneManager.GetActiveScene().path;
            var paths = new List<string>();

            foreach (var (folder, name, componentType) in Scenes)
            {
                string path = $"{folder}/{name}.unity";
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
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
            Debug.Log("Phase 12: Built and registered level5-level12 and Act II/III screens.");
        }

        private static void RegisterBuildSettings(IEnumerable<string> scenePaths)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (string path in scenePaths)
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
