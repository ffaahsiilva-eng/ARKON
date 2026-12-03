using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

namespace Survival2D.World
{
    /// <summary>
    /// Pooled video VFX player that plays the burst animation (BetaCoinDropBurst.mp4)
    /// when a dropped BetaCoin lands on the ground, using chroma-keying matching EnemyDeathSkullPool.
    /// </summary>
    public class BetaCoinDropVfxPool : MonoBehaviour
    {
        public static BetaCoinDropVfxPool Instance { get; private set; }

        [SerializeField] private int poolSize = 10;
        [SerializeField] private float effectScale = 1.65f;
        [SerializeField] private float verticalOffset = 0.78f;
        [SerializeField] private float maxDuration = 1.25f;

        private class VfxSlot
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

        private readonly List<VfxSlot> slots = new List<VfxSlot>();
        private VideoClip clip;
        private Material materialTemplate;
        private Shader fallbackShader;
        private Camera mainCamera;

        public static void SpawnAt(Vector3 worldPos)
        {
            if (Instance == null)
            {
                var go = new GameObject("BetaCoinDropVfxPool");
                Instance = go.AddComponent<BetaCoinDropVfxPool>();
            }
            Instance.PlayAt(worldPos);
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

            clip = Resources.Load<VideoClip>("VFX/BetaCoinDropBurst");
            materialTemplate = Resources.Load<Material>("VFX/Mat_EnemyDeathDust");
            fallbackShader = Shader.Find("Survival2D/DustVideoChromaKeyURP");
            if (clip == null) return;

            for (int i = 0; i < poolSize; i++)
            {
                slots.Add(CreateSlot(i));
            }
        }

        private VfxSlot CreateSlot(int index)
        {
            var slot = new VfxSlot();

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = $"BetaCoinVfx_{index}";
            quad.transform.SetParent(transform, false);
            quad.transform.localScale = new Vector3(effectScale, effectScale, 1f);
            var col = quad.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var rt = new RenderTexture(256, 256, 0, RenderTextureFormat.ARGB32);
            rt.Create();
            ClearRenderTexture(rt);

            Material mat;
            if (materialTemplate != null) mat = new Material(materialTemplate);
            else if (fallbackShader != null) mat = new Material(fallbackShader);
            else mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));

            mat.SetTexture("_BaseMap", rt);
            mat.mainTexture = rt;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);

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
            vp.skipOnDrop = true;
            vp.clip = clip;

            vp.frameReady += (source, frameIdx) =>
            {
                if (slot.inUse && slot.waitingFirstFrame)
                {
                    slot.waitingFirstFrame = false;
                    if (slot.renderer != null) slot.renderer.enabled = true;
                }
            };

            vp.loopPointReached += (source) => ReleaseSlot(slot);
            vp.Prepare();

            slot.root = quad;
            slot.renderer = mr;
            slot.player = vp;
            slot.rt = rt;
            slot.mat = mat;
            return slot;
        }

        private void PlayAt(Vector3 worldPos)
        {
            if (clip == null || slots.Count == 0) return;
            if (mainCamera == null) mainCamera = Camera.main;

            VfxSlot chosen = null;
            float oldest = -1f;
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (!s.inUse) { chosen = s; break; }
                if (s.elapsed > oldest) { oldest = s.elapsed; chosen = s; }
            }
            if (chosen == null) return;

            chosen.inUse = true;
            chosen.elapsed = 0f;
            chosen.waitingFirstFrame = true;
            chosen.renderer.enabled = false;
            ClearRenderTexture(chosen.rt);

            chosen.root.transform.position = new Vector3(worldPos.x, worldPos.y + verticalOffset, worldPos.z);
            if (mainCamera != null) chosen.root.transform.rotation = mainCamera.transform.rotation;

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
                if (mainCamera != null) s.root.transform.rotation = mainCamera.transform.rotation;

                if (s.waitingFirstFrame && s.player.isPlaying && s.player.frame >= 0)
                {
                    s.waitingFirstFrame = false;
                    s.renderer.enabled = true;
                }

                if (s.elapsed >= maxDuration) ReleaseSlot(s);
            }
        }

        private static void ReleaseSlot(VfxSlot slot)
        {
            if (slot == null) return;
            slot.inUse = false;
            slot.waitingFirstFrame = false;
            if (slot.renderer != null) slot.renderer.enabled = false;
            if (slot.player != null) slot.player.Stop();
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
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].rt != null)
                {
                    slots[i].rt.Release();
                    Destroy(slots[i].rt);
                }
            }
        }
    }
}
