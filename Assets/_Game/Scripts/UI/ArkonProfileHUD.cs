using UnityEngine;
using UnityEngine.UI;
using Survival2D.Core;
using Survival2D.Inventory;

namespace Survival2D.UI
{
    /// <summary>
    /// Top-left ARKON character profile HUD displaying the clean pumpkin portrait frame,
    /// live character level (starting at 1), and name directly over the ornate frame.
    /// </summary>
    public class ArkonProfileHUD : MonoBehaviour
    {
        private GameObject hudRoot;
        private Text levelText;
        private Text nameText;
        private int lastScore;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (FindAnyObjectByType<ArkonProfileHUD>() != null) return;
            var go = new GameObject("ArkonProfileHUD");
            DontDestroyOnLoad(go);
            go.AddComponent<ArkonProfileHUD>();
        }

        private void Awake()
        {
            BuildUI();
        }

        private void Start()
        {
            if (GameManager.Instance != null)
            {
                lastScore = GameManager.Instance.Score;
                GameManager.Instance.onScoreChanged.AddListener(OnScoreChanged);
            }
            if (CharacterStats.Instance != null)
            {
                CharacterStats.Instance.OnStatsUpdated += RefreshProfile;
            }
            RefreshProfile();
        }

        private void OnScoreChanged(int newScore)
        {
            int delta = newScore - lastScore;
            lastScore = newScore;
            if (delta > 0 && CharacterStats.Instance != null)
            {
                CharacterStats.Instance.AddXP(delta);
            }
            RefreshProfile();
        }

        private void Update()
        {
            bool hideForScreens = FindAnyObjectByType<ArkonLoadingScreen>() != null ||
                                  FindAnyObjectByType<ArkonCharacterSelectScreen>() != null;

            if (hudRoot != null && hudRoot.activeSelf == hideForScreens)
            {
                hudRoot.SetActive(!hideForScreens);
            }
        }

        private void BuildUI()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();

            hudRoot = new GameObject("ProfileRoot");
            hudRoot.transform.SetParent(transform, false);
            var rootRect = hudRoot.AddComponent<RectTransform>();
            rootRect.anchorMin = new Vector2(0f, 1f);
            rootRect.anchorMax = new Vector2(0f, 1f);
            rootRect.pivot = new Vector2(0f, 1f);
            rootRect.anchoredPosition = new Vector2(18f, -14f);
            rootRect.sizeDelta = new Vector2(420f, 138f);

            // Clean profile frame image (baked text already removed)
            var frameGo = new GameObject("ProfileFrame");
            frameGo.transform.SetParent(hudRoot.transform, false);
            var frameImg = frameGo.AddComponent<Image>();
            Texture2D tex = Resources.Load<Texture2D>("UI/ArkonProfileFrame");
            if (tex != null)
            {
                frameImg.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
                frameImg.preserveAspect = true;
            }
            StretchFull(frameImg.rectTransform);

            // Live level directly inside the crimson shield
            levelText = CreateText("LiveLevelText", hudRoot.transform, "Nv.\n1", 15, FontStyle.Bold, new Color(0.98f, 0.90f, 0.62f, 1f));
            levelText.lineSpacing = 0.85f;
            levelText.rectTransform.anchorMin = new Vector2(0.292f, 0.335f);
            levelText.rectTransform.anchorMax = new Vector2(0.392f, 0.660f);
            levelText.rectTransform.offsetMin = Vector2.zero;
            levelText.rectTransform.offsetMax = Vector2.zero;
            var lvlShadow = levelText.gameObject.AddComponent<Shadow>();
            lvlShadow.effectColor = Color.black;
            lvlShadow.effectDistance = new Vector2(1.5f, -1.5f);

            // Live hero name directly inside the ornate nameplate
            nameText = CreateText("LiveNameText", hudRoot.transform, "ARKON01", 20, FontStyle.Bold, new Color(0.98f, 0.86f, 0.44f, 1f));
            nameText.rectTransform.anchorMin = new Vector2(0.405f, 0.365f);
            nameText.rectTransform.anchorMax = new Vector2(0.875f, 0.645f);
            nameText.rectTransform.offsetMin = Vector2.zero;
            nameText.rectTransform.offsetMax = Vector2.zero;
            var nameShadow = nameText.gameObject.AddComponent<Shadow>();
            nameShadow.effectColor = Color.black;
            nameShadow.effectDistance = new Vector2(1.8f, -1.8f);
        }

        public void RefreshProfile()
        {
            int lvl = CharacterStats.Instance != null ? CharacterStats.Instance.Level : 1;
            string heroName = CharacterStats.Instance != null ? CharacterStats.Instance.GetHeroName() : "ARKON01";

            if (levelText != null) levelText.text = $"Nv.\n{lvl}";
            if (nameText != null) nameText.text = heroName;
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
            t.raycastTarget = false;
            return t;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
