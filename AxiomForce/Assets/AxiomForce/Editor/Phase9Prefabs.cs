using System.IO;
using UnityEditor;
using UnityEngine;

namespace AxiomForce.Editor
{
    /// <summary>Builds the Phase 9 actor, trigger, and HUD/scorecard prefabs under <c>Resources/Phase9</c>.</summary>
    public static class Phase9Prefabs
    {
        private const string Output = "Assets/AxiomForce/Resources/Phase9";

        /// <summary>Generates all Phase 9 prefabs from the original's authored geometry and control documents.</summary>
        [MenuItem("Wardline 2157/Phase 9/Build prefabs")]
        public static void Apply()
        {
            Directory.CreateDirectory(Output);
            BuildPlayerPrefab<CyberShogun>("cyber_shogun", new Vector2(54f, 67f), new Vector2(-2f, 0.5f),
                new Vector2(44f, 56f), new Vector2(26f, 0f), 2f, 0.37f);
            BuildPlayerPrefab<MainCharacter>("main_character", new Vector2(54f, 67f), new Vector2(-2f, 0.5f),
                new Vector2(44f, 56f), new Vector2(26f, 0f), 2f, 0.16f);
            BuildPlayerPrefab<PalaceOperative>("palace_operative", new Vector2(40f, 94f), new Vector2(0f, -13f),
                new Vector2(86f, 86f), new Vector2(26f, 0f), 1.35f, 0.37f);
            BuildCollectablePrefab();
            BuildFinishPrefab();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void BuildPlayerPrefab<T>(string name, Vector2 bodySize, Vector2 bodyOffset,
            Vector2 attackSize, Vector2 attackOffset, float scale, float spriteScale) where T : BaseCharacter
        {
            var root = new GameObject(name);
            var character = root.AddComponent<T>();
            character.BodySize = bodySize;
            character.BodyOffset = bodyOffset;
            character.BodyScale = new Vector2(scale, scale);
            character.AttackSize = attackSize;
            character.AttackOffset = attackOffset;

            var spriteGo = new GameObject("Sprite2D");
            spriteGo.transform.SetParent(root.transform, false);
            spriteGo.transform.localScale = new Vector3(spriteScale, spriteScale, 1f);
            spriteGo.AddComponent<AxCanvasItem>();
            spriteGo.AddComponent<AxAnimatedSprite2D>();

            var colGo = new GameObject("CollisionShape2D");
            colGo.transform.SetParent(root.transform, false);

            var jumpGo = new GameObject("JumpSound");
            jumpGo.transform.SetParent(root.transform, false);
            var jump = jumpGo.AddComponent<AxAudioStreamPlayer>();
            const string jumpPath = "app://assets/music/arcade-game-jump-epic-stock-media-1-00-00.mp3";
            var stream = AxAudioStream.Load(jumpPath);
            if (stream != null) jump.Stream = stream;
            jump.VolumeDb = 24f;

            var attackGo = new GameObject("AttackArea");
            attackGo.transform.SetParent(root.transform, false);
            var attackColGo = new GameObject("CollisionShape2D");
            attackColGo.transform.SetParent(attackGo.transform, false);

            SavePrefab(root, $"{Output}/{name}.prefab");
        }

        private static void BuildCollectablePrefab()
        {
            var root = new GameObject("collectable");
            var collectable = root.AddComponent<Collectable>();
            collectable.Radius = 16f;

            var colGo = new GameObject("CollisionShape2D");
            colGo.transform.SetParent(root.transform, false);

            var soundGo = new GameObject("CoinSound");
            soundGo.transform.SetParent(root.transform, false);
            soundGo.AddComponent<AxAudioStreamPlayer>();

            SavePrefab(root, $"{Output}/collectable.prefab");
        }

        private static void BuildFinishPrefab()
        {
            var root = new GameObject("finish");
            var finish = root.AddComponent<FinishLine>();
            finish.TriggerSize = new Vector2(44f, 43f);
            finish.TriggerOffset = new Vector2(0f, 10.5f);

            var colGo = new GameObject("CollisionShape2D");
            colGo.transform.SetParent(root.transform, false);

            var soundGo = new GameObject("FinishAudio");
            soundGo.transform.SetParent(root.transform, false);
            soundGo.AddComponent<AxAudioStreamPlayer>();

            SavePrefab(root, $"{Output}/finish.prefab");
        }

        private static void SavePrefab(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }
    }
}
