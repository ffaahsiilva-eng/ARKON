using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Arkon.NPCs;
using Arkon.Items;
using Arkon.UI;

namespace Arkon.Dialogue
{
    /// <summary>
    /// Medieval modal dialogue UI for ARKON NPCs (e.g. Gareth - Comerciante).
    /// Enforces single-window display and closes on ESC or leaving interaction distance.
    /// </summary>
    public class ArkonDialogueUI : MonoBehaviour
    {
        public static ArkonDialogueUI Instance { get; private set; }

        private GameObject panelRoot;
        private Text npcNameText;
        private Text professionText;
        private Text bodyText;
        private ArkonNpcController currentNpc;
        private Transform currentPlayer;

        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        public static void OpenFor(ArkonNpcController npc, Transform player)
        {
            if (npc == null || npc.Definition == null) return;
            if (Instance == null)
            {
                var go = new GameObject("ArkonDialogueUI");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<ArkonDialogueUI>();
            }
            Instance.Show(npc, player);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            BuildUI();
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }

            if (currentNpc == null || currentPlayer == null || !currentNpc.ValidateInteractionDistance(currentPlayer.position))
            {
                Close();
            }
        }

        public void Show(ArkonNpcController npc, Transform player)
        {
            if (ArkonMerchantSellUI.Instance != null && ArkonMerchantSellUI.Instance.IsOpen)
                ArkonMerchantSellUI.Instance.Close();

            currentNpc = npc;
            currentPlayer = player;

            npcNameText.text = npc.Definition.npcName;
            professionText.text = $"Profissão: {npc.Definition.profession}";
            bodyText.text = npc.Definition.initialDialogue;
            panelRoot.SetActive(true);
        }

        public void Close()
        {
            if (panelRoot != null) panelRoot.SetActive(false);
            currentNpc = null;
            currentPlayer = null;
        }

        private void OnSellClicked()
        {
            if (currentNpc == null) return;
            var npc = currentNpc;
            var player = currentPlayer;
            Close();
            ArkonMerchantSellUI.OpenFor(npc, player);
        }

        private void OnWhatDoYouBuyClicked()
        {
            if (currentNpc == null || currentNpc.Definition == null) return;

            var sb = new StringBuilder();
            sb.AppendLine("<b>Produtos que estou comprando no momento:</b>");
            foreach (var rule in currentNpc.GetAllRules())
            {
                var item = Survival2D.Inventory.ItemDatabase.Get(rule.itemId);
                string itemName = item != null ? item.displayName : rule.itemId;
                sb.AppendLine($"• {itemName}: <b>{rule.unitPriceBetaCoin} BetaCoin</b> / unid. (Limite: {rule.maxBuyQuantity - rule.currentBoughtCount})");
            }
            bodyText.text = sb.ToString();
        }

        private void BuildUI()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 540;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();

            panelRoot = new GameObject("ArkonDialoguePanel");
            panelRoot.transform.SetParent(transform, false);
            var rt = panelRoot.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(640f, 410f);

            var bg = panelRoot.AddComponent<Image>();
            bg.color = new Color(0.07f, 0.06f, 0.09f, 0.95f);

            var outline = panelRoot.AddComponent<Outline>();
            outline.effectColor = new Color(0.88f, 0.70f, 0.25f, 0.95f);
            outline.effectDistance = new Vector2(2f, -2f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            npcNameText = CreateText("NpcName", panelRoot.transform, font, 24, FontStyle.Bold, new Color(1f, 0.86f, 0.42f, 1f), new Vector2(0f, 165f), new Vector2(560f, 34f));
            professionText = CreateText("Profession", panelRoot.transform, font, 15, FontStyle.Bold, new Color(0.75f, 0.85f, 0.96f, 1f), new Vector2(0f, 136f), new Vector2(560f, 24f));

            bodyText = CreateText("DialogueBody", panelRoot.transform, font, 15, FontStyle.Normal, new Color(0.94f, 0.94f, 0.94f, 1f), new Vector2(0f, 34f), new Vector2(570f, 165f));
            bodyText.alignment = TextAnchor.UpperLeft;
            bodyText.supportRichText = true;

            CreateButton("SellBtn", panelRoot.transform, font, "Quero vender meus produtos.", new Vector2(0f, -72f), OnSellClicked);
            CreateButton("InfoBtn", panelRoot.transform, font, "O que você compra?", new Vector2(0f, -118f), OnWhatDoYouBuyClicked);
            CreateButton("CloseBtn", panelRoot.transform, font, "Encerrar conversa.", new Vector2(0f, -164f), Close);

            panelRoot.SetActive(false);
        }

        private static Text CreateText(string name, Transform parent, Font font, int size, FontStyle style, Color col, Vector2 pos, Vector2 sizeDelta)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;

            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
            return t;
        }

        private static void CreateButton(string name, Transform parent, Font font, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(520f, 38f);

            var img = go.AddComponent<Image>();
            img.color = new Color(0.20f, 0.14f, 0.08f, 0.96f);

            var outl = go.AddComponent<Outline>();
            outl.effectColor = new Color(0.86f, 0.68f, 0.25f, 0.92f);
            outl.effectDistance = new Vector2(1.2f, -1.2f);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var txt = CreateText("Label", go.transform, font, 15, FontStyle.Bold, new Color(1f, 0.92f, 0.72f, 1f), Vector2.zero, new Vector2(500f, 36f));
            txt.text = label;
        }
    }
}
