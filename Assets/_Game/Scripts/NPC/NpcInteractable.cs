using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

namespace Survival2D.NPC
{
    public enum NpcRole
    {
        QuestGiver,
        Merchant,
        Blacksmith
    }

    /// <summary>
    /// Interactive medieval NPC with a world-space nameplate and [E] proximity interaction.
    /// </summary>
    public class NpcInteractable : MonoBehaviour
    {
        public string npcName = "Capitão Rowan";
        public string npcTitle = "Missões";
        public NpcRole role = NpcRole.QuestGiver;
        [TextArea] public string greeting = "Bem-vindo a Pedra-Clara, viajante.";

        private Transform player;
        private Transform labelRoot;
        private Canvas labelCanvas;
        private Text promptText;
        private Camera mainCam;

        private const float InteractRange = 2.8f;

        public void Initialize(string nameText, string titleText, NpcRole npcRole, string greetText)
        {
            npcName = nameText;
            npcTitle = titleText;
            role = npcRole;
            greeting = greetText;
            EnsureSolidCollider();
            BuildNameplate();
        }

        private void EnsureSolidCollider()
        {
            var existing = GetComponent<Collider>();
            if (existing != null && !existing.isTrigger) return;

            float maxTop = 2.0f;
            float maxWidth = 1.2f;
            var renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                Bounds b = renderers[i].bounds;
                float top = b.max.y - transform.position.y;
                if (top > maxTop) maxTop = top;
                float w = Mathf.Max(b.size.x, b.size.z);
                if (w > maxWidth) maxWidth = w;
            }

            var cap = gameObject.AddComponent<CapsuleCollider>();
            cap.isTrigger = false;
            cap.height = Mathf.Max(2.0f, maxTop);
            cap.radius = Mathf.Clamp(maxWidth * 0.32f, 0.48f, 0.75f);
            cap.center = new Vector3(0f, cap.height * 0.5f, 0f);
        }

        private float GetNameplateLocalHeight()
        {
            float maxLocalY = 0f;
            var renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                float top = renderers[i].bounds.max.y - transform.position.y;
                if (top > maxLocalY) maxLocalY = top;
            }
            return Mathf.Max(2.85f, maxLocalY + 0.85f);
        }

        private void BuildNameplate()
        {
            var anchor = new GameObject("NpcNameplateAnchor");
            anchor.transform.SetParent(transform, false);
            anchor.transform.localPosition = new Vector3(0f, GetNameplateLocalHeight(), 0f);
            labelRoot = anchor.transform;

            var go = new GameObject("NpcNameplate");
            go.transform.SetParent(anchor.transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = Vector3.one * 0.0085f;

            labelCanvas = go.AddComponent<Canvas>();
            labelCanvas.renderMode = RenderMode.WorldSpace;
            labelCanvas.sortingOrder = 30;

            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(420f, 110f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            CreateWorldLabel(go.transform, "Name", $"{npcName}\n<size=24>[{npcTitle}]</size>", font, 30, new Color(1f, 0.88f, 0.45f, 1f), new Vector2(0f, 14f));
            promptText = CreateWorldLabel(go.transform, "Prompt", "[E] Conversar", font, 24, new Color(0.55f, 0.94f, 1f, 1f), new Vector2(0f, -34f));
            promptText.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (mainCam == null) mainCam = Camera.main;
            if (labelCanvas != null && labelCanvas.worldCamera == null && mainCam != null)
            {
                labelCanvas.worldCamera = mainCam;
            }
            if (labelRoot != null && mainCam != null)
            {
                labelRoot.rotation = mainCam.transform.rotation;
            }
        }

        private void Update()
        {

            if (player == null)
            {
                var p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) player = p.transform;
                if (player == null) return;
            }

            bool inRange = Vector3.Distance(transform.position, player.position) <= InteractRange;
            if (promptText != null && promptText.gameObject.activeSelf != inRange)
            {
                promptText.gameObject.SetActive(inRange);
            }

            if (inRange && Time.timeScale > 0f && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                NpcDialogShopUI.OpenFor(this);
            }
        }

        private static Text CreateWorldLabel(Transform parent, string name, string text, Font font, int size, Color color, Vector2 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(420f, 80f);
            rt.anchoredPosition = pos;

            var t = go.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = Color.black;
            outline.effectDistance = new Vector2(2f, -2f);
            return t;
        }
    }
}
