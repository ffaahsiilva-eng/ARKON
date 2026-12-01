using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Survival2D.Core;

namespace Survival2D.UI
{
    /// <summary>
    /// Press 'I' to toggle the MU-Online style Inventory window with the standing character preview on the left
    /// and equipment + 8x4 bag grid on the right.
    /// </summary>
    public class ArkonInventoryWindow : MonoBehaviour
    {
        private struct EquipSlotDef
        {
            public string label;
            public string equippedItem;
            public string description;
            public Vector2 normMin;
            public Vector2 normMax;
        }

        private struct BagItem
        {
            public int slotIndex;
            public string name;
            public string description;
            public Color badgeColor;
            public string shortCode;
        }

        private static readonly EquipSlotDef[] EquipSlots =
        {
            new EquipSlotDef { label = "Mascote / Fada", equippedItem = "Vazio", description = "Slot para mascote guardião", normMin = new Vector2(0.03f, 0.69f), normMax = new Vector2(0.28f, 0.96f) },
            new EquipSlotDef { label = "Elmo", equippedItem = "Cabeça de Abóbora Amaldiçoada", description = "Defesa +45 | Visão Noturna", normMin = new Vector2(0.39f, 0.69f), normMax = new Vector2(0.62f, 0.96f) },
            new EquipSlotDef { label = "Asas / Capa", equippedItem = "Vazio", description = "Slot para asas de classe", normMin = new Vector2(0.67f, 0.69f), normMax = new Vector2(0.97f, 0.96f) },

            new EquipSlotDef { label = "Arma Principal", equippedItem = "Espada Gélida de Arkon +9", description = "Ataque +120 | Corte Amplo", normMin = new Vector2(0.03f, 0.34f), normMax = new Vector2(0.27f, 0.65f) },
            new EquipSlotDef { label = "Colar", equippedItem = "Vazio", description = "Slot para pingente mágico", normMin = new Vector2(0.27f, 0.49f), normMax = new Vector2(0.39f, 0.65f) },
            new EquipSlotDef { label = "Armadura", equippedItem = "Manto Sombrio Rasgado +7", description = "Defesa +80 | Resistência Sombria", normMin = new Vector2(0.39f, 0.34f), normMax = new Vector2(0.62f, 0.65f) },
            new EquipSlotDef { label = "Escudo / Arma Sec.", equippedItem = "Vazio", description = "Slot para escudo ou segunda arma", normMin = new Vector2(0.75f, 0.34f), normMax = new Vector2(0.97f, 0.65f) },

            new EquipSlotDef { label = "Luvas", equippedItem = "Manoplas de Ferro Sombrio", description = "Vel. Ataque +10%", normMin = new Vector2(0.03f, 0.03f), normMax = new Vector2(0.26f, 0.30f) },
            new EquipSlotDef { label = "Anel Esquerdo", equippedItem = "Anel de Veneno", description = "Resistência +15%", normMin = new Vector2(0.26f, 0.13f), normMax = new Vector2(0.38f, 0.29f) },
            new EquipSlotDef { label = "Calça", equippedItem = "Grevas Sombrias", description = "Defesa +50", normMin = new Vector2(0.39f, 0.03f), normMax = new Vector2(0.62f, 0.30f) },
            new EquipSlotDef { label = "Anel Direito", equippedItem = "Anel de Fogo", description = "Dano Crítico +8%", normMin = new Vector2(0.63f, 0.13f), normMax = new Vector2(0.74f, 0.29f) },
            new EquipSlotDef { label = "Botas", equippedItem = "Botas do Andarilho", description = "Velocidade +15%", normMin = new Vector2(0.75f, 0.03f), normMax = new Vector2(0.97f, 0.30f) },
        };

