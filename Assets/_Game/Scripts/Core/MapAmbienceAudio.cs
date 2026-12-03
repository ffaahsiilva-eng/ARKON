using UnityEngine;
using Survival2D.UI;

namespace Survival2D.Core
{
    /// <summary>
    /// Plays continuous looping ambient nature/crow audio while the player is in the starting map,
    /// pausing during loading and character selection screens.
    /// </summary>
    public class MapAmbienceAudio : MonoBehaviour
    {
        private AudioSource ambienceSource;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<MapAmbienceAudio>() != null) return;
            var go = new GameObject("ArkonMapAmbienceAudio");
            DontDestroyOnLoad(go);
            go.AddComponent<MapAmbienceAudio>();
        }

        private void Awake()
        {
            AudioClip clip = Resources.Load<AudioClip>("Audio/MapAmbience");
            if (clip == null) return;

            ambienceSource = gameObject.AddComponent<AudioSource>();
            ambienceSource.clip = clip;
            ambienceSource.loop = true;
            ambienceSource.playOnAwake = false;
            ambienceSource.spatialBlend = 0f;
            ambienceSource.volume = 0.45f;
        }

        private void Update()
        {
            if (ambienceSource == null) return;

            bool shouldPlay = !ArkonLoadingScreen.IsShowing && !ArkonCharacterSelectScreen.IsShowing;
            if (shouldPlay)
            {
                if (!ambienceSource.isPlaying) ambienceSource.Play();
            }
            else if (ambienceSource.isPlaying)
            {
                ambienceSource.Pause();
            }
        }
    }
}
