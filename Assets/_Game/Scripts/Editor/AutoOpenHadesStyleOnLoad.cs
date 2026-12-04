using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Survival2D.Editor
{
    /// <summary>
    /// Automatically opens Assets/_Game/Scenes/HadesStyle.unity in the Unity Editor
    /// whenever the Editor opens on an empty Untitled scene.
    /// </summary>
    [InitializeOnLoad]
    public static class AutoOpenHadesStyleOnLoad
    {
        private const string MainScenePath = "Assets/_Game/Scenes/HadesStyle.unity";

        static AutoOpenHadesStyleOnLoad()
        {
            EditorApplication.delayCall += OpenIfUntitled;
        }

        private static void OpenIfUntitled()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && File.Exists(MainScenePath))
            {
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            }
        }
    }
}
