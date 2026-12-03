using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Survival2D.Inventory;
using Arkon.NPCs;
using Arkon.Economy;

namespace Arkon.UI
{
    /// <summary>
    /// Commercial selling window for Gareth and future ARKON merchant NPCs.
    /// Displays portrait, NPC description, player BetaCoin balance, sellable products,
    /// selected quantity, total value, VENDER / VENDER TUDO, and server-confirmed feedback.
    /// </summary>
    public class ArkonMerchantSellUI : MonoBehaviour
    {
        public static ArkonMerchantSellUI Instance { get; private set; }

        private GameObject panelRoot;
        private Image portraitImage;
        private Text npcNameText;
        private Text npcDescText;
        private Text playerBalanceText;
        private Text feedbackText;
        private Text selectedItemText;
        private Text selectedQtyText;
        private Text totalValueText;
        private Transform listContainer;

        private ArkonNpcController currentNpc;
        private Transform currentPlayer;
        private string selectedItemId;
        private int selectedQty = 1;

        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        public static void OpenFor(ArkonNpcController npc, Transform player)
        {
            if (npc == null || npc.Definition == null) return;
            if (Instance == null)
            {
                var go = new GameObject("ArkonMerchantSellUI");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<ArkonMerchantSellUI>();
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
            currentNpc = npc;
            currentPlayer = player;
            selectedItemId = null;
            selectedQty = 1;
            feedbackText.text = "";

            npcNameText.text = $"{npc.Definition.npcName} — {npc.Definition.profession}";
            npcDescText.text = $"{npc.Definition.establishmentType} ({npc.Definition.tradeCategory})\nOrçamento: {npc.RemainingBudgetBetaCoin:N0} BetaCoin";
            if (portraitImage != null)
            {
                portraitImage.sprite = npc.Definition.sprite;
                portraitImage.enabled = npc.Definition.sprite != null;
            }

            panelRoot.SetActive(true);
            RefreshList();
        }

        public void Close()
        {
            if (panelRoot != null) panelRoot.SetActive(false);
            currentNpc = null;
            currentPlayer = null;
        }

        public void RefreshList()
        {
            if (currentNpc == null) return;

            long balance = CurrencyManager.Instance != null ? CurrencyManager.Instance.Zen : 0;
            playerBalanceText.text = $"Seu Saldo: {balance:N0} BetaCoin";
            npcDescText.text = $"{currentNpc.Definition.establishmentType} ({currentNpc.Definition.tradeCategory})  |  Orçamento: {currentNpc.RemainingBudgetBetaCoin:N0} BetaCoin";

            for (int i = listContainer.childCount - 1; i >= 0; i--)
                Destroy(listContainer.GetChild(i).gameObject);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var inv = InventoryManager.Instance;

            foreach (var rule in currentNpc.GetAllRules())
            {
                var data = ItemDatabase.Get(rule.itemId);
                string itemName = data != null ? data.displayName : rule.itemId;
                int owned = ArkonEconomyService.CountItemInInventory(inv, rule.itemId);

                if (selectedItemId == null && owned > 0)
                    selectedItemId = rule.itemId;

                var row = new GameObject($"Row_{rule.itemId}");
                row.transform.SetParent(listContainer, false);
                var rRt = row.AddComponent<RectTransform>();
                rRt.sizeDelta = new Vector2(680f, 34f);

                var rowBg = row.AddComponent<Image>();
                rowBg.color = selectedItemId == rule.itemId
                    ? new Color(0.28f, 0.20f, 0.08f, 0.96f)
                    : new Color(0.11f, 0.11f, 0.15f, 0.90f);

                string capturedId = rule.itemId;
                var btn = row.AddComponent<Button>();
                btn.targetGraphic = rowBg;
                btn.onClick.AddListener(() =>
                {
                    selectedItemId = capturedId;
                    int maxOwned = Mathf.Max(1, ArkonEconomyService.CountItemInInventory(InventoryManager.Instance, capturedId));
                    selectedQty = Mathf.Clamp(selectedQty, 1, maxOwned);
                    RefreshList();
                });

                var lbl = CreateText("Label", row.transform, font, 14, FontStyle.Bold,
                    owned > 0 ? Color.white : new Color(0.6f, 0.6f, 0.6f, 1f),
                    Vector2.zero, new Vector2(650f, 32f));
                lbl.alignment = TextAnchor.MiddleLeft;
                lbl.text = $"[{data?.shortCode ?? "MAT"}] {itemName}   |   Na mochila: {owned}   |   Preço: {rule.unitPriceBetaCoin} BetaCoin";
            }

            UpdateSelectionSummary();
        }

        private void UpdateSelectionSummary()
        {
            if (currentNpc == null || string.IsNullOrEmpty(selectedItemId))
            {
                selectedItemText.text = "Selecione um produto acima";
                selectedQtyText.text = "Qtd: 0";
                totalValueText.text = "Total: 0 BetaCoin";
                return;
            }

            var data = ItemDatabase.Get(selectedItemId);
            var rule = currentNpc.GetRule(selectedItemId);
            long unitPrice = rule != null ? rule.unitPriceBetaCoin : 0;
            selectedItemText.text = $"Selecionado: {(data != null ? data.displayName : selectedItemId)} ({unitPrice} BetaCoin/un)";
            selectedQtyText.text = $"Qtd: {selectedQty}";
            totalValueText.text = $"Total: {unitPrice * selectedQty:N0} BetaCoin";
        }

        private void OnAdjustQty(int delta)
        {
            int owned = ArkonEconomyService.CountItemInInventory(InventoryManager.Instance, selectedItemId);
            selectedQty = Mathf.Clamp(selectedQty + delta, 1, Mathf.Max(1, owned));
            UpdateSelectionSummary();
        }

        private void OnSellClicked(bool sellAll)
        {
            if (currentNpc == null) return;
            if (string.IsNullOrEmpty(selectedItemId))
            {
                feedbackText.text = "Você não possui esse item.";
                return;
            }

            int owned = ArkonEconomyService.CountItemInInventory(InventoryManager.Instance, selectedItemId);
            int qty = sellAll ? Mathf.Max(1, owned) : selectedQty;

            var svc = ArkonEconomyService.Instance;
            if (svc == null)
            {
                var go = new GameObject("ArkonEconomyService");
                DontDestroyOnLoad(go);
                svc = go.AddComponent<ArkonEconomyService>();
            }

            var res = svc.ExecuteSellToNpcServer(
                "local_player",
                InventoryManager.Instance,
                CurrencyManager.Instance,
                currentNpc,
                selectedItemId,
                qty,
                Guid.NewGuid().ToString("N")
            );

            feedbackText.color = res.success ? new Color(0.45f, 1f, 0.55f, 1f) : new Color(1f, 0.45f, 0.45f, 1f);
            feedbackText.text = res.message;
            RefreshList();
        }

        private void BuildUI()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 545;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            panelRoot = new GameObject("ArkonSellPanel");
            panelRoot.transform.SetParent(transform, false);
            var rt = panelRoot.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(760f, 600f);

            var bg = panelRoot.AddComponent<Image>();
            bg.color = new Color(0.06f, 0.06f, 0.09f, 0.96f);
            var outl = panelRoot.AddComponent<Outline>();
            outl.effectColor = new Color(0.88f, 0.70f, 0.25f, 0.95f);
            outl.effectDistance = new Vector2(2f, -2f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var pGo = new GameObject("Portrait");
            pGo.transform.SetParent(panelRoot.transform, false);
            var pRt = pGo.AddComponent<RectTransform>();
            pRt.anchoredPosition = new Vector2(-315f, 240f);
            pRt.sizeDelta = new Vector2(72f, 72f);
            portraitImage = pGo.AddComponent<Image>();

            npcNameText = CreateText("NpcName", panelRoot.transform, font, 22, FontStyle.Bold, new Color(1f, 0.86f, 0.42f, 1f), new Vector2(20f, 258f), new Vector2(560f, 30f));
            npcDescText = CreateText("NpcDesc", panelRoot.transform, font, 13, FontStyle.Normal, new Color(0.85f, 0.88f, 0.94f, 1f), new Vector2(20f, 226f), new Vector2(560f, 28f));
            playerBalanceText = CreateText("Balance", panelRoot.transform, font, 16, FontStyle.Bold, new Color(1f, 0.90f, 0.35f, 1f), new Vector2(0f, 194f), new Vector2(680f, 26f));

            var listGo = new GameObject("ProductList");
            listGo.transform.SetParent(panelRoot.transform, false);
            var lRt = listGo.AddComponent<RectTransform>();
            lRt.anchoredPosition = new Vector2(0f, 32f);
            lRt.sizeDelta = new Vector2(700f, 290f);
            var vlg = listGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            listContainer = listGo.transform;

            selectedItemText = CreateText("SelItem", panelRoot.transform, font, 14, FontStyle.Bold, Color.white, new Vector2(-110f, -138f), new Vector2(440f, 26f));
            selectedQtyText = CreateText("SelQty", panelRoot.transform, font, 15, FontStyle.Bold, new Color(1f, 0.92f, 0.72f, 1f), new Vector2(180f, -138f), new Vector2(100f, 26f));
            totalValueText = CreateText("Total", panelRoot.transform, font, 16, FontStyle.Bold, new Color(0.45f, 1f, 0.55f, 1f), new Vector2(0f, -172f), new Vector2(420f, 28f));
            feedbackText = CreateText("Feedback", panelRoot.transform, font, 14, FontStyle.Bold, Color.white, new Vector2(0f, -262f), new Vector2(680f, 38f));

            CreateSmallBtn("-", panelRoot.transform, font, new Vector2(115f, -138f), new Vector2(36f, 28f), () => OnAdjustQty(-1));
            CreateSmallBtn("+", panelRoot.transform, font, new Vector2(245f, -138f), new Vector2(36f, 28f), () => OnAdjustQty(1));
            CreateSmallBtn("VENDER", panelRoot.transform, font, new Vector2(-130f, -214f), new Vector2(220f, 40f), () => OnSellClicked(false));
            CreateSmallBtn("VENDER TUDO", panelRoot.transform, font, new Vector2(130f, -214f), new Vector2(220f, 40f), () => OnSellClicked(true));
            CreateSmallBtn("X", panelRoot.transform, font, new Vector2(352f, 272f), new Vector2(34f, 34f), Close);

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

        private static void CreateSmallBtn(string label, Transform parent, Font font, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject($"Btn_{label}");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = new Color(0.24f, 0.14f, 0.08f, 0.96f);
            var outl = go.AddComponent<Outline>();
            outl.effectColor = new Color(0.86f, 0.68f, 0.25f, 0.92f);
            outl.effectDistance = new Vector2(1.2f, -1.2f);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            var txt = CreateText("Txt", go.transform, font, 14, FontStyle.Bold, new Color(1f, 0.92f, 0.72f, 1f), Vector2.zero, size);
            txt.text = label;
        }
    }
}
