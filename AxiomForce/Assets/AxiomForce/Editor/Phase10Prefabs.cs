using System.IO;
using UnityEditor;
using UnityEngine;

namespace AxiomForce.Editor
{
    /// <summary>Builds the Phase 10 enemy, boss, missile, and hazard prefabs under <c>Resources/Phase10</c>.</summary>
    public static class Phase10Prefabs
    {
        private const string Output = "Assets/AxiomForce/Resources/Phase10";

        /// <summary>Generates all five Phase 10 prefabs.</summary>
        [MenuItem("Wardline 2157/Phase 10/Build prefabs")]
        public static void Apply()
        {
            Directory.CreateDirectory(Output);
            BuildDronePrefab();
            BuildBossPrefab();
            BuildMissilePrefab();
            BuildHazardFloorPrefab();
            BuildLaserGridPrefab();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void BuildDronePrefab()
        {
            var root = new GameObject("cyber_drone_2d");
            var drone = root.AddComponent<CyberDrone2D>();
            drone.CollisionRadius = 22f;

            var spriteGo = new GameObject("Sprite2D");
            spriteGo.transform.SetParent(root.transform, false);
            spriteGo.transform.localScale = new Vector3(0.3f, 0.3f, 1f);
            spriteGo.AddComponent<AxCanvasItem>();
            spriteGo.AddComponent<AxAnimatedSprite2D>();

            var colGo = new GameObject("CollisionShape2D");
            colGo.transform.SetParent(root.transform, false);

            var lightGo = new GameObject("EyeLight");
            lightGo.transform.SetParent(root.transform, false);
            var light = lightGo.AddComponent<AxLight2D>();
            light.TextureScale = 1.5f;

            SavePrefab(root, $"{Output}/cyber_drone_2d.prefab");
        }

        private static void BuildBossPrefab()
        {
            var root = new GameObject("cyber_boss_mech_2d");
            var boss = root.AddComponent<CyberBossMech2D>();
            boss.CollisionSize = new Vector2(80f, 60f);

            var spriteGo = new GameObject("Sprite2D");
            spriteGo.transform.SetParent(root.transform, false);
            spriteGo.transform.localScale = new Vector3(0.65f, 0.65f, 1f);
            spriteGo.AddComponent<AxCanvasItem>();
            spriteGo.AddComponent<AxAnimatedSprite2D>();

            var colGo = new GameObject("CollisionShape2D");
            colGo.transform.SetParent(root.transform, false);

            var lightGo = new GameObject("EyeLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            var light = lightGo.AddComponent<AxLight2D>();
            light.TextureScale = 2.2f;

            SavePrefab(root, $"{Output}/cyber_boss_mech_2d.prefab");
        }

        private static void BuildMissilePrefab()
        {
            var root = new GameObject("cyber_boss_missile_2d");
            root.AddComponent<AxCanvasItem>();
            root.AddComponent<CyberBossMissile2D>();
            SavePrefab(root, $"{Output}/cyber_boss_missile_2d.prefab");
        }

        private static void BuildHazardFloorPrefab()
        {
            var root = new GameObject("cyber_hazard_floor_2d");
            root.AddComponent<CyberHazardFloor2D>();
            var areaGo = new GameObject("HazardArea");
            areaGo.transform.SetParent(root.transform, false);
            new GameObject("CollisionShape2D").transform.SetParent(areaGo.transform, false);
            new GameObject("FloorVisual").transform.SetParent(root.transform, false);
            var sparksGo = new GameObject("Sparks");
            sparksGo.transform.SetParent(root.transform, false);
            sparksGo.AddComponent<AxCpuParticles2D>();
            SavePrefab(root, $"{Output}/cyber_hazard_floor_2d.prefab");
        }

        private static void BuildLaserGridPrefab()
        {
            var root = new GameObject("cyber_laser_grid_2d");
            var grid = root.AddComponent<CyberLaserGrid2D>();
            grid.Direction = new Vector2(0f, 1f);
            var beamGo = new GameObject("BeamLine");
            beamGo.transform.SetParent(root.transform, false);
            beamGo.AddComponent<AxCanvasItem>();
            beamGo.AddComponent<AxLine2D>();
            var areaGo = new GameObject("HazardArea");
            areaGo.transform.SetParent(root.transform, false);
            new GameObject("CollisionShape2D").transform.SetParent(areaGo.transform, false);
            var lightGo = new GameObject("GlowLight");
            lightGo.transform.SetParent(root.transform, false);
            var light = lightGo.AddComponent<AxLight2D>();
            light.TextureScale = 2.0f;
            SavePrefab(root, $"{Output}/cyber_laser_grid_2d.prefab");
        }

        private static void SavePrefab(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }
    }
}
