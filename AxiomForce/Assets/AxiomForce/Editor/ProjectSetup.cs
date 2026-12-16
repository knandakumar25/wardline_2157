using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace AxiomForce.Editor
{
    /// <summary>
    /// Writes the project-wide settings the parity contract requires (docs/PARITY_HARNESS.md,
    /// docs/DRAW_ORDER.md), so they are recorded in code rather than set by hand in the Editor.
    /// Run once after the project is created, and again whenever a value here changes:
    /// <c>unity command script eval 'AxiomForce.Editor.ProjectSetup.Apply();'</c>.
    /// Re-running it is safe: every step sets an absolute value.
    /// Side effects: edits ProjectSettings (Player, Time, TagManager), creates or overwrites
    /// Assets/AxiomForce/Scenes/Boot.unity, and replaces the Build Settings scene list.
    /// </summary>
    public static class ProjectSetup
    {
        /// <summary>The scene the player build starts in (the only one until later phases add more).</summary>
        public const string BootScenePath = "Assets/AxiomForce/Scenes/Boot.unity";

        /// <summary>The original physics/process rate: 60 ticks per second.</summary>
        public const float FixedDeltaTime = 1f / 60f;

        /// <summary>Orthographic size that shows 1080 the original px (10.8 units) of height.</summary>
        public const float CameraOrthographicSize = 5.4f;

        /// <summary>Physics layers named after the original collision bits they stand for (DRAW_ORDER.md).</summary>
        public static readonly (int index, string name)[] PhysicsLayers =
        {
            (8, "Phys1_World"),
            (9, "Phys2_Hurtbox"),
            (10, "Phys3_Iso"),
        };

        /// <summary>Sorting layers in draw order: negative the original CanvasLayers, Unity's Default and the original world layer, then the original CanvasLayers 0 and above (<c>AxCanvasLayer</c>).</summary>
        public static readonly string[] SortingLayers = { "Backdrop", "Default", "World", "Screen" };

        /// <summary>Applies every setting and saves the assets.</summary>
        public static void Apply()
        {
            ApplyPlayerSettings();
            ApplyFixedTimestep();
            ApplyLayers();
            CreateBootScene();
            AssetDatabase.SaveAssets();
            Debug.Log("AxiomForce ProjectSetup applied.");
        }

        /// <summary>Gamma colour (the original's mobile renderer), 1920x1080 windowed, product names.</summary>
        private static void ApplyPlayerSettings()
        {
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.companyName = "Axiom Force";
            PlayerSettings.productName = "Wardline 2157";
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
        }

        /// <summary>
        /// Writes the original's 60 Hz tick into ProjectSettings/TimeManager.asset. Setting
        /// Time.fixedDeltaTime from the Editor only changes the in-memory value and is not saved.
        /// In Unity 6 the asset stores "Fixed Timestep" as a RationalTime (a tick count m_Count at a
        /// rate m_Rate = numerator/denominator ticks per second; 0.02 s is 2,352,000 at 117,600,000/s),
        /// so the exact count for 1/60 s is rate / 60. Throws if the rate does not divide evenly,
        /// rather than store an approximate step.
        /// </summary>
        private static void ApplyFixedTimestep()
        {
            var timeManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset")[0]);
            SerializedProperty step = timeManager.FindProperty("Fixed Timestep");
            SerializedProperty rate = step.FindPropertyRelative("m_Rate");
            long numerator = rate.FindPropertyRelative("m_Numerator").longValue;
            long denominator = rate.FindPropertyRelative("m_Denominator").longValue;
            long ticksPerSecondTimesDenominator = numerator;
            if (denominator <= 0 || ticksPerSecondTimesDenominator % (denominator * 60) != 0)
                throw new System.InvalidOperationException($"TimeManager rate {numerator}/{denominator} cannot represent 1/60 s exactly.");
            step.FindPropertyRelative("m_Count").longValue = numerator / (denominator * 60);
            timeManager.ApplyModifiedPropertiesWithoutUndo();
            // Project settings are written to disk only when marked dirty before SaveAssets.
            EditorUtility.SetDirty(timeManager.targetObject);
            Time.fixedDeltaTime = FixedDeltaTime;
        }

        /// <summary>Names the physics layers and rebuilds the sorting layer list in TagManager.asset.</summary>
        private static void ApplyLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            foreach (var (index, name) in PhysicsLayers)
                layers.GetArrayElementAtIndex(index).stringValue = name;

            // Keep Default's fixed id (0); give the other layers stable ids derived from their names.
            SerializedProperty sorting = tagManager.FindProperty("m_SortingLayers");
            sorting.ClearArray();
            for (int i = 0; i < SortingLayers.Length; i++)
            {
                sorting.InsertArrayElementAtIndex(i);
                SerializedProperty entry = sorting.GetArrayElementAtIndex(i);
                string name = SortingLayers[i];
                entry.FindPropertyRelative("name").stringValue = name;
                entry.FindPropertyRelative("uniqueID").uintValue = name == "Default" ? 0u : StableId(name);
            }
            tagManager.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(tagManager.targetObject);
        }

        /// <summary>A non-zero id that is the same on every machine for the same layer name.</summary>
        private static uint StableId(string name)
        {
            uint hash = 2166136261;
            foreach (char c in name) hash = (hash ^ c) * 16777619;
            return hash == 0 ? 1u : hash;
        }

        /// <summary>
        /// Generates the Boot scene and sets it as the only Build Settings scene.
        /// The template's SampleScene is removed.
        /// </summary>
        private static void CreateBootScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PopulateBootScene(scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(BootScenePath, true) };

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/SampleScene.unity") != null)
                AssetDatabase.DeleteAsset("Assets/Scenes/SampleScene.unity");
            if (AssetDatabase.IsValidFolder("Assets/Scenes") && !AssetDatabase.FindAssets("", new[] { "Assets/Scenes" }).Any())
                AssetDatabase.DeleteAsset("Assets/Scenes");
        }

        /// <summary>Regenerates only Boot while preserving the current scene and project-wide settings.</summary>
        public static void RegenerateBootScene()
        {
            var existing = SceneManager.GetSceneByPath(BootScenePath);
            if (existing.isLoaded)
            {
                if (existing.isDirty) throw new System.InvalidOperationException("Save the open Boot scene before regenerating it.");
                if (!existing.GetRootGameObjects().Any(root => root.GetComponent<ManagerRoot>() != null))
                {
                    var managers = new GameObject("Managers");
                    managers.AddComponent<ManagerRoot>();
                    // New GameObjects enter the active scene, which can differ in additive editing.
                    if (managers.scene != existing) SceneManager.MoveGameObjectToScene(managers, existing);
                    EditorSceneManager.SaveScene(existing);
                }
                return;
            }
            var active = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try { PopulateBootScene(scene); }
            finally
            {
                SceneManager.SetActiveScene(active);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>Writes a fresh Boot scene with its manager root and black orthographic URP camera.</summary>
        private static void PopulateBootScene(Scene scene)
        {
            SceneManager.SetActiveScene(scene);
            new GameObject("Managers").AddComponent<ManagerRoot>();
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = CameraOrthographicSize;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            var urp = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = false;
            EditorSceneManager.SaveScene(scene, BootScenePath);
        }
    }
}
