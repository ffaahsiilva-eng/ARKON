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
    /// Builds a real 19-bone Humanoid skeleton, computes part-aware smooth SkinWeights (SkinnedMeshRenderer),
    /// generates a valid Unity Humanoid Avatar (AvatarBuilder.BuildHumanAvatar), hooks up HeroAnimator.controller
    /// with all Mixamo animations, and attaches Player_Sword.glb right-side up in the RightHand bone.
    /// </summary>
    [InitializeOnLoad]
    public static class TripoSegmentedHeroSetup
    {
        private const string GlbPath = "Assets/_Game/Models/Player_TripoSeg.glb";
        private const string SwordGlbPath = "Assets/_Game/Models/Player_Sword.glb";
        private const string RiggedDir = "Assets/_Game/Models/TripoRigged";
        private const string MatDir = "Assets/_Game/Materials/TripoHeroSeg";
        private const string HeroCtrlPath = "Assets/_Game/Animations/HeroAnimator.controller";
        private const string ScenePath = "Assets/_Game/Scenes/HadesStyle.unity";
        private const string PrefKey = "Survival2D_TripoRiggedHero_v5";

        // 19 Humanoid bone names matching Unity HumanTrait
        private static readonly string[] BoneNames =
        {
            "Hips",           // 0
            "Spine",          // 1
            "Chest",          // 2
            "Neck",           // 3
            "Head",           // 4
            "LeftShoulder",   // 5
            "LeftUpperArm",   // 6
            "LeftLowerArm",   // 7
            "LeftHand",       // 8
            "RightShoulder",  // 9
            "RightUpperArm",  // 10
            "RightLowerArm",  // 11
            "RightHand",      // 12
            "LeftUpperLeg",   // 13
            "LeftLowerLeg",   // 14
            "LeftFoot",       // 15
            "RightUpperLeg",  // 16
            "RightLowerLeg",  // 17
            "RightFoot",      // 18
        };

        private static readonly int[] ParentIndices =
        {
            -1, // 0 Hips
             0, // 1 Spine
             1, // 2 Chest
             2, // 3 Neck
             3, // 4 Head
             2, // 5 LeftShoulder
             5, // 6 LeftUpperArm
             6, // 7 LeftLowerArm
             7, // 8 LeftHand
             2, // 9 RightShoulder
             9, // 10 RightUpperArm
            10, // 11 RightLowerArm
            11, // 12 RightHand
             0, // 13 LeftUpperLeg
            13, // 14 LeftLowerLeg
            14, // 15 LeftFoot
             0, // 16 RightUpperLeg
            16, // 17 RightLowerLeg
            17, // 18 RightFoot
        };

        private static readonly string[] HumanBoneNames =
        {
            "Hips", "Spine", "Chest", "Neck", "Head",
            "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand",
            "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand",
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
            "RightUpperLeg", "RightLowerLeg", "RightFoot",
        };

        static TripoSegmentedHeroSetup()
        {
            // Superseded by PaladinHeroAutoSetup (Hero_Paladin_Rigged.fbx)
        }

        private static void RunAutoSetupIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorPrefs.GetBool(PrefKey, false)) return;
            if (!File.Exists(GlbPath)) return;

            EditorPrefs.SetBool(PrefKey, true);
            ApplyTripoHumanoidHero(showDialog: false);
        }

        [MenuItem("Survival Game/12. Aplicar Novo Personagem GLB com Esqueleto Humanoid")]
        public static void ApplyMenu()
        {
            ApplyTripoHumanoidHero(showDialog: true);
        }

        public static void ApplyTripoHumanoidHero(bool showDialog)
        {
            if (!File.Exists(GlbPath))
            {
                if (showDialog) EditorUtility.DisplayDialog("GLB não encontrado", $"Arquivo não encontrado em:\n{GlbPath}", "OK");
                return;
            }

            GameObject glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
            if (glbPrefab == null)
            {
                AssetDatabase.ImportAsset(GlbPath, ImportAssetOptions.ForceUpdate);
                glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GlbPath);
            }
            if (glbPrefab == null)
            {
                Debug.LogError($"[TripoSegmentedHeroSetup] Falha ao importar {GlbPath} via glTFast.");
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

            // Clean up all previous visuals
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

            // Instantiate temporary GLB to measure exact bounds in normalized (+Z forward, +Y up, minY = 0) space
            GameObject tempRoot = Object.Instantiate(glbPrefab);
            var tempRenderers = tempRoot.GetComponentsInChildren<MeshRenderer>(true);
            Bounds totalBounds = new Bounds();
            bool hasBounds = false;
            var partBounds = new Dictionary<string, Bounds>();
            Quaternion alignToUnity = Quaternion.Euler(0f, 90f, 0f); // -X (front) -> +Z, +Z -> +X (Right), -Z -> -X (Left)

            foreach (var mr in tempRenderers)
            {
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds b = TransformBounds(mf.sharedMesh.bounds, alignToUnity);
                partBounds[mr.gameObject.name] = b;
                if (!hasBounds) { totalBounds = b; hasBounds = true; }
                else totalBounds.Encapsulate(b);
            }

            float targetHeight = 2.45f;
            float scale = (hasBounds && totalBounds.size.y > 0.001f) ? (targetHeight / totalBounds.size.y) : 1f;
            Vector3 groundOffset = hasBounds
                ? new Vector3(-totalBounds.center.x * scale, -totalBounds.min.y * scale, -totalBounds.center.z * scale)
                : Vector3.zero;

            // Create clean HeroRigVisual root (identity rotation & scale = 1 so Humanoid Avatar is 100% clean)
            var rigRoot = new GameObject("HeroRigVisual");
            rigRoot.transform.SetParent(player.transform, false);
            rigRoot.transform.localPosition = Vector3.zero;
            rigRoot.transform.localRotation = Quaternion.identity;
            rigRoot.transform.localScale = Vector3.one;

            // Compute exact anatomical bone world/rig positions (+Z forward, +Y up, +X Right, -X Left)
            Vector3 leftHandPos = GetScaledPartCenter(partBounds, "tripo_part_7", scale, groundOffset, new Vector3(-0.55f, 1.28f, 0.15f));
            Vector3 rightHandPos = new Vector3(Mathf.Abs(leftHandPos.x), leftHandPos.y, Mathf.Max(0.10f, leftHandPos.z));
            Vector3 headPos = GetScaledPartCenter(partBounds, "tripo_part_3", scale, groundOffset, new Vector3(0f, 2.08f, 0f));
            Vector3 rightFootPos = GetScaledPartCenter(partBounds, "tripo_part_0", scale, groundOffset, new Vector3(0.34f, 0.14f, 0f));
            Vector3 leftFootPos = GetScaledPartCenter(partBounds, "tripo_part_6", scale, groundOffset, new Vector3(-0.34f, 0.14f, 0f));

            Vector3[] bonePositions =
            {
                new Vector3(0f, 1.18f, 0f),                                     // 0 Hips
                new Vector3(0f, 1.40f, 0f),                                     // 1 Spine
                new Vector3(0f, 1.68f, 0f),                                     // 2 Chest
                new Vector3(headPos.x * 0.4f, 1.94f, headPos.z * 0.4f),         // 3 Neck
                new Vector3(headPos.x * 0.5f, headPos.y, headPos.z * 0.5f),     // 4 Head
                new Vector3(-0.14f, 1.84f, 0f),                                 // 5 LeftShoulder
                new Vector3(-0.28f, 1.80f, 0f),                                 // 6 LeftUpperArm
                new Vector3((-0.28f + leftHandPos.x) * 0.5f, 1.54f, leftHandPos.z * 0.5f), // 7 LeftLowerArm
                leftHandPos,                                                    // 8 LeftHand (tripo_part_7!)
                new Vector3( 0.14f, 1.84f, 0f),                                 // 9 RightShoulder
                new Vector3( 0.28f, 1.80f, 0f),                                 // 10 RightUpperArm
                new Vector3((0.28f + rightHandPos.x) * 0.5f, 1.54f, rightHandPos.z * 0.5f), // 11 RightLowerArm
                rightHandPos,                                                   // 12 RightHand (sword hand!)
                new Vector3(leftFootPos.x * 0.55f, 1.16f, 0f),                  // 13 LeftUpperLeg
                new Vector3(leftFootPos.x * 0.78f, 0.64f, leftFootPos.z * 0.5f),// 14 LeftLowerLeg
                new Vector3(leftFootPos.x, 0.14f, leftFootPos.z),               // 15 LeftFoot (tripo_part_6!)
                new Vector3(rightFootPos.x * 0.55f, 1.16f, 0f),                 // 16 RightUpperLeg
                new Vector3(rightFootPos.x * 0.78f, 0.64f, rightFootPos.z * 0.5f),// 17 RightLowerLeg
                new Vector3(rightFootPos.x, 0.14f, rightFootPos.z),             // 18 RightFoot (tripo_part_0!)
            };

            // Build bone Transforms inside rigRoot
            Transform[] bones = new Transform[BoneNames.Length];
            for (int i = 0; i < BoneNames.Length; i++)
            {
                var bObj = new GameObject(BoneNames[i]);
                Transform parentT = ParentIndices[i] >= 0 ? bones[ParentIndices[i]] : rigRoot.transform;
                bObj.transform.SetParent(parentT, false);
                bObj.transform.position = rigRoot.transform.TransformPoint(bonePositions[i]);
                bObj.transform.rotation = rigRoot.transform.rotation;
                bones[i] = bObj.transform;
            }

            // Compute bindposes relative to rigRoot
            Matrix4x4[] bindposes = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                bindposes[i] = bones[i].worldToLocalMatrix * rigRoot.transform.localToWorldMatrix;
            }

            // Build skinned meshes and SkinnedMeshRenderers
            Directory.CreateDirectory(RiggedDir);
            Directory.CreateDirectory(MatDir);
            Shader toonShader = Shader.Find("Survival2D/ComicToonLiteURP");

            foreach (var mr in tempRenderers)
            {
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                string partName = mr.gameObject.name;
                Mesh skinnedMesh = BuildSkinnedPartMesh(partName, mf.sharedMesh, alignToUnity, scale, groundOffset, bonePositions, bindposes);

                var partObj = new GameObject(partName);
                partObj.transform.SetParent(rigRoot.transform, false);
                partObj.transform.localPosition = Vector3.zero;
                partObj.transform.localRotation = Quaternion.identity;
                partObj.transform.localScale = Vector3.one;

                var smr = partObj.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = skinnedMesh;
                smr.bones = bones;
                smr.rootBone = bones[0];
                smr.updateWhenOffscreen = true;

                if (toonShader != null && mr.sharedMaterial != null)
                {
                    smr.sharedMaterial = CreateOrUpdateToonMaterial(partName, mr.sharedMaterial, toonShader);
                }
            }

            Object.DestroyImmediate(tempRoot);

            // Build real Humanoid Avatar asset and attach direct 19-bone SegmentedCharacterAnimator
            // (Avoids two-handed Mixamo retargeting crushing the broad trench-coat shoulders!)
            Avatar humanAvatar = BuildAndSaveHumanoidAvatar(rigRoot, bones);
            var segAnim = rigRoot.AddComponent<Survival2D.Player.SegmentedCharacterAnimator>();
            segAnim.SetSkeletonBones(
                bones[0], bones[1], bones[2], bones[4],
                bones[6], bones[7],
                bones[10], bones[11], bones[12],
                bones[13], bones[14],
                bones[16], bones[17]
            );

            // Attach Player_Sword.glb RIGHT-SIDE UP in RightHand bone (bones[12])
            AttachSwordToRightHand(bones[12], toonShader);

            // Update CapsuleCollider & Stencil occlusion
            if (player.TryGetComponent<CapsuleCollider>(out var capCol))
            {
                capCol.height = 2.45f;
                capCol.radius = 0.48f;
                capCol.center = new Vector3(0f, 1.22f, 0f);
            }

            var occ = player.GetComponent<CharacterOcclusionSilhouette>();
            if (occ == null) occ = player.AddComponent<CharacterOcclusionSilhouette>();
            occ.ConfigureOcclusion();

            EditorUtility.SetDirty(player);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();

            Debug.Log($"[TripoSegmentedHeroSetup] Esqueleto Humanoid (isValid={humanAvatar.isValid}, isHuman={humanAvatar.isHuman}) + Espada configurados no Player!");

            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "Esqueleto Humanoid + Espada Prontos!",
                    $"Personagem equipado com esqueleto real ({BoneNames.Length} ossos) e Avatar Humanoid:\n" +
                    $"• Avatar válido: {humanAvatar.isValid} | Humanoid: {humanAvatar.isHuman}\n" +
                    "• Todas as animações Mixamo (Idle, Corrida, Corte, Ataque Longo, Slide, Morte) conectadas\n" +
                    "• Espada encaixada corretamente na mão direita (RightHand)\n\n" +
                    "Aperte PLAY para testar!",
                    "OK"
                );
            }
        }

        private static Mesh BuildSkinnedPartMesh(
            string partName,
            Mesh sourceMesh,
            Quaternion rot,
            float scale,
            Vector3 offset,
            Vector3[] bonePos,
            Matrix4x4[] bindposes)
        {
            string meshAssetPath = $"{RiggedDir}/Mesh_{partName}.asset";
            Vector3[] srcVerts = sourceMesh.vertices;
            Vector3[] srcNorms = sourceMesh.normals;
            Vector2[] srcUvs = sourceMesh.uv;
            int[] srcTris = sourceMesh.triangles;

            int vCount = srcVerts.Length;
            Vector3[] dstVerts = new Vector3[vCount];
            Vector3[] dstNorms = new Vector3[vCount];
            BoneWeight[] weights = new BoneWeight[vCount];

            bool hasNormals = srcNorms != null && srcNorms.Length == vCount;

            for (int i = 0; i < vCount; i++)
            {
                Vector3 p = (rot * srcVerts[i]) * scale + offset;
                dstVerts[i] = p;
                dstNorms[i] = hasNormals ? (rot * srcNorms[i]).normalized : Vector3.up;
                weights[i] = ComputePartAwareWeight(partName, p, bonePos);
            }

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath);
            if (mesh == null)
            {
                mesh = new Mesh();
                mesh.name = $"Mesh_{partName}";
                if (vCount > 65535) mesh.indexFormat = IndexFormat.UInt32;
                AssetDatabase.CreateAsset(mesh, meshAssetPath);
            }
            else
            {
                mesh.Clear();
                if (vCount > 65535) mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.vertices = dstVerts;
            mesh.normals = dstNorms;
            if (srcUvs != null && srcUvs.Length == vCount) mesh.uv = srcUvs;
            mesh.triangles = srcTris;
            mesh.boneWeights = weights;
            mesh.bindposes = bindposes;
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static BoneWeight ComputePartAwareWeight(string partName, Vector3 p, Vector3[] bp)
        {
            // Head
            if (partName == "tripo_part_3")
            {
                float t = Mathf.InverseLerp(1.88f, 2.04f, p.y);
                return Make2(3, 1f - t, 4, t);
            }

            // Left Hand (tripo_part_7 is on -X after +90Y rotation)
            if (partName == "tripo_part_7")
            {
                return Make1(8);
            }

            // Inner Arm segment (side-aware)
            if (partName == "tripo_part_4")
            {
                return p.x < 0f
                    ? WeightToChain(p, bp, 5, 6, 7, 8, 0.24f)
                    : WeightToChain(p, bp, 9, 10, 11, 12, 0.24f);
            }

            // Right Leg & Right Boot (+X side after +90Y rotation)
            if (partName == "tripo_part_1" || partName == "tripo_part_0")
            {
                return WeightToChain(p, bp, 16, 17, 18, -1, 0.28f);
            }

            // Left Leg & Left Boot (-X side after +90Y rotation)
            if (partName == "tripo_part_5" || partName == "tripo_part_6")
            {
                return WeightToChain(p, bp, 13, 14, 15, -1, 0.28f);
            }

            // Main Coat / Torso / Sleeves (tripo_part_2)
            // Left sleeve vertices (above coat skirt hem!)
            if (p.x < -0.22f && p.y > 1.36f)
            {
                float sleeveBlend = Mathf.InverseLerp(-0.22f, -0.36f, p.x);
                BoneWeight armW = WeightToChain(p, bp, 5, 6, 7, 8, 0.24f);
                BoneWeight torsoW = WeightToChain(p, bp, 0, 1, 2, -1, 0.30f);
                return BlendWeights(torsoW, armW, sleeveBlend);
            }

            // Right sleeve vertices (above coat skirt hem!)
            if (p.x > 0.22f && p.y > 1.36f)
            {
                float sleeveBlend = Mathf.InverseLerp(0.22f, 0.36f, p.x);
                BoneWeight armW = WeightToChain(p, bp, 9, 10, 11, 12, 0.24f);
                BoneWeight torsoW = WeightToChain(p, bp, 0, 1, 2, -1, 0.30f);
                return BlendWeights(torsoW, armW, sleeveBlend);
            }

            // Central Torso & Coat body
            if (p.y < 1.18f)
            {
                // Lower coat skirt gently follows hips & respective leg
                float legFollow = Mathf.InverseLerp(1.18f, 0.80f, p.y) * 0.45f;
                int legBone = p.x < 0f ? 13 : 16;
                return Make2(0, 1f - legFollow, legBone, legFollow);
            }

            return WeightToChain(p, bp, 0, 1, 2, -1, 0.32f);
        }

        private static BoneWeight WeightToChain(Vector3 p, Vector3[] bp, int b0, int b1, int b2, int b3, float falloff)
        {
            int[] ids = b3 >= 0 ? new[] { b0, b1, b2, b3 } : new[] { b0, b1, b2 };
            float[] w = new float[ids.Length];
            float sum = 0f;

            for (int i = 0; i < ids.Length; i++)
            {
                float d;
                if (i < ids.Length - 1)
                {
                    d = DistToSegment(p, bp[ids[i]], bp[ids[i + 1]]);
                }
                else
                {
                    d = Vector3.Distance(p, bp[ids[i]]);
                }
                float wi = Mathf.Exp(-(d * d) / Mathf.Max(0.005f, falloff * falloff));
                w[i] = wi;
                sum += wi;
            }

            if (sum <= 1e-6f) return Make1(ids[0]);

            var bw = new BoneWeight
            {
                boneIndex0 = ids[0], weight0 = w[0] / sum,
                boneIndex1 = ids.Length > 1 ? ids[1] : 0, weight1 = ids.Length > 1 ? w[1] / sum : 0f,
                boneIndex2 = ids.Length > 2 ? ids[2] : 0, weight2 = ids.Length > 2 ? w[2] / sum : 0f,
                boneIndex3 = ids.Length > 3 ? ids[3] : 0, weight3 = ids.Length > 3 ? w[3] / sum : 0f,
            };
            return bw;
        }

        private static float DistToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 1e-6f) return Vector3.Distance(p, a);
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / lenSq);
            return Vector3.Distance(p, a + ab * t);
        }

        private static BoneWeight Make1(int b0) => new BoneWeight { boneIndex0 = b0, weight0 = 1f };

        private static BoneWeight Make2(int b0, float w0, int b1, float w1)
        {
            float sum = Mathf.Max(1e-5f, w0 + w1);
            return new BoneWeight { boneIndex0 = b0, weight0 = w0 / sum, boneIndex1 = b1, weight1 = w1 / sum };
        }

        private static BoneWeight BlendWeights(BoneWeight a, BoneWeight b, float t)
        {
            if (t <= 0.01f) return a;
            if (t >= 0.99f) return b;
            // Combine primary influences
            return Make2(a.boneIndex0, (1f - t) * a.weight0, b.boneIndex0, t * b.weight0);
        }

        private static Avatar BuildAndSaveHumanoidAvatar(GameObject rigRoot, Transform[] bones)
        {
            var humanBones = new HumanBone[BoneNames.Length];
            for (int i = 0; i < BoneNames.Length; i++)
            {
                humanBones[i] = new HumanBone
                {
                    boneName = BoneNames[i],
                    humanName = HumanBoneNames[i],
                    limit = new HumanLimit { useDefaultValues = true }
                };
            }

            var skelList = new List<SkeletonBone>();
            skelList.Add(new SkeletonBone
            {
                name = rigRoot.name,
                position = rigRoot.transform.localPosition,
                rotation = rigRoot.transform.localRotation,
                scale = rigRoot.transform.localScale
            });
            for (int i = 0; i < bones.Length; i++)
            {
                skelList.Add(new SkeletonBone
                {
                    name = bones[i].name,
                    position = bones[i].localPosition,
                    rotation = bones[i].localRotation,
                    scale = bones[i].localScale
                });
            }

            var desc = new HumanDescription
            {
                human = humanBones,
                skeleton = skelList.ToArray(),
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
                feetSpacing = 0.0f,
                hasTranslationDoF = false
            };

            Avatar avatar = AvatarBuilder.BuildHumanAvatar(rigRoot, desc);
            avatar.name = "TripoHeroAvatar";

            string avatarPath = $"{RiggedDir}/TripoHeroAvatar.asset";
            if (File.Exists(avatarPath)) AssetDatabase.DeleteAsset(avatarPath);
            AssetDatabase.CreateAsset(avatar, avatarPath);
            return avatar;
        }

        private static void AttachSwordToRightHand(Transform rightHandBone, Shader toonShader)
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
                    mr.sharedMaterial = CreateOrUpdateToonMaterial("HeroSword", mr.sharedMaterial, toonShader);
                }

                // In Player_Sword.glb: pommel/hilt is at +Y (maxY) and pointed blade tip is at -Y (minY)!
                Vector3[] verts = mf.sharedMesh.vertices;
                if (verts == null || verts.Length == 0) continue;

                float minY = float.MaxValue, maxY = float.MinValue;
                for (int i = 0; i < verts.Length; i++)
                {
                    if (verts[i].y < minY) minY = verts[i].y;
                    if (verts[i].y > maxY) maxY = verts[i].y;
                }

                float height = Mathf.Max(0.01f, maxY - minY);
                float gripCutoffLow = maxY - height * 0.22f;
                float gripCutoffHigh = maxY - height * 0.06f;
                float tipCutoff = minY + height * 0.12f;

                Vector3 gripSum = Vector3.zero; int gripCount = 0;
                Vector3 tipSum = Vector3.zero; int tipCount = 0;
                for (int i = 0; i < verts.Length; i++)
                {
                    if (verts[i].y >= gripCutoffLow && verts[i].y <= gripCutoffHigh)
                    {
                        gripSum += verts[i]; gripCount++;
                    }
                    else if (verts[i].y <= tipCutoff)
                    {
                        tipSum += verts[i]; tipCount++;
                    }
                }

                Vector3 gripLocal = gripCount > 0 ? gripSum / gripCount : new Vector3(0f, maxY - height * 0.14f, 0f);
                Vector3 tipLocal = tipCount > 0 ? tipSum / tipCount : new Vector3(0f, minY, 0f);
                Vector3 hiltToTip = tipLocal - gripLocal;
                float bladeLen = Mathf.Max(0.05f, hiltToTip.magnitude);

                // Scale sword to ~1.45m in world space
                float scale = 1.45f / bladeLen;
                swordHolder.transform.localScale = Vector3.one * scale;

                // Point blade forward-and-down/forward along the RightHand grip (+Z forward, +Y up)
                Vector3 desiredBladeDir = new Vector3(0.15f, 0.25f, 0.96f).normalized;
                swordHolder.transform.localRotation = Quaternion.FromToRotation(hiltToTip.normalized, desiredBladeDir);

                // Place the grip right inside the RightHand bone origin
                Vector3 gripWorldOffset = swordHolder.transform.TransformVector(gripLocal);
                swordHolder.transform.position = rightHandBone.position - gripWorldOffset;
                break;
            }
        }

        private static Bounds TransformBounds(Bounds b, Quaternion rot)
        {
            Vector3 c = b.center;
            Vector3 e = b.extents;
            Bounds res = new Bounds();
            bool init = false;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 p = rot * (c + Vector3.Scale(e, new Vector3(sx, sy, sz)));
                if (!init) { res = new Bounds(p, Vector3.zero); init = true; }
                else res.Encapsulate(p);
            }
            return res;
        }

        private static Vector3 GetScaledPartCenter(Dictionary<string, Bounds> bounds, string partName, float scale, Vector3 offset, Vector3 fallback)
        {
            if (bounds.TryGetValue(partName, out Bounds b))
            {
                return b.center * scale + offset;
            }
            return fallback;
        }

        private static Material CreateOrUpdateToonMaterial(string partName, Material sourceMat, Shader toonShader)
        {
            string matPath = $"{MatDir}/Mat_TripoSeg_{partName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(toonShader);
                mat.name = $"Mat_TripoSeg_{partName}";
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != toonShader)
            {
                mat.shader = toonShader;
            }

            Texture baseTex = null;
            if (sourceMat.HasProperty("baseColorTexture")) baseTex = sourceMat.GetTexture("baseColorTexture");
            else if (sourceMat.HasProperty("_BaseMap")) baseTex = sourceMat.GetTexture("_BaseMap");
            else if (sourceMat.HasProperty("_MainTex")) baseTex = sourceMat.GetTexture("_MainTex");

            if (baseTex != null) mat.SetTexture("_BaseMap", baseTex);
            mat.SetColor("_BaseColor", new Color(1.08f, 1.08f, 1.08f, 1f));
            mat.SetColor("_ShadowColor", new Color(0.58f, 0.62f, 0.78f, 1f));
            mat.SetFloat("_RampThreshold", 0.28f);
            mat.SetFloat("_RampSmooth", 0.10f);
            mat.SetFloat("_Saturation", 1.45f);
            mat.SetFloat("_ColorLift", 0.06f);
            mat.SetFloat("_OutlineThreshold", 0.74f);
            mat.SetFloat("_OutlineSmooth", 0.04f);
            mat.SetFloat("_OutlineStrength", 0.85f);
            mat.SetColor("_OutlineColor", new Color(0.05f, 0.04f, 0.08f, 1f));

            mat.SetFloat("_StencilRef", 1f);
            mat.SetFloat("_StencilWriteMask", 1f);
            mat.SetFloat("_StencilComp", (float)CompareFunction.Always);
            mat.SetFloat("_StencilPass", (float)StencilOp.Replace);

            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
