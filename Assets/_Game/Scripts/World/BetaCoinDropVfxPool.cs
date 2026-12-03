using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;

namespace Survival2D.World
{
    /// <summary>
    /// Pooled video VFX player that plays the feather/spark burst animation (BetaCoinDropBurst.mp4)
    /// whenever a dropped BetaCoin lands on the ground.
    /// </summary>
    public class BetaCoinDropVfxPool : MonoBehaviour
    {
        public static BetaCoinDropVfxPool Instance { get; private set; }

        [SerializeField] private int poolSize = 8;
        [SerializeField] private float effectScale = 1.55f;
        [SerializeField] private float verticalOffset = 0.38f;
        [SerializeField] private float maxDuration = 1.1f;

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
            if (clip == null) return;

            for (int i = 0; i < poolSize; i++)
            {
                slots.Add(CreateSlot(i));
            }
        }

        private VfxSlot CreateSlot(int index)
        {
            var slot = new VfxSlot();

            var root = GameObject.CreatePrimitive(PrimitiveType.Quad);
            root.name = $"BetaCoinVfx_{index}";
            root.transform.SetParent(transform, false);
            var col = root.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var rt = new RenderTexture(256, 256, 0, RenderTextureFormat.ARGB32);
            rt.Create();

            Shader sh = materialTemplate != null ? materialTemplate.shader : Shader.Find("Universal Render Pipeline/Unlit");
            var mat = materialTemplate != null ? new Material(materialTemplate) : new Material(sh);
            mat.mainTexture = rt;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", rt);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", rt);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);

            var mr = root.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var vp = root.AddComponent<VideoPlayer>();
            vp.playOnAwake = false;
            vp.isLooping = false;
            vp.clip = clip;
            vp.renderMode = VideoRenderMode.RenderTexture;
            vp.targetTexture = rt;
            vp.audioOutputMode = VideoAudioOutputMode.None;
            vp.skipOnDrop = true;

            root.SetActive(false);

            slot.root = root;
            slot.renderer = mr;
            slot.player = vp;
            slot.rt = rt;
            slot.mat = mat;
            return slot;
        }

        private void PlayAt(Vector3 worldPos)
        {
            if (clip == null || slots.Count == 0) return;

            VfxSlot chosen = null;
            for (int i = 0; i < slots.Count; i++)
            {
                if (!slots[i].inUse) { chosen = slots[i]; break; }
            }
            if (chosen == null) chosen = slots[0];

            chosen.inUse = true;
            chosen.elapsed = 0f;
            chosen.waitingFirstFrame = true;

            chosen.root.transform.position = worldPos + Vector3.up * verticalOffset;
            chosen.root.transform.localScale = Vector3.one * effectScale;
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera != null) chosen.root.transform.rotation = mainCamera.transform.rotation;

            chosen.renderer.enabled = false;
            chosen.root.SetActive(true);
            chosen.player.Stop();
            chosen.player.Play();
        }

        private void Update()
        {
            if (mainCamera == null) mainCamera = Camera.main;

            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (!s.inUse) continue;

                s.elapsed += Time.deltaTime;
                if (mainCamera != null) s.root.transform.rotation = mainCamera.transform.rotation;

                if (s.waitingFirstFrame && s.player.frame >= 0 && s.player.isPlaying)
                {
                    s.waitingFirstFrame = false;
                    s.renderer.enabled = true;
                }

                if (s.elapsed >= maxDuration || (!s.waitingFirstFrame && !s.player.isPlaying && s.elapsed > 0.2f))
                {
                    s.inUse = false;
                    s.player.Stop();
                    s.root.SetActive(false);
                }
            }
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
