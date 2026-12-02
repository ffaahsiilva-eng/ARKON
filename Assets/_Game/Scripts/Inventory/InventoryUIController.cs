using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Survival2D.UI;

namespace Survival2D.Inventory
{
    /// <summary>
    /// Complete commercial MMORPG Inventory UI controller for ARKON, matching the dark-blue/gold medieval
    /// layout with 8-tab sidebar, 3D interactive character preview, 12 equipment slots, 8x4 bag grid,
    /// rarity glows, hover comparison tooltip, right-click context menu, currencies, and persistence.
    /// </summary>
    public class InventoryUIController : MonoBehaviour
    {
        public static InventoryUIController Instance { get; private set; }

        private enum SidebarTab { Inventario, Atributos, Habilidades, Asas, Mascote, Refinar, Joias, Missoes }
        private enum BagFilter { Todos, Equipamento, Consumiveis, Outros }

        private struct EquipLayoutDef
        {
            public EquipSlotType type;
            public string label;
            public Vector2 pos;
            public Vector2 size;
        }

        private static readonly EquipLayoutDef[] EquipLayout =
        {
            new EquipLayoutDef { type = EquipSlotType.Mascote, label = "Mascote", pos = new Vector2(-170f, 92f), size = new Vector2(106f, 72f) },
            new EquipLayoutDef { type = EquipSlotType.Elmo, label = "Elmo", pos = new Vector2(0f, 92f), size = new Vector2(106f, 72f) },
            new EquipLayoutDef { type = EquipSlotType.Asas, label = "Asas", pos = new Vector2(158f, 92f), size = new Vector2(150f, 72f) },

            new EquipLayoutDef { type = EquipSlotType.Arma, label = "Arma", pos = new Vector2(-170f, 0f), size = new Vector2(106f, 98f) },
            new EquipLayoutDef { type = EquipSlotType.Colar, label = "Colar", pos = new Vector2(-86f, 20f), size = new Vector2(52f, 52f) },
            new EquipLayoutDef { type = EquipSlotType.Armadura, label = "Armadura", pos = new Vector2(0f, 0f), size = new Vector2(106f, 98f) },
            new EquipLayoutDef { type = EquipSlotType.Escudo, label = "Escudo", pos = new Vector2(158f, 0f), size = new Vector2(106f, 98f) },

            new EquipLayoutDef { type = EquipSlotType.Luvas, label = "Luvas", pos = new Vector2(-170f, -92f), size = new Vector2(106f, 72f) },
            new EquipLayoutDef { type = EquipSlotType.AnelEsquerdo, label = "Anel", pos = new Vector2(-86f, -76f), size = new Vector2(52f, 52f) },
            new EquipLayoutDef { type = EquipSlotType.Calca, label = "Calça", pos = new Vector2(0f, -92f), size = new Vector2(106f, 72f) },
            new EquipLayoutDef { type = EquipSlotType.AnelDireito, label = "Anel", pos = new Vector2(86f, -76f), size = new Vector2(52f, 52f) },
            new EquipLayoutDef { type = EquipSlotType.Botas, label = "Botas", pos = new Vector2(158f, -92f), size = new Vector2(106f, 72f) },
        };

        private static readonly (SidebarTab tab, string label)[] SidebarTabs =
        {
            (SidebarTab.Inventario, "Inventário"),
            (SidebarTab.Atributos, "Atributos"),
            (SidebarTab.Habilidades, "Habilidades"),
            (SidebarTab.Asas, "Asas"),
            (SidebarTab.Mascote, "Mascote"),
            (SidebarTab.Refinar, "Refinar"),
            (SidebarTab.Joias, "Joias"),
            (SidebarTab.Missoes, "Missões"),
        };

        // Managers
        private InventoryManager invMgr;
        private EquipmentManager equipMgr;
        private CharacterStats statsMgr;
        private CurrencyManager currencyMgr;
        private HeroPreviewStudio studio;

        // Root UI & Animation
        private Canvas rootCanvas;
        private GameObject windowRoot;
        private CanvasGroup windowGroup;
        private RectTransform mainFrameRect;
        private bool isOpen;
        private float openAnimT;

        // Left Hero Panel
        private RawImage heroPreviewRaw;
        private CharacterPreview heroPreviewInput;
        private Text heroNameHeader;
        private Text heroClassHeader;
        private Text heroLevelBadge;
        private readonly Dictionary<string, Text> statCardValues = new Dictionary<string, Text>();

        // Sidebar & Right Pages
        private readonly Dictionary<SidebarTab, Image> sidebarTabBgs = new Dictionary<SidebarTab, Image>();
        private GameObject inventoryPageRoot;
        private GameObject subPageRoot;
        private Text subPageTitle;
        private Text subPageBody;
        private Button refineActionBtn;
        private SidebarTab activeTab = SidebarTab.Inventario;

        // Filter tabs & Slots
        private readonly Dictionary<BagFilter, Image> filterTabBgs = new Dictionary<BagFilter, Image>();
        private BagFilter activeFilter = BagFilter.Todos;
        private readonly List<InventorySlot> bagSlots = new List<InventorySlot>();
        private readonly Dictionary<EquipSlotType, EquipmentSlot> equipSlots = new Dictionary<EquipSlotType, EquipmentSlot>();

        // Action Bar, Currencies, Tooltip, Context Menu, Drag Ghost
        private Button primaryActionBtn;
        private Image primaryActionBg;
        private Text primaryActionLabel;
        private Text feedbackText;
        private Text currencyText;
        private ItemTooltip tooltip;
        private RawImage dragGhost;
        private GameObject contextMenuRoot;
        private Text contextEquipBtnLabel;

        // Selection & Drag State
        private int selectedBagIndex = -1;
        private EquipSlotType selectedEquipType = EquipSlotType.None;
        private bool isDragging;
        private bool dragFromEquip;
        private int dragBagIndex = -1;
        private EquipSlotType dragEquipType = EquipSlotType.None;
        private int contextBagIndex = -1;
        private EquipSlotType contextEquipType = EquipSlotType.None;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<InventoryUIController>() != null) return;
            var go = new GameObject("ArkonInventorySystem");
            DontDestroyOnLoad(go);
            go.AddComponent<InventoryUIController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            EnsureEventSystem();
            ItemDatabase.EnsureInitialized();

            currencyMgr = gameObject.AddComponent<CurrencyManager>();
            statsMgr = gameObject.AddComponent<CharacterStats>();
            invMgr = gameObject.AddComponent<InventoryManager>();
            equipMgr = gameObject.AddComponent<EquipmentManager>();

            if (!invMgr.LoadAll(equipMgr, currencyMgr))
            {
                equipMgr.InitializeDefaults();
                invMgr.SaveAll();
            }

