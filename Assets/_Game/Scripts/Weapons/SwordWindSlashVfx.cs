using UnityEngine;
using UnityEngine.Video;

namespace Survival2D.Weapons
{
    /// <summary>
    /// Pre-warmed video VFX attached to the sword tip during slash attacks,
    /// keeping position, orientation, and playback speed synchronized with the swing.
    /// </summary>
    public class SwordWindSlashVfx : MonoBehaviour
    {
        [SerializeField] private float quadScale = 1.25f;
        [SerializeField] private float chromaOpacity = 1.35f;

        private VideoClip windClip;
        private GameObject quadRoot;
        private MeshRenderer quadRenderer;
        private VideoPlayer videoPlayer;
        private RenderTexture rt;
        private Material mat;
        private Camera mainCamera;

        private bool isPlaying;
        private bool waitingFirstFrame;
        private float elapsed;
        private float activeDuration = 0.34f;

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");

        private void Awake()
        {
            windClip = Resources.Load<VideoClip>("VFX/SwordWindSlash");
            if (windClip == null) return;

            mainCamera = Camera.main;

            quadRoot = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quadRoot.name = "SwordTipWindVFX";
            quadRoot.transform.SetParent(transform, false);
            quadRoot.transform.localScale = new Vector3(quadScale, quadScale, 1f);
            var col = quadRoot.GetComponent<Collider>();
            if (col != null) Destroy(col);

            rt = new RenderTexture(256, 256, 0, RenderTextureFormat.ARGB32);
            rt.Create();
            ClearRenderTexture(rt);

            Material template = Resources.Load<Material>("VFX/Mat_SwordWindSlash");
            if (template != null)
            {
                mat = new Material(template);
            }
            else
            {
                Shader windShader = Shader.Find("Survival2D/WindSlashVideoURP");
                if (windShader == null) windShader = Shader.Find("Survival2D/DustVideoChromaKeyURP");
                if (windShader != null)
                {
                    mat = new Material(windShader);
                }
                else
                {
                    Material fallbackMat = Resources.Load<Material>("VFX/Mat_VFX_CortePersonagem");
                    mat = fallbackMat != null ? new Material(fallbackMat) : new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                }
            }
            mat.SetTexture(BaseMapId, rt);
            mat.mainTexture = rt;
            if (mat.HasProperty(OpacityId)) mat.SetFloat(OpacityId, chromaOpacity);

            quadRenderer = quadRoot.GetComponent<MeshRenderer>();
            quadRenderer.sharedMaterial = mat;
            quadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            quadRenderer.receiveShadows = false;
            quadRenderer.enabled = false;

            videoPlayer = quadRoot.AddComponent<VideoPlayer>();
            videoPlayer.playOnAwake = false;
            videoPlayer.isLooping = false;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = rt;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            videoPlayer.waitForFirstFrame = true;
            videoPlayer.sendFrameReadyEvents = true;
            videoPlayer.clip = windClip;

            videoPlayer.frameReady += (source, frameIdx) =>
            {
                if (isPlaying && waitingFirstFrame)
                {
                    waitingFirstFrame = false;
                    if (quadRenderer != null) quadRenderer.enabled = true;
                }
            };

            videoPlayer.loopPointReached += (source) =>
            {
                StopVfx();
            };

            videoPlayer.Prepare();
            quadRoot.SetActive(false);
        }

        public void PlaySlash(float duration)
        {
            if (windClip == null || videoPlayer == null || quadRenderer == null || quadRoot == null) return;

            activeDuration = Mathf.Max(0.15f, duration);
            elapsed = 0f;
            isPlaying = true;
            waitingFirstFrame = true;
            quadRenderer.enabled = false;
            quadRoot.SetActive(true);

            ClearRenderTexture(rt);

            double clipLen = videoPlayer.length > 0.05 ? videoPlayer.length : windClip.length;
            if (clipLen > 0.05)
            {
                videoPlayer.playbackSpeed = Mathf.Clamp((float)(clipLen / activeDuration), 0.5f, 5.0f);
            }

            videoPlayer.Stop();
            videoPlayer.time = 0;
            videoPlayer.Play();
        }

        public void SyncToSwordTip(Vector3 tipWorldPos, Vector3 bladeWorldDir)
        {
            if (!isPlaying || quadRoot == null) return;

            if (mainCamera == null) mainCamera = Camera.main;

            quadRoot.transform.position = tipWorldPos;
            if (mainCamera != null && bladeWorldDir.sqrMagnitude > 0.001f)
            {
                Vector3 toCam = mainCamera.transform.forward;
                quadRoot.transform.rotation = Quaternion.LookRotation(toCam, bladeWorldDir.normalized);
            }
        }

        private void LateUpdate()
        {
            if (!isPlaying) return;

            elapsed += Time.deltaTime;
            if (elapsed >= activeDuration)
            {
                StopVfx();
            }
        }

        public void StopVfx()
        {
            isPlaying = false;
            waitingFirstFrame = false;
            if (quadRenderer != null) quadRenderer.enabled = false;
            if (quadRoot != null) quadRoot.SetActive(false);
            if (videoPlayer != null && videoPlayer.isPlaying) videoPlayer.Stop();
        }

        private static void ClearRenderTexture(RenderTexture target)
        {
            if (target == null) return;
            var prev = RenderTexture.active;
            RenderTexture.active = target;
            GL.Clear(true, true, Color.clear);
            RenderTexture.active = prev;
        }

        private void OnDestroy()
        {
            if (rt != null)
            {
                rt.Release();
                Destroy(rt);
            }
            if (mat != null) Destroy(mat);
            if (quadRoot != null) Destroy(quadRoot);
        }
    }
}
