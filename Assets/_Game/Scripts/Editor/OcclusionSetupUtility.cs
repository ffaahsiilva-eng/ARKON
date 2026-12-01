using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Survival2D.Core;
using Survival2D.Enemies;

namespace Survival2D.Editor
{
    /// <summary>
    /// Automatically ensures Layer 8 ("Enemy"), CharacterOcclusionFeature on Hades3D_Renderer.asset,
    /// Stencil setup on Hero/Enemy materials, and clean scene CharacterOcclusionSilhouette setup.
    /// </summary>
    [InitializeOnLoad]
    public static class OcclusionSetupUtility
    {
        private const string RendererAssetPath = "Assets/_Game/Settings/Hades3D_Renderer.asset";
        private const string HelperShaderPath = "Assets/_Game/Shaders/CharacterOcclusionSilhouetteURP.shader";
        private const string HeroMatPath = "Assets/_Game/Materials/Mat_HeroFBX_CartoonLite.mat";
        private const string EnemyMatPath = "Assets/_Game/Materials/Mat_EnemyFBX_CartoonLite_0.mat";
        private const string SetupPrefKey = "Survival2D_OcclusionFeature_v1";

        static OcclusionSetupUtility()
        {
            EditorApplication.delayCall += RunAutoSetupIfNeeded;
        }

