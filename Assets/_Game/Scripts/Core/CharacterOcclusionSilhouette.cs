using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Survival2D.Core
{
    /// <summary>
    /// Attaches to any character (Player, Enemy, NPC) to ensure they are never hidden behind obstacles,
    /// roofs, walls, cars, or trees. When occluded, a pixel-perfect companion renderer draws the character's
    /// real textured appearance framed by a vibrant, stylish cartoon comic border (ZTest Greater pass).
    /// </summary>
    [DisallowMultipleComponent]
    public class CharacterOcclusionSilhouette : MonoBehaviour
    {
        [Header("Shader Reference")]
        [SerializeField] private Shader silhouetteShader;

        [Header("Occluded Border (Comic Ink Rim)")]
        [Tooltip("Color of the outer border when the character is behind obstacles.")]
        [SerializeField] private Color borderColor = new Color(0f, 0.95f, 1f, 1f); // Electric Cyan default

        [Range(0.2f, 0.95f)]
        [SerializeField] private float borderThreshold = 0.52f;

        [Range(0.01f, 0.25f)]
        [SerializeField] private float borderSmooth = 0.05f;

        [Range(0f, 1f)]
        [SerializeField] private float borderStrength = 0.98f;

        [Tooltip("Slight extrusion along vertex normals so the border hugs outside the silhouette.")]
        [Range(0f, 0.08f)]
        [SerializeField] private float borderExpand = 0.022f;

        [Header("Character Model Preservation")]
        [Range(0.2f, 1f)]
        [SerializeField] private float occludedAlpha = 0.94f;

        [Tooltip("Brightness multiplier so the character is clearly legible and vivid through dark roofs.")]
        [Range(0.5f, 2.5f)]
        [SerializeField] private float occludedBrightness = 1.30f;

        [Header("Inner Contour Glow")]
        [SerializeField] private Color innerGlowColor = new Color(0.1f, 0.85f, 1f, 1f);

        [Range(0f, 1f)]
        [SerializeField] private float innerGlowStrength = 0.35f;

        private class GhostPair
        {
            public Renderer sourceRenderer;
            public Renderer ghostRenderer;
            public GameObject ghostObject;
            public Material ghostMaterial;
            public bool isSkinned;
        }

        private readonly List<GhostPair> ghostPairs = new List<GhostPair>();
        private bool isInitialized;

        private void Awake()
        {
            EnsureShaderLoaded();
        }

        private void Start()
        {
            InitializeSilhouetteGhosts();
        }

        private void OnEnable()
        {
            if (isInitialized)
            {
                SetGhostsActive(true);
            }
        }

        private void OnDisable()
        {
            SetGhostsActive(false);
        }

        private void OnDestroy()
        {
            CleanupGhosts();
        }

        private void LateUpdate()
        {
            if (!isInitialized) return;

            for (int i = ghostPairs.Count - 1; i >= 0; i--)
            {
                var pair = ghostPairs[i];
                if (pair.sourceRenderer == null || pair.ghostObject == null)
                {
                    if (pair.ghostObject != null) Destroy(pair.ghostObject);
                    ghostPairs.RemoveAt(i);
                    continue;
                }

                bool shouldBeActive = pair.sourceRenderer.enabled && pair.sourceRenderer.gameObject.activeInHierarchy;
                if (pair.ghostObject.activeSelf != shouldBeActive)
                {
                    pair.ghostObject.SetActive(shouldBeActive);
                }

                // If non-skinned mesh renderer, sync position/rotation in case it moved relative to parent
                if (!pair.isSkinned && shouldBeActive)
                {
                    pair.ghostObject.transform.position = pair.sourceRenderer.transform.position;
                    pair.ghostObject.transform.rotation = pair.sourceRenderer.transform.rotation;
                    pair.ghostObject.transform.localScale = pair.sourceRenderer.transform.lossyScale;
                }
            }
        }

        public void InitializeSilhouetteGhosts()
        {
            if (isInitialized) return;
            EnsureShaderLoaded();

            if (silhouetteShader == null)
            {
                Debug.LogWarning("[CharacterOcclusionSilhouette] Shader 'Survival2D/CharacterOcclusionSilhouetteURP' not found!");
                return;
            }

            CleanupGhosts();

            // Collect all valid renderers (excluding any pre-existing ghosts)
            var renderers = GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                if (r == null || r.gameObject.name.Contains("SilhouetteGhost")) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

                if (r is SkinnedMeshRenderer smr)
                {
                    CreateSkinnedGhost(smr);
                }
                else if (r is MeshRenderer mr)
                {
                    CreateMeshGhost(mr);
                }
            }

            isInitialized = true;
        }

        private void CreateSkinnedGhost(SkinnedMeshRenderer sourceSmr)
        {
            if (sourceSmr.sharedMesh == null) return;

            var ghostObj = new GameObject($"SilhouetteGhost_{sourceSmr.gameObject.name}");
            ghostObj.transform.SetParent(sourceSmr.transform.parent, false);
            ghostObj.transform.localPosition = sourceSmr.transform.localPosition;
            ghostObj.transform.localRotation = sourceSmr.transform.localRotation;
            ghostObj.transform.localScale = sourceSmr.transform.localScale;

            var ghostSmr = ghostObj.AddComponent<SkinnedMeshRenderer>();
            ghostSmr.sharedMesh = sourceSmr.sharedMesh;
            ghostSmr.bones = sourceSmr.bones;
            ghostSmr.rootBone = sourceSmr.rootBone;
            ghostSmr.updateWhenOffscreen = true;
            ghostSmr.shadowCastingMode = ShadowCastingMode.Off;
            ghostSmr.receiveShadows = false;
            ghostSmr.lightProbeUsage = LightProbeUsage.Off;
            ghostSmr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            Material ghostMat = CreateSilhouetteMaterial(sourceSmr.sharedMaterial);
            ghostSmr.sharedMaterial = ghostMat;

            ghostPairs.Add(new GhostPair
            {
                sourceRenderer = sourceSmr,
                ghostRenderer = ghostSmr,
                ghostObject = ghostObj,
                ghostMaterial = ghostMat,
                isSkinned = true
            });
        }

        private void CreateMeshGhost(MeshRenderer sourceMr)
        {
            var filter = sourceMr.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return;

            var ghostObj = new GameObject($"SilhouetteGhost_{sourceMr.gameObject.name}");
            ghostObj.transform.SetParent(sourceMr.transform.parent, false);
            ghostObj.transform.position = sourceMr.transform.position;
            ghostObj.transform.rotation = sourceMr.transform.rotation;
            ghostObj.transform.localScale = sourceMr.transform.lossyScale;

            var ghostFilter = ghostObj.AddComponent<MeshFilter>();
            ghostFilter.sharedMesh = filter.sharedMesh;

            var ghostMr = ghostObj.AddComponent<MeshRenderer>();
            ghostMr.shadowCastingMode = ShadowCastingMode.Off;
            ghostMr.receiveShadows = false;
            ghostMr.lightProbeUsage = LightProbeUsage.Off;
            ghostMr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            Material ghostMat = CreateSilhouetteMaterial(sourceMr.sharedMaterial);
            ghostMr.sharedMaterial = ghostMat;

            ghostPairs.Add(new GhostPair
            {
                sourceRenderer = sourceMr,
                ghostRenderer = ghostMr,
                ghostObject = ghostObj,
                ghostMaterial = ghostMat,
                isSkinned = false
            });
        }

        private Material CreateSilhouetteMaterial(Material sourceMat)
        {
            var mat = new Material(silhouetteShader)
            {
                name = $"Mat_OccludedSilhouette_{gameObject.name}",
                hideFlags = HideFlags.DontSave
            };

            // Copy base texture from source material
            Texture baseTex = null;
            Color baseCol = Color.white;

            if (sourceMat != null)
            {
                if (sourceMat.HasProperty("_BaseMap")) baseTex = sourceMat.GetTexture("_BaseMap");
                else if (sourceMat.HasProperty("_MainTex")) baseTex = sourceMat.GetTexture("_MainTex");

                if (sourceMat.HasProperty("_BaseColor")) baseCol = sourceMat.GetColor("_BaseColor");
                else if (sourceMat.HasProperty("_Color")) baseCol = sourceMat.GetColor("_Color");
            }

            if (baseTex != null) mat.SetTexture("_BaseMap", baseTex);
            mat.SetColor("_BaseColor", baseCol);
            mat.SetColor("_BorderColor", borderColor);
            mat.SetFloat("_BorderThreshold", borderThreshold);
            mat.SetFloat("_BorderSmooth", borderSmooth);
            mat.SetFloat("_BorderStrength", borderStrength);
            mat.SetFloat("_BorderExpand", borderExpand);
            mat.SetFloat("_OccludedAlpha", occludedAlpha);
            mat.SetFloat("_OccludedBrightness", occludedBrightness);
            mat.SetColor("_InnerGlowColor", innerGlowColor);
            mat.SetFloat("_InnerGlowStrength", innerGlowStrength);

            mat.renderQueue = (int)RenderQueue.Transparent + 150;
            return mat;
        }

        public void SetBorderColor(Color border, Color innerGlow)
        {
            borderColor = border;
            innerGlowColor = innerGlow;
            UpdateMaterialProperties();
        }

        public void SetOcclusionStyle(Color border, float width, float alpha, float brightness)
        {
            borderColor = border;
            borderExpand = width;
            occludedAlpha = alpha;
            occludedBrightness = brightness;
            UpdateMaterialProperties();
        }

        private void UpdateMaterialProperties()
        {
            foreach (var pair in ghostPairs)
            {
                if (pair.ghostMaterial != null)
                {
                    pair.ghostMaterial.SetColor("_BorderColor", borderColor);
                    pair.ghostMaterial.SetFloat("_BorderThreshold", borderThreshold);
                    pair.ghostMaterial.SetFloat("_BorderSmooth", borderSmooth);
                    pair.ghostMaterial.SetFloat("_BorderStrength", borderStrength);
                    pair.ghostMaterial.SetFloat("_BorderExpand", borderExpand);
                    pair.ghostMaterial.SetFloat("_OccludedAlpha", occludedAlpha);
                    pair.ghostMaterial.SetFloat("_OccludedBrightness", occludedBrightness);
                    pair.ghostMaterial.SetColor("_InnerGlowColor", innerGlowColor);
                    pair.ghostMaterial.SetFloat("_InnerGlowStrength", innerGlowStrength);
                }
            }
        }

        private void SetGhostsActive(bool active)
        {
            foreach (var pair in ghostPairs)
            {
                if (pair.ghostObject != null)
                {
                    pair.ghostObject.SetActive(active);
                }
            }
        }

        private void CleanupGhosts()
        {
            foreach (var pair in ghostPairs)
            {
                if (pair.ghostObject != null)
                {
                    Destroy(pair.ghostObject);
                }
                if (pair.ghostMaterial != null)
                {
                    Destroy(pair.ghostMaterial);
                }
            }
            ghostPairs.Clear();
            isInitialized = false;
        }

        private void EnsureShaderLoaded()
        {
            if (silhouetteShader == null)
            {
                silhouetteShader = Shader.Find("Survival2D/CharacterOcclusionSilhouetteURP");
            }
        }

        /// <summary>
        /// Convenience static helper to attach or update occlusion silhouette on any target.
        /// </summary>
        public static CharacterOcclusionSilhouette AddOrUpdate(GameObject target, Color borderCol, Color innerGlowCol, float expand = 0.022f)
        {
            if (target == null) return null;
            var sil = target.GetComponent<CharacterOcclusionSilhouette>();
            if (sil == null) sil = target.AddComponent<CharacterOcclusionSilhouette>();
            sil.borderColor = borderCol;
            sil.innerGlowColor = innerGlowCol;
            sil.borderExpand = expand;
            if (sil.isInitialized)
            {
                sil.UpdateMaterialProperties();
            }
            return sil;
        }
    }
}
