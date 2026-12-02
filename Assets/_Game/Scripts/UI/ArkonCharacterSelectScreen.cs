using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Survival2D.UI
{
    /// <summary>
    /// MU-Online inspired character selection screen showing only the player's actual 3D character
    /// rendered live in front of the gothic castle gate.
    /// </summary>
    public class ArkonCharacterSelectScreen : MonoBehaviour
    {
        public static int SelectedSlotIndex { get; private set; } = 0;
        public static string SelectedCharacterName { get; private set; } = "ARKON01";
        public static string SelectedCharacterClass { get; private set; } = "Cavaleiro Abóbora";

        private float prevTimeScale = 1f;
        private CanvasGroup rootGroup;
        private RectTransform bgRect;
        private RectTransform slotRoot;
        private Image pedestalGlow;
        private Image infoBoxBg;
        private Button startButton;
        private Image startButtonBg;
        private Text statusPrompt;
        private CanvasGroup startButtonGroup;
        private HeroPreviewStudio studio;

        private bool isSelected;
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
            studio = HeroPreviewStudio.Create(new Vector3(450f, -200f, 450f), 640, 860, "CharSelectIdle");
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

            var backdrop = CreateImage("Backdrop", transform, Color.black);
            StretchFull(backdrop.rectTransform);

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

            var title = CreateText("HeaderTitle", transform, "SELECIONE SEU PERSONAGEM", 30, FontStyle.Bold, new Color(0.96f, 0.84f, 0.52f, 1f));
            title.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -20f);
            title.rectTransform.sizeDelta = new Vector2(820f, 46f);
            var titleShadow = title.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0f, 0f, 0f, 0.95f);
            titleShadow.effectDistance = new Vector2(2f, -2f);

            // Single centered character slot (exact 3D in-game character)
            BuildSingleCharacterSlot();

            statusPrompt = CreateText(
                "SelectionPrompt",
                transform,
                "Clique no personagem para selecionar",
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

            var startLabel = CreateText("StartLabel", btnGo.transform, "INICIAR JOGO", 30, FontStyle.Bold, new Color(0.98f, 0.88f, 0.56f, 1f));
            StretchFull(startLabel.rectTransform);
            var lblShadow = startLabel.gameObject.AddComponent<Shadow>();
            lblShadow.effectColor = new Color(0f, 0f, 0f, 0.95f);
            lblShadow.effectDistance = new Vector2(2f, -2f);
        }

        private void BuildSingleCharacterSlot()
        {
            var slotGo = new GameObject("CharSlot_1");
            slotGo.transform.SetParent(transform, false);
            slotRoot = slotGo.AddComponent<RectTransform>();
            slotRoot.anchorMin = new Vector2(0.5f, 0.5f);
            slotRoot.anchorMax = new Vector2(0.5f, 0.5f);
            slotRoot.pivot = new Vector2(0.5f, 0.5f);
            slotRoot.anchoredPosition = new Vector2(0f, 22f);
            slotRoot.sizeDelta = new Vector2(380f, 720f);

            var hitImg = slotGo.AddComponent<Image>();
            hitImg.color = new Color(0f, 0f, 0f, 0.001f);
            var btn = slotGo.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(SelectCharacter);

            // 1. Red "Noob" top rank banner
            var rankBg = CreateImage("RankBanner", slotRoot, new Color(0.58f, 0.08f, 0.08f, 0.92f));
            rankBg.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            rankBg.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            rankBg.rectTransform.pivot = new Vector2(0.5f, 1f);
            rankBg.rectTransform.anchoredPosition = new Vector2(0f, -4f);
            rankBg.rectTransform.sizeDelta = new Vector2(246f, 24f);
            rankBg.raycastTarget = false;
            var rankTxt = CreateText("RankText", rankBg.transform, "Noob", 15, FontStyle.Bold, new Color(1f, 0.88f, 0.72f, 1f));
            StretchFull(rankTxt.rectTransform);

            // 2. Blue & silver crest shield
            var crestGo = new GameObject("GuildCrest");
            crestGo.transform.SetParent(slotRoot, false);
            var crestImg = crestGo.AddComponent<Image>();
            crestImg.sprite = crestSprite;
            crestImg.raycastTarget = false;
            crestImg.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            crestImg.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            crestImg.rectTransform.pivot = new Vector2(0.5f, 1f);
            crestImg.rectTransform.anchoredPosition = new Vector2(0f, -34f);
            crestImg.rectTransform.sizeDelta = new Vector2(56f, 60f);

            // 3. MU Online dark translucent stat box
            infoBoxBg = CreateImage("InfoBox", slotRoot, new Color(0.03f, 0.04f, 0.06f, 0.86f));
            infoBoxBg.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            infoBoxBg.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            infoBoxBg.rectTransform.pivot = new Vector2(0.5f, 1f);
            infoBoxBg.rectTransform.anchoredPosition = new Vector2(0f, -104f);
            infoBoxBg.rectTransform.sizeDelta = new Vector2(236f, 146f);
            infoBoxBg.raycastTarget = false;

            var infoOutline = infoBoxBg.gameObject.AddComponent<Outline>();
            infoOutline.effectColor = new Color(0.52f, 0.56f, 0.64f, 0.85f);
            infoOutline.effectDistance = new Vector2(1.5f, -1.5f);

            string infoString =
                "<color=#FFFFFF><b>ARKON01</b></color>\n" +
                "<color=#B8C0CC>(Cidadão)</color>\n" +
                "<color=#F2B438><b>Cavaleiro Abóbora</b></color>\n" +
                "<color=#E0E4EC>Nivel: 1\n" +
                "Reset(s): 0\n" +
                "MReset(s): 0</color>";

            var infoText = CreateText("InfoText", infoBoxBg.transform, infoString, 15, FontStyle.Normal, Color.white);
            infoText.supportRichText = true;
            infoText.lineSpacing = 1.05f;
            StretchFull(infoText.rectTransform, 6f);

            // 4. Ground glow ring under character
            pedestalGlow = CreateImage("PedestalGlow", slotRoot, new Color(1f, 0.55f, 0.15f, 0.15f));
            pedestalGlow.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            pedestalGlow.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            pedestalGlow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            pedestalGlow.rectTransform.anchoredPosition = new Vector2(0f, 34f);
            pedestalGlow.rectTransform.sizeDelta = new Vector2(240f, 28f);
            pedestalGlow.raycastTarget = false;

            // 5. Live 3D Character RawImage (transparent background!)
            var heroGo = new GameObject("Live3DCharacter");
            heroGo.transform.SetParent(slotRoot, false);
            var heroRaw = heroGo.AddComponent<RawImage>();
            heroRaw.texture = studio != null ? studio.HeroTexture : null;
            heroRaw.raycastTarget = false;
            heroRaw.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            heroRaw.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            heroRaw.rectTransform.pivot = new Vector2(0.5f, 0f);
            heroRaw.rectTransform.anchoredPosition = new Vector2(0f, 18f);
            heroRaw.rectTransform.sizeDelta = new Vector2(360f, 465f);
        }

        private void SelectCharacter()
        {
            if (startingGame) return;
            isSelected = true;
            SelectedSlotIndex = 0;
            SelectedCharacterName = "ARKON01";
            SelectedCharacterClass = "Cavaleiro Abóbora";

            if (infoBoxBg != null) infoBoxBg.color = new Color(0.06f, 0.08f, 0.12f, 0.94f);
            if (pedestalGlow != null) pedestalGlow.color = new Color(1f, 0.62f, 0.18f, 0.52f);

            if (statusPrompt != null)
            {
                statusPrompt.text = "Selecionado: ARKON01 (Cavaleiro Abóbora)";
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
            if (startingGame || !isSelected) return;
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

            if (slotRoot != null)
            {
                float targetScale = isSelected ? 1.06f : 1f;
                float next = Mathf.Lerp(slotRoot.localScale.x, targetScale, dt * 10f);
                slotRoot.localScale = new Vector3(next, next, 1f);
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

            if (isSelected && startButton != null)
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

        private void OnDestroy()
        {
            if (studio != null) Destroy(studio.gameObject);
        }

        private static Sprite CreateCrestSprite()
        {
            const int w = 48;
            const int h = 52;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };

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
                        tex.SetPixel(x, y, clear);
                    else if (nx > halfWidth - 0.07f || ny > 0.87f)
                        tex.SetPixel(x, y, silver);
                    else
                    {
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