        private static readonly BagItem[] StarterItems =
        {
            new BagItem { slotIndex = 0, name = "Poção de Vida x5", description = "Restaura 50 de HP instantaneamente.", badgeColor = new Color(0.86f, 0.16f, 0.18f, 0.95f), shortCode = "HP" },
            new BagItem { slotIndex = 1, name = "Poção de Mana x3", description = "Restaura energia arcana para habilidades.", badgeColor = new Color(0.18f, 0.44f, 0.92f, 0.95f), shortCode = "MP" },
            new BagItem { slotIndex = 2, name = "Pergaminho de Retorno", description = "Teleporta de volta para a praça segura.", badgeColor = new Color(0.86f, 0.72f, 0.28f, 0.95f), shortCode = "TP" },
            new BagItem { slotIndex = 3, name = "Joia da Alma", description = "Melhora equipamentos de +6 até +9.", badgeColor = new Color(0.68f, 0.28f, 0.90f, 0.95f), shortCode = "SOUL" },
        };

        private GameObject windowRoot;
        private Text heroNameText;
        private Text heroStatsText;
        private Text itemDetailText;
        private Image heroPreviewImage;
        private bool isOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (FindAnyObjectByType<ArkonInventoryWindow>() != null) return;
            var go = new GameObject("ArkonInventoryWindow");
            DontDestroyOnLoad(go);
            go.AddComponent<ArkonInventoryWindow>();
        }

        private void Awake()
        {
            EnsureEventSystem();
            BuildUI();
            SetOpen(false);
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private void Update()
        {
            if (Keyboard.current == null) return;

            // Do not open while loading or character select is visible
            if (FindAnyObjectByType<ArkonLoadingScreen>() != null ||
                FindAnyObjectByType<ArkonCharacterSelectScreen>() != null)
            {
                if (isOpen) SetOpen(false);
                return;
            }

            if (Keyboard.current.iKey.wasPressedThisFrame)
            {
                SetOpen(!isOpen);
            }
            else if (isOpen && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                SetOpen(false);
            }
        }

        private void SetOpen(bool open)
        {
            isOpen = open;
            if (windowRoot != null)
            {
                windowRoot.SetActive(open);
            }

            if (open)
            {
                RefreshHeroInfo();
            }
        }

        private void RefreshHeroInfo()
        {
            string charName = ArkonCharacterSelectScreen.SelectedCharacterName;
            string charClass = ArkonCharacterSelectScreen.SelectedCharacterClass;
            if (heroNameText != null)
            {
                heroNameText.text = $"{charName}  •  {charClass}";
            }

            if (heroPreviewImage != null)
            {
                int idx = ArkonCharacterSelectScreen.SelectedSlotIndex;
                string path = idx > 0 ? $"UI/ArkonChar_{idx + 1}" : "UI/ArkonHeroStanding";
                Texture2D tex = Resources.Load<Texture2D>(path);
                if (tex == null) tex = Resources.Load<Texture2D>("UI/ArkonHeroStanding");
                if (tex != null)
                {
                    heroPreviewImage.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                }
            }

            int hp = 100, maxHp = 100;
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null && player.TryGetComponent<Health>(out var h))
            {
                hp = h.CurrentHealth;
                maxHp = h.MaxHealth;
            }

            if (heroStatsText != null)
            {
                heroStatsText.text = $"Nível: 400   |   HP: {hp}/{maxHp}   |   Ataque: 120   |   Defesa: 175";
            }
        }

        private void BuildUI()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 8500;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();

            windowRoot = new GameObject("InventoryPanelRoot");
            windowRoot.transform.SetParent(transform, false);
            var rootRect = windowRoot.AddComponent<RectTransform>();
            StretchFull(rootRect);

            // Subtle dim backdrop
            var dim = CreateImage("DimBackdrop", windowRoot.transform, new Color(0f, 0f, 0f, 0.52f));
            StretchFull(dim.rectTransform);

            // Main centered MU-style dual window (Left: Standing Hero, Right: Full Inventory)
            var frame = CreateImage("MainFrame", windowRoot.transform, new Color(0.06f, 0.06f, 0.08f, 0.96f));
            frame.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            frame.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            frame.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            frame.rectTransform.sizeDelta = new Vector2(1060f, 760f);

            var frameOutline = frame.gameObject.AddComponent<Outline>();
            frameOutline.effectColor = new Color(0.68f, 0.54f, 0.28f, 0.95f);
            frameOutline.effectDistance = new Vector2(2.5f, -2.5f);

