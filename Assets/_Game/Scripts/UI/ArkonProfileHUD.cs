using UnityEngine;
using UnityEngine.UI;
using Survival2D.Core;
using Survival2D.Inventory;

namespace Survival2D.UI
{
    /// <summary>
    /// Top-left ARKON character profile HUD displaying the custom pumpkin portrait frame,
    /// live character level (starting at 1), name, and HP bar.
    /// </summary>
    public class ArkonProfileHUD : MonoBehaviour
    {
        private GameObject hudRoot;
        private Text levelText;
        private Text nameText;
        private Image hpFill;
        private Health playerHealth;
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

            if (playerHealth == null)
            {
                var p = GameObject.FindGameObjectWithTag("Player");
                if (p != null && p.TryGetComponent<Health>(out var h))
                {
                    playerHealth = h;
                    playerHealth.onHealthChanged.AddListener((_, __) => RefreshHP());
                    RefreshHP();
                }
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

            // Profile frame image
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

            // Cover baked "Nv. 400" inside the center shield with live level (100% opaque)
            var lvlCover = CreateImage("LevelShieldPatch", hudRoot.transform, new Color(0.26f, 0.015f, 0.025f, 1.0f));
            lvlCover.rectTransform.anchorMin = new Vector2(0.292f, 0.335f);
            lvlCover.rectTransform.anchorMax = new Vector2(0.392f, 0.660f);
            lvlCover.rectTransform.offsetMin = Vector2.zero;
            lvlCover.rectTransform.offsetMax = Vector2.zero;
            lvlCover.raycastTarget = false;

            levelText = CreateText("LiveLevelText", lvlCover.transform, "Nv.\n1", 15, FontStyle.Bold, new Color(0.98f, 0.90f, 0.62f, 1f));
            levelText.lineSpacing = 0.85f;
            StretchFull(levelText.rectTransform);

            // Cover baked "ARKON01" inside the nameplate bar with live hero name (100% opaque)
            var nameCover = CreateImage("NameplatePatch", hudRoot.transform, new Color(0.055f, 0.063f, 0.086f, 1.0f));
            nameCover.rectTransform.anchorMin = new Vector2(0.405f, 0.365f);
            nameCover.rectTransform.anchorMax = new Vector2(0.875f, 0.645f);
            nameCover.rectTransform.offsetMin = Vector2.zero;
            nameCover.rectTransform.offsetMax = Vector2.zero;
            nameCover.raycastTarget = false;

            nameText = CreateText("LiveNameText", nameCover.transform, "ARKON01", 19, FontStyle.Bold, new Color(0.98f, 0.86f, 0.44f, 1f));
            StretchFull(nameText.rectTransform);

            // Slim HP Bar below nameplate
            var hpBg = CreateImage("ProfileHPBg", hudRoot.transform, new Color(0.04f, 0.04f, 0.06f, 0.90f));
            hpBg.rectTransform.anchorMin = new Vector2(0.41f, 0.25f);
            hpBg.rectTransform.anchorMax = new Vector2(0.86f, 0.33f);
            hpBg.rectTransform.offsetMin = Vector2.zero;
            hpBg.rectTransform.offsetMax = Vector2.zero;
            hpBg.raycastTarget = false;

            hpFill = CreateImage("ProfileHPFill", hpBg.transform, new Color(0.82f, 0.16f, 0.18f, 1f));
            hpFill.rectTransform.anchorMin = Vector2.zero;
            hpFill.rectTransform.anchorMax = Vector2.one;
            hpFill.rectTransform.offsetMin = new Vector2(1.5f, 1.5f);
            hpFill.rectTransform.offsetMax = new Vector2(-1.5f, -1.5f);
            hpFill.raycastTarget = false;
        }

        public void RefreshProfile()
        {
            int lvl = CharacterStats.Instance != null ? CharacterStats.Instance.Level : 1;
            string heroName = CharacterStats.Instance != null ? CharacterStats.Instance.GetHeroName() : "ARKON01";

            if (levelText != null) levelText.text = $"Nv.\n{lvl}";
            if (nameText != null) nameText.text = heroName;
            RefreshHP();
        }

        private void RefreshHP()
        {
            if (hpFill == null || playerHealth == null) return;
            float pct = playerHealth.MaxHealth > 0 ? Mathf.Clamp01((float)playerHealth.CurrentHealth / playerHealth.MaxHealth) : 1f;
            hpFill.rectTransform.anchorMax = new Vector2(pct, 1f);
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
