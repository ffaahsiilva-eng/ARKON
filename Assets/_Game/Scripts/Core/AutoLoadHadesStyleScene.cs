using UnityEngine;
using UnityEngine.SceneManagement;
using Survival2D.Player;

namespace Survival2D.Core
{
    /// <summary>
    /// Ensures Play mode never accidentally runs on an empty Untitled scene.
    /// Automatically loads HadesStyle (the main 3D isometric world) if no player/scene is loaded.
    /// </summary>
    public static class AutoLoadHadesStyleScene
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureMain3DSceneLoaded()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName == "HadesStyle" || sceneName == "ARKON_Multiplayer_Test")
                return;

            if (Object.FindAnyObjectByType<IsometricPlayerController>() == null)
            {
                SceneManager.LoadScene("HadesStyle");
            }
        }
    }
}