            BuildLeftHeroPanel(frame.transform);
            BuildRightInventoryPanel(frame.transform);
        }

        private void BuildLeftHeroPanel(Transform parent)
        {
            var left = CreateImage("HeroStandingPanel", parent, new Color(0.08f, 0.09f, 0.12f, 0.96f));
            left.rectTransform.anchorMin = new Vector2(0f, 0f);
            left.rectTransform.anchorMax = new Vector2(0.45f, 1f);
            left.rectTransform.offsetMin = new Vector2(14f, 14f);
            left.rectTransform.offsetMax = new Vector2(-7f, -14f);

            var leftOutline = left.gameObject.AddComponent<Outline>();
            leftOutline.effectColor = new Color(0.32f, 0.34f, 0.40f, 0.9f);
            leftOutline.effectDistance = new Vector2(1.5f, -1.5f);

            // Header
            var headerBg = CreateImage("HeroHeader", left.transform, new Color(0.14f, 0.10f, 0.08f, 0.98f));
            headerBg.rectTransform.anchorMin = new Vector2(0f, 1f);
            headerBg.rectTransform.anchorMax = new Vector2(1f, 1f);
            headerBg.rectTransform.pivot = new Vector2(0.5f, 1f);
            headerBg.rectTransform.anchoredPosition = Vector2.zero;
            headerBg.rectTransform.sizeDelta = new Vector2(0f, 50f);

            heroNameText = CreateText("HeroName", headerBg.transform, "ARKON01  •  Cavaleiro Abóbora", 21, FontStyle.Bold, new Color(0.96f, 0.82f, 0.44f, 1f));
            StretchFull(heroNameText.rectTransform, 8f);

            // Standing Hero Preview
            var previewFrame = CreateImage("PreviewFrame", left.transform, new Color(0.16f, 0.17f, 0.20f, 1f));
            previewFrame.rectTransform.anchorMin = new Vector2(0f, 0f);
            previewFrame.rectTransform.anchorMax = new Vector2(1f, 1f);
            previewFrame.rectTransform.offsetMin = new Vector2(12f, 66f);
            previewFrame.rectTransform.offsetMax = new Vector2(-12f, -60f);

            var previewGo = new GameObject("StandingHeroImage");
            previewGo.transform.SetParent(previewFrame.transform, false);
            heroPreviewImage = previewGo.AddComponent<Image>();
            heroPreviewImage.preserveAspect = true;
            StretchFull(heroPreviewImage.rectTransform, 6f);

            // Stats footer
            var statsBg = CreateImage("StatsFooter", left.transform, new Color(0.05f, 0.06f, 0.08f, 0.95f));
            statsBg.rectTransform.anchorMin = new Vector2(0f, 0f);
            statsBg.rectTransform.anchorMax = new Vector2(1f, 0f);
            statsBg.rectTransform.pivot = new Vector2(0.5f, 0f);
            statsBg.rectTransform.anchoredPosition = Vector2.zero;
            statsBg.rectTransform.sizeDelta = new Vector2(0f, 54f);

            heroStatsText = CreateText("HeroStats", statsBg.transform, "Nível: 400 | HP: 100/100 | Ataque: 120 | Defesa: 175", 15, FontStyle.Bold, new Color(0.84f, 0.88f, 0.95f, 1f));
            StretchFull(heroStatsText.rectTransform, 6f);
        }

        private void BuildRightInventoryPanel(Transform parent)
        {
            var right = CreateImage("InventoryGridPanel", parent, new Color(0.07f, 0.07f, 0.09f, 0.98f));
            right.rectTransform.anchorMin = new Vector2(0.45f, 0f);
            right.rectTransform.anchorMax = new Vector2(1f, 1f);
            right.rectTransform.offsetMin = new Vector2(7f, 14f);
            right.rectTransform.offsetMax = new Vector2(-14f, -14f);

            var rightOutline = right.gameObject.AddComponent<Outline>();
            rightOutline.effectColor = new Color(0.32f, 0.34f, 0.40f, 0.9f);
            rightOutline.effectDistance = new Vector2(1.5f, -1.5f);

            // Header + Close Button
            var header = CreateImage("InvHeader", right.transform, new Color(0.14f, 0.10f, 0.08f, 0.98f));
            header.rectTransform.anchorMin = new Vector2(0f, 1f);
            header.rectTransform.anchorMax = new Vector2(1f, 1f);
            header.rectTransform.pivot = new Vector2(0.5f, 1f);
            header.rectTransform.anchoredPosition = Vector2.zero;
            header.rectTransform.sizeDelta = new Vector2(0f, 50f);

            var invTitle = CreateText("InvTitle", header.transform, "INVENTÁRIO  [ I ]", 22, FontStyle.Bold, new Color(0.96f, 0.82f, 0.44f, 1f));
            StretchFull(invTitle.rectTransform);

            var closeGo = new GameObject("CloseButton");
            closeGo.transform.SetParent(header.transform, false);
            var closeImg = closeGo.AddComponent<Image>();
            closeImg.color = new Color(0.62f, 0.14f, 0.14f, 0.95f);
            closeImg.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            closeImg.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            closeImg.rectTransform.pivot = new Vector2(1f, 0.5f);
            closeImg.rectTransform.anchoredPosition = new Vector2(-10f, 0f);
            closeImg.rectTransform.sizeDelta = new Vector2(36f, 34f);

            var closeBtn = closeGo.AddComponent<Button>();
            closeBtn.onClick.AddListener(() => SetOpen(false));
            var closeTxt = CreateText("X", closeGo.transform, "X", 18, FontStyle.Bold, Color.white);
            StretchFull(closeTxt.rectTransform);

            // 1. Equipment Slots Section (MU Online layout image + interactive buttons)
            var equipContainer = new GameObject("EquipmentSlots");
            equipContainer.transform.SetParent(right.transform, false);
            var equipRect = equipContainer.AddComponent<RectTransform>();
            equipRect.anchorMin = new Vector2(0.5f, 1f);
            equipRect.anchorMax = new Vector2(0.5f, 1f);
            equipRect.pivot = new Vector2(0.5f, 1f);
            equipRect.anchoredPosition = new Vector2(0f, -60f);
            equipRect.sizeDelta = new Vector2(340f, 315f);

            var equipBg = equipContainer.AddComponent<Image>();
            Texture2D eqTex = Resources.Load<Texture2D>("UI/ArkonEquipSlots");
            if (eqTex != null)
            {
                equipBg.sprite = Sprite.Create(eqTex, new Rect(0, 0, eqTex.width, eqTex.height), new Vector2(0.5f, 0.5f));
                equipBg.preserveAspect = true;
            }
            else
            {
                equipBg.color = new Color(0.12f, 0.12f, 0.14f, 1f);
            }

            for (int i = 0; i < EquipSlots.Length; i++)
            {
                var def = EquipSlots[i];
                var slotGo = new GameObject($"Equip_{def.label}");
                slotGo.transform.SetParent(equipRect, false);
                var sImg = slotGo.AddComponent<Image>();
                bool hasItem = def.equippedItem != "Vazio";
                sImg.color = hasItem ? new Color(0.95f, 0.72f, 0.22f, 0.14f) : new Color(0f, 0f, 0f, 0.01f);
                sImg.rectTransform.anchorMin = def.normMin;
                sImg.rectTransform.anchorMax = def.normMax;
                sImg.rectTransform.offsetMin = Vector2.zero;
                sImg.rectTransform.offsetMax = Vector2.zero;

                var btn = slotGo.AddComponent<Button>();
                var captured = def;
                btn.onClick.AddListener(() => ShowItemDetail($"{captured.label}: {captured.equippedItem}", captured.description));
            }

            // 2. 8x4 Bag Grid
            var bagRoot = new GameObject("BagGrid");
            bagRoot.transform.SetParent(right.transform, false);
            var bagRect = bagRoot.AddComponent<RectTransform>();
            bagRect.anchorMin = new Vector2(0.5f, 0f);
            bagRect.anchorMax = new Vector2(0.5f, 0f);
            bagRect.pivot = new Vector2(0.5f, 0f);
            bagRect.anchoredPosition = new Vector2(0f, 108f);
            bagRect.sizeDelta = new Vector2(464f, 232f);

            var starterMap = new Dictionary<int, BagItem>();
            for (int i = 0; i < StarterItems.Length; i++)
            {
                starterMap[StarterItems[i].slotIndex] = StarterItems[i];
            }

            const int cols = 8;
            const int rows = 4;
            float cellSize = 54f;
            float gap = 4f;
            float totalW = cols * cellSize + (cols - 1) * gap;
            float totalH = rows * cellSize + (rows - 1) * gap;

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    var cell = CreateImage($"BagCell_{idx}", bagRect, new Color(0.11f, 0.12f, 0.15f, 0.96f));
                    cell.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                    cell.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                    cell.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    float x = -totalW * 0.5f + cellSize * 0.5f + c * (cellSize + gap);
                    float y = totalH * 0.5f - cellSize * 0.5f - r * (cellSize + gap);
                    cell.rectTransform.anchoredPosition = new Vector2(x, y);
                    cell.rectTransform.sizeDelta = new Vector2(cellSize, cellSize);

                    var cellOutline = cell.gameObject.AddComponent<Outline>();
                    cellOutline.effectColor = new Color(0.28f, 0.30f, 0.36f, 0.85f);
                    cellOutline.effectDistance = new Vector2(1f, -1f);

                    var btn = cell.gameObject.AddComponent<Button>();
                    if (starterMap.TryGetValue(idx, out var item))
                    {
                        var badge = CreateImage("ItemBadge", cell.transform, item.badgeColor);
                        StretchFull(badge.rectTransform, 8f);
                        badge.raycastTarget = false;
                        var code = CreateText("Code", badge.transform, item.shortCode, 13, FontStyle.Bold, Color.white);
                        StretchFull(code.rectTransform);
                        var capturedItem = item;
                        btn.onClick.AddListener(() => ShowItemDetail(capturedItem.name, capturedItem.description));
                    }
                    else
                    {
                        btn.onClick.AddListener(() => ShowItemDetail("Slot Vazio", "Espaço livre na mochila."));
                    }
                }
            }

            // 3. Item Detail + Zen Footer
            var detailBg = CreateImage("DetailBox", right.transform, new Color(0.05f, 0.06f, 0.08f, 0.96f));
            detailBg.rectTransform.anchorMin = new Vector2(0f, 0f);
            detailBg.rectTransform.anchorMax = new Vector2(1f, 0f);
            detailBg.rectTransform.pivot = new Vector2(0.5f, 0f);
            detailBg.rectTransform.anchoredPosition = new Vector2(0f, 44f);
            detailBg.rectTransform.sizeDelta = new Vector2(-24f, 54f);

            itemDetailText = CreateText("DetailText", detailBg.transform, "Clique em qualquer equipamento ou item para ver os detalhes.", 15, FontStyle.Normal, new Color(0.86f, 0.88f, 0.92f, 1f));
            StretchFull(itemDetailText.rectTransform, 8f);

            var zenBg = CreateImage("ZenBar", right.transform, new Color(0.10f, 0.09f, 0.06f, 0.96f));
            zenBg.rectTransform.anchorMin = new Vector2(0f, 0f);
            zenBg.rectTransform.anchorMax = new Vector2(1f, 0f);
            zenBg.rectTransform.pivot = new Vector2(0.5f, 0f);
            zenBg.rectTransform.anchoredPosition = new Vector2(0f, 6f);
            zenBg.rectTransform.sizeDelta = new Vector2(-24f, 32f);

            var zenText = CreateText("ZenText", zenBg.transform, "ZEN: 12.500", 17, FontStyle.Bold, new Color(0.98f, 0.82f, 0.28f, 1f));
            StretchFull(zenText.rectTransform, 6f);
        }

        private void ShowItemDetail(string title, string desc)
        {
            if (itemDetailText == null) return;
            itemDetailText.text = $"<color=#F2B438><b>{title}</b></color> — {desc}";
        }

        private static Image CreateImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            return img;
        }

        private static Text CreateText(string name, Transform parent, string text, int fontSize, FontStyle style, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = text;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }

        private static void StretchFull(RectTransform rt, float padding = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
        }
    }
}
