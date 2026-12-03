using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Survival2D.Inventory;

namespace Survival2D.NPC
{
    /// <summary>
    /// Clean medieval modal window for NPC dialogue, quests (Capitão Rowan),
    /// item shop (Mercadora Elara), and equipment upgrades (Ferreiro Borin).
    /// </summary>
    public class NpcDialogShopUI : MonoBehaviour
    {
        public static NpcDialogShopUI Instance { get; private set; }

        private GameObject panelRoot;
        private GameObject rowanFirstDialogRoot;
        private GameObject rowanFirstRewardRoot;
        private Text headerText;
        private Text bodyText;
        private Transform actionsContainer;
        private NpcInteractable currentNpc;

        public static void OpenFor(NpcInteractable npc)
        {
            if (npc == null) return;
            if (Instance == null)
            {
                var go = new GameObject("ArkonNpcDialogUI");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<NpcDialogShopUI>();
            }
            Instance.Show(npc);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildUI();
        }

        private void Update()
        {
            bool anyOpen = (panelRoot != null && panelRoot.activeSelf) ||
                           (rowanFirstDialogRoot != null && rowanFirstDialogRoot.activeSelf) ||
                           (rowanFirstRewardRoot != null && rowanFirstRewardRoot.activeSelf);
            if (anyOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close();
            }
        }

        public void Show(NpcInteractable npc)
        {
            currentNpc = npc;
            RefreshContent();
        }

        public void Close()
        {
            if (panelRoot != null) panelRoot.SetActive(false);
            if (rowanFirstDialogRoot != null) rowanFirstDialogRoot.SetActive(false);
            if (rowanFirstRewardRoot != null) rowanFirstRewardRoot.SetActive(false);
            currentNpc = null;
        }

        private void RefreshContent()
        {
            if (currentNpc == null) return;

            if (currentNpc.role == NpcRole.QuestGiver)
            {
                var firstQ = QuestManager.Instance != null ? QuestManager.Instance.GetCurrentOfferOrActiveQuest() : null;
                if (firstQ != null && firstQ.questId == "pedra_clara_tetel_1")
                {
                    if (firstQ.state == QuestState.Available && rowanFirstDialogRoot != null)
                    {
                        panelRoot.SetActive(false);
                        if (rowanFirstRewardRoot != null) rowanFirstRewardRoot.SetActive(false);
                        rowanFirstDialogRoot.SetActive(true);
                        return;
                    }
                    if (firstQ.state == QuestState.ReadyToTurnIn && rowanFirstRewardRoot != null)
                    {
                        panelRoot.SetActive(false);
                        if (rowanFirstDialogRoot != null) rowanFirstDialogRoot.SetActive(false);
                        rowanFirstRewardRoot.SetActive(true);
                        return;
                    }
                }
            }

            if (rowanFirstDialogRoot != null) rowanFirstDialogRoot.SetActive(false);
            if (rowanFirstRewardRoot != null) rowanFirstRewardRoot.SetActive(false);
            panelRoot.SetActive(true);

            headerText.text = $"{currentNpc.npcName} — {currentNpc.npcTitle}";
            for (int i = actionsContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(actionsContainer.GetChild(i).gameObject);
            }

            if (currentNpc.role == NpcRole.QuestGiver)
            {
                var q = QuestManager.Instance != null ? QuestManager.Instance.GetCurrentOfferOrActiveQuest() : null;
                if (q == null)
                {
                    bodyText.text = $"{currentNpc.greeting}\n\nTodas as patrulhas atuais em Pedra-Clara foram concluídas! Continue explorando o continente.";
                }
                else if (q.state == QuestState.Available)
                {
                    bodyText.text = $"{currentNpc.greeting}\n\n<b>{q.title}</b>\n{q.description}\n\nRecompensa: +{q.rewardXp} XP  |  +{q.rewardZen} BetaCoin";
                    AddActionButton($"Aceitar Missão: {q.title}", () =>
                    {
                        QuestManager.Instance.AcceptQuest(q.questId);
                        RefreshContent();
                    });
                }
                else if (q.state == QuestState.Active)
                {
                    bodyText.text = $"<b>{q.title}</b> (Em andamento)\nProgresso: {q.currentKills} / {q.targetKills} Tetel derrotados fora das muralhas.";
                }
                else if (q.state == QuestState.ReadyToTurnIn)
                {
                    bodyText.text = $"Excelente trabalho, guerreiro!\n<b>{q.title}</b> concluída.\n\nReceba: +{q.rewardXp} XP  |  +{q.rewardZen} BetaCoin";
                    AddActionButton("Receber Recompensa", () =>
                    {
                        QuestManager.Instance.TurnInQuest(q.questId);
                        RefreshContent();
                    });
                }
            }
            else if (currentNpc.role == NpcRole.Merchant)
            {
                long zen = CurrencyManager.Instance != null ? CurrencyManager.Instance.Zen : 0;
                bodyText.text = $"{currentNpc.greeting}\n\nSeu BetaCoin atual: <b>{zen:N0} BetaCoin</b>";

                AddShopItemButton("Poção de Vida (+35 HP)", "potion_health_small", 60);
                AddShopItemButton("Elixir de Força (+5 FOR)", "elixir_strength", 120);
            }
            else if (currentNpc.role == NpcRole.Blacksmith)
            {
                long zen = CurrencyManager.Instance != null ? CurrencyManager.Instance.Zen : 0;
                bodyText.text = $"{currentNpc.greeting}\n\nSeu BetaCoin atual: <b>{zen:N0} BetaCoin</b>\nAprimore sua arma ou escudo equipado (+1 nível de forja):";

                AddUpgradeButton(EquipSlotType.Arma, "Aprimorar Espada Equipada", 200);
                AddUpgradeButton(EquipSlotType.Escudo, "Aprimorar Escudo Equipado", 200);
            }
        }

