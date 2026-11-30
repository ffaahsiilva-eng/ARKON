using UnityEngine;

namespace Survival2D.Core
{
    /// <summary>
    /// Flickers a Light component to simulate a torch flame.
    /// Uses Perlin noise for organic, non-repeating variation.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class TorchFlicker : MonoBehaviour
    {
        [SerializeField] private float baseIntensity = 3.5f;
        [SerializeField] private float flickerStrength = 0.8f;
        [SerializeField] private float flickerSpeed = 3.5f;
        [SerializeField] private float baseRange = 7f;
        [SerializeField] private float rangeFlicker = 0.5f;

        private Light torchLight;
        private float seed;

        private void Awake()
        {
            torchLight = GetComponent<Light>();
            seed = Random.Range(0f, 100f);
        }

        private void Update()
        {
            float t = Time.time * flickerSpeed + seed;
            float noise = Mathf.PerlinNoise(t, seed);
            torchLight.intensity = baseIntensity + (noise - 0.5f) * 2f * flickerStrength;
            torchLight.range     = baseRange + (Mathf.PerlinNoise(t + 50f, seed) - 0.5f) * rangeFlicker;
        }
    }
}
