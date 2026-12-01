using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Survival2D.Core;

namespace Survival2D.Editor
{
    /// <summary>
    /// Automatically configures Hero_Paladin_Rigged.fbx as a Humanoid rig, converts its materials to
    /// ComicToonLiteURP with Stencil occlusion, hooks up HeroAnimator.controller (Mixamo animations),
    /// attaches Player_Sword.glb to RightHand, and applies it to Player in HadesStyle.unity.
    /// </summary>
    [InitializeOnLoad]
    public static class PaladinHeroAutoSetup
    {
        private const string FbxPath = "Assets/_Game/Models/HeroFBX/Hero_Paladin_Rigged.fbx";
        private const string SwordGlbPath = "Assets/_Game/Models/Player_Sword.glb";
        private const string TexDir = "Assets/_Game/Textures/PaladinHero";
        private const string MatDir = "Assets/_Game/Materials/PaladinHero";
        private const string HeroCtrlPath = "Assets/_Game/Animations/HeroAnimator.controller";
        private const string ScenePath = "Assets/_Game/Scenes/HadesStyle.unity";
        private const string PrefKey = "Survival2D_PaladinHeroSetup_v3";

        static PaladinHeroAutoSetup()
        {
            EditorApplication.delayCall += RunAutoSetupIfNeeded;
        }

        private static void RunAutoSetupIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorPrefs.GetBool(PrefKey, false)) return;
            if (!File.Exists(FbxPath)) return;

