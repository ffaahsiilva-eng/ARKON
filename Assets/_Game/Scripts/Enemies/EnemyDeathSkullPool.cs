using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

namespace Survival2D.Enemies
{
    /// <summary>
    /// Pooled video VFX player that plays the ghostly skull animation right when a monster dies.
    /// Uses the chroma-key URP shader to key out the dark video background.
    /// </summary>
    public class EnemyDeathSkullPool : MonoBehaviour
    {
        public static EnemyDeathSkullPool Instance { get; private set; }

        [Header("Video & Material")]
        [SerializeField] private VideoClip skullClip;
        [SerializeField] private Material materialTemplate;
        [SerializeField] private int poolSize = 6;
        [SerializeField] private float effectScale = 2.6f;
        [SerializeField] private float verticalOffset = 1.15f;
        [SerializeField] private float maxDuration = 1.35f;

        private class SkullSlot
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

        private readonly List<SkullSlot> slots = new List<SkullSlot>();
        private Camera mainCamera;
        private Shader fallbackShader;

        public static void SpawnAt(Vector3 worldPos)
        {
            if (Instance == null)
            {
                var go = new GameObject("EnemyDeathSkullPool");
                Instance = go.AddComponent<EnemyDeathSkullPool>();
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

            if (skullClip == null) skullClip = Resources.Load<VideoClip>("VFX/EnemyDeathSkull");
            if (materialTemplate == null) materialTemplate = Resources.Load<Material>("VFX/Mat_EnemyDeathDust");
            fallbackShader = Shader.Find("Survival2D/DustVideoChromaKeyURP");

            BuildPool();
        }

        private void BuildPool()
        {
            if (skullClip == null) return;

            for (int i = 0; i < poolSize; i++)
            {
                slots.Add(CreateSlot(i));
            }
        }

        private SkullSlot CreateSlot(int index)
        {
            var slot = new SkullSlot();

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = $"SkullVFX_{index}";
            quad.transform.SetParent(transform, false);
            quad.transform.localScale = new Vector3(effectScale, effectScale, 1f);
            Destroy(quad.GetComponent<Collider>());

            var rt = new RenderTexture(256, 256, 0, RenderTextureFormat.ARGB32);
            rt.Create();
            ClearRenderTexture(rt);

            Material mat;
            if (materialTemplate != null)
            {
                mat = new Material(materialTemplate);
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
            vp.clip = skullClip;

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
            if (skullClip == null || slots.Count == 0) return;
            if (mainCamera == null) mainCamera = Camera.main;

            SkullSlot chosen = null;
            float oldestTime = -1f;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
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

        private void ReleaseSlot(SkullSlot slot)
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
    }
}