        private void AddShopItemButton(string label, string itemId, long price)
        {
            AddActionButton($"{label} — {price} BetaCoin", () =>
            {
                if (CurrencyManager.Instance == null || InventoryManager.Instance == null) return;
                if (!CurrencyManager.Instance.SpendZen(price))
                {
                    bodyText.text = "BetaCoin insuficiente para comprar este item.";
                    return;
                }
                InventoryManager.Instance.TryAddItem(new InventoryItem(itemId, 1), out _);
                RefreshContent();
            });
        }

        private void AddUpgradeButton(EquipSlotType slot, string label, long cost)
        {
            var item = EquipmentManager.Instance != null ? EquipmentManager.Instance.GetEquipped(slot) : null;
            if (item == null || !item.IsValid) return;

            AddActionButton($"{label} (+{item.upgradeLevel} -> +{item.upgradeLevel + 1}) — {cost} BetaCoin", () =>
            {
                if (CurrencyManager.Instance == null || !CurrencyManager.Instance.SpendZen(cost))
                {
                    bodyText.text = "BetaCoin insuficiente na forja.";
                    return;
                }
                item.upgradeLevel++;
                CharacterStats.Instance?.Recalculate(EquipmentManager.Instance);
                InventoryManager.Instance?.SaveAll();
                RefreshContent();
            });
        }

        private void AddActionButton(string label, UnityEngine.Events.UnityAction onClick)
        {
            var btnGo = new GameObject("ActionBtn");
            btnGo.transform.SetParent(actionsContainer, false);
            var rt = btnGo.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(460f, 38f);

            var img = btnGo.AddComponent<Image>();
            img.color = new Color(0.18f, 0.14f, 0.08f, 0.95f);

            var outline = btnGo.AddComponent<Outline>();
            outline.effectColor = new Color(0.86f, 0.68f, 0.25f, 0.9f);
            outline.effectDistance = new Vector2(1.2f, -1.2f);

            var btn = btnGo.AddComponent<Button>();
            btn.onClick.AddListener(onClick);

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(btnGo.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            var t = txtGo.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = label;
            t.fontSize = 15;
            t.fontStyle = FontStyle.Bold;
            t.color = new Color(1f, 0.92f, 0.72f, 1f);
            t.alignment = TextAnchor.MiddleCenter;
            t.raycastTarget = false;
        }

        private void BuildUI()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 520;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();

            panelRoot = new GameObject("NpcModal");
            panelRoot.transform.SetParent(transform, false);
            var rt = panelRoot.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(540f, 360f);

            var bg = panelRoot.AddComponent<Image>();
            bg.color = new Color(0.06f, 0.06f, 0.09f, 0.94f);

            var outline = panelRoot.AddComponent<Outline>();
            outline.effectColor = new Color(0.88f, 0.70f, 0.25f, 0.95f);
            outline.effectDistance = new Vector2(2f, -2f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            headerText = CreateText("Header", panelRoot.transform, font, 20, FontStyle.Bold, new Color(1f, 0.86f, 0.42f, 1f), new Vector2(0f, 145f), new Vector2(460f, 36f));
            bodyText = CreateText("Body", panelRoot.transform, font, 15, FontStyle.Normal, new Color(0.92f, 0.92f, 0.92f, 1f), new Vector2(0f, 45f), new Vector2(480f, 140f));
            bodyText.supportRichText = true;
            bodyText.alignment = TextAnchor.UpperLeft;

            var actGo = new GameObject("Actions");
            actGo.transform.SetParent(panelRoot.transform, false);
            var actRt = actGo.AddComponent<RectTransform>();
            actRt.sizeDelta = new Vector2(480f, 110f);
            actRt.anchoredPosition = new Vector2(0f, -85f);
            var vlg = actGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            actionsContainer = actGo.transform;

            // Close button
            var closeGo = new GameObject("CloseBtn");
            closeGo.transform.SetParent(panelRoot.transform, false);
            var cRt = closeGo.AddComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-10f, -10f);
            cRt.sizeDelta = new Vector2(30f, 30f);
            closeGo.AddComponent<Image>().color = new Color(0.65f, 0.14f, 0.14f, 0.95f);
            closeGo.AddComponent<Button>().onClick.AddListener(Close);
            var cTxt = CreateText("X", closeGo.transform, font, 16, FontStyle.Bold, Color.white, Vector2.zero, new Vector2(30f, 30f));
            cTxt.alignment = TextAnchor.MiddleCenter;

            panelRoot.SetActive(false);
            BuildRowanFirstDialog();
            BuildRowanFirstReward();
        }

