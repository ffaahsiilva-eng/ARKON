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
                new Vector3(-6.5f, 0f, 6.5f),
                new Vector3(0f, 135f, 0f),
                "Capitão Rowan",
                "Missões",
                NpcRole.QuestGiver,
                "Os Tetel estão rondando cada vez mais perto das muralhas de Pedra-Clara.",
                new Color(0.18f, 0.42f, 0.78f, 1f)
            );

            SpawnNpcIfMissing(
                "NPC_MercadoraElara",
                new Vector3(6.5f, 0f, 6.5f),
                new Vector3(0f, 225f, 0f),
                "Mercadora Elara",
                "Loja da Liga Dourada",
                NpcRole.Merchant,
                "Trouxe suprimentos frescos das caravanas de Aurelia. O que deseja comprar?",
                new Color(0.18f, 0.62f, 0.36f, 1f)
            );

            SpawnNpcIfMissing(
                "NPC_FerreiroBorin",
                new Vector3(6.5f, 0f, -6.5f),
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

            var root = new GameObject(objName);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(euler);

            if (objName == "NPC_CapitaoRowan")
            {
                GameObject rowanPrefab = Resources.Load<GameObject>("NPCs/Npc_CapitaoRowan");
                if (rowanPrefab != null)
                {
                    GameObject model = Instantiate(rowanPrefab, root.transform, false);
                    model.name = "RowanModel";

                    Bounds b = CalculateBounds(model);
                    float height = Mathf.Max(0.1f, b.size.y);
                    float scale = 2.05f / height;
                    model.transform.localScale = Vector3.one * scale;
                    model.transform.localPosition = new Vector3(-b.center.x * scale, -b.min.y * scale, -b.center.z * scale);

                    var anim = model.GetComponentInChildren<Animator>();
                    if (anim == null) anim = model.AddComponent<Animator>();
                    var ctrl = Resources.Load<RuntimeAnimatorController>("NPCs/CapitaoRowanAnimator");
                    if (ctrl != null) anim.runtimeAnimatorController = ctrl;
                    anim.applyRootMotion = false;

                    var npcComp = root.AddComponent<NpcInteractable>();
                    npcComp.Initialize(npcName, title, role, greeting);
                    return;
                }
            }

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
