using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

namespace Survival2D.Enemies
{
    /// <summary>
    /// Pooled video VFX player that plays the transparent dust-swirl clip at enemy death positions.
    /// Pre-warms VideoPlayers and uses a chroma-key URP shader to key out the dark video background.
    /// </summary>
    public class EnemyDeathDustPool : MonoBehaviour
    {
        public static EnemyDeathDustPool Instance { get; private set; }

        [Header("Video & Material")]
        [SerializeField] private VideoClip dustClip;
        [SerializeField] private Material dustMaterialTemplate;
        [SerializeField] private int poolSize = 6;
        [SerializeField] private float effectScale = 3.2f;
        [SerializeField] private float verticalOffset = 0.85f;
        [SerializeField] private float maxDuration = 1.25f;

        private class DustSlot
        {
            public GameObject root;
            public MeshRenderer renderer;
            public VideoPlayer player;
            public RenderTexture rt;
            public Material mat;
            public bool inUse;
            public float elapsed;
            public bool waitingFirstFrame;
        }

        private readonly List<DustSlot> slots = new List<DustSlot>();
        private Camera mainCamera;
        private Shader fallbackShader;

        public static void SpawnAt(Vector3 worldPos)
        {
            if (Instance == null)
            {
                var go = new GameObject("EnemyDeathDustPool");
                Instance = go.AddComponent<EnemyDeathDustPool>();
            }
            Instance.PlayEffectAt(worldPos);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            mainCamera = Camera.main;

            if (dustClip == null) dustClip = Resources.Load<VideoClip>("VFX/EnemyDeathSkull");
            if (dustMaterialTemplate == null) dustMaterialTemplate = Resources.Load<Material>("VFX/Mat_EnemyDeathDust");
            fallbackShader = Shader.Find("Survival2D/DustVideoChromaKeyURP");

            BuildPool();
        }

        private void BuildPool()
        {
            if (dustClip == null) return;

            for (int i = 0; i < poolSize; i++)
            {
                slots.Add(CreateSlot(i));
            }
        }

        private DustSlot CreateSlot(int index)
        {
            var slot = new DustSlot();

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = $"DustVFX_{index}";
            quad.transform.SetParent(transform, false);
            quad.transform.localScale = new Vector3(effectScale, effectScale, 1f);
            Destroy(quad.GetComponent<Collider>());

            var rt = new RenderTexture(256, 256, 0, RenderTextureFormat.ARGB32);
            rt.Create();
            ClearRenderTexture(rt);

            Material mat;
            if (dustMaterialTemplate != null)
            {
                mat = new Material(dustMaterialTemplate);
            }
            else if (fallbackShader != null)
            {
                mat = new Material(fallbackShader);
            }
            else
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            }

            mat.SetTexture("_BaseMap", rt);
            mat.mainTexture = rt;

            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.enabled = false;

            var vp = quad.AddComponent<VideoPlayer>();
            vp.playOnAwake = false;
            vp.isLooping = false;
            vp.renderMode = VideoRenderMode.RenderTexture;
            vp.targetTexture = rt;
            vp.audioOutputMode = VideoAudioOutputMode.None;
            vp.waitForFirstFrame = true;
            vp.sendFrameReadyEvents = true;
            vp.clip = dustClip;

            vp.frameReady += (source, frameIdx) =>
            {
                if (slot.inUse && slot.waitingFirstFrame)
                {
                    slot.waitingFirstFrame = false;
                    if (slot.renderer != null) slot.renderer.enabled = true;
                }
            };

            vp.loopPointReached += (source) =>
            {
                ReleaseSlot(slot);
            };

            vp.Prepare();

            slot.root = quad;
            slot.renderer = mr;
            slot.player = vp;
            slot.rt = rt;
            slot.mat = mat;
            return slot;
        }

        private void PlayEffectAt(Vector3 worldPos)
        {
            if (dustClip == null || slots.Count == 0) return;
            if (mainCamera == null) mainCamera = Camera.main;

            DustSlot chosen = null;
            float oldestTime = -1f;
            foreach (var s in slots)
            {
                if (!s.inUse)
                {
                    chosen = s;
                    break;
                }
                if (s.elapsed > oldestTime)
                {
                    oldestTime = s.elapsed;
                    chosen = s;
                }
            }

            if (chosen == null) return;

            chosen.inUse = true;
            chosen.elapsed = 0f;
            chosen.waitingFirstFrame = true;
            chosen.renderer.enabled = false;

            ClearRenderTexture(chosen.rt);

            chosen.root.transform.position = worldPos + Vector3.up * verticalOffset;
            if (mainCamera != null)
            {
                chosen.root.transform.rotation = mainCamera.transform.rotation;
            }

            chosen.player.Stop();
            chosen.player.time = 0;
            chosen.player.Play();
        }

        private void LateUpdate()
        {
            if (mainCamera == null) mainCamera = Camera.main;

            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (!s.inUse) continue;

                s.elapsed += Time.deltaTime;
                if (mainCamera != null)
                {
                    s.root.transform.rotation = mainCamera.transform.rotation;
                }

                // Fallback in case frameReady fired synchronously or video finished
                if (s.waitingFirstFrame && s.elapsed > 0.05f && s.player.isPlaying)
                {
                    s.waitingFirstFrame = false;
                    s.renderer.enabled = true;
                }

                if (s.elapsed >= maxDuration)
                {
                    ReleaseSlot(s);
                }
            }
        }

        private void ReleaseSlot(DustSlot slot)
        {
            if (!slot.inUse) return;
            slot.inUse = false;
            slot.waitingFirstFrame = false;
            slot.elapsed = 0f;

            if (slot.renderer != null) slot.renderer.enabled = false;
            if (slot.player != null)
            {
                slot.player.Stop();
                slot.player.time = 0;
                slot.player.Prepare();
            }
            ClearRenderTexture(slot.rt);
        }

        private static void ClearRenderTexture(RenderTexture rt)
        {
            if (rt == null) return;
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, Color.clear);
            RenderTexture.active = prev;
        }

        private void OnDestroy()
        {
            foreach (var s in slots)
            {
                if (s.rt != null)
                {
                    s.rt.Release();
                    Destroy(s.rt);
                }
                if (s.mat != null) Destroy(s.mat);
            }
            slots.Clear();
            if (Instance == this) Instance = null;
        }

        public void SetConfig(VideoClip clip, Material matTemplate)
        {
            dustClip = clip;
            dustMaterialTemplate = matTemplate;
        }
    }
}
