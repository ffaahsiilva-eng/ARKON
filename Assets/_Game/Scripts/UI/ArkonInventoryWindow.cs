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
    /// Press 'I' to toggle the MU-Online style Inventory window with the live 3D standing character on the left,
    /// the real 3D sword in the equipment/bag slot, and Equip / Move-to-Bag (Unequip) actions.
    /// </summary>
    public class ArkonInventoryWindow : MonoBehaviour
    {
        public static bool IsSwordEquipped { get; private set; } = true;

        private struct EquipSlotDef
        {
            public string label;
            public string shortTitle;
            public string emptyDesc;
            public Vector2 anchoredPos;
            public Vector2 size;
            public bool isWeaponSlot;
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
            // Row 1 (Top)
            new EquipSlotDef { label = "Mascote / Fada", shortTitle = "MASCOTE", emptyDesc = "Slot para mascote guardião", anchoredPos = new Vector2(-158f, 102f), size = new Vector2(92f, 78f) },
            new EquipSlotDef { label = "Elmo", shortTitle = "ELMO", emptyDesc = "Cabeça de Abóbora Amaldiçoada (Equipado)", anchoredPos = new Vector2(0f, 102f), size = new Vector2(96f, 78f) },
            new EquipSlotDef { label = "Asas / Capa", shortTitle = "ASAS", emptyDesc = "Slot para asas de classe", anchoredPos = new Vector2(140f, 102f), size = new Vector2(128f, 78f) },

            // Row 2 (Middle)
            new EquipSlotDef { label = "Arma Principal", shortTitle = "ARMA", emptyDesc = "Slot vazio para arma principal", anchoredPos = new Vector2(-158f, 0f), size = new Vector2(92f, 112f), isWeaponSlot = true },
            new EquipSlotDef { label = "Colar", shortTitle = "COLAR", emptyDesc = "Slot para pingente mágico", anchoredPos = new Vector2(-80f, 24f), size = new Vector2(48f, 48f) },
            new EquipSlotDef { label = "Armadura", shortTitle = "ARMADURA", emptyDesc = "Manto Sombrio Rasgado +7 (Equipado)", anchoredPos = new Vector2(0f, 0f), size = new Vector2(96f, 112f) },
            new EquipSlotDef { label = "Escudo / Arma Sec.", shortTitle = "ESCUDO", emptyDesc = "Slot para escudo ou segunda arma", anchoredPos = new Vector2(158f, 0f), size = new Vector2(92f, 112f) },

            // Row 3 (Bottom)
            new EquipSlotDef { label = "Luvas", shortTitle = "LUVAS", emptyDesc = "Manoplas de Ferro Sombrio (Equipado)", anchoredPos = new Vector2(-158f, -102f), size = new Vector2(92f, 78f) },
            new EquipSlotDef { label = "Anel Esquerdo", shortTitle = "ANEL", emptyDesc = "Anel de Veneno (Equipado)", anchoredPos = new Vector2(-80f, -86f), size = new Vector2(48f, 48f) },
            new EquipSlotDef { label = "Calça", shortTitle = "CALÇA", emptyDesc = "Grevas Sombrias (Equipado)", anchoredPos = new Vector2(0f, -102f), size = new Vector2(96f, 78f) },
            new EquipSlotDef { label = "Anel Direito", shortTitle = "ANEL", emptyDesc = "Anel de Fogo (Equipado)", anchoredPos = new Vector2(80f, -86f), size = new Vector2(48f, 48f) },
            new EquipSlotDef { label = "Botas", shortTitle = "BOTAS", emptyDesc = "Botas do Andarilho (Equipado)", anchoredPos = new Vector2(158f, -102f), size = new Vector2(92f, 78f) },
        };

        private static readonly BagItem[] StarterItems =
        {
            new BagItem { slotIndex = 0, name = "Poção de Vida x5", description = "Restaura 50 de HP instantaneamente.", badgeColor = new Color(0.86f, 0.16f, 0.18f, 0.95f), shortCode = "HP" },
            new BagItem { slotIndex = 1, name = "Poção de Mana x3", description = "Restaura energia arcana para habilidades.", badgeColor = new Color(0.18f, 0.44f, 0.92f, 0.95f), shortCode = "MP" },
            new BagItem { slotIndex = 2, name = "Pergaminho de Retorno", description = "Teleporta de volta para a praça segura.", badgeColor = new Color(0.86f, 0.72f, 0.28f, 0.95f), shortCode = "TP" },
            new BagItem { slotIndex = 3, name = "Joia da Alma", description = "Melhora equipamentos de +6 até +9.", badgeColor = new Color(0.68f, 0.28f, 0.90f, 0.95f), shortCode = "SOUL" },
        };

        private const int BagCols = 8;
        private const int BagRows = 4;
        private const int BagCapacity = BagCols * BagRows;

        private GameObject windowRoot;
        private Text heroNameText;
        private Text heroStatsText;
        private Text itemDetailText;
        private RawImage heroPreviewRaw;
        private RawImage equippedSwordIcon;
        private RectTransform weaponSlotRect;
        private RawImage dragGhostIcon;
        private Canvas rootCanvas;
        private Button swordActionButton;
        private Text swordActionLabel;
        private Image swordActionBg;

        private readonly RawImage[] bagSwordIcons = new RawImage[BagCapacity];
        private readonly RectTransform[] bagCellRects = new RectTransform[BagCapacity];
        private readonly HashSet<int> occupiedStarterSlots = new HashSet<int>();

        private HeroPreviewStudio studio;
        private bool isOpen;
        private int swordBagSlot = -1; // -1 = equipped in Arma Principal
        private bool inspectingSword;
        private bool isDraggingSword;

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
            for (int i = 0; i < StarterItems.Length; i++)
            {
                occupiedStarterSlots.Add(StarterItems[i].slotIndex);
            }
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

        private void EnsureStudio()
        {
            if (studio == null)
            {
                studio = HeroPreviewStudio.Create(new Vector3(480f, -200f, 480f), 540, 760);
                if (heroPreviewRaw != null) heroPreviewRaw.texture = studio.HeroTexture;
                if (equippedSwordIcon != null) equippedSwordIcon.texture = studio.SwordTexture;
                if (dragGhostIcon != null) dragGhostIcon.texture = studio.SwordTexture;
                for (int i = 0; i < bagSwordIcons.Length; i++)
                {
                    if (bagSwordIcons[i] != null) bagSwordIcons[i].texture = studio.SwordTexture;
                }
            }
            else
            {
                studio.CloneFromPlayer();
            }

            studio.SetSwordEquipped(IsSwordEquipped);
        }

        private void Update()
        {
            if (Keyboard.current == null) return;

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
                EnsureStudio();
                RefreshHeroInfo();
                RefreshSwordVisuals();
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

            int hp = 100, maxHp = 100;
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null && player.TryGetComponent<Health>(out var h))
            {
                hp = h.CurrentHealth;
                maxHp = h.MaxHealth;
            }

            int atk = IsSwordEquipped ? 120 : 25;
            if (heroStatsText != null)
            {
                heroStatsText.text = $"Nível: 400   |   HP: {hp}/{maxHp}   |   Ataque: {atk}   |   Defesa: 175";
            }
        }

        private void RefreshSwordVisuals()
        {
            bool equipped = IsSwordEquipped;
            if (equippedSwordIcon != null)
            {
                equippedSwordIcon.gameObject.SetActive(equipped && !isDraggingSword);
            }

            for (int i = 0; i < bagSwordIcons.Length; i++)
            {
                if (bagSwordIcons[i] != null)
                {
                    bagSwordIcons[i].gameObject.SetActive(!equipped && i == swordBagSlot && !isDraggingSword);
                }
            }

            if (studio != null)
            {
                studio.SetSwordEquipped(equipped);
            }

            UpdateSwordActionButton();
            RefreshHeroInfo();
        }

        private void UpdateSwordActionButton()
        {
            if (swordActionButton == null) return;

            swordActionButton.gameObject.SetActive(inspectingSword);
            if (!inspectingSword) return;

            if (IsSwordEquipped)
            {
                swordActionLabel.text = "DESEQUIPAR / MOVER PARA BOLSA";
                swordActionBg.color = new Color(0.68f, 0.22f, 0.14f, 0.96f);
            }
            else
            {
                swordActionLabel.text = "EQUIPAR ESPADA";
                swordActionBg.color = new Color(0.18f, 0.56f, 0.26f, 0.96f);
            }
        }

        private void OnSwordActionClicked()
        {
            if (IsSwordEquipped)
            {
                int freeSlot = FindFirstFreeBagSlot();
                if (freeSlot < 0)
                {
                    ShowItemDetail("Mochila Cheia", "Não há espaço livre na bolsa para desequipar a espada.", false);
                    return;
                }

                IsSwordEquipped = false;
                swordBagSlot = freeSlot;
                inspectingSword = true;
                RefreshSwordVisuals();
                ShowItemDetail("Espada Gélida de Arkon +9 (Na Bolsa)", "Desequipada e movida para a bolsa. Clique em 'Equipar Espada' para usá-la novamente.", true);
            }
            else
            {
                IsSwordEquipped = true;
                swordBagSlot = -1;
                inspectingSword = true;
                RefreshSwordVisuals();
                ShowItemDetail("Espada Gélida de Arkon +9 (Equipada)", "Ataque +120 | Corte Amplo. Clique em 'Desequipar / Mover para Bolsa' para guardá-la.", true);
            }
        }

        private int FindFirstFreeBagSlot()
        {
            for (int i = 0; i < BagCapacity; i++)
            {
                if (!occupiedStarterSlots.Contains(i)) return i;
            }
            return -1;
        }

        private void BuildUI()
        {
            rootCanvas = gameObject.AddComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = 8500;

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

            var dim = CreateImage("DimBackdrop", windowRoot.transform, new Color(0f, 0f, 0f, 0.52f));
            StretchFull(dim.rectTransform);

            var frame = CreateImage("MainFrame", windowRoot.transform, new Color(0.06f, 0.06f, 0.08f, 0.96f));
            frame.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            frame.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            frame.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            frame.rectTransform.sizeDelta = new Vector2(1080f, 790f);

            var frameOutline = frame.gameObject.AddComponent<Outline>();
            frameOutline.effectColor = new Color(0.68f, 0.54f, 0.28f, 0.95f);
            frameOutline.effectDistance = new Vector2(2.5f, -2.5f);

            BuildLeftHeroPanel(frame.transform);
            BuildRightInventoryPanel(frame.transform);

            // Floating drag ghost for sword drag-and-drop
            var ghostGo = new GameObject("SwordDragGhost");
            ghostGo.transform.SetParent(windowRoot.transform, false);
            dragGhostIcon = ghostGo.AddComponent<RawImage>();
            dragGhostIcon.raycastTarget = false;
            dragGhostIcon.rectTransform.sizeDelta = new Vector2(86f, 86f);
            ghostGo.SetActive(false);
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

            var headerBg = CreateImage("HeroHeader", left.transform, new Color(0.14f, 0.10f, 0.08f, 0.98f));
            headerBg.rectTransform.anchorMin = new Vector2(0f, 1f);
            headerBg.rectTransform.anchorMax = new Vector2(1f, 1f);
            headerBg.rectTransform.pivot = new Vector2(0.5f, 1f);
            headerBg.rectTransform.anchoredPosition = Vector2.zero;
            headerBg.rectTransform.sizeDelta = new Vector2(0f, 50f);

            heroNameText = CreateText("HeroName", headerBg.transform, "ARKON01  •  Cavaleiro Abóbora", 21, FontStyle.Bold, new Color(0.96f, 0.82f, 0.44f, 1f));
            StretchFull(heroNameText.rectTransform, 8f);

            var previewFrame = CreateImage("PreviewFrame", left.transform, new Color(0.04f, 0.045f, 0.06f, 1f));
            previewFrame.rectTransform.anchorMin = new Vector2(0f, 0f);
            previewFrame.rectTransform.anchorMax = new Vector2(1f, 1f);
            previewFrame.rectTransform.offsetMin = new Vector2(12f, 66f);
            previewFrame.rectTransform.offsetMax = new Vector2(-12f, -60f);

            var previewGo = new GameObject("StandingHero3DRaw");
            previewGo.transform.SetParent(previewFrame.transform, false);
            heroPreviewRaw = previewGo.AddComponent<RawImage>();
            heroPreviewRaw.raycastTarget = false;
            StretchFull(heroPreviewRaw.rectTransform, 4f);

            // Rotate Left / Right buttons for the 3D hero
            CreateRotateButton(previewFrame.transform, "RotateLeft", "<", new Vector2(0f, 0.5f), new Vector2(18f, 0f), () => studio?.RotatePreview(-35f));
            CreateRotateButton(previewFrame.transform, "RotateRight", ">", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), () => studio?.RotatePreview(35f));

            var statsBg = CreateImage("StatsFooter", left.transform, new Color(0.05f, 0.06f, 0.08f, 0.95f));
            statsBg.rectTransform.anchorMin = new Vector2(0f, 0f);
            statsBg.rectTransform.anchorMax = new Vector2(1f, 0f);
            statsBg.rectTransform.pivot = new Vector2(0.5f, 0f);
            statsBg.rectTransform.anchoredPosition = Vector2.zero;
            statsBg.rectTransform.sizeDelta = new Vector2(0f, 54f);

            heroStatsText = CreateText("HeroStats", statsBg.transform, "Nível: 400 | HP: 100/100 | Ataque: 120 | Defesa: 175", 15, FontStyle.Bold, new Color(0.84f, 0.88f, 0.95f, 1f));
            StretchFull(heroStatsText.rectTransform, 6f);
        }

        private static void CreateRotateButton(Transform parent, string name, string label, Vector2 anchor, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.12f, 0.13f, 0.17f, 0.85f);
            img.rectTransform.anchorMin = anchor;
            img.rectTransform.anchorMax = anchor;
            img.rectTransform.pivot = anchor;
            img.rectTransform.anchoredPosition = pos;
            img.rectTransform.sizeDelta = new Vector2(34f, 44f);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            var txt = CreateText("Lbl", go.transform, label, 20, FontStyle.Bold, new Color(0.96f, 0.84f, 0.48f, 1f));
            StretchFull(txt.rectTransform);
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

            // 1. Clean Procedural Equipment Slots Section (no screenshot background)
            var equipContainer = new GameObject("EquipmentSlots");
            equipContainer.transform.SetParent(right.transform, false);
            var equipRect = equipContainer.AddComponent<RectTransform>();
            equipRect.anchorMin = new Vector2(0.5f, 1f);
            equipRect.anchorMax = new Vector2(0.5f, 1f);
            equipRect.pivot = new Vector2(0.5f, 1f);
            equipRect.anchoredPosition = new Vector2(0f, -60f);
            equipRect.sizeDelta = new Vector2(464f, 304f);

            var equipBg = equipContainer.AddComponent<Image>();
            equipBg.color = new Color(0.05f, 0.055f, 0.075f, 0.96f);
            var eqOutline = equipContainer.AddComponent<Outline>();
            eqOutline.effectColor = new Color(0.26f, 0.28f, 0.34f, 0.85f);
            eqOutline.effectDistance = new Vector2(1.5f, -1.5f);

            for (int i = 0; i < EquipSlots.Length; i++)
            {
                var def = EquipSlots[i];
                var slotGo = new GameObject($"Equip_{def.label}");
                slotGo.transform.SetParent(equipRect, false);
                var sImg = slotGo.AddComponent<Image>();
                sImg.color = new Color(0.10f, 0.11f, 0.15f, 0.98f);
                sImg.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                sImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                sImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                sImg.rectTransform.anchoredPosition = def.anchoredPos;
                sImg.rectTransform.sizeDelta = def.size;

                var slotOutline = slotGo.AddComponent<Outline>();
                slotOutline.effectColor = def.isWeaponSlot
                    ? new Color(0.62f, 0.50f, 0.26f, 0.92f)
                    : new Color(0.28f, 0.30f, 0.38f, 0.90f);
                slotOutline.effectDistance = new Vector2(1.5f, -1.5f);

                var slotLabel = CreateText(
                    "SlotLabel",
                    slotGo.transform,
                    def.shortTitle,
                    def.size.x < 60f ? 10 : 12,
                    FontStyle.Bold,
                    new Color(0.52f, 0.56f, 0.64f, 0.72f)
                );
                slotLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
                slotLabel.rectTransform.anchorMax = new Vector2(1f, 0f);
                slotLabel.rectTransform.pivot = new Vector2(0.5f, 0f);
                slotLabel.rectTransform.anchoredPosition = new Vector2(0f, 4f);
                slotLabel.rectTransform.sizeDelta = new Vector2(-4f, 16f);

                var btn = slotGo.AddComponent<Button>();
                if (def.isWeaponSlot)
                {
                    weaponSlotRect = sImg.rectTransform;
                    var swGo = new GameObject("EquippedSword3DIcon");
                    swGo.transform.SetParent(slotGo.transform, false);
                    equippedSwordIcon = swGo.AddComponent<RawImage>();
                    equippedSwordIcon.raycastTarget = false;
                    StretchFull(equippedSwordIcon.rectTransform, -8f);

                    var drag = slotGo.AddComponent<SwordDragHandler>();
                    drag.Init(this, -1);

                    btn.onClick.AddListener(() =>
                    {
                        if (IsSwordEquipped)
                        {
                            ShowItemDetail("Espada Gélida de Arkon +9 (Equipada)", "Arraste para a bolsa ou clique no botão abaixo para desequipar.", true);
                        }
                        else
                        {
                            ShowItemDetail("Arma Principal: Vazio", "Arraste a espada da bolsa para cá ou clique em 'Equipar Espada'.", false);
                        }
                    });
                }
                else
                {
                    var captured = def;
                    btn.onClick.AddListener(() => ShowItemDetail(captured.label, captured.emptyDesc, false));
                }
            }

            // 2. 8x4 Bag Grid
            var bagRoot = new GameObject("BagGrid");
            bagRoot.transform.SetParent(right.transform, false);
            var bagRect = bagRoot.AddComponent<RectTransform>();
            bagRect.anchorMin = new Vector2(0.5f, 0f);
            bagRect.anchorMax = new Vector2(0.5f, 0f);
            bagRect.pivot = new Vector2(0.5f, 0f);
            bagRect.anchoredPosition = new Vector2(0f, 142f);
            bagRect.sizeDelta = new Vector2(464f, 232f);

            var starterMap = new Dictionary<int, BagItem>();
            for (int i = 0; i < StarterItems.Length; i++)
            {
                starterMap[StarterItems[i].slotIndex] = StarterItems[i];
            }

            float cellSize = 54f;
            float gap = 4f;
            float totalW = BagCols * cellSize + (BagCols - 1) * gap;
            float totalH = BagRows * cellSize + (BagRows - 1) * gap;

            for (int r = 0; r < BagRows; r++)
            {
                for (int c = 0; c < BagCols; c++)
                {
                    int idx = r * BagCols + c;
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

                    bagCellRects[idx] = cell.rectTransform;
                    var btn = cell.gameObject.AddComponent<Button>();

                    // 3D sword icon inside bag cell (shown when swordBagSlot == idx)
                    var swBagGo = new GameObject("BagSword3DIcon");
                    swBagGo.transform.SetParent(cell.transform, false);
                    var swBagRaw = swBagGo.AddComponent<RawImage>();
                    swBagRaw.raycastTarget = false;
                    StretchFull(swBagRaw.rectTransform, -3f);
                    swBagGo.SetActive(false);
                    bagSwordIcons[idx] = swBagRaw;

                    var bagDrag = cell.gameObject.AddComponent<SwordDragHandler>();
                    bagDrag.Init(this, idx);

                    if (starterMap.TryGetValue(idx, out var item))
                    {
                        var badge = CreateImage("ItemBadge", cell.transform, item.badgeColor);
                        StretchFull(badge.rectTransform, 8f);
                        badge.raycastTarget = false;
                        var code = CreateText("Code", badge.transform, item.shortCode, 13, FontStyle.Bold, Color.white);
                        StretchFull(code.rectTransform);
                        var capturedItem = item;
                        btn.onClick.AddListener(() => ShowItemDetail(capturedItem.name, capturedItem.description, false));
                    }
                    else
                    {
                        int capturedSlot = idx;
                        btn.onClick.AddListener(() =>
                        {
                            if (!IsSwordEquipped && swordBagSlot == capturedSlot)
                            {
                                ShowItemDetail("Espada Gélida de Arkon +9 (Na Bolsa)", "Ataque +120 | Corte Amplo. Clique abaixo para equipar.", true);
                            }
                            else
                            {
                                ShowItemDetail("Slot Vazio", "Espaço livre na mochila.", false);
                            }
                        });
                    }
                }
            }

            // 3. Action button (Desequipar / Mover para Bolsa / Equipar)
            var actionGo = new GameObject("SwordActionButton");
            actionGo.transform.SetParent(right.transform, false);
            var actionRect = actionGo.AddComponent<RectTransform>();
            actionRect.anchorMin = new Vector2(0.5f, 0f);
            actionRect.anchorMax = new Vector2(0.5f, 0f);
            actionRect.pivot = new Vector2(0.5f, 0f);
            actionRect.anchoredPosition = new Vector2(0f, 96f);
            actionRect.sizeDelta = new Vector2(360f, 38f);

            swordActionBg = actionGo.AddComponent<Image>();
            swordActionBg.color = new Color(0.68f, 0.22f, 0.14f, 0.96f);
            swordActionButton = actionGo.AddComponent<Button>();
            swordActionButton.onClick.AddListener(OnSwordActionClicked);
            swordActionLabel = CreateText("ActionLabel", actionGo.transform, "DESEQUIPAR / MOVER PARA BOLSA", 15, FontStyle.Bold, Color.white);
            StretchFull(swordActionLabel.rectTransform);
            actionGo.SetActive(false);

            // 4. Item Detail + Zen Footer
            var detailBg = CreateImage("DetailBox", right.transform, new Color(0.05f, 0.06f, 0.08f, 0.96f));
            detailBg.rectTransform.anchorMin = new Vector2(0f, 0f);
            detailBg.rectTransform.anchorMax = new Vector2(1f, 0f);
            detailBg.rectTransform.pivot = new Vector2(0.5f, 0f);
            detailBg.rectTransform.anchoredPosition = new Vector2(0f, 42f);
            detailBg.rectTransform.sizeDelta = new Vector2(-24f, 48f);

            itemDetailText = CreateText("DetailText", detailBg.transform, "Clique na espada equipada ou em qualquer item para gerenciar.", 14, FontStyle.Normal, new Color(0.86f, 0.88f, 0.92f, 1f));
            StretchFull(itemDetailText.rectTransform, 8f);

            var zenBg = CreateImage("ZenBar", right.transform, new Color(0.10f, 0.09f, 0.06f, 0.96f));
            zenBg.rectTransform.anchorMin = new Vector2(0f, 0f);
            zenBg.rectTransform.anchorMax = new Vector2(1f, 0f);
            zenBg.rectTransform.pivot = new Vector2(0.5f, 0f);
            zenBg.rectTransform.anchoredPosition = new Vector2(0f, 6f);
            zenBg.rectTransform.sizeDelta = new Vector2(-24f, 30f);

            var zenText = CreateText("ZenText", zenBg.transform, "ZEN: 12.500", 16, FontStyle.Bold, new Color(0.98f, 0.82f, 0.28f, 1f));
            StretchFull(zenText.rectTransform, 6f);
        }

        private void ShowItemDetail(string title, string desc, bool isSword)
        {
            inspectingSword = isSword;
            UpdateSwordActionButton();
            if (itemDetailText == null) return;
            itemDetailText.text = $"<color=#F2B438><b>{title}</b></color> — {desc}";
        }

        private void OnDestroy()
        {
            if (studio != null) Destroy(studio.gameObject);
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

        internal bool CanDragFromSlot(int slotIdx)
        {
            if (slotIdx < 0) return IsSwordEquipped;
            return !IsSwordEquipped && swordBagSlot == slotIdx;
        }

        internal void BeginSwordDrag(Vector2 screenPos)
        {
            isDraggingSword = true;
            RefreshSwordVisuals();
            if (dragGhostIcon != null)
            {
                dragGhostIcon.gameObject.SetActive(true);
                UpdateSwordDrag(screenPos);
            }
        }

        internal void UpdateSwordDrag(Vector2 screenPos)
        {
            if (dragGhostIcon == null || windowRoot == null) return;
            var rootRect = windowRoot.GetComponent<RectTransform>();
            Camera uiCam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect, screenPos, uiCam, out Vector2 localPos))
            {
                dragGhostIcon.rectTransform.anchoredPosition = localPos;
            }
        }

        internal void EndSwordDrag(Vector2 screenPos)
        {
            isDraggingSword = false;
            if (dragGhostIcon != null) dragGhostIcon.gameObject.SetActive(false);

            Camera uiCam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;

            if (weaponSlotRect != null && RectTransformUtility.RectangleContainsScreenPoint(weaponSlotRect, screenPos, uiCam))
            {
                IsSwordEquipped = true;
                swordBagSlot = -1;
                RefreshSwordVisuals();
                ShowItemDetail("Espada Gélida de Arkon +9 (Equipada)", "Arraste para a bolsa ou clique abaixo para desequipar.", true);
                return;
            }

            for (int i = 0; i < BagCapacity; i++)
            {
                if (occupiedStarterSlots.Contains(i) || bagCellRects[i] == null) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(bagCellRects[i], screenPos, uiCam))
                {
                    IsSwordEquipped = false;
                    swordBagSlot = i;
                    RefreshSwordVisuals();
                    ShowItemDetail("Espada Gélida de Arkon +9 (Na Bolsa)", "Arraste de volta para a mão ou clique em 'Equipar Espada'.", true);
                    return;
                }
            }

            RefreshSwordVisuals();
        }

        internal void SetSwordHover(bool hovering)
        {
            if (studio != null) studio.SetSwordHoverSpin(hovering);
        }

        private class SwordDragHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler
        {
            private ArkonInventoryWindow owner;
            private int slotIdx;
            private bool activeDrag;

            public void Init(ArkonInventoryWindow win, int idx)
            {
                owner = win;
                slotIdx = idx;
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (owner != null && owner.CanDragFromSlot(slotIdx))
                {
                    owner.SetSwordHover(true);
                }
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                if (owner != null) owner.SetSwordHover(false);
            }

            public void OnBeginDrag(PointerEventData eventData)
            {
                if (owner == null || !owner.CanDragFromSlot(slotIdx)) return;
                activeDrag = true;
                owner.SetSwordHover(false);
                owner.BeginSwordDrag(eventData.position);
            }

            public void OnDrag(PointerEventData eventData)
            {
                if (!activeDrag || owner == null) return;
                owner.UpdateSwordDrag(eventData.position);
            }

            public void OnEndDrag(PointerEventData eventData)
            {
                if (!activeDrag || owner == null) return;
                activeDrag = false;
                owner.EndSwordDrag(eventData.position);
            }
        }
    }
}