            invMgr.OnInventoryChanged += RefreshAllUI;
            equipMgr.OnEquipmentChanged += _ => RefreshAllUI();
            equipMgr.OnActionFeedback += SetFeedback;
            currencyMgr.OnCurrenciesChanged += RefreshCurrencies;
            statsMgr.OnStatsUpdated += RefreshStatsUI;

            BuildUI();
            windowRoot.SetActive(false);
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
                if (heroPreviewInput != null) heroPreviewInput.Bind(studio);
            }
            else
            {
                studio.CloneFromPlayer();
            }

            studio.SetSwordEquipped(equipMgr.HasWeaponEquipped());
        }

        private void Update()
        {
            if (Keyboard.current != null)
            {
                if (FindAnyObjectByType<ArkonLoadingScreen>() != null ||
                    FindAnyObjectByType<ArkonCharacterSelectScreen>() != null)
                {
                    if (isOpen) SetOpen(false);
                }
                else
                {
                    if (Keyboard.current.iKey.wasPressedThisFrame)
                    {
                        SetOpen(!isOpen);
                    }
                    else if (isOpen && Keyboard.current.escapeKey.wasPressedThisFrame)
                    {
                        SetOpen(false);
                    }
                }
            }

            // Smooth open/close animation
            if (windowRoot != null && windowRoot.activeSelf)
            {
                float target = isOpen ? 1f : 0f;
                openAnimT = Mathf.MoveTowards(openAnimT, target, Time.unscaledDeltaTime * 7.5f);
                float eased = 1f - Mathf.Pow(1f - openAnimT, 2.2f);
                windowGroup.alpha = eased;
                float scale = Mathf.Lerp(0.93f, 1f, eased);
                mainFrameRect.localScale = new Vector3(scale, scale, 1f);

                if (!isOpen && openAnimT <= 0.01f)
                {
                    windowRoot.SetActive(false);
                }
            }
        }

        public void SetOpen(bool open)
        {
            isOpen = open;
            HideContextMenu();
            tooltip?.Hide();

            if (open)
            {
                windowRoot.SetActive(true);
                EnsureStudio();
                statsMgr.Recalculate(equipMgr);
                RefreshAllUI();
            }
        }

        private void BuildUI()
        {
            rootCanvas = gameObject.AddComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = 8600;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();

            windowRoot = new GameObject("InventoryWindowRoot");
            windowRoot.transform.SetParent(transform, false);
            StretchFull(windowRoot.AddComponent<RectTransform>());
            windowGroup = windowRoot.AddComponent<CanvasGroup>();
            windowGroup.alpha = 0f;

            var dim = CreateImage("DimBackdrop", windowRoot.transform, new Color(0.01f, 0.02f, 0.05f, 0.62f));
            StretchFull(dim.rectTransform);

            // Main obsidian-navy & gold medieval frame
            var mainFrame = CreateImage("MainFrame", windowRoot.transform, new Color(0.035f, 0.05f, 0.09f, 0.98f));
            mainFrameRect = mainFrame.rectTransform;
            mainFrameRect.anchorMin = new Vector2(0.5f, 0.5f);
            mainFrameRect.anchorMax = new Vector2(0.5f, 0.5f);
            mainFrameRect.pivot = new Vector2(0.5f, 0.5f);
            mainFrameRect.sizeDelta = new Vector2(1320f, 830f);

            var goldBorder = mainFrame.gameObject.AddComponent<Outline>();
            goldBorder.effectColor = new Color(0.76f, 0.56f, 0.22f, 0.98f);
            goldBorder.effectDistance = new Vector2(3f, -3f);

            BuildTopBanner(mainFrame.transform);
            BuildSidebar(mainFrame.transform);
            BuildCharacterPanel(mainFrame.transform);
            BuildRightPanel(mainFrame.transform);
            BuildContextMenu(windowRoot.transform);

            tooltip = ItemTooltip.Create(windowRoot.transform, rootCanvas);

            var ghostGo = new GameObject("DragGhostIcon");
            ghostGo.transform.SetParent(windowRoot.transform, false);
            dragGhost = ghostGo.AddComponent<RawImage>();
            dragGhost.raycastTarget = false;
            dragGhost.rectTransform.sizeDelta = new Vector2(78f, 78f);
            ghostGo.SetActive(false);
        }

        private void BuildTopBanner(Transform parent)
        {
            var topBar = CreateImage("TopBanner", parent, new Color(0.18f, 0.05f, 0.06f, 0.98f));
            topBar.rectTransform.anchorMin = new Vector2(0f, 1f);
            topBar.rectTransform.anchorMax = new Vector2(1f, 1f);
            topBar.rectTransform.pivot = new Vector2(0.5f, 1f);
            topBar.rectTransform.anchoredPosition = Vector2.zero;
            topBar.rectTransform.sizeDelta = new Vector2(0f, 54f);

            var topLine = topBar.gameObject.AddComponent<Outline>();
            topLine.effectColor = new Color(0.76f, 0.56f, 0.22f, 0.95f);
            topLine.effectDistance = new Vector2(0f, -2f);

            var title = CreateText("WindowTitle", topBar.transform, "INVENTÁRIO", 28, FontStyle.Bold, new Color(0.98f, 0.85f, 0.48f, 1f));
            StretchFull(title.rectTransform);
            var shadow = title.gameObject.AddComponent<Shadow>();
            shadow.effectColor = Color.black;
            shadow.effectDistance = new Vector2(2f, -2f);

            var closeGo = new GameObject("CloseButton");
            closeGo.transform.SetParent(topBar.transform, false);
            var closeImg = closeGo.AddComponent<Image>();
            closeImg.color = new Color(0.68f, 0.12f, 0.14f, 0.98f);
            closeImg.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            closeImg.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            closeImg.rectTransform.pivot = new Vector2(1f, 0.5f);
            closeImg.rectTransform.anchoredPosition = new Vector2(-10f, 0f);
            closeImg.rectTransform.sizeDelta = new Vector2(38f, 36f);
            var cOut = closeGo.AddComponent<Outline>();
            cOut.effectColor = new Color(0.92f, 0.70f, 0.28f, 0.95f);
            cOut.effectDistance = new Vector2(1.5f, -1.5f);
            closeGo.AddComponent<Button>().onClick.AddListener(() => SetOpen(false));
            var cTxt = CreateText("X", closeGo.transform, "X", 20, FontStyle.Bold, Color.white);
            StretchFull(cTxt.rectTransform);
        }

        private void BuildSidebar(Transform parent)
        {
            var bar = CreateImage("Sidebar", parent, new Color(0.03f, 0.04f, 0.07f, 0.98f));
            bar.rectTransform.anchorMin = new Vector2(0f, 0f);
            bar.rectTransform.anchorMax = new Vector2(0f, 1f);
            bar.rectTransform.offsetMin = new Vector2(10f, 12f);
            bar.rectTransform.offsetMax = new Vector2(146f, -62f);

            var barOut = bar.gameObject.AddComponent<Outline>();
            barOut.effectColor = new Color(0.44f, 0.34f, 0.18f, 0.85f);
            barOut.effectDistance = new Vector2(1.5f, -1.5f);

            // Top Crest Banner
            var crest = CreateImage("ArkonBanner", bar.transform, new Color(0.44f, 0.08f, 0.10f, 0.96f));
            crest.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            crest.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            crest.rectTransform.pivot = new Vector2(0.5f, 1f);
            crest.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            crest.rectTransform.sizeDelta = new Vector2(114f, 52f);
            var cOut = crest.gameObject.AddComponent<Outline>();
            cOut.effectColor = new Color(0.84f, 0.64f, 0.26f, 0.95f);
            cOut.effectDistance = new Vector2(1.5f, -1.5f);
            var crestTxt = CreateText("CrestTxt", crest.transform, "ARKON", 18, FontStyle.Bold, new Color(0.98f, 0.84f, 0.42f, 1f));
            StretchFull(crestTxt.rectTransform);

            float y = -74f;
            for (int i = 0; i < SidebarTabs.Length; i++)
            {
                var entry = SidebarTabs[i];
                var tabGo = new GameObject($"Tab_{entry.label}");
                tabGo.transform.SetParent(bar.transform, false);
                var tImg = tabGo.AddComponent<Image>();
                tImg.rectTransform.anchorMin = new Vector2(0.5f, 1f);
                tImg.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                tImg.rectTransform.pivot = new Vector2(0.5f, 1f);
                tImg.rectTransform.anchoredPosition = new Vector2(0f, y);
                tImg.rectTransform.sizeDelta = new Vector2(118f, 68f);

                var tOut = tabGo.AddComponent<Outline>();
                tOut.effectColor = new Color(0.46f, 0.36f, 0.18f, 0.85f);
                tOut.effectDistance = new Vector2(1.5f, -1.5f);

                var captured = entry.tab;
                tabGo.AddComponent<Button>().onClick.AddListener(() => SwitchSidebarTab(captured));

                var lbl = CreateText("Lbl", tabGo.transform, entry.label, 15, FontStyle.Bold, new Color(0.92f, 0.90f, 0.86f, 1f));
                StretchFull(lbl.rectTransform, 4f);

                sidebarTabBgs[entry.tab] = tImg;
                y -= 78f;
            }
        }

        private void BuildCharacterPanel(Transform parent)
        {
            var panel = CreateImage("CharacterPanel", parent, new Color(0.04f, 0.055f, 0.095f, 0.98f));
            panel.rectTransform.anchorMin = new Vector2(0f, 0f);
            panel.rectTransform.anchorMax = new Vector2(0f, 1f);
            panel.rectTransform.offsetMin = new Vector2(156f, 12f);
            panel.rectTransform.offsetMax = new Vector2(616f, -62f);

            var pOut = panel.gameObject.AddComponent<Outline>();
            pOut.effectColor = new Color(0.54f, 0.42f, 0.20f, 0.90f);
            pOut.effectDistance = new Vector2(1.5f, -1.5f);

            // Hero Header
            var header = CreateImage("HeroHeader", panel.transform, new Color(0.06f, 0.08f, 0.13f, 0.96f));
            header.rectTransform.anchorMin = new Vector2(0f, 1f);
            header.rectTransform.anchorMax = new Vector2(1f, 1f);
            header.rectTransform.pivot = new Vector2(0.5f, 1f);
            header.rectTransform.anchoredPosition = Vector2.zero;
            header.rectTransform.sizeDelta = new Vector2(0f, 68f);

            heroNameHeader = CreateText("HeroName", header.transform, "ARKON01", 22, FontStyle.Bold, new Color(0.98f, 0.86f, 0.48f, 1f));
            heroNameHeader.alignment = TextAnchor.MiddleLeft;
            heroNameHeader.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            heroNameHeader.rectTransform.anchorMax = new Vector2(0.7f, 1f);
            heroNameHeader.rectTransform.offsetMin = new Vector2(18f, 0f);
            heroNameHeader.rectTransform.offsetMax = Vector2.zero;

            heroClassHeader = CreateText("HeroClass", header.transform, "Cavaleiro Abóbora", 15, FontStyle.Normal, new Color(0.78f, 0.84f, 0.94f, 1f));
            heroClassHeader.alignment = TextAnchor.MiddleLeft;
            heroClassHeader.rectTransform.anchorMin = new Vector2(0f, 0f);
            heroClassHeader.rectTransform.anchorMax = new Vector2(0.7f, 0.5f);
            heroClassHeader.rectTransform.offsetMin = new Vector2(18f, 4f);
            heroClassHeader.rectTransform.offsetMax = Vector2.zero;

            heroLevelBadge = CreateText("LevelBadge", header.transform, "Nível 400", 19, FontStyle.Bold, new Color(0.98f, 0.84f, 0.46f, 1f));
            heroLevelBadge.alignment = TextAnchor.MiddleRight;
            heroLevelBadge.rectTransform.anchorMin = new Vector2(0.65f, 0f);
            heroLevelBadge.rectTransform.anchorMax = new Vector2(1f, 1f);
            heroLevelBadge.rectTransform.offsetMin = Vector2.zero;
            heroLevelBadge.rectTransform.offsetMax = new Vector2(-18f, 0f);

            // 3D Stage Frame with gothic castle backdrop
            var stageFrame = CreateImage("StageFrame", panel.transform, new Color(0.02f, 0.03f, 0.06f, 1f));
            stageFrame.rectTransform.anchorMin = new Vector2(0f, 0f);
            stageFrame.rectTransform.anchorMax = new Vector2(1f, 1f);
            stageFrame.rectTransform.offsetMin = new Vector2(12f, 166f);
            stageFrame.rectTransform.offsetMax = new Vector2(-12f, -74f);

            Texture2D stageBg = Resources.Load<Texture2D>("UI/ArkonCharSelectBg");
            if (stageBg != null)
            {
                var bgGo = new GameObject("StageBackdrop");
                bgGo.transform.SetParent(stageFrame.transform, false);
                var bgRaw = bgGo.AddComponent<RawImage>();
                bgRaw.texture = stageBg;
                bgRaw.color = new Color(0.55f, 0.60f, 0.72f, 0.85f);
                bgRaw.raycastTarget = false;
                StretchFull(bgRaw.rectTransform);
            }

            // Golden floor ring under feet
            var ring = CreateImage("GoldFloorGlow", stageFrame.transform, new Color(0.95f, 0.68f, 0.22f, 0.22f));
            ring.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            ring.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            ring.rectTransform.pivot = new Vector2(0.5f, 0f);
            ring.rectTransform.anchoredPosition = new Vector2(0f, 16f);
            ring.rectTransform.sizeDelta = new Vector2(280f, 34f);
            ring.raycastTarget = false;

            // Live 3D Hero RawImage + Drag/Zoom
            var heroGo = new GameObject("Live3DHero");
            heroGo.transform.SetParent(stageFrame.transform, false);
            heroPreviewRaw = heroGo.AddComponent<RawImage>();
            StretchFull(heroPreviewRaw.rectTransform, 4f);
            heroPreviewInput = heroGo.AddComponent<CharacterPreview>();

            CreateRotateBtn(stageFrame.transform, "RotL", "<", new Vector2(0f, 0.5f), new Vector2(12f, 0f), () => heroPreviewInput.RotateBy(-35f));
            CreateRotateBtn(stageFrame.transform, "RotR", ">", new Vector2(1f, 0.5f), new Vector2(-12f, 0f), () => heroPreviewInput.RotateBy(35f));

            // Bottom Stats Grid (Nível, HP, Mana, Ataque, Defesa, Força, Agilidade)
            var statsRoot = new GameObject("StatsCards");
            statsRoot.transform.SetParent(panel.transform, false);
            var statsRect = statsRoot.AddComponent<RectTransform>();
            statsRect.anchorMin = new Vector2(0f, 0f);
            statsRect.anchorMax = new Vector2(1f, 0f);
            statsRect.pivot = new Vector2(0.5f, 0f);
            statsRect.anchoredPosition = new Vector2(0f, 12f);
            statsRect.sizeDelta = new Vector2(-24f, 144f);

            string[] row1 = { "Nível", "HP", "Mana", "Ataque" };
            string[] row2 = { "Defesa", "Força", "Agilidade", "Crítico" };
            BuildStatRow(statsRect, row1, 36f);
            BuildStatRow(statsRect, row2, -36f);
        }

        private void BuildStatRow(Transform parent, string[] keys, float yPos)
        {
            float cardW = 102f;
            float gap = 6f;
            float totalW = keys.Length * cardW + (keys.Length - 1) * gap;
            for (int i = 0; i < keys.Length; i++)
            {
                var card = CreateImage($"Stat_{keys[i]}", parent, new Color(0.06f, 0.08f, 0.14f, 0.96f));
                card.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                card.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                card.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                float x = -totalW * 0.5f + cardW * 0.5f + i * (cardW + gap);
                card.rectTransform.anchoredPosition = new Vector2(x, yPos);
                card.rectTransform.sizeDelta = new Vector2(cardW, 64f);

                var cOut = card.gameObject.AddComponent<Outline>();
                cOut.effectColor = new Color(0.46f, 0.36f, 0.18f, 0.85f);
                cOut.effectDistance = new Vector2(1.2f, -1.2f);

                var lbl = CreateText("Lbl", card.transform, keys[i], 13, FontStyle.Normal, new Color(0.74f, 0.80f, 0.90f, 1f));
                lbl.rectTransform.anchorMin = new Vector2(0f, 0.52f);
                lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
                lbl.rectTransform.offsetMin = Vector2.zero;
                lbl.rectTransform.offsetMax = Vector2.zero;

                var val = CreateText("Val", card.transform, "-", 16, FontStyle.Bold, new Color(0.98f, 0.86f, 0.48f, 1f));
                val.rectTransform.anchorMin = new Vector2(0f, 0f);
                val.rectTransform.anchorMax = new Vector2(1f, 0.56f);
                val.rectTransform.offsetMin = Vector2.zero;
                val.rectTransform.offsetMax = Vector2.zero;
                statCardValues[keys[i]] = val;
            }
        }

        private void BuildRightPanel(Transform parent)
        {
            var right = CreateImage("RightPanel", parent, new Color(0.04f, 0.055f, 0.095f, 0.98f));
            right.rectTransform.anchorMin = new Vector2(0f, 0f);
            right.rectTransform.anchorMax = new Vector2(1f, 1f);
            right.rectTransform.offsetMin = new Vector2(626f, 12f);
            right.rectTransform.offsetMax = new Vector2(-12f, -62f);

            var rOut = right.gameObject.AddComponent<Outline>();
            rOut.effectColor = new Color(0.54f, 0.42f, 0.20f, 0.90f);
            rOut.effectDistance = new Vector2(1.5f, -1.5f);

            // Main Inventory Page
            inventoryPageRoot = new GameObject("InventoryPage");
            inventoryPageRoot.transform.SetParent(right.transform, false);
            StretchFull(inventoryPageRoot.AddComponent<RectTransform>());

            BuildFilterTabs(inventoryPageRoot.transform);
            BuildEquipmentSection(inventoryPageRoot.transform);
            BuildBagGrid(inventoryPageRoot.transform);
            BuildBottomActionAndCurrencyBar(inventoryPageRoot.transform);

            // Secondary Sidebar Page (Atributos, Habilidades, Refinar, etc.)
            subPageRoot = new GameObject("SecondaryPage");
            subPageRoot.transform.SetParent(right.transform, false);
            StretchFull(subPageRoot.AddComponent<RectTransform>(), 18f);

            subPageTitle = CreateText("SubTitle", subPageRoot.transform, "", 24, FontStyle.Bold, new Color(0.98f, 0.84f, 0.46f, 1f));
            subPageTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            subPageTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            subPageTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
            subPageTitle.rectTransform.anchoredPosition = new Vector2(0f, -12f);
            subPageTitle.rectTransform.sizeDelta = new Vector2(0f, 44f);

            subPageBody = CreateText("SubBody", subPageRoot.transform, "", 16, FontStyle.Normal, new Color(0.86f, 0.90f, 0.96f, 1f));
            subPageBody.alignment = TextAnchor.UpperLeft;
            subPageBody.rectTransform.anchorMin = Vector2.zero;
            subPageBody.rectTransform.anchorMax = Vector2.one;
            subPageBody.rectTransform.offsetMin = new Vector2(16f, 90f);
            subPageBody.rectTransform.offsetMax = new Vector2(-16f, -70f);

            var refGo = new GameObject("RefineWeaponBtn");
            refGo.transform.SetParent(subPageRoot.transform, false);
            var refImg = refGo.AddComponent<Image>();
            refImg.color = new Color(0.68f, 0.44f, 0.10f, 0.98f);
            refImg.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            refImg.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            refImg.rectTransform.pivot = new Vector2(0.5f, 0f);
            refImg.rectTransform.anchoredPosition = new Vector2(0f, 24f);
            refImg.rectTransform.sizeDelta = new Vector2(320f, 48f);
            refineActionBtn = refGo.AddComponent<Button>();
            refineActionBtn.onClick.AddListener(TryRefineEquippedWeapon);
            var refLbl = CreateText("Lbl", refGo.transform, "REFINAR ARMA (+1) — 2.500 ZEN", 15, FontStyle.Bold, Color.white);
            StretchFull(refLbl.rectTransform);
            refGo.SetActive(false);

            subPageRoot.SetActive(false);
        }

        private void BuildFilterTabs(Transform parent)
        {
            (BagFilter f, string label)[] tabs =
            {
                (BagFilter.Todos, "Equipamento"),
                (BagFilter.Equipamento, "Itens"),
                (BagFilter.Consumiveis, "Consumíveis"),
                (BagFilter.Outros, "Outros")
            };

            float w = 154f;
            float gap = 8f;
            float totalW = tabs.Length * w + (tabs.Length - 1) * gap;
            for (int i = 0; i < tabs.Length; i++)
            {
                var tGo = new GameObject($"Filter_{tabs[i].label}");
                tGo.transform.SetParent(parent, false);
                var img = tGo.AddComponent<Image>();
                img.rectTransform.anchorMin = new Vector2(0.5f, 1f);
                img.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                img.rectTransform.pivot = new Vector2(0.5f, 1f);
                float x = -totalW * 0.5f + w * 0.5f + i * (w + gap);
                img.rectTransform.anchoredPosition = new Vector2(x, -10f);
                img.rectTransform.sizeDelta = new Vector2(w, 38f);

                var outl = tGo.AddComponent<Outline>();
                outl.effectColor = new Color(0.54f, 0.42f, 0.20f, 0.90f);
                outl.effectDistance = new Vector2(1.5f, -1.5f);

                var captured = tabs[i].f;
                tGo.AddComponent<Button>().onClick.AddListener(() =>
                {
                    activeFilter = captured;
                    RefreshAllUI();
                });

                var txt = CreateText("Txt", tGo.transform, tabs[i].label, 14, FontStyle.Bold, Color.white);
                StretchFull(txt.rectTransform);
                filterTabBgs[tabs[i].f] = img;
            }
        }

        private void BuildEquipmentSection(Transform parent)
        {
            var box = CreateImage("EquipBox", parent, new Color(0.03f, 0.04f, 0.07f, 0.98f));
            box.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            box.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            box.rectTransform.pivot = new Vector2(0.5f, 1f);
            box.rectTransform.anchoredPosition = new Vector2(0f, -54f);
            box.rectTransform.sizeDelta = new Vector2(648f, 274f);

            var outl = box.gameObject.AddComponent<Outline>();
            outl.effectColor = new Color(0.42f, 0.34f, 0.18f, 0.85f);
            outl.effectDistance = new Vector2(1.5f, -1.5f);

            for (int i = 0; i < EquipLayout.Length; i++)
            {
                var def = EquipLayout[i];
                var sGo = new GameObject($"EquipSlot_{def.type}");
                sGo.transform.SetParent(box.transform, false);
                var img = sGo.AddComponent<Image>();
                img.color = new Color(0.08f, 0.10f, 0.16f, 0.98f);
                img.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                img.rectTransform.anchoredPosition = def.pos;
                img.rectTransform.sizeDelta = def.size;

                var slotComp = sGo.AddComponent<EquipmentSlot>();
                slotComp.Build(def.type, def.label, img.rectTransform, this);
                equipSlots[def.type] = slotComp;
            }
        }

        private void BuildBagGrid(Transform parent)
        {
            var bagRoot = new GameObject("BagGridContainer");
            bagRoot.transform.SetParent(parent, false);
            var bagRect = bagRoot.AddComponent<RectTransform>();
            bagRect.anchorMin = new Vector2(0.5f, 0f);
            bagRect.anchorMax = new Vector2(0.5f, 0f);
            bagRect.pivot = new Vector2(0.5f, 0f);
            bagRect.anchoredPosition = new Vector2(0f, 148f);
            bagRect.sizeDelta = new Vector2(648f, 270f);

            float cellSize = 62f;
            float gap = 6f;
            float totalW = InventoryManager.Columns * cellSize + (InventoryManager.Columns - 1) * gap;
            float totalH = invMgr.Rows * cellSize + (invMgr.Rows - 1) * gap;

            for (int r = 0; r < invMgr.Rows; r++)
            {
                for (int c = 0; c < InventoryManager.Columns; c++)
                {
                    int idx = r * InventoryManager.Columns + c;
                    var cellImg = CreateImage($"BagCell_{idx}", bagRect, new Color(0.065f, 0.08f, 0.13f, 0.98f));
                    cellImg.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                    cellImg.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                    cellImg.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    float x = -totalW * 0.5f + cellSize * 0.5f + c * (cellSize + gap);
                    float y = totalH * 0.5f - cellSize * 0.5f - r * (cellSize + gap);
                    cellImg.rectTransform.anchoredPosition = new Vector2(x, y);
                    cellImg.rectTransform.sizeDelta = new Vector2(cellSize, cellSize);

                    var slotComp = cellImg.gameObject.AddComponent<InventorySlot>();
                    slotComp.Build(idx, cellImg.rectTransform, this);
                    bagSlots.Add(slotComp);
                }
            }
        }

        private void BuildBottomActionAndCurrencyBar(Transform parent)
        {
            // Primary Equip / Unequip Action Button
            var btnGo = new GameObject("PrimaryActionBtn");
            btnGo.transform.SetParent(parent, false);
            primaryActionBg = btnGo.AddComponent<Image>();
            primaryActionBg.color = new Color(0.14f, 0.44f, 0.22f, 0.96f);
            primaryActionBg.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            primaryActionBg.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            primaryActionBg.rectTransform.pivot = new Vector2(0.5f, 0f);
            primaryActionBg.rectTransform.anchoredPosition = new Vector2(-24f, 94f);
            primaryActionBg.rectTransform.sizeDelta = new Vector2(360f, 42f);
            var bOut = btnGo.AddComponent<Outline>();
            bOut.effectColor = new Color(0.84f, 0.68f, 0.28f, 0.95f);
            bOut.effectDistance = new Vector2(1.5f, -1.5f);

            primaryActionBtn = btnGo.AddComponent<Button>();
            primaryActionBtn.onClick.AddListener(OnPrimaryActionClicked);
            primaryActionLabel = CreateText("Lbl", btnGo.transform, "SELECIONE UM ITEM", 16, FontStyle.Bold, Color.white);
            StretchFull(primaryActionLabel.rectTransform);

            // Sort / Refresh Button
            var sortGo = new GameObject("RefreshBtn");
            sortGo.transform.SetParent(parent, false);
            var sortImg = sortGo.AddComponent<Image>();
            sortImg.color = new Color(0.12f, 0.16f, 0.24f, 0.96f);
            sortImg.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            sortImg.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            sortImg.rectTransform.pivot = new Vector2(0.5f, 0f);
            sortImg.rectTransform.anchoredPosition = new Vector2(182f, 94f);
            sortImg.rectTransform.sizeDelta = new Vector2(42f, 42f);
            sortGo.AddComponent<Outline>().effectColor = new Color(0.56f, 0.44f, 0.22f, 0.9f);
            sortGo.AddComponent<Button>().onClick.AddListener(() =>
            {
                statsMgr.Recalculate(equipMgr);
                RefreshAllUI();
                SetFeedback("Inventário e atributos atualizados.");
            });
            var sTxt = CreateText("Icon", sortGo.transform, "↻", 20, FontStyle.Bold, new Color(0.96f, 0.84f, 0.46f, 1f));
            StretchFull(sTxt.rectTransform);

            // Feedback Strip
            feedbackText = CreateText("FeedbackText", parent, "Arraste equipamentos para equipar, desequipar ou passe o mouse para detalhes.", 14, FontStyle.Normal, new Color(0.84f, 0.88f, 0.94f, 1f));
            feedbackText.rectTransform.anchorMin = new Vector2(0f, 0f);
            feedbackText.rectTransform.anchorMax = new Vector2(1f, 0f);
            feedbackText.rectTransform.pivot = new Vector2(0.5f, 0f);
            feedbackText.rectTransform.anchoredPosition = new Vector2(0f, 52f);
            feedbackText.rectTransform.sizeDelta = new Vector2(-24f, 34f);

            // Currency Bar (ZEN | Gemas | Moedas)
            var curBar = CreateImage("CurrencyBar", parent, new Color(0.03f, 0.04f, 0.07f, 0.98f));
            curBar.rectTransform.anchorMin = new Vector2(0f, 0f);
            curBar.rectTransform.anchorMax = new Vector2(1f, 0f);
            curBar.rectTransform.pivot = new Vector2(0.5f, 0f);
            curBar.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            curBar.rectTransform.sizeDelta = new Vector2(-24f, 36f);
            curBar.gameObject.AddComponent<Outline>().effectColor = new Color(0.46f, 0.36f, 0.18f, 0.9f);

            currencyText = CreateText("CurrencyText", curBar.transform, "", 16, FontStyle.Bold, new Color(0.98f, 0.84f, 0.34f, 1f));
            StretchFull(currencyText.rectTransform, 6f);
        }

        private void BuildContextMenu(Transform parent)
        {
            contextMenuRoot = new GameObject("ContextMenu");
            contextMenuRoot.transform.SetParent(parent, false);
            var rect = contextMenuRoot.AddComponent<RectTransform>();
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(170f, 106f);
            var bg = contextMenuRoot.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.07f, 0.12f, 0.98f);
            contextMenuRoot.AddComponent<Outline>().effectColor = new Color(0.84f, 0.64f, 0.24f, 0.95f);

            var eqBtn = CreateContextBtn(contextMenuRoot.transform, "Equipar / Mover", 0f, () =>
            {
                if (contextEquipType != EquipSlotType.None) equipMgr.TryUnequipToBag(contextEquipType);
                else if (contextBagIndex >= 0) equipMgr.TryEquipFromBag(contextBagIndex);
                HideContextMenu();
            });
            contextEquipBtnLabel = eqBtn.GetComponentInChildren<Text>();

            CreateContextBtn(contextMenuRoot.transform, "Inspecionar", -34f, () =>
            {
                InventoryItem item = contextEquipType != EquipSlotType.None
                    ? equipMgr.GetEquipped(contextEquipType)
                    : invMgr.GetSlot(contextBagIndex);
                if (item != null) SetFeedback($"{item.GetDisplayTitle()} — {item.Data.description}");
                HideContextMenu();
            });

            CreateContextBtn(contextMenuRoot.transform, "Fechar Menu", -68f, HideContextMenu);
            contextMenuRoot.SetActive(false);
        }

        private static Button CreateContextBtn(Transform parent, string label, float yOffset, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject($"Ctx_{label}");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.10f, 0.13f, 0.21f, 0.96f);
            img.rectTransform.anchorMin = new Vector2(0f, 1f);
            img.rectTransform.anchorMax = new Vector2(1f, 1f);
            img.rectTransform.pivot = new Vector2(0.5f, 1f);
            img.rectTransform.anchoredPosition = new Vector2(0f, yOffset - 4f);
            img.rectTransform.sizeDelta = new Vector2(-8f, 30f);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            var txt = CreateText("Txt", go.transform, label, 13, FontStyle.Bold, Color.white);
            StretchFull(txt.rectTransform);
            return btn;
        }

        private void SwitchSidebarTab(SidebarTab tab)
        {
            activeTab = tab;
            HideContextMenu();
            bool isInv = tab == SidebarTab.Inventario;
            inventoryPageRoot.SetActive(isInv);
            subPageRoot.SetActive(!isInv);

            if (!isInv) RefreshSecondaryPage();
            RefreshSidebarVisuals();
        }

        private void RefreshSidebarVisuals()
        {
            foreach (var kvp in sidebarTabBgs)
            {
                bool active = kvp.Key == activeTab;
                kvp.Value.color = active
                    ? new Color(0.46f, 0.26f, 0.08f, 0.98f)
                    : new Color(0.07f, 0.09f, 0.15f, 0.96f);
            }
        }

        private void RefreshSecondaryPage()
        {
            refineActionBtn.gameObject.SetActive(activeTab == SidebarTab.Refinar);
            switch (activeTab)
            {
                case SidebarTab.Atributos:
                    subPageTitle.text = "ATRIBUTOS DO PERSONAGEM";
                    subPageBody.text =
                        $"Nome: <b>{statsMgr.GetHeroName()}</b>\n" +
                        $"Classe: <b>{statsMgr.GetHeroClass()}</b>\n" +
                        $"Nível: <b>{statsMgr.Level}</b>\n\n" +
                        $"HP: <color=#F26464><b>{statsMgr.CurrentHP} / {statsMgr.MaxHP}</b></color>\n" +
                        $"Mana: <color=#4DA3FF><b>{statsMgr.CurrentMana} / {statsMgr.MaxMana}</b></color>\n" +
                        $"Ataque Total: <color=#F5C443><b>{statsMgr.Attack}</b></color>\n" +
                        $"Defesa Total: <color=#6BD48F><b>{statsMgr.Defense}</b></color>\n" +
                        $"Força: <b>{statsMgr.Strength}</b>\n" +
                        $"Agilidade: <b>{statsMgr.Agility}</b>\n" +
                        $"Chance Crítica: <b>{statsMgr.CritChance:0.#}%</b>";
                    break;
                case SidebarTab.Habilidades:
                    subPageTitle.text = "HABILIDADES DE COMBATE";
                    subPageBody.text =
                        "<color=#F5C443><b>• Corte Amplo (Botão Esquerdo / J)</b></color>\nGolpe horizontal em arco de 135° à frente do herói.\n\n" +
                        "<color=#4DA3FF><b>• Estocada Perfurante (Botão Direito / K)</b></color>\nAvança com golpe perfurante de longo alcance.\n\n" +
                        "<color=#6BD48F><b>• Deslizar (Espaço)</b></color>\nEsquiva rápida na direção do movimento.\n\n" +
                        "<color=#B8C2D4><b>• Correr (Shift)</b></color>\nAumenta a velocidade de deslocamento pelo mapa.";
                    break;
                case SidebarTab.Asas:
                    var wings = equipMgr.GetEquipped(EquipSlotType.Asas);
                    subPageTitle.text = "ASAS & CAPAS";
                    subPageBody.text = wings != null && wings.IsValid
                        ? $"Equipado: <b>{wings.GetDisplayTitle()}</b>\n{wings.Data.description}"
                        : "Nenhuma asa equipada no momento.\nArraste uma asa do inventário para o slot Asas para equipar.";
                    break;
                case SidebarTab.Mascote:
                    var pet = equipMgr.GetEquipped(EquipSlotType.Mascote);
                    subPageTitle.text = "MASCOTE GUARDIÃO";
                    subPageBody.text = pet != null && pet.IsValid
                        ? $"Mascote ativo: <b>{pet.GetDisplayTitle()}</b>\n{pet.Data.description}"
                        : "Nenhum mascote equipado no momento.\nArraste um mascote para o slot Mascote quando adquirir um.";
                    break;
                case SidebarTab.Refinar:
                    var weapon = equipMgr.GetEquipped(EquipSlotType.Arma);
                    subPageTitle.text = "FORJA DE REFINAMENTO";
                    subPageBody.text = weapon != null && weapon.IsValid
                        ? $"Arma selecionada: <color=#F5B82E><b>{weapon.GetDisplayTitle()}</b></color>\nAtaque atual: <b>+{weapon.GetAttack()}</b>\n\nCada refinamento aumenta +8 de Ataque por 2.500 ZEN (máx. +15)."
                        : "Equipe sua espada no slot Arma para poder refiná-la.";
                    refineActionBtn.interactable = weapon != null && weapon.IsValid && weapon.upgradeLevel < 15;
                    break;
                case SidebarTab.Joias:
                    subPageTitle.text = "JOIAS DE APRIMORAMENTO";
                    subPageBody.text = "As joias coletadas durante suas caçadas aparecerão automaticamente no seu inventário para refinar equipamentos.";
                    break;
                case SidebarTab.Missoes:
                    subPageTitle.text = "MISSÕES DE ARKON";
                    subPageBody.text = "• Saia da praça segura e derrote os monstros que rondam a vila.\n• Proteja os portões de Arkon.";
                    break;
            }
        }

        private void TryRefineEquippedWeapon()
        {
            var weapon = equipMgr.GetEquipped(EquipSlotType.Arma);
            if (weapon == null || !weapon.IsValid || weapon.upgradeLevel >= 15) return;
            if (!currencyMgr.SpendZen(2500))
            {
                SetFeedback("ZEN insuficiente para refinar (necessário 2.500 ZEN).");
                return;
            }

            weapon.upgradeLevel++;
            statsMgr.Recalculate(equipMgr);
            invMgr.SaveAll();
            RefreshAllUI();
            RefreshSecondaryPage();
            SetFeedback($"{weapon.GetDisplayTitle()} refinada com sucesso!");
        }

        public void RefreshAllUI()
        {
            RefreshSidebarVisuals();
            RefreshStatsUI();
            RefreshCurrencies();

            foreach (var kvp in filterTabBgs)
            {
                kvp.Value.color = kvp.Key == activeFilter
                    ? new Color(0.52f, 0.34f, 0.10f, 0.98f)
                    : new Color(0.08f, 0.10f, 0.16f, 0.96f);
            }

            Texture swordTex = studio != null ? studio.SwordTexture : null;
            if (studio != null) studio.SetSwordEquipped(equipMgr.HasWeaponEquipped());

            foreach (var kvp in equipSlots)
            {
                bool sel = selectedEquipType == kvp.Key;
                bool hideDrag = isDragging && dragFromEquip && dragEquipType == kvp.Key;
                kvp.Value.Refresh(equipMgr.GetEquipped(kvp.Key), swordTex, sel, hideDrag);
            }

            for (int i = 0; i < bagSlots.Count; i++)
            {
                InventoryItem item = invMgr.GetSlot(i);
                bool sel = selectedBagIndex == i;
                bool hideDrag = isDragging && !dragFromEquip && dragBagIndex == i;
                bool dimmed = item != null && item.IsValid && !MatchesFilter(item);
                bagSlots[i].Refresh(item, swordTex, sel, dimmed, hideDrag);
            }

            UpdatePrimaryActionButton();
        }

        private bool MatchesFilter(InventoryItem item)
        {
            if (activeFilter == BagFilter.Todos) return true;
            if (activeFilter == BagFilter.Equipamento) return item.Data.IsEquippable;
            if (activeFilter == BagFilter.Consumiveis) return item.Data.category == ItemCategory.Consumivel || item.Data.category == ItemCategory.Pergaminho;
            return !item.Data.IsEquippable && item.Data.category != ItemCategory.Consumivel && item.Data.category != ItemCategory.Pergaminho;
        }

        private void RefreshStatsUI()
        {
            if (heroNameHeader != null) heroNameHeader.text = statsMgr.GetHeroName();
            if (heroClassHeader != null) heroClassHeader.text = statsMgr.GetHeroClass();
            if (heroLevelBadge != null) heroLevelBadge.text = $"Nível {statsMgr.Level}";

            SetStatText("Nível", statsMgr.Level.ToString());
            SetStatText("HP", $"{statsMgr.CurrentHP}/{statsMgr.MaxHP}");
            SetStatText("Mana", $"{statsMgr.CurrentMana}/{statsMgr.MaxMana}");
            SetStatText("Ataque", statsMgr.Attack.ToString());
            SetStatText("Defesa", statsMgr.Defense.ToString());
            SetStatText("Força", statsMgr.Strength.ToString());
            SetStatText("Agilidade", statsMgr.Agility.ToString());
            SetStatText("Crítico", $"{statsMgr.CritChance:0.#}%");
        }

        private void SetStatText(string key, string value)
        {
            if (statCardValues.TryGetValue(key, out var txt) && txt != null) txt.text = value;
        }

        private void RefreshCurrencies()
        {
            if (currencyText != null)
            {
                currencyText.text = $"ZEN: {currencyMgr.Zen:N0}     |     GEMAS: {currencyMgr.Gems}     |     MOEDAS ARKON: {currencyMgr.ArkonCoins}";
            }
        }

        private void UpdatePrimaryActionButton()
        {
            if (selectedEquipType != EquipSlotType.None)
            {
                var eq = equipMgr.GetEquipped(selectedEquipType);
                if (eq != null && eq.IsValid)
                {
                    primaryActionBtn.interactable = true;
                    primaryActionBg.color = new Color(0.68f, 0.22f, 0.14f, 0.98f);
                    primaryActionLabel.text = "DESEQUIPAR / MOVER PARA BOLSA";
                    return;
                }
            }

            if (selectedBagIndex >= 0)
            {
                var bagItem = invMgr.GetSlot(selectedBagIndex);
                if (bagItem != null && bagItem.IsValid && bagItem.Data.IsEquippable)
                {
                    primaryActionBtn.interactable = true;
                    primaryActionBg.color = new Color(0.16f, 0.56f, 0.24f, 0.98f);
                    primaryActionLabel.text = "EQUIPAR ITEM";
                    return;
                }
            }

            primaryActionBtn.interactable = false;
            primaryActionBg.color = new Color(0.14f, 0.16f, 0.22f, 0.85f);
            primaryActionLabel.text = "SELECIONE UM EQUIPAMENTO";
        }

        private void OnPrimaryActionClicked()
        {
            if (selectedEquipType != EquipSlotType.None)
            {
                if (equipMgr.TryUnequipToBag(selectedEquipType))
                {
                    selectedEquipType = EquipSlotType.None;
                }
            }
            else if (selectedBagIndex >= 0)
            {
                if (equipMgr.TryEquipFromBag(selectedBagIndex))
                {
                    selectedBagIndex = -1;
                }
            }
            RefreshAllUI();
        }

        // Interaction callbacks from DragDropHandler
        public void OnSelectBagSlot(int idx)
        {
            HideContextMenu();
            selectedBagIndex = idx;
            selectedEquipType = EquipSlotType.None;
            RefreshAllUI();
        }

        public void OnSelectEquipSlot(EquipSlotType type)
        {
            HideContextMenu();
            selectedEquipType = type;
            selectedBagIndex = -1;
            RefreshAllUI();
        }

        public void OnHoverBagSlot(int idx)
        {
            var item = invMgr.GetSlot(idx);
            if (item == null || !item.IsValid)
            {
                tooltip.Hide();
                return;
            }

            if (item.Data.usesLiveSword3DIcon) studio?.SetSwordHoverSpin(true);
            InventoryItem equippedCompare = item.Data.IsEquippable ? equipMgr.GetEquipped(item.Data.equipSlot) : null;
            tooltip.Show(item, equippedCompare);
        }

        public void OnHoverEquipSlot(EquipSlotType type)
        {
            var item = equipMgr.GetEquipped(type);
            if (item == null || !item.IsValid)
            {
                tooltip.Hide();
                return;
            }

            if (item.Data.usesLiveSword3DIcon) studio?.SetSwordHoverSpin(true);
            tooltip.Show(item, null);
        }

        public void OnHoverExit()
        {
            studio?.SetSwordHoverSpin(false);
            tooltip?.Hide();
        }

        public void OnRightClickBagSlot(int idx, Vector2 screenPos)
        {
            var item = invMgr.GetSlot(idx);
            if (item == null || !item.IsValid) return;

            contextBagIndex = idx;
            contextEquipType = EquipSlotType.None;
            contextEquipBtnLabel.text = item.Data.IsEquippable ? "Equipar" : "Usar";
            ShowContextMenu(screenPos);
        }

        public void OnRightClickEquipSlot(EquipSlotType type, Vector2 screenPos)
        {
            var item = equipMgr.GetEquipped(type);
            if (item == null || !item.IsValid) return;

            contextEquipType = type;
            contextBagIndex = -1;
            contextEquipBtnLabel.text = "Desequipar";
            ShowContextMenu(screenPos);
        }

        private void ShowContextMenu(Vector2 screenPos)
        {
            var rootRect = windowRoot.GetComponent<RectTransform>();
            Camera uiCam = rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect, screenPos, uiCam, out Vector2 local))
            {
                contextMenuRoot.GetComponent<RectTransform>().anchoredPosition = local;
            }
            contextMenuRoot.SetActive(true);
        }

        private void HideContextMenu()
        {
            if (contextMenuRoot != null) contextMenuRoot.SetActive(false);
        }

        public bool TryBeginDrag(bool fromEquip, int bagIdx, EquipSlotType eqType, Vector2 screenPos)
        {
            InventoryItem item = fromEquip ? equipMgr.GetEquipped(eqType) : invMgr.GetSlot(bagIdx);
            if (item == null || !item.IsValid) return false;

            isDragging = true;
            dragFromEquip = fromEquip;
            dragBagIndex = bagIdx;
            dragEquipType = eqType;

            HideContextMenu();
            tooltip.Hide();
            studio?.SetSwordHoverSpin(false);

            dragGhost.texture = studio != null ? studio.SwordTexture : null;
            dragGhost.gameObject.SetActive(true);
            UpdateDrag(screenPos);
            RefreshAllUI();
            return true;
        }

        public void UpdateDrag(Vector2 screenPos)
        {
            if (!isDragging || dragGhost == null) return;
            var rootRect = windowRoot.GetComponent<RectTransform>();
            Camera uiCam = rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRect, screenPos, uiCam, out Vector2 local))
            {
                dragGhost.rectTransform.anchoredPosition = local;
            }
        }

        public void EndDrag(Vector2 screenPos)
        {
            if (!isDragging) return;
            isDragging = false;
            dragGhost.gameObject.SetActive(false);

            Camera uiCam = rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;

            // 1. Check drop onto any Equipment Slot
            foreach (var kvp in equipSlots)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(kvp.Value.Rect, screenPos, uiCam))
                {
                    if (!dragFromEquip)
                    {
                        equipMgr.TryEquipFromBag(dragBagIndex, kvp.Key);
                    }
                    RefreshAllUI();
                    return;
                }
            }

            // 2. Check drop onto any Bag Slot
            for (int i = 0; i < bagSlots.Count; i++)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(bagSlots[i].Rect, screenPos, uiCam))
                {
                    if (dragFromEquip)
                    {
                        equipMgr.TryUnequipToBag(dragEquipType, i);
                    }
                    else
                    {
                        invMgr.MoveOrSwap(dragBagIndex, i);
                    }
                    RefreshAllUI();
                    return;
                }
            }

            RefreshAllUI();
        }

        private void SetFeedback(string msg)
        {
            if (feedbackText != null) feedbackText.text = msg;
        }

        private void OnDestroy()
        {
            if (studio != null) Destroy(studio.gameObject);
        }

        private static void CreateRotateBtn(Transform parent, string name, string lbl, Vector2 anchor, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = new Color(0.08f, 0.10f, 0.16f, 0.88f);
            img.rectTransform.anchorMin = anchor;
            img.rectTransform.anchorMax = anchor;
            img.rectTransform.pivot = anchor;
            img.rectTransform.anchoredPosition = pos;
            img.rectTransform.sizeDelta = new Vector2(36f, 44f);
            go.AddComponent<Outline>().effectColor = new Color(0.68f, 0.54f, 0.24f, 0.9f);
            go.AddComponent<Button>().onClick.AddListener(onClick);
            var txt = CreateText("Txt", go.transform, lbl, 20, FontStyle.Bold, new Color(0.98f, 0.84f, 0.46f, 1f));
            StretchFull(txt.rectTransform);
        }

        private static Image CreateImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            return img;
        }

        private static Text CreateText(string name, Transform parent, string text, int size, FontStyle style, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = text;
            t.fontSize = size;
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
