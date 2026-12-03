using System.Collections.Generic;
using UnityEngine;

namespace Survival2D.NPC
{
    /// <summary>
    /// Automatically populates Pedra-Clara's central safe plaza with canonical NPCs:
    /// Capitão Rowan (Quests), Mercadora Elara (Shop), and Ferreiro Borin (Forge).
    /// </summary>
    public class PedraClaraNpcSpawner : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<PedraClaraNpcSpawner>() != null) return;
            var go = new GameObject("PedraClaraNpcSpawner");
            go.AddComponent<PedraClaraNpcSpawner>();
        }

        private void Start()
        {
            SpawnNpcIfMissing(
                "NPC_CapitaoRowan",
                new Vector3(-5.2f, 0f, 5.2f),
                new Vector3(0f, 135f, 0f),
                "Capitão Rowan",
                "Missões",
                NpcRole.QuestGiver,
                "Os Tetel estão rondando cada vez mais perto das muralhas de Pedra-Clara.",
                new Color(0.18f, 0.42f, 0.78f, 1f)
            );

            SpawnNpcIfMissing(
                "NPC_MercadoraElara",
                new Vector3(5.2f, 0f, 5.2f),
                new Vector3(0f, 225f, 0f),
                "Mercadora Elara",
                "Loja da Liga Dourada",
                NpcRole.Merchant,
                "Trouxe suprimentos frescos das caravanas de Aurelia. O que deseja comprar?",
                new Color(0.18f, 0.62f, 0.36f, 1f)
            );

            SpawnNpcIfMissing(
                "NPC_FerreiroBorin",
                new Vector3(5.2f, 0f, -5.2f),
                new Vector3(0f, 315f, 0f),
                "Ferreiro Borin",
                "Forja de Kaldor",
                NpcRole.Blacksmith,
                "Aço bom precisa de martelo firme. Posso temperar sua espada ou escudo.",
                new Color(0.75f, 0.38f, 0.14f, 1f)
            );
        }

        private static void SpawnNpcIfMissing(
            string objName,
            Vector3 pos,
            Vector3 euler,
            string npcName,
            string title,
            NpcRole role,
            string greeting,
            Color cloakColor)
        {
            if (GameObject.Find(objName) != null) return;

            if (Physics.Raycast(pos + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 15f, ~0, QueryTriggerInteraction.Ignore))
                pos.y = hit.point.y;

            var root = new GameObject(objName);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(euler);

            if (objName == "NPC_CapitaoRowan" && TrySpawnModelNpc(root, "NPCs/Npc_CapitaoRowan", "NPCs/CapitaoRowanAnimator", 2.05f, npcName, title, role, greeting))
                return;

            if (objName == "NPC_MercadoraElara" && TrySpawnModelNpc(root, "NPCs/Npc_MercadoraElara", "NPCs/MercadoraElaraAnimator", 1.90f, npcName, title, role, greeting))
                return;

            Shader toonShader = Shader.Find("Survival2D/ComicToonURP") ?? Shader.Find("Universal Render Pipeline/Lit");
            Material bodyMat = new Material(toonShader);
            bodyMat.SetColor("_BaseColor", cloakColor);
            bodyMat.color = cloakColor;

            Material headMat = new Material(toonShader);
            Color skin = new Color(0.88f, 0.72f, 0.58f, 1f);
            headMat.SetColor("_BaseColor", skin);
            headMat.color = skin;

            // Torso
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.92f, 0f);
            body.transform.localScale = new Vector3(0.72f, 0.88f, 0.55f);
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            // Head
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.75f, 0f);
            head.transform.localScale = Vector3.one * 0.44f;
            Destroy(head.GetComponent<Collider>());
            head.GetComponent<Renderer>().sharedMaterial = headMat;

            var npc = root.AddComponent<NpcInteractable>();
            npc.Initialize(npcName, title, role, greeting);
        }

        private static bool TrySpawnModelNpc(
            GameObject root,
            string modelResource,
            string animResource,
            float targetHeight,
            string npcName,
            string title,
            NpcRole role,
            string greeting)
        {
            GameObject prefab = Resources.Load<GameObject>(modelResource);
            if (prefab == null) return false;

            GameObject model = Instantiate(prefab, root.transform, false);
            model.name = "NpcModel";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            var anim = model.GetComponentInChildren<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            if (anim.avatar == null || !anim.avatar.isHuman)
            {
                Avatar humanAvatar = TryBuildTripoHumanoidAvatar(anim.gameObject);
                if (humanAvatar != null) anim.avatar = humanAvatar;
            }
            var ctrl = Resources.Load<RuntimeAnimatorController>(animResource);
            if (ctrl != null) anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.Update(0.02f);

            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
            }

            Bounds b = CalculateBounds(model);
            float height = Mathf.Max(0.1f, b.size.y);
            float scale = targetHeight / height;
            Vector3 localCenter = b.center - model.transform.position;
            float localMinY = b.min.y - model.transform.position.y;

            model.transform.localScale = Vector3.one * scale;
            model.transform.localPosition = new Vector3(-localCenter.x * scale, -localMinY * scale, -localCenter.z * scale);

            if (anim != null && anim.isHuman)
            {
                Transform lf = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform rf = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                float minFootY = float.MaxValue;
                if (lf != null) minFootY = Mathf.Min(minFootY, lf.position.y);
                if (rf != null) minFootY = Mathf.Min(minFootY, rf.position.y);
                if (minFootY < float.MaxValue)
                {
                    float deltaY = (root.transform.position.y + 0.06f) - minFootY;
                    if (deltaY > 0f)
                        model.transform.position += new Vector3(0f, deltaY, 0f);
                }
            }

            var npcComp = root.AddComponent<NpcInteractable>();
            npcComp.Initialize(npcName, title, role, greeting);
            return true;
        }

        private static Avatar TryBuildTripoHumanoidAvatar(GameObject avatarRoot)
        {
            if (avatarRoot == null) return null;

            var byName = new Dictionary<string, Transform>();
            var allTransforms = avatarRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (!byName.ContainsKey(t.name))
                    byName[t.name] = t;
            }

            if (!byName.ContainsKey("Hip") || !byName.ContainsKey("Head"))
                return null;

            string[,] map = new string[,]
            {
                { "Hip", "Hips" },
                { "Waist", "Spine" },
                { "Spine01", "Chest" },
                { "Spine02", "UpperChest" },
                { "NeckTwist01", "Neck" },
                { "Head", "Head" },
                { "L_Clavicle", "LeftShoulder" },
                { "L_Upperarm", "LeftUpperArm" },
                { "L_Forearm", "LeftLowerArm" },
                { "L_Hand", "LeftHand" },
                { "R_Clavicle", "RightShoulder" },
                { "R_Upperarm", "RightUpperArm" },
                { "R_Forearm", "RightLowerArm" },
                { "R_Hand", "RightHand" },
                { "L_Thigh", "LeftUpperLeg" },
                { "L_Calf", "LeftLowerLeg" },
                { "L_Foot", "LeftFoot" },
                { "R_Thigh", "RightUpperLeg" },
                { "R_Calf", "RightLowerLeg" },
                { "R_Foot", "RightFoot" }
            };

            var humanBones = new List<HumanBone>();
            for (int i = 0; i < map.GetLength(0); i++)
            {
                string boneName = map[i, 0];
                string humanName = map[i, 1];
                if (!byName.ContainsKey(boneName)) continue;

                humanBones.Add(new HumanBone
                {
                    boneName = boneName,
                    humanName = humanName,
                    limit = new HumanLimit { useDefaultValues = true }
                });
            }

            if (humanBones.Count < 15) return null;

            var skelBones = new List<SkeletonBone>(byName.Count);
            foreach (var kv in byName)
            {
                Transform t = kv.Value;
                skelBones.Add(new SkeletonBone
                {
                    name = t.name,
                    position = t.localPosition,
                    rotation = t.localRotation,
                    scale = t.localScale
                });
            }

            var desc = new HumanDescription
            {
                human = humanBones.ToArray(),
                skeleton = skelBones.ToArray(),
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
                feetSpacing = 0.0f,
                hasTranslationDoF = false
            };

            Avatar avatar = AvatarBuilder.BuildHumanAvatar(avatarRoot, desc);
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
                return null;

            avatar.name = "TripoRuntimeHumanAvatar";
            return avatar;
        }

        private static Bounds CalculateBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            Bounds b = new Bounds(go.transform.position, Vector3.zero);
            bool has = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                if (!has) { b = renderers[i].bounds; has = true; }
                else b.Encapsulate(renderers[i].bounds);
            }
            if (!has) b = new Bounds(go.transform.position, new Vector3(1f, 2f, 1f));
            return b;
        }
    }
}