        private static void RunAutoSetupIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorPrefs.GetBool(SetupPrefKey, false))
            {
                // Still verify renderer feature hasn't been stripped
                var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererAssetPath);
                if (rd != null && HasOcclusionFeature(rd)) return;
            }

            ApplyOcclusionPipelineSetup(saveOpenScenes: false);
            EditorPrefs.SetBool(SetupPrefKey, true);
        }

        [MenuItem("Survival Game/11. Configurar Borda & Silhueta (Stencil URP)")]
        public static void ApplyOcclusionMenu()
        {
            ApplyOcclusionPipelineSetup(saveOpenScenes: true);
            EditorUtility.DisplayDialog(
                "Silhueta & Borda URP Configuradas!",
                "Pipeline atualizado com sucesso:\n" +
                "• Layer 'Enemy' (8) e 'Player' (6) configuradas\n" +
                "• CharacterOcclusionFeature adicionada em Hades3D_Renderer.asset\n" +
                "• Stencil anti-auto-oclusão ativo nos materiais de Herói e Monstros\n" +
                "• Objetos antigos SilhouetteGhost removidos da cena",
                "OK"
            );
        }

        public static void ApplyOcclusionPipelineSetup(bool saveOpenScenes)
        {
            EnsureLayersExist();
            EnsureRendererFeature();
            EnsureCharacterMaterialStencil(HeroMatPath);
            EnsureCharacterMaterialStencil(EnemyMatPath);
            RefreshActiveSceneCharacters(saveOpenScenes);
            AssetDatabase.SaveAssets();
        }

        private static void EnsureLayersExist()
        {
            var tagManagerAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tagManagerAssets == null || tagManagerAssets.Length == 0) return;

            var so = new SerializedObject(tagManagerAssets[0]);
            var layersProp = so.FindProperty("layers");
            if (layersProp == null || !layersProp.isArray) return;

            bool changed = false;
            changed |= TrySetLayerName(layersProp, CharacterOcclusionSilhouette.PlayerLayerIndex, "Player");
            changed |= TrySetLayerName(layersProp, CharacterOcclusionSilhouette.EnemyLayerIndex, "Enemy");

            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static bool TrySetLayerName(SerializedProperty layersProp, int index, string desiredName)
        {
            if (index < 0 || index >= layersProp.arraySize) return false;
            var prop = layersProp.GetArrayElementAtIndex(index);
            if (string.IsNullOrEmpty(prop.stringValue))
            {
                prop.stringValue = desiredName;
                return true;
            }
            return false;
        }

        private static bool HasOcclusionFeature(UniversalRendererData rd)
        {
            if (rd == null || rd.rendererFeatures == null) return false;
            foreach (var f in rd.rendererFeatures)
            {
                if (f is CharacterOcclusionFeature) return true;
            }
            return false;
        }

        private static void EnsureRendererFeature()
        {
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererAssetPath);
            if (rendererData == null)
            {
                Debug.LogWarning($"[OcclusionSetupUtility] Renderer asset não encontrado em {RendererAssetPath}");
                return;
            }

            Shader helperShader = AssetDatabase.LoadAssetAtPath<Shader>(HelperShaderPath);

            // Update existing feature if present
            foreach (var f in rendererData.rendererFeatures)
            {
                if (f is CharacterOcclusionFeature existing)
                {
                    existing.settings.playerLayerMask = 1 << CharacterOcclusionSilhouette.PlayerLayerIndex;
                    existing.settings.enemyLayerMask = 1 << CharacterOcclusionSilhouette.EnemyLayerIndex;
                    if (helperShader != null) existing.settings.occlusionHelperShader = helperShader;
                    EditorUtility.SetDirty(existing);
                    rendererData.SetDirty();
                    return;
                }
            }

            // Create and attach new CharacterOcclusionFeature
            var feature = ScriptableObject.CreateInstance<CharacterOcclusionFeature>();
            feature.name = "CharacterOcclusionFeature";
            feature.settings.passEvent = RenderPassEvent.AfterRenderingOpaques;
            feature.settings.playerLayerMask = 1 << CharacterOcclusionSilhouette.PlayerLayerIndex;
            feature.settings.enemyLayerMask = 1 << CharacterOcclusionSilhouette.EnemyLayerIndex;
            feature.settings.playerBorderColor = new Color(0.0f, 0.92f, 1.0f, 1.0f);
            feature.settings.enemyBorderColor = new Color(1.0f, 0.22f, 0.26f, 1.0f);
            feature.settings.borderWidth = 0.036f;
            if (helperShader != null) feature.settings.occlusionHelperShader = helperShader;

            AssetDatabase.AddObjectToAsset(feature, rendererData);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

            var so = new SerializedObject(rendererData);
            var featuresProp = so.FindProperty("m_RendererFeatures");
            var mapProp = so.FindProperty("m_RendererFeatureMap");

            if (featuresProp != null && mapProp != null)
            {
                int idx = featuresProp.arraySize;
                featuresProp.InsertArrayElementAtIndex(idx);
                featuresProp.GetArrayElementAtIndex(idx).objectReferenceValue = feature;

                int mapIdx = mapProp.arraySize;
                mapProp.InsertArrayElementAtIndex(mapIdx);
                mapProp.GetArrayElementAtIndex(mapIdx).longValue = localId;

                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                rendererData.rendererFeatures.Add(feature);
            }

            feature.Create();
            rendererData.SetDirty();
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(rendererData);
        }

        private static void EnsureCharacterMaterialStencil(string matPath)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) return;
            if (!mat.HasProperty("_StencilRef")) return;

            mat.SetFloat("_StencilRef", 1f);
            mat.SetFloat("_StencilWriteMask", 1f);
            mat.SetFloat("_StencilComp", (float)CompareFunction.Always);
            mat.SetFloat("_StencilPass", (float)StencilOp.Replace);
            EditorUtility.SetDirty(mat);
        }

        private static void RefreshActiveSceneCharacters(bool saveScene)
        {
            bool sceneModified = false;

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                var sil = player.GetComponent<CharacterOcclusionSilhouette>();
                if (sil == null) sil = player.AddComponent<CharacterOcclusionSilhouette>();
                sil.ConfigureOcclusion();
                EditorUtility.SetDirty(player);
                sceneModified = true;
            }

            var enemies = Object.FindObjectsByType<IsometricEnemy>();
            foreach (var e in enemies)
            {
                if (e == null) continue;
                var sil = e.GetComponent<CharacterOcclusionSilhouette>();
                if (sil == null) sil = e.gameObject.AddComponent<CharacterOcclusionSilhouette>();
                sil.ConfigureOcclusion();
                EditorUtility.SetDirty(e.gameObject);
                sceneModified = true;
            }

            if (sceneModified)
            {
                var activeScene = EditorSceneManager.GetActiveScene();
                EditorSceneManager.MarkSceneDirty(activeScene);
                if (saveScene)
                {
                    EditorSceneManager.SaveOpenScenes();
                }
            }
        }
    }
}