        private void BuildRowanFirstReward()
        {
            Texture2D tex = Resources.Load<Texture2D>("UI/RowanQuestReward1");
            if (tex == null) return;

            rowanFirstRewardRoot = new GameObject("RowanFirstRewardRoot");
            rowanFirstRewardRoot.transform.SetParent(transform, false);
            var rt = rowanFirstRewardRoot.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;

            float width = 960f;
            float height = width * ((float)tex.height / Mathf.Max(1, tex.width));
            rt.sizeDelta = new Vector2(width, height);

            var raw = rowanFirstRewardRoot.AddComponent<RawImage>();
            raw.texture = tex;
            raw.color = Color.white;

            // Claim reward button hotspot ("Receber Recompensa")
            CreateHotspotButton(
                "ClaimRewardHotspot",
                rowanFirstRewardRoot.transform,
                new Vector2(0.20f, 0.08f),
                new Vector2(0.82f, 0.20f),
                () =>
                {
                    if (QuestManager.Instance != null)
                        QuestManager.Instance.TurnInQuest("pedra_clara_tetel_1");
                    RefreshContent();
                }
            );

            // Close (X) button hotspot
            CreateHotspotButton(
                "CloseHotspot",
                rowanFirstRewardRoot.transform,
                new Vector2(0.87f, 0.78f),
                new Vector2(0.93f, 0.87f),
                Close
            );

            rowanFirstRewardRoot.SetActive(false);
        }

        private void BuildRowanFirstDialog()
        {
            Texture2D tex = Resources.Load<Texture2D>("UI/RowanQuestDialog1");
            if (tex == null) return;

            rowanFirstDialogRoot = new GameObject("RowanFirstDialogRoot");
            rowanFirstDialogRoot.transform.SetParent(transform, false);
            var rt = rowanFirstDialogRoot.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;

            float width = 960f;
            float height = width * ((float)tex.height / Mathf.Max(1, tex.width));
            rt.sizeDelta = new Vector2(width, height);

            var raw = rowanFirstDialogRoot.AddComponent<RawImage>();
            raw.texture = tex;
            raw.color = Color.white;

            // Accept quest button hotspot ("Aceitar Missão: Ameaça nos Arredores")
            CreateHotspotButton(
                "AcceptQuestHotspot",
                rowanFirstDialogRoot.transform,
                new Vector2(0.20f, 0.08f),
                new Vector2(0.82f, 0.20f),
                () =>
                {
                    if (QuestManager.Instance != null)
                        QuestManager.Instance.AcceptQuest("pedra_clara_tetel_1");
                    RefreshContent();
                }
            );

            // Close (X) button hotspot
            CreateHotspotButton(
                "CloseHotspot",
                rowanFirstDialogRoot.transform,
                new Vector2(0.87f, 0.78f),
                new Vector2(0.93f, 0.87f),
                Close
            );

            rowanFirstDialogRoot.SetActive(false);
        }

        private static void CreateHotspotButton(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var img = go.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.001f);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0.001f);
            colors.highlightedColor = new Color(1f, 0.88f, 0.45f, 0.14f);
            colors.pressedColor = new Color(1f, 0.72f, 0.25f, 0.24f);
            btn.colors = colors;
            btn.onClick.AddListener(onClick);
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
    }
}
