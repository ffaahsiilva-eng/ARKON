using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Survival2D.Core;
using Survival2D.Player;

namespace Survival2D.Editor
{
    /// <summary>
    /// Automatically imports Player_TripoSeg.glb, builds a clean anatomical joint hierarchy
    /// (Torso, Head, Arm/Weapon, Left/Right Hip+Leg+Foot), applies ComicToonLiteURP materials
    /// preserving original textures, attaches SegmentedCharacterAnimator, and updates Player in HadesStyle.unity.
    /// </summary>
    [InitializeOnLoad]
    public static class TripoSegmentedHeroSetup
    {
        private const string GlbPath = "Assets/_Game/Models/Player_TripoSeg.glb";
        private const string SwordGlbPath = "Assets/_Game/Models/Player_Sword.glb";
        private const string MatDir = "Assets/_Game/Materials/TripoHeroSeg";
        private const string ScenePath = "Assets/_Game/Scenes/HadesStyle.unity";
        private const string PrefKey = "Survival2D_TripoSegHeroSetup_v2";

        static TripoSegmentedHeroSetup()
        {
            EditorApplication.delayCall += RunAutoSetupIfNeeded;
        }

        private static void RunAutoSetupIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorPrefs.GetBool(PrefKey, false)) return;

            if (!File.Exists(GlbPath)) return;

