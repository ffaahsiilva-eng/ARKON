using UnityEngine;
using UnityEngine.Rendering;

namespace Survival2D.Core
{
    /// <summary>
    /// Configures any character (Player or Enemy) for clean, artifact-free occlusion rendering via
    /// CharacterOcclusionFeature:
    /// - Marks visible character pixels with Stencil Bit 0 (= 1) so self-occlusion never triggers in the open.
    /// - Assigns visual meshes to the Player (6) or Enemy (8) render layer so the URP Renderer Feature
    ///   draws preserved character bodies + outer borders strictly behind obstacles.
    /// </summary>
    [DisallowMultipleComponent]
    public class CharacterOcclusionSilhouette : MonoBehaviour
    {
        public const int PlayerLayerIndex = 6;
        public const int EnemyLayerIndex = 8;

        private static readonly int StencilRefId = Shader.PropertyToID("_StencilRef");
        private static readonly int StencilWriteMaskId = Shader.PropertyToID("_StencilWriteMask");
        private static readonly int StencilCompId = Shader.PropertyToID("_StencilComp");
        private static readonly int StencilPassId = Shader.PropertyToID("_StencilPass");

        private bool isConfigured;

        private void Start()
        {
            ConfigureOcclusion();
        }

        public void ConfigureOcclusion()
        {
            CleanupLegacyGhosts();

            bool isPlayer = CompareTag("Player");
            int targetLayer = ResolveVisualLayer(isPlayer);

            var renderers = GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                if (r == null) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (r.gameObject.name.StartsWith("SilhouetteGhost_")) continue;

                // Keep root physics colliders on their original layer; only move pure visual mesh GameObjects
                if (r.GetComponent<Collider>() == null && targetLayer >= 0 && targetLayer < 32)
                {
                    r.gameObject.layer = targetLayer;
                }

                // Enable Stencil Bit 0 write on this character's runtime material instances
                Material[] mats = Application.isPlaying ? r.materials : r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null) continue;
                    if (m.HasProperty(StencilRefId))
                    {
                        m.SetFloat(StencilRefId, 1f);
                        m.SetFloat(StencilWriteMaskId, 1f);
                        m.SetFloat(StencilCompId, (float)CompareFunction.Always);
                        m.SetFloat(StencilPassId, (float)StencilOp.Replace);
                    }
                }
            }

            isConfigured = true;
        }

        private void CleanupLegacyGhosts()
        {
            var transforms = GetComponentsInChildren<Transform>(true);
            for (int i = transforms.Length - 1; i >= 0; i--)
            {
                Transform t = transforms[i];
                if (t == null || t == transform) continue;
                if (t.name.StartsWith("SilhouetteGhost_"))
                {
                    if (Application.isPlaying) Destroy(t.gameObject);
                    else DestroyImmediate(t.gameObject);
                }
            }
        }

        private static int ResolveVisualLayer(bool isPlayer)
        {
            if (isPlayer)
            {
                int layer = LayerMask.NameToLayer("Player");
                return layer >= 0 ? layer : PlayerLayerIndex;
            }
            else
            {
                int layer = LayerMask.NameToLayer("Enemy");
                return layer >= 0 ? layer : EnemyLayerIndex;
            }
        }

        /// <summary>
        /// Convenience helper preserving backward-compatible signature for callers.
        /// </summary>
        public static CharacterOcclusionSilhouette AddOrUpdate(
            GameObject target,
            Color borderCol,
            Color innerGlowCol,
            float expand = 0.022f)
        {
            if (target == null) return null;
            _ = borderCol;
            _ = innerGlowCol;
            _ = expand;

            var sil = target.GetComponent<CharacterOcclusionSilhouette>();
            if (sil == null) sil = target.AddComponent<CharacterOcclusionSilhouette>();
            if (!sil.isConfigured && Application.isPlaying)
            {
                sil.ConfigureOcclusion();
            }
            return sil;
        }
    }
}
