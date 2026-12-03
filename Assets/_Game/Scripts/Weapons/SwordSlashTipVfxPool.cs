using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Video;
using Survival2D.Player;

namespace Survival2D.Weapons
{
    /// <summary>
    /// Pooled video VFX player that plays the X-slash clip at the tip of the sword during slash attacks.
    /// Uses the chroma-key URP shader to key out the dark video background.
    /// </summary>
    public class SwordSlashTipVfxPool : MonoBehaviour
    {
        public static SwordSlashTipVfxPool Instance { get; private set; }

        [Header("Video & Material")]
        [SerializeField] private VideoClip slashClip;
        [SerializeField] private Material materialTemplate;
        [SerializeField] private int poolSize = 4;
        [SerializeField] private float effectScale = 4.2f;
        [SerializeField] private float playbackSpeed = 1.45f;
        [SerializeField] private float maxDuration = 0.9f;

        private class SlashSlot
        {
            public GameObject root;
            public MeshRenderer renderer;
            public VideoPlayer player;
            public RenderTexture rt;
            public Material mat;
            public OpenSwordArcModifier tipSource;
            public Vector3 lastPos;
            public bool flipX;
            public bool inUse;
            public float elapsed;
            public bool waitingFirstFrame;
        }

        private readonly List<SlashSlot> slots = new List<SlashSlot>();
        private Camera mainCamera;
        private Shader fallbackShader;

        public static void SpawnAt(Vector3 fallbackPos, OpenSwordArcModifier tipSource = null, bool flipX = false)
        {
            if (Instance == null)
            {
                var go = new GameObject("SwordSlashTipVfxPool");
                Instance = go.AddComponent<SwordSlashTipVfxPool>();
            }
            Instance.PlayEffectAt(fallbackPos, tipSource, flipX);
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

            if (slashClip == null) slashClip = Resources.Load<VideoClip>("VFX/SwordSlashTip");
            if (materialTemplate == null) materialTemplate = Resources.Load<Material>("VFX/Mat_EnemyDeathDust");
            fallbackShader = Shader.Find("Survival2D/DustVideoChromaKeyURP");

            BuildPool();
        }

        private void BuildPool()
        {
            if (slashClip == null) return;

            for (int i = 0; i < poolSize; i++)
            {
                slots.Add(CreateSlot(i));
            }
        }

        private SlashSlot CreateSlot(int index)
        {
            var slot = new SlashSlot();

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = $"SwordTipVFX_{index}";
            quad.transform.SetParent(transform, false);
            quad.transform.localScale = new Vector3(effectScale, effectScale, 1f);
            Destroy(quad.GetComponent<Collider>());

            var rt = new RenderTexture(512, 512, 0, RenderTextureFormat.ARGB32);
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
            vp.playbackSpeed = playbackSpeed;
            vp.waitForFirstFrame = true;
            vp.sendFrameReadyEvents = true;
            vp.clip = slashClip;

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

        private void PlayEffectAt(Vector3 fallbackPos, OpenSwordArcModifier tipSource, bool flipX)
        {
            if (slashClip == null || slots.Count == 0) return;
            if (mainCamera == null) mainCamera = Camera.main;

            SlashSlot chosen = null;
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
            chosen.tipSource = tipSource;
            chosen.flipX = flipX;
            chosen.lastPos = tipSource != null ? tipSource.GetSwordTipWorldPosition(fallbackPos) : fallbackPos;

            ClearRenderTexture(chosen.rt);

            chosen.root.transform.position = chosen.lastPos;
            chosen.root.transform.localScale = new Vector3(flipX ? -effectScale : effectScale, effectScale, 1f);
            if (mainCamera != null)
            {
                chosen.root.transform.rotation = mainCamera.transform.rotation;
            }

            chosen.player.Stop();
            chosen.player.time = 0;
            chosen.player.playbackSpeed = playbackSpeed;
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
                if (s.tipSource != null)
                {
                    s.lastPos = s.tipSource.GetSwordTipWorldPosition(s.lastPos);
                }
                s.root.transform.position = s.lastPos;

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

        private void ReleaseSlot(SlashSlot slot)
        {
            if (!slot.inUse) return;
            slot.inUse = false;
            slot.waitingFirstFrame = false;
            slot.elapsed = 0f;
            slot.tipSource = null;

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
