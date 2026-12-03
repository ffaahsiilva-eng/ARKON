using UnityEngine;
using UnityEngine.UI;
using Survival2D.World;

namespace Survival2D.UI
{
    /// <summary>
    /// Displays a non-blocking medieval zone transition banner below the ARKON logo
    /// whenever the player enters Pedra-Clara or surrounding wilderness regions.
    /// </summary>
    public class WorldZoneBannerUI : MonoBehaviour
    {
        private CanvasGroup bannerGroup;
        private Text titleText;
        private Text subtitleText;
        private float displayTimer;

        private const float HoldDuration = 2.4f;
        private const float FadeDuration = 0.6f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<WorldZoneBannerUI>() != null) return;
            var go = new GameObject("ArkonZoneBannerUI");
            DontDestroyOnLoad(go);
            go.AddComponent<WorldZoneBannerUI>();
        }

        private void Awake()
        {
            BuildUI();
        }

        private void OnEnable()
        {
            WorldZoneRegistry.OnPlayerZoneChanged += HandleZoneChanged;
        }

        private void OnDisable()
        {
            WorldZoneRegistry.OnPlayerZoneChanged -= HandleZoneChanged;
        }

        private void HandleZoneChanged(WorldZoneInfo zone)
        {
            if (zone == null || titleText == null || subtitleText == null) return;
            titleText.text = zone.displayName.ToUpperInvariant();
            titleText.color = zone.isSafeZone
                ? new Color(0.55f, 0.90f, 1.0f, 1f)
                : new Color(1.0f, 0.84f, 0.42f, 1f);
            subtitleText.text = zone.subtitle;
            displayTimer = HoldDuration + FadeDuration;
        }

        private void Update()
        {
            if (bannerGroup == null) return;

            if (ArkonLoadingScreen.IsShowing || ArkonCharacterSelectScreen.IsShowing)
            {
                bannerGroup.alpha = 0f;
                return;
            }

            if (displayTimer <= 0f)
            {
                bannerGroup.alpha = 0f;
                return;
            }

            displayTimer -= Time.deltaTime;
            bannerGroup.alpha = displayTimer < FadeDuration
                ? Mathf.Clamp01(displayTimer / FadeDuration)
                : 1f;
        }

        private void BuildUI()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 420;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var root = new GameObject("ZoneBanner");
            root.transform.SetParent(transform, false);
            var rt = root.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -104f);
            rt.sizeDelta = new Vector2(460f, 64f);

            bannerGroup = root.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f;
            bannerGroup.blocksRaycasts = false;
            bannerGroup.interactable = false;

            var bg = root.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.05f, 0.08f, 0.62f);
            bg.raycastTarget = false;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            titleText = CreateLabel("ZoneTitle", root.transform, font, 22, FontStyle.Bold, new Vector2(0f, 10f));
            subtitleText = CreateLabel("ZoneSubtitle", root.transform, font, 14, FontStyle.Normal, new Vector2(0f, -14f));
            subtitleText.color = new Color(0.88f, 0.86f, 0.80f, 0.95f);
        }

        private static Text CreateLabel(string name, Transform parent, Font font, int size, FontStyle style, Vector2 offset)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.anchoredPosition = offset;

            var t = go.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.raycastTarget = false;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.95f);
            outline.effectDistance = new Vector2(1.4f, -1.4f);
            return t;
        }
    }
}