            EditorPrefs.SetBool(PrefKey, true);
            ApplyPaladinHero(showDialog: false);
        }

        [MenuItem("Survival Game/13. Aplicar Novo Personagem Paladino FBX")]
        public static void ApplyMenu()
        {
            ApplyPaladinHero(showDialog: true);
        }

        public static void ApplyPaladinHero(bool showDialog)
        {
            if (!File.Exists(FbxPath))
            {
                if (showDialog) EditorUtility.DisplayDialog("FBX não encontrado", $"Arquivo não encontrado em:\n{FbxPath}", "OK");
                return;
            }

            // 1. Configure FBX as Humanoid and extract textures
            Directory.CreateDirectory(TexDir);
            Directory.CreateDirectory(MatDir);

            AssetDatabase.ImportAsset(FbxPath, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (imp != null)
            {
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.importAnimation = false;
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                imp.meshCompression = ModelImporterMeshCompression.Off;
                imp.meshOptimizationFlags = MeshOptimizationFlags.Everything;
                imp.SaveAndReimport();

                imp.ExtractTextures(TexDir);
                AssetDatabase.Refresh();
                AssetDatabase.ImportAsset(FbxPath, ImportAssetOptions.ForceUpdate);
            }

            GameObject fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbxPrefab == null)
            {
                Debug.LogError($"[PaladinHeroAutoSetup] Falha ao carregar {FbxPath}");
                return;
            }

            var heroCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(HeroCtrlPath);
            if (heroCtrl == null)
            {
                Debug.LogError($"[PaladinHeroAutoSetup] HeroAnimator.controller não encontrado em {HeroCtrlPath}");
                return;
            }

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null && File.Exists(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                player = GameObject.FindGameObjectWithTag("Player");
            }
            if (player == null)
            {
                if (showDialog) EditorUtility.DisplayDialog("Player não encontrado", "Nenhum GameObject com a tag 'Player' foi encontrado.", "OK");
                return;
            }

            // 2. Remove previous hero visuals
            string[] oldNames = { "HeroFbxVisual", "HeroSegVisual", "HeroRigVisual", "HeroVisualPivot", "CoatTorso", "Hood", "WeaponPivot", "HeroSprite", "ContactShadow" };
            foreach (string oldName in oldNames)
            {
                Transform existing = player.transform.Find(oldName);
                while (existing != null)
                {
                    Object.DestroyImmediate(existing.gameObject);
                    existing = player.transform.Find(oldName);
                }
            }

            // 3. Instantiate FBX visual under Player
            GameObject modelInstance = Object.Instantiate(fbxPrefab, player.transform);
            modelInstance.name = "HeroFbxVisual";
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.identity;
            modelInstance.transform.localScale = Vector3.one;

            var animator = modelInstance.GetComponent<Animator>();
            if (animator == null) animator = modelInstance.AddComponent<Animator>();
            animator.runtimeAnimatorController = heroCtrl;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            animator.Rebind();
            animator.Update(0f);

            // 4. Convert materials to ComicToonLiteURP & measure bounds
            Shader toonShader = Shader.Find("Survival2D/ComicToonLiteURP");
            Texture2D fallbackTex = FindFirstExtractedTexture();
            var slotMatMap = new Dictionary<Material, Material>();
            Bounds localBounds = new Bounds();
            bool hasBounds = false;
            Mesh tempBaked = new Mesh();

            Renderer[] renderers = modelInstance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                Material[] origMats = r.sharedMaterials;
                Material[] mapped = new Material[Mathf.Max(1, origMats.Length)];
                for (int m = 0; m < mapped.Length; m++)
                {
                    Material src = m < origMats.Length ? origMats[m] : null;
                    if (src != null && slotMatMap.TryGetValue(src, out Material cached))
                    {
                        mapped[m] = cached;
                    }
                    else
                    {
                        Material toonMat = CreatePaladinToonMaterial($"Slot_{i}_{m}", src, toonShader, fallbackTex);
                        if (src != null) slotMatMap[src] = toonMat;
                        mapped[m] = toonMat;
                    }
                }
                r.sharedMaterials = mapped;

                if (r is SkinnedMeshRenderer smr)
                {
                    smr.updateWhenOffscreen = true;
                    smr.BakeMesh(tempBaked, false);
                    tempBaked.RecalculateBounds();
                    Matrix4x4 toOwner = player.transform.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                    EncapsulateMeshBounds(ref localBounds, ref hasBounds, tempBaked, toOwner);
                }
                else if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                {
                    Matrix4x4 toOwner = player.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
                    EncapsulateMeshBounds(ref localBounds, ref hasBounds, mf.sharedMesh, toOwner);
                }
            }
            Object.DestroyImmediate(tempBaked);

            // 5. Scale cleanly to 2.50m height and ground at Y = 0
            if (hasBounds && localBounds.size.y > 0.001f)
            {
                float targetHeight = 2.50f;
                float scaleFactor = targetHeight / localBounds.size.y;
                modelInstance.transform.localScale = Vector3.one * scaleFactor;
                Vector3 centerXZ = new Vector3(localBounds.center.x, 0f, localBounds.center.z) * scaleFactor;
                float minY = localBounds.min.y * scaleFactor;
                modelInstance.transform.localPosition = new Vector3(-centerXZ.x, -minY, -centerXZ.z);
            }

            // 6. Attach Player_Sword.glb to RightHand Humanoid bone (oriented in Player space while in Idle_CombatGuard)
            Transform rightHand = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (rightHand != null)
            {
                AttachSwordToRightHand(rightHand, player.transform, toonShader);
            }
            else
            {
                Debug.LogWarning("[PaladinHeroAutoSetup] Osso RightHand não encontrado no Avatar Humanoid.");
            }

            // 7. Update CapsuleCollider & Stencil occlusion
            if (player.TryGetComponent<CapsuleCollider>(out var capCol))
            {
                capCol.height = 2.50f;
                capCol.radius = 0.48f;
                capCol.center = new Vector3(0f, 1.25f, 0f);
            }

            var occ = player.GetComponent<CharacterOcclusionSilhouette>();
            if (occ == null) occ = player.AddComponent<CharacterOcclusionSilhouette>();
            occ.ConfigureOcclusion();

            if (modelInstance.GetComponent<Survival2D.Player.OpenSwordArcModifier>() == null)
            {
                modelInstance.AddComponent<Survival2D.Player.OpenSwordArcModifier>();
            }

            EditorUtility.SetDirty(player);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log($"[PaladinHeroAutoSetup] Paladino Humanoid (isHuman={animator.isHuman}) + Espada configurados no Player!");

            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "Personagem Paladino FBX Aplicado!",
                    $"Personagem configurado com Rig Humanoid e Animações Mixamo:\n" +
                    $"• Humanoid válido: {animator.isHuman}\n" +
                    "• Animações: Idle, Corrida, Corte, Ataque Longo, Dash/Slide, Dano e Morte\n" +
                    "• Espada encaixada no osso RightHand\n\n" +
                    "Aperte PLAY para testar!",
                    "OK"
                );
            }
        }

        private static Texture2D FindFirstExtractedTexture()
        {
            if (!Directory.Exists(TexDir)) return null;
            string[] files = Directory.GetFiles(TexDir);
            foreach (string f in files)
            {
                if (f.EndsWith(".meta")) continue;
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(f.Replace("\\", "/"));
                if (tex != null && !f.ToLower().Contains("normal") && !f.ToLower().Contains("rough") && !f.ToLower().Contains("metal"))
                {
                    return tex;
                }
            }
            foreach (string f in files)
            {
                if (f.EndsWith(".meta")) continue;
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(f.Replace("\\", "/"));
                if (tex != null) return tex;
            }
            return null;
        }

        private static Material CreatePaladinToonMaterial(string slotName, Material sourceMat, Shader toonShader, Texture2D fallbackTex)
        {
            string matPath = $"{MatDir}/Mat_Paladin_{slotName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(toonShader);
                mat.name = $"Mat_Paladin_{slotName}";
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != toonShader)
            {
                mat.shader = toonShader;
            }

            Texture baseTex = null;
            if (sourceMat != null)
            {
                if (sourceMat.HasProperty("_BaseMap")) baseTex = sourceMat.GetTexture("_BaseMap");
                if (baseTex == null && sourceMat.HasProperty("_MainTex")) baseTex = sourceMat.GetTexture("_MainTex");
            }
            if (baseTex == null) baseTex = fallbackTex;

            if (baseTex != null) mat.SetTexture("_BaseMap", baseTex);
            mat.SetColor("_BaseColor", new Color(1.08f, 1.08f, 1.08f, 1f));
            mat.SetColor("_ShadowColor", new Color(0.58f, 0.62f, 0.78f, 1f));
            mat.SetFloat("_RampThreshold", 0.28f);
            mat.SetFloat("_RampSmooth", 0.10f);
            mat.SetFloat("_Saturation", 1.45f);
            mat.SetFloat("_ColorLift", 0.05f);
            mat.SetFloat("_OutlineThreshold", 0.74f);
            mat.SetFloat("_OutlineSmooth", 0.04f);
            mat.SetFloat("_OutlineStrength", 0.85f);
            mat.SetColor("_OutlineColor", new Color(0.05f, 0.04f, 0.08f, 1f));

            // Stencil Bit 0 = 1 for clean occlusion behind obstacles
            mat.SetFloat("_StencilRef", 1f);
            mat.SetFloat("_StencilWriteMask", 1f);
            mat.SetFloat("_StencilComp", (float)CompareFunction.Always);
            mat.SetFloat("_StencilPass", (float)StencilOp.Replace);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void AttachSwordToRightHand(Transform rightHandBone, Transform playerTransform, Shader toonShader)
        {
            if (rightHandBone == null || !File.Exists(SwordGlbPath)) return;

            GameObject swordPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SwordGlbPath);
            if (swordPrefab == null)
            {
                AssetDatabase.ImportAsset(SwordGlbPath, ImportAssetOptions.ForceUpdate);
                swordPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SwordGlbPath);
            }
            if (swordPrefab == null) return;

            var swordHolder = new GameObject("SwordAttachPivot");
            swordHolder.transform.SetParent(rightHandBone, false);
            swordHolder.transform.localPosition = Vector3.zero;
            swordHolder.transform.localRotation = Quaternion.identity;
            swordHolder.transform.localScale = Vector3.one;

            GameObject swordInst = (GameObject)PrefabUtility.InstantiatePrefab(swordPrefab, swordHolder.transform);
            if (swordInst == null) swordInst = Object.Instantiate(swordPrefab, swordHolder.transform);
            swordInst.name = "HeroSwordMesh";
            swordInst.transform.localPosition = Vector3.zero;
            swordInst.transform.localRotation = Quaternion.identity;
            swordInst.transform.localScale = Vector3.one;

            var mfs = swordInst.GetComponentsInChildren<MeshFilter>(true);
            foreach (var mf in mfs)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null && toonShader != null && mr.sharedMaterial != null)
                {
                    mr.sharedMaterial = CreatePaladinToonMaterial("Sword", mr.sharedMaterial, toonShader, null);
                }

                // In Player_Sword.glb: pommel/hilt is at +Y (maxY) and blade tip is at -Y (minY)
                Vector3[] verts = mf.sharedMesh.vertices;
                if (verts == null || verts.Length == 0) continue;

                float minY = float.MaxValue, maxY = float.MinValue;
                for (int i = 0; i < verts.Length; i++)
                {
                    if (verts[i].y < minY) minY = verts[i].y;
                    if (verts[i].y > maxY) maxY = verts[i].y;
                }

                float height = Mathf.Max(0.01f, maxY - minY);
                float gripLow = maxY - height * 0.22f;
                float gripHigh = maxY - height * 0.06f;
                float tipCut = minY + height * 0.12f;

                Vector3 gripSum = Vector3.zero; int gripCount = 0;
                Vector3 tipSum = Vector3.zero; int tipCount = 0;
                for (int i = 0; i < verts.Length; i++)
                {
                    if (verts[i].y >= gripLow && verts[i].y <= gripHigh) { gripSum += verts[i]; gripCount++; }
                    else if (verts[i].y <= tipCut) { tipSum += verts[i]; tipCount++; }
                }

                Vector3 gripLocal = gripCount > 0 ? gripSum / gripCount : new Vector3(0f, maxY - height * 0.14f, 0f);
                Vector3 tipLocal = tipCount > 0 ? tipSum / tipCount : new Vector3(0f, minY, 0f);
                Vector3 hiltToTip = tipLocal - gripLocal;
                float bladeLen = Mathf.Max(0.05f, hiltToTip.magnitude);

                // Scale sword to ~1.35m in world space (compensating for rightHand lossyScale!)
                float parentScale = Mathf.Max(0.001f, rightHandBone.lossyScale.x);
                float worldScale = 1.35f / bladeLen;
                swordHolder.transform.localScale = Vector3.one * (worldScale / parentScale);

                // Orient blade in Player world space (forward, upward, slightly right) while in Idle_CombatGuard
                Vector3 desiredWorldDir = (playerTransform.forward * 0.72f + playerTransform.up * 0.62f + playerTransform.right * 0.22f).normalized;
                Vector3 currentWorldDir = swordHolder.transform.TransformDirection(hiltToTip).normalized;
                swordHolder.transform.rotation = Quaternion.FromToRotation(currentWorldDir, desiredWorldDir) * swordHolder.transform.rotation;

                // Place the grip cleanly inside the RightHand palm
                Vector3 gripWorldOffset = swordHolder.transform.TransformVector(gripLocal);
                swordHolder.transform.position = rightHandBone.position - gripWorldOffset;
                break;
            }
        }

        private static void EncapsulateMeshBounds(ref Bounds bounds, ref bool hasBounds, Mesh mesh, Matrix4x4 xform)
        {
            Bounds mb = mesh.bounds;
            Vector3 c = mb.center;
            Vector3 e = mb.extents;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 p = xform.MultiplyPoint3x4(c + Vector3.Scale(e, new Vector3(sx, sy, sz)));
                if (!hasBounds) { bounds = new Bounds(p, Vector3.zero); hasBounds = true; }
                else bounds.Encapsulate(p);
            }
        }
    }
}
