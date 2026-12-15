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
    /// <summary>Builds all 15 Unity cutscene scenes and enables them in EditorBuildSettings.</summary>
    public static class Phase13Scenes
    {
        private const string CutscenesFolder = "Assets/AxiomForce/Scenes/Cutscenes";

        private static readonly (string Name, Type ComponentType)[] Scenes =
        {
            ("act_ii_opening", typeof(ActIIOpening)),
            ("cyber_grave_intro", typeof(CyberGraveIntro)),
            ("cyber_grave_aftermath", typeof(CyberGraveAftermath)),
            ("foundry_forge_intro", typeof(FoundryForgeIntro)),
            ("foundry_forge_aftermath", typeof(FoundryForgeAftermath)),
            ("stratos_docks_intro", typeof(StratosDocksIntro)),
            ("stratos_docks_aftermath", typeof(StratosDocksAftermath)),
            ("spire_outer_hull_intro", typeof(SpireOuterHullIntro)),
            ("spire_outer_hull_aftermath", typeof(SpireOuterHullAftermath)),
            ("cyber_nexus_intro", typeof(CyberNexusIntro)),
            ("cyber_nexus_aftermath", typeof(CyberNexusAftermath)),
            ("apex_bastion_intro", typeof(ApexBastionIntro)),
            ("apex_bastion_aftermath", typeof(ApexBastionAftermath)),
            ("judgment_day_intro", typeof(JudgmentDayIntro)),
            ("judgment_day_aftermath", typeof(JudgmentDayAftermath)),
        };

        [MenuItem("Wardline 2157/Phase 13/Build cutscene scenes")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(CutscenesFolder);
            string original = SceneManager.GetActiveScene().path;
            var paths = new List<string>();

            foreach (var (name, componentType) in Scenes)
            {
                string path = $"{CutscenesFolder}/{name}.unity";
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var camGo = new GameObject("Main Camera");
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5.4f;
                cam.backgroundColor = new Color(0.01f, 0.02f, 0.04f, 1f);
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
            Debug.Log("Phase 13: Built and registered 15 cutscene scenes.");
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