            EditorPrefs.SetBool(PrefKey, true);
            ApplyTripoSegmentedHero(showDialog: false);
        }

        [MenuItem("Survival Game/12. Aplicar Novo Personagem GLB com Esqueleto Procedural")]
        public static void ApplyMenu()
        {
            ApplyTripoSegmentedHero(showDialog: true);
        }

        public static void ApplyTripoSegmentedHero(bool showDialog)
        {
            if (!File.Exists(GlbPath))
            {
                if (showDialog)
                {
                    EditorUtility.DisplayDialog("GLB não encontrado", $"Arquivo não encontrado em:\n{GlbPath}", "OK");
                }
                return;
            }

            // Ensure glTFast has imported the GLB asset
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
                if (showDialog)
                {
                    EditorUtility.DisplayDialog("Player não encontrado", "Nenhum GameObject com a tag 'Player' foi encontrado.", "OK");
                }
                return;
            }

            // Remove previous hero visuals cleanly
            string[] oldNames = { "HeroFbxVisual", "HeroSegVisual", "HeroVisualPivot", "CoatTorso", "Hood", "WeaponPivot", "HeroSprite", "ContactShadow" };
            foreach (string oldName in oldNames)
            {
                Transform existing = player.transform.Find(oldName);
                while (existing != null)
                {
                    Object.DestroyImmediate(existing.gameObject);
                    existing = player.transform.Find(oldName);
                }
            }

            // Create HeroSegVisual root
            var visualRoot = new GameObject("HeroSegVisual");
            visualRoot.transform.SetParent(player.transform, false);
            visualRoot.transform.localPosition = Vector3.zero;
            visualRoot.transform.localRotation = Quaternion.identity;
            visualRoot.transform.localScale = Vector3.one;

            // BodyPivot holds the rotated + scaled model so +X in GLB becomes +Z forward
            var bodyPivot = new GameObject("BodyPivot");
            bodyPivot.transform.SetParent(visualRoot.transform, false);
            bodyPivot.transform.localPosition = Vector3.zero;
            bodyPivot.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
            bodyPivot.transform.localScale = Vector3.one;

            GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab, bodyPivot.transform);
            if (modelInstance == null) modelInstance = Object.Instantiate(glbPrefab, bodyPivot.transform);
            modelInstance.name = "TripoSegModel";
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.identity;
            modelInstance.transform.localScale = Vector3.one;

            // Compute total bounds in BodyPivot space & build Cartoon materials
            Directory.CreateDirectory(MatDir);
            Shader toonShader = Shader.Find("Survival2D/ComicToonLiteURP");

            var partRenderers = modelInstance.GetComponentsInChildren<MeshRenderer>(true);
            Bounds totalBounds = new Bounds();
            bool hasBounds = false;
            var partMap = new Dictionary<string, Transform>();

            foreach (var mr in partRenderers)
            {
                if (mr == null) continue;
                partMap[mr.gameObject.name] = mr.transform;

                var mf = mr.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    Bounds b = mf.sharedMesh.bounds;
                    Vector3 min = mr.transform.TransformPoint(b.min);
                    Vector3 max = mr.transform.TransformPoint(b.max);
                    // Convert into bodyPivot local space
                    Vector3 lMin = bodyPivot.transform.InverseTransformPoint(min);
                    Vector3 lMax = bodyPivot.transform.InverseTransformPoint(max);
                    Bounds localB = new Bounds();
                    localB.SetMinMax(Vector3.Min(lMin, lMax), Vector3.Max(lMin, lMax));

                    if (!hasBounds)
                    {
                        totalBounds = localB;
                        hasBounds = true;
                    }
                    else
                    {
                        totalBounds.Encapsulate(localB);
                    }
                }

                // Convert glTFast material into ComicToonLiteURP preserving base texture
                if (toonShader != null && mr.sharedMaterial != null)
                {
                    mr.sharedMaterial = CreateOrUpdateToonMaterial(mr.gameObject.name, mr.sharedMaterial, toonShader);
                }
            }

            // Scale to 2.45m height and ground bottom at Y = 0
            if (hasBounds && totalBounds.size.y > 0.001f)
            {
                float targetHeight = 2.45f;
                float scaleFactor = targetHeight / totalBounds.size.y;
                bodyPivot.transform.localScale = Vector3.one * scaleFactor;
                // Center XZ and place feet at Y = 0
                Vector3 centerLocal = totalBounds.center;
                Vector3 offsetWorld = bodyPivot.transform.TransformVector(new Vector3(-centerLocal.x, -totalBounds.min.y, -centerLocal.z));
                bodyPivot.transform.localPosition = visualRoot.transform.InverseTransformVector(offsetWorld);
            }

            // Build anatomical skeleton pivots inside modelInstance (in model local space)
            Transform torsoPivot = CreatePivot("TorsoPivot", modelInstance.transform, GetPartPivotPos(partMap, "tripo_part_2", 0.25f));
            Transform headPivot = CreatePivot("HeadPivot", torsoPivot, GetPartPivotPos(partMap, "tripo_part_3", 0.05f));
            Transform armPivot = CreatePivot("ArmPivot", torsoPivot, GetPartPivotPos(partMap, "tripo_part_4", 0.92f));
            Transform handPivot = CreatePivot("HandWeaponPivot", armPivot, GetPartPivotPos(partMap, "tripo_part_7", 0.42f));
            Transform legLPivot = CreatePivot("LegLeftPivot", modelInstance.transform, GetPartPivotPos(partMap, "tripo_part_1", 0.92f));
            Transform legRPivot = CreatePivot("LegRightPivot", modelInstance.transform, GetPartPivotPos(partMap, "tripo_part_5", 0.92f));

            // Reparent segmented parts under their anatomical pivots (keeping exact positions!)
            ReparentPart(partMap, "tripo_part_2", torsoPivot);
            ReparentPart(partMap, "tripo_part_3", headPivot);
            ReparentPart(partMap, "tripo_part_4", armPivot);
            ReparentPart(partMap, "tripo_part_7", handPivot);
            ReparentPart(partMap, "tripo_part_1", legLPivot);
            ReparentPart(partMap, "tripo_part_0", legLPivot);
            ReparentPart(partMap, "tripo_part_5", legRPivot);
            ReparentPart(partMap, "tripo_part_6", legRPivot);

            // Attach the sword into the character's hand (HandWeaponPivot)
            AttachSwordToHand(handPivot, toonShader);

            // Attach and wire SegmentedCharacterAnimator
            var segAnim = visualRoot.AddComponent<SegmentedCharacterAnimator>();
            segAnim.SetPivots(bodyPivot.transform, torsoPivot, headPivot, armPivot, handPivot, legLPivot, legRPivot);

            // Update CapsuleCollider and CharacterOcclusionSilhouette on Player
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

            Debug.Log("[TripoSegmentedHeroSetup] Novo personagem GLB com esqueleto procedural aplicado no Player com sucesso!");

            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "Personagem GLB Configurado!",
                    "Novo personagem aplicado como Jogadora Principal:\n" +
                    "• Pivôs anatômicos criados (Tronco, Cabeça, Braço/Arma, Pernas e Pés)\n" +
                    "• Animações procedurais de Corrida, Dash, Corte, Ataque Longo, Dano e Morte\n" +
                    "• Shader Cartoon + Stencil de oclusão preservado\n\n" +
                    "Aperte PLAY para testar!",
                    "OK"
                );
            }
        }

        private static void AttachSwordToHand(Transform handPivot, Shader toonShader)
        {
            if (handPivot == null || !File.Exists(SwordGlbPath)) return;

            GameObject swordPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SwordGlbPath);
            if (swordPrefab == null)
            {
                AssetDatabase.ImportAsset(SwordGlbPath, ImportAssetOptions.ForceUpdate);
                swordPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SwordGlbPath);
            }
            if (swordPrefab == null)
            {
                Debug.LogWarning($"[TripoSegmentedHeroSetup] Falha ao importar espada em {SwordGlbPath}");
                return;
            }

            var swordHolder = new GameObject("SwordAttachPivot");
            swordHolder.transform.SetParent(handPivot, false);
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

                // Analyze vertex distribution along Y to locate hilt (bottom) and tip (top)
                Vector3[] verts = mf.sharedMesh.vertices;
                if (verts == null || verts.Length == 0) continue;

                float minY = float.MaxValue, maxY = float.MinValue;
                for (int i = 0; i < verts.Length; i++)
                {
                    if (verts[i].y < minY) minY = verts[i].y;
                    if (verts[i].y > maxY) maxY = verts[i].y;
                }

                float height = Mathf.Max(0.01f, maxY - minY);
                float lowCut = minY + height * 0.16f;
                float highCut = maxY - height * 0.16f;

                Vector3 hiltSum = Vector3.zero; int hiltCount = 0;
                Vector3 tipSum = Vector3.zero; int tipCount = 0;
                for (int i = 0; i < verts.Length; i++)
                {
                    if (verts[i].y <= lowCut) { hiltSum += verts[i]; hiltCount++; }
                    else if (verts[i].y >= highCut) { tipSum += verts[i]; tipCount++; }
                }

                Vector3 hiltLocal = hiltCount > 0 ? hiltSum / hiltCount : new Vector3(0f, minY, 0f);
                Vector3 tipLocal = tipCount > 0 ? tipSum / tipCount : new Vector3(0f, maxY, 0f);
                Vector3 bladeVec = tipLocal - hiltLocal;
                float rawLen = Mathf.Max(0.05f, bladeVec.magnitude);

                // In model-local units (hero height = ~0.98 units -> 2.45m), target sword = ~0.56 units (~1.40m)
                float scale = 0.56f / rawLen;
                swordHolder.transform.localScale = Vector3.one * scale;

                // Orient blade forward-and-up (+X forward, +Y up in BodyPivot space)
                Vector3 desiredDir = new Vector3(0.76f, 0.65f, 0f).normalized;
                Quaternion alignRot = Quaternion.FromToRotation(bladeVec.normalized, desiredDir);
                swordHolder.transform.localRotation = alignRot;

                // Shift so the hilt sits cleanly inside the fist at HandWeaponPivot origin
                Vector3 hiltWorldOffset = swordHolder.transform.TransformVector(hiltLocal);
                swordHolder.transform.position = handPivot.position - hiltWorldOffset;
                break;
            }
        }

        private static Transform CreatePivot(string name, Transform parent, Vector3 localPosInModel)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = parent.root != null
                ? localPosInModel
                : localPosInModel;
            // Convert model-space localPosInModel into parent's space cleanly using root of model
            Transform modelRoot = FindModelRoot(parent);
            if (modelRoot != null)
            {
                go.transform.position = modelRoot.TransformPoint(localPosInModel);
            }
            return go.transform;
        }

        private static Transform FindModelRoot(Transform t)
        {
            Transform cur = t;
            while (cur != null)
            {
                if (cur.name == "TripoSegModel") return cur;
                cur = cur.parent;
            }
            return t;
        }

        private static Vector3 GetPartPivotPos(Dictionary<string, Transform> map, string partName, float normalizedY)
        {
            if (!map.TryGetValue(partName, out var t) || t == null) return Vector3.zero;
            var mf = t.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return t.localPosition;
            Bounds b = mf.sharedMesh.bounds;
            return new Vector3(b.center.x, Mathf.Lerp(b.min.y, b.max.y, normalizedY), b.center.z);
        }

        private static void ReparentPart(Dictionary<string, Transform> map, string partName, Transform newParent)
        {
            if (map.TryGetValue(partName, out var t) && t != null && newParent != null)
            {
                t.SetParent(newParent, true);
            }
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

            // Character Stencil Bit 0 = 1
            mat.SetFloat("_StencilRef", 1f);
            mat.SetFloat("_StencilWriteMask", 1f);
            mat.SetFloat("_StencilComp", (float)CompareFunction.Always);
            mat.SetFloat("_StencilPass", (float)StencilOp.Replace);

            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
