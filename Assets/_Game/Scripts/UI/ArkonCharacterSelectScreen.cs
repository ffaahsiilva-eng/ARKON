using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Survival2D.UI
{
    /// <summary>
    /// MU-Online inspired 5-slot character selection screen shown after clicking PLAY on ArkonLoadingScreen.
    /// Keeps gameplay paused until the player selects a character and clicks "INICIAR JOGO".
    /// </summary>
    public class ArkonCharacterSelectScreen : MonoBehaviour
    {
        public static int SelectedSlotIndex { get; private set; } = -1;
        public static string SelectedCharacterName { get; private set; } = "ARKON01";
        public static string SelectedCharacterClass { get; private set; } = "Cavaleiro Abóbora";

        private struct CharacterDef
        {
            public string name;
            public string subtitle;
            public string className;
            public int level;
            public int resets;
            public int mResets;
            public string texturePath;
            public Color accentColor;
        }

        private class SlotUI
        {
            public int index;
            public RectTransform root;
            public RectTransform cardRect;
            public Image borderGlow;
            public Image portraitImg;
            public Image infoBoxBg;
            public Image pedestalGlow;
            public Color accentColor;
            public float targetScale = 1f;
        }

        private static readonly CharacterDef[] Characters =
        {
            new CharacterDef
            {
                name = "ARKON01", subtitle = "(Cidadão)", className = "Cavaleiro Abóbora",
                level = 400, resets = 0, mResets = 0,
                texturePath = "UI/ArkonChar_1", accentColor = new Color(1f, 0.55f, 0.15f, 1f)
            },
            new CharacterDef
            {
                name = "TYRRBK01", subtitle = "(Cidadão)", className = "Blade Knight",
                level = 400, resets = 0, mResets = 0,
                texturePath = "UI/ArkonChar_2", accentColor = new Color(1f, 0.28f, 0.20f, 1f)
            },
            new CharacterDef
            {
                name = "TYRRSM01", subtitle = "(Cidadão)", className = "Soul Master",
                level = 400, resets = 0, mResets = 0,
                texturePath = "UI/ArkonChar_3", accentColor = new Color(0.45f, 0.72f, 1f, 1f)
            },
            new CharacterDef
            {
                name = "TYRRELF01", subtitle = "(Cidadão)", className = "High Elf",
                level = 400, resets = 0, mResets = 0,
                texturePath = "UI/ArkonChar_4", accentColor = new Color(0.35f, 0.95f, 0.62f, 1f)
            },
            new CharacterDef
            {
                name = "TYRRDL01", subtitle = "(Cidadão)", className = "Dark Lord",
                level = 400, resets = 0, mResets = 0,
                texturePath = "UI/ArkonChar_5", accentColor = new Color(0.95f, 0.72f, 0.22f, 1f)
            },
        };

        private float prevTimeScale = 1f;
        private CanvasGroup rootGroup;
        private RectTransform bgRect;
        private Button startButton;
        private Image startButtonBg;
        private Text startButtonLabel;
        private Text statusPrompt;
        private CanvasGroup startButtonGroup;

        private readonly List<SlotUI> slots = new List<SlotUI>();
        private int selectedIndex = -1;
        private bool startingGame;
        private float fadeOutTimer;
        private float animTime;
        private const float FadeOutDuration = 0.42f;

        private Sprite crestSprite;

        public static ArkonCharacterSelectScreen Show(float restoredTimeScale)
        {
            var go = new GameObject("ArkonCharacterSelectScreen");
            DontDestroyOnLoad(go);
            var screen = go.AddComponent<ArkonCharacterSelectScreen>();
            screen.prevTimeScale = restoredTimeScale > 0.01f ? restoredTimeScale : 1f;
            Time.timeScale = 0f;
            return screen;
        }

        private void Awake()
        {
            EnsureEventSystem();
            crestSprite = CreateCrestSprite();
            BuildUI();
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildUI()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10000;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();

            rootGroup = gameObject.AddComponent<CanvasGroup>();
            rootGroup.alpha = 0f;

            // Black base
            var backdrop = CreateImage("Backdrop", transform, Color.black);
            StretchFull(backdrop.rectTransform);

            // Gothic gate background
            Texture2D bgTex = Resources.Load<Texture2D>("UI/ArkonCharSelectBg");
            if (bgTex != null)
            {
                var bgGo = new GameObject("GothicBackground");
                bgGo.transform.SetParent(transform, false);
                var raw = bgGo.AddComponent<RawImage>();
                raw.texture = bgTex;
                raw.color = new Color(0.92f, 0.92f, 0.96f, 1f);
                raw.raycastTarget = false;
                bgRect = raw.rectTransform;
                StretchFull(bgRect, -30f);
            }

            // Top & bottom subtle dark gradient bars for readability
            var topShade = CreateImage("TopShade", transform, new Color(0f, 0f, 0f, 0.45f));
            topShade.rectTransform.anchorMin = new Vector2(0f, 0.86f);
            topShade.rectTransform.anchorMax = Vector2.one;
            topShade.rectTransform.offsetMin = Vector2.zero;
            topShade.rectTransform.offsetMax = Vector2.zero;
            topShade.raycastTarget = false;

            var bottomShade = CreateImage("BottomShade", transform, new Color(0f, 0f, 0f, 0.72f));
            bottomShade.rectTransform.anchorMin = Vector2.zero;
            bottomShade.rectTransform.anchorMax = new Vector2(1f, 0.16f);
            bottomShade.rectTransform.offsetMin = Vector2.zero;
            bottomShade.rectTransform.offsetMax = Vector2.zero;
            bottomShade.raycastTarget = false;

            // Title header
            var title = CreateText("HeaderTitle", transform, "SELECIONE SEU PERSONAGEM", 30, FontStyle.Bold, new Color(0.96f, 0.84f, 0.52f, 1f));
            title.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -20f);
            title.rectTransform.sizeDelta = new Vector2(820f, 46f);
            var titleShadow = title.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0f, 0f, 0f, 0.95f);
            titleShadow.effectDistance = new Vector2(2f, -2f);

            // 5 MU-style Character Slots
            float spacing = 330f;
            float startX = -spacing * 2f;
            for (int i = 0; i < Characters.Length; i++)
            {
                BuildSlot(i, Characters[i], startX + i * spacing);
            }

            // Bottom Selection Prompt + "INICIAR JOGO" button
            statusPrompt = CreateText(
                "SelectionPrompt",
                transform,
                "Clique em um personagem acima para selecionar",
                22,
                FontStyle.Bold,
                new Color(0.86f, 0.86f, 0.90f, 1f)
            );
            statusPrompt.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            statusPrompt.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            statusPrompt.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            statusPrompt.rectTransform.anchoredPosition = new Vector2(0f, 126f);
            statusPrompt.rectTransform.sizeDelta = new Vector2(900f, 36f);

            var btnGo = new GameObject("StartGameButton");
            btnGo.transform.SetParent(transform, false);
            var btnRect = btnGo.AddComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(0.5f, 0f);
            btnRect.anchorMax = new Vector2(0.5f, 0f);
            btnRect.pivot = new Vector2(0.5f, 0.5f);
            btnRect.anchoredPosition = new Vector2(0f, 62f);
            btnRect.sizeDelta = new Vector2(360f, 74f);

            startButtonGroup = btnGo.AddComponent<CanvasGroup>();
            startButtonGroup.alpha = 0.35f;

            startButtonBg = btnGo.AddComponent<Image>();
            startButtonBg.color = new Color(0.25f, 0.14f, 0.08f, 0.92f);

            var btnOutline = btnGo.AddComponent<Outline>();
            btnOutline.effectColor = new Color(0.95f, 0.72f, 0.24f, 0.95f);
            btnOutline.effectDistance = new Vector2(2.5f, -2.5f);

            startButton = btnGo.AddComponent<Button>();
            startButton.interactable = false;
            startButton.targetGraphic = startButtonBg;
            startButton.onClick.AddListener(OnStartGameClicked);

            startButtonLabel = CreateText("StartLabel", btnGo.transform, "INICIAR JOGO", 30, FontStyle.Bold, new Color(0.98f, 0.88f, 0.56f, 1f));
            StretchFull(startButtonLabel.rectTransform);
            var lblShadow = startButtonLabel.gameObject.AddComponent<Shadow>();
            lblShadow.effectColor = new Color(0f, 0f, 0f, 0.95f);
            lblShadow.effectDistance = new Vector2(2f, -2f);
        }

        private void BuildSlot(int index, CharacterDef def, float xPos)
        {
            var slotGo = new GameObject($"CharSlot_{index + 1}");
            slotGo.transform.SetParent(transform, false);
            var root = slotGo.AddComponent<RectTransform>();
            root.anchorMin = new Vector2(0.5f, 0.5f);
            root.anchorMax = new Vector2(0.5f, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = new Vector2(xPos, 28f);
            root.sizeDelta = new Vector2(290f, 700f);

            // Invisible hit target covering the entire slot
            var hitImg = slotGo.AddComponent<Image>();
            hitImg.color = new Color(0f, 0f, 0f, 0.001f);
            var btn = slotGo.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            int captured = index;
            btn.onClick.AddListener(() => SelectSlot(captured));

            // 1. Red "Noob" top rank banner
            var rankBg = CreateImage("RankBanner", root, new Color(0.58f, 0.08f, 0.08f, 0.92f));
            rankBg.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            rankBg.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            rankBg.rectTransform.pivot = new Vector2(0.5f, 1f);
            rankBg.rectTransform.anchoredPosition = new Vector2(0f, -4f);
            rankBg.rectTransform.sizeDelta = new Vector2(236f, 24f);
            rankBg.raycastTarget = false;
            var rankTxt = CreateText("RankText", rankBg.transform, "Noob", 15, FontStyle.Bold, new Color(1f, 0.88f, 0.72f, 1f));
            StretchFull(rankTxt.rectTransform);

            // 2. Blue & silver winged crest shield
            var crestGo = new GameObject("GuildCrest");
            crestGo.transform.SetParent(root, false);
            var crestImg = crestGo.AddComponent<Image>();
            crestImg.sprite = crestSprite;
            crestImg.raycastTarget = false;
            crestImg.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            crestImg.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            crestImg.rectTransform.pivot = new Vector2(0.5f, 1f);
            crestImg.rectTransform.anchoredPosition = new Vector2(0f, -34f);
            crestImg.rectTransform.sizeDelta = new Vector2(56f, 60f);

            // 3. MU Online dark translucent stat box
            var infoBg = CreateImage("InfoBox", root, new Color(0.03f, 0.04f, 0.06f, 0.86f));
            infoBg.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            infoBg.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            infoBg.rectTransform.pivot = new Vector2(0.5f, 1f);
            infoBg.rectTransform.anchoredPosition = new Vector2(0f, -104f);
            infoBg.rectTransform.sizeDelta = new Vector2(214f, 146f);
            infoBg.raycastTarget = false;

            var infoOutline = infoBg.gameObject.AddComponent<Outline>();
            infoOutline.effectColor = new Color(0.52f, 0.56f, 0.64f, 0.85f);
            infoOutline.effectDistance = new Vector2(1.5f, -1.5f);

            string infoString =
                $"<color=#FFFFFF><b>{def.name}</b></color>\n" +
                $"<color=#B8C0CC>{def.subtitle}</color>\n" +
                $"<color=#F2B438><b>{def.className}</b></color>\n" +
                $"<color=#E0E4EC>Nivel: {def.level}\n" +
                $"Reset(s): {def.resets}\n" +
                $"MReset(s): {def.mResets}</color>";

            var infoText = CreateText("InfoText", infoBg.transform, infoString, 15, FontStyle.Normal, Color.white);
            infoText.supportRichText = true;
            infoText.lineSpacing = 1.05f;
            StretchFull(infoText.rectTransform, 6f);

            // 4. Character Portrait Card below the info box
            var cardGo = new GameObject("CharacterCard");
            cardGo.transform.SetParent(root, false);
            var cardRect = cardGo.AddComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0f);
            cardRect.anchorMax = new Vector2(0.5f, 0f);
            cardRect.pivot = new Vector2(0.5f, 0f);
            cardRect.anchoredPosition = new Vector2(0f, 14f);
            cardRect.sizeDelta = new Vector2(266f, 415f);

            var borderGlow = cardGo.AddComponent<Image>();
            borderGlow.color = new Color(0.28f, 0.30f, 0.36f, 0.72f);
            borderGlow.raycastTarget = false;

            var innerFrame = CreateImage("InnerFrame", cardRect, new Color(0.02f, 0.02f, 0.03f, 0.96f));
            StretchFull(innerFrame.rectTransform, 4f);
            innerFrame.raycastTarget = false;

            var portraitGo = new GameObject("Portrait");
            portraitGo.transform.SetParent(innerFrame.transform, false);
            var portraitImg = portraitGo.AddComponent<Image>();
            portraitImg.raycastTarget = false;
            Texture2D charTex = Resources.Load<Texture2D>(def.texturePath);
            if (charTex != null)
            {
                portraitImg.sprite = Sprite.Create(
                    charTex,
                    new Rect(0, 0, charTex.width, charTex.height),
                    new Vector2(0.5f, 0.5f)
                );
                portraitImg.preserveAspect = true;
            }
            StretchFull(portraitImg.rectTransform, 4f);

            // Bottom pedestal glow bar
            var pedGlow = CreateImage("PedestalGlow", innerFrame.transform, new Color(def.accentColor.r, def.accentColor.g, def.accentColor.b, 0.16f));
            pedGlow.rectTransform.anchorMin = new Vector2(0f, 0f);
            pedGlow.rectTransform.anchorMax = new Vector2(1f, 0.10f);
            pedGlow.rectTransform.offsetMin = Vector2.zero;
            pedGlow.rectTransform.offsetMax = Vector2.zero;
            pedGlow.raycastTarget = false;

            slots.Add(new SlotUI
            {
                index = index,
                root = root,
                cardRect = cardRect,
                borderGlow = borderGlow,
                portraitImg = portraitImg,
                infoBoxBg = infoBg,
                pedestalGlow = pedGlow,
                accentColor = def.accentColor,
                targetScale = 1f
            });
        }

        private void SelectSlot(int index)
        {
            if (startingGame || index < 0 || index >= Characters.Length) return;

            selectedIndex = index;
            SelectedSlotIndex = index;
            SelectedCharacterName = Characters[index].name;
            SelectedCharacterClass = Characters[index].className;

            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                bool isSel = i == selectedIndex;
                s.targetScale = isSel ? 1.07f : 0.96f;
                s.borderGlow.color = isSel
                    ? s.accentColor
                    : new Color(0.24f, 0.26f, 0.32f, 0.55f);
                s.portraitImg.color = isSel
                    ? Color.white
                    : new Color(0.68f, 0.68f, 0.72f, 1f);
                s.infoBoxBg.color = isSel
                    ? new Color(0.06f, 0.08f, 0.12f, 0.94f)
                    : new Color(0.03f, 0.04f, 0.06f, 0.80f);
                s.pedestalGlow.color = isSel
                    ? new Color(s.accentColor.r, s.accentColor.g, s.accentColor.b, 0.55f)
                    : new Color(s.accentColor.r, s.accentColor.g, s.accentColor.b, 0.12f);
            }

            if (statusPrompt != null)
            {
                statusPrompt.text = $"Selecionado: {Characters[index].name} ({Characters[index].className})";
                statusPrompt.color = new Color(0.98f, 0.88f, 0.52f, 1f);
            }

            if (startButton != null)
            {
                startButton.interactable = true;
                startButtonBg.color = new Color(0.76f, 0.24f, 0.10f, 0.98f);
                startButtonGroup.alpha = 1f;
            }
        }

        private void OnStartGameClicked()
        {
            if (startingGame || selectedIndex < 0) return;
            startingGame = true;
            fadeOutTimer = 0f;
            rootGroup.blocksRaycasts = false;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            animTime += dt;

            if (bgRect != null)
            {
                float zoom = 1.03f + Mathf.Sin(animTime * 0.28f) * 0.015f;
                bgRect.localScale = new Vector3(zoom, zoom, 1f);
            }

            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                float cur = s.root.localScale.x;
                float next = Mathf.Lerp(cur, s.targetScale, dt * 10f);
                s.root.localScale = new Vector3(next, next, 1f);
            }

            if (startingGame)
            {
                fadeOutTimer += dt;
                rootGroup.alpha = 1f - Mathf.Clamp01(fadeOutTimer / FadeOutDuration);
                if (fadeOutTimer >= FadeOutDuration)
                {
                    Time.timeScale = prevTimeScale;
                    Destroy(gameObject);
                }
                return;
            }

            rootGroup.alpha = Mathf.MoveTowards(rootGroup.alpha, 1f, dt * 3.5f);

            if (selectedIndex >= 0 && startButton != null)
            {
                float pulse = 1f + Mathf.Sin(animTime * 4f) * 0.03f;
                startButton.transform.localScale = Vector3.one * pulse;

                if (Keyboard.current != null &&
                    (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
                {
                    OnStartGameClicked();
                }
            }
        }

        private static Sprite CreateCrestSprite()
        {
            const int w = 48;
            const int h = 52;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear
            };

            Color clear = new Color(0f, 0f, 0f, 0f);
            Color silver = new Color(0.86f, 0.90f, 0.96f, 1f);
            Color blue = new Color(0.10f, 0.34f, 0.72f, 1f);
            Color white = new Color(0.95f, 0.98f, 1f, 1f);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                float halfWidth = ny < 0.45f
                    ? Mathf.Lerp(0.06f, 0.44f, ny / 0.45f)
                    : Mathf.Lerp(0.44f, 0.40f, (ny - 0.45f) / 0.55f);

                for (int x = 0; x < w; x++)
                {
                    float nx = Mathf.Abs(x / (float)(w - 1) - 0.5f);
                    if (nx > halfWidth || ny > 0.94f || ny < 0.06f)
                    {
                        tex.SetPixel(x, y, clear);
                    }
                    else if (nx > halfWidth - 0.07f || ny > 0.87f)
                    {
                        tex.SetPixel(x, y, silver);
                    }
                    else
                    {
                        // Inner stylized winged emblem
                        bool emblem = (nx < 0.06f && ny > 0.25f && ny < 0.75f) ||
                                      (Mathf.Abs(nx - (ny - 0.30f) * 0.55f) < 0.07f && ny > 0.35f && ny < 0.78f);
                        tex.SetPixel(x, y, emblem ? white : blue);
                    }
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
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
