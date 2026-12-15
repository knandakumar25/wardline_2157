using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AxiomForce.Editor
{
    /// <summary>
    /// Editor menu <c>Wardline 2157 &gt; Audio Listening Test</c>: opens a new, unsaved scene with a camera, an audio
    /// listener and <see cref="AudioListeningTest"/>, then enters Play Mode. Nothing is written to the project; the
    /// user is asked to save the open scene first if it has changes.
    /// </summary>
    public static class AudioListeningTestMenu
    {
        /// <summary>Builds the listening scene and starts it.</summary>
        [MenuItem("Wardline 2157/Audio Listening Test")]
        public static void Open()
        {
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Camera");
            var c = cam.AddComponent<Camera>();
            c.orthographic = true;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(0.08f, 0.09f, 0.16f);
            cam.AddComponent<AudioListener>();
            new GameObject("Audio Listening Test").AddComponent<AudioListeningTest>();
            EditorApplication.isPlaying = true;
        }
    }
}
