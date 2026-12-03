using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Survival2D.Core;
using Survival2D.Inventory;
using Survival2D.Player;

namespace Survival2D.UI
{
    public class GameHUD : MonoBehaviour
    {
        [Header("Health UI")]
        [SerializeField] private Slider healthSlider;
        [SerializeField] private Text healthText;

        [Header("Stamina / Dash UI")]
        [SerializeField] private Slider staminaSlider;
        [SerializeField] private Text staminaText;

        [Header("Score & Timer UI")]
        [SerializeField] private Text scoreText;
        [SerializeField] private Text timerText;

        [Header("Game Over Screen")]
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private Text finalScoreText;
        [SerializeField] private Button restartButton;

        private Health playerHealth;
        private IsometricPlayerController isoPlayer;
        private Image hpOrbFill;
        private Text hpOrbText;
        private Image staminaOrbFill;
        private Text staminaOrbText;
        private long lastDisplayedBetaCoin = -1L;
        private bool subscribedCurrency;

        private void Start()
        {
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
            if (restartButton != null) restartButton.onClick.AddListener(OnRestartClicked);

            ReplaceTimerWithLogo();
            ReplaceBottomHudWithDragonBar();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.onScoreChanged.AddListener(UpdateScore);
                GameManager.Instance.onTimerUpdated.AddListener(UpdateTimer);
                GameManager.Instance.onGameOver.AddListener(ShowGameOver);
            }

            TrySubscribeCurrency();
            UpdateBetaCoinDisplay();
            HookPlayer();
        }

        private void OnDestroy()
        {
            if (subscribedCurrency && CurrencyManager.Instance != null)
            {
                CurrencyManager.Instance.OnCurrenciesChanged -= UpdateBetaCoinDisplay;
            }
        }

        private void TrySubscribeCurrency()
        {
            if (subscribedCurrency || CurrencyManager.Instance == null) return;
            CurrencyManager.Instance.OnCurrenciesChanged += UpdateBetaCoinDisplay;
            subscribedCurrency = true;
        }

        private void Update()
        {
            if (playerHealth == null) HookPlayer();
            if (!subscribedCurrency) TrySubscribeCurrency();
            if (CurrencyManager.Instance != null && CurrencyManager.Instance.Zen != lastDisplayedBetaCoin)
            {
                UpdateBetaCoinDisplay();
            }

            if (isoPlayer != null)
            {
                if (staminaSlider != null)
                {
                    staminaSlider.maxValue = 1f;
                    staminaSlider.value = isoPlayer.StaminaNormalized;
                }
                if (staminaText != null)
                {
                    staminaText.text = $"{isoPlayer.StaminaPercent}%";
                }
                if (staminaOrbFill != null)
                {
                    staminaOrbFill.fillAmount = isoPlayer.StaminaNormalized;
                }
                if (staminaOrbText != null)
                {
                    staminaOrbText.text = $"{isoPlayer.StaminaPercent}%";
                }
            }

            if (GameManager.Instance != null && GameManager.Instance.IsGameOver)
            {
                if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                {
                    OnRestartClicked();
                }
            }
        }

        private void HookPlayer()
        {
            var playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj == null) return;

            if (playerObj.TryGetComponent<Health>(out var health))
            {
                playerHealth = health;
                playerHealth.onHealthChanged.AddListener(UpdateHealthUI);
                playerHealth.onDeath.AddListener(OnPlayerDeath);
                UpdateHealthUI(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            }

            playerObj.TryGetComponent(out isoPlayer);
        }

        public void UpdateHealthUI(int current, int max)
        {
            if (healthSlider != null)
            {
                healthSlider.maxValue = max;
                healthSlider.value = current;
            }

            if (healthText != null)
            {
                healthText.text = $"{current}/{max}";
            }

            if (hpOrbFill != null)
            {
                hpOrbFill.fillAmount = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
            }
            if (hpOrbText != null)
            {
                hpOrbText.text = $"{current}/{max}";
            }
        }

        private void UpdateScore(int score)
        {
            UpdateBetaCoinDisplay();
        }

        private void UpdateBetaCoinDisplay()
        {
            long bc = CurrencyManager.Instance != null ? CurrencyManager.Instance.Zen : 0L;
            lastDisplayedBetaCoin = bc;
            if (scoreText != null) scoreText.text = $"BetaCoin: {bc:N0}";
        }

        private void UpdateTimer(float time)
        {
            // Top timer replaced by the ARKON logo
        }

        private void ReplaceTimerWithLogo()
        {
            Transform parentTransform = timerText != null ? timerText.transform.parent : transform;
            if (timerText != null)
            {
                timerText.gameObject.SetActive(false);
            }

            Texture2D logoTex = Resources.Load<Texture2D>("UI/ArkonTopLogo");
            if (logoTex == null || parentTransform == null) return;

            var logoGo = new GameObject("ArkonTopLogo");
            logoGo.transform.SetParent(parentTransform, false);

            var rt = logoGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -12f);

            float targetHeight = 76f;
            float aspect = logoTex.height > 0 ? (float)logoTex.width / logoTex.height : 2.8f;
            rt.sizeDelta = new Vector2(targetHeight * aspect, targetHeight);

            var rawImg = logoGo.AddComponent<RawImage>();
            rawImg.texture = logoTex;
            rawImg.color = Color.white;
            rawImg.raycastTarget = false;

            Shader shineShader = Shader.Find("Survival2D/UiLogoSwordShineURP");
            if (shineShader != null)
            {
                rawImg.material = new Material(shineShader);
            }
        }

        private void ReplaceBottomHudWithDragonBar()
        {
            // Hide legacy bars and controls hint
            if (healthSlider != null)
            {
                Transform barRoot = healthSlider.transform.parent != null ? healthSlider.transform.parent : healthSlider.transform;
                barRoot.gameObject.SetActive(false);
            }
            if (staminaSlider != null)
            {
                Transform barRoot = staminaSlider.transform.parent != null ? staminaSlider.transform.parent : staminaSlider.transform;
                barRoot.gameObject.SetActive(false);
            }
            if (healthText != null && healthText.gameObject.activeInHierarchy) healthText.gameObject.SetActive(false);
            if (staminaText != null && staminaText.gameObject.activeInHierarchy) staminaText.gameObject.SetActive(false);

            var hintObj = GameObject.Find("ControlsHint");
            if (hintObj != null) hintObj.SetActive(false);

            Texture2D barTex = Resources.Load<Texture2D>("UI/ArkonBottomBar");
            if (barTex == null) return;

            Transform hudRoot = timerText != null ? timerText.transform.parent : transform;
            if (hudRoot == null) return;

            var barGo = new GameObject("ArkonDragonBottomBar");
            barGo.transform.SetParent(hudRoot, false);

            var barRt = barGo.AddComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.5f, 0f);
            barRt.anchorMax = new Vector2(0.5f, 0f);
            barRt.pivot = new Vector2(0.5f, 0f);
            float aspect = barTex.height > 0 ? (float)barTex.width / barTex.height : 3.0f;
            float hudWidth = hudRoot is RectTransform hudRt && hudRt.rect.width > 200f ? hudRt.rect.width : 1280f;
            float targetWidth = hudWidth * 0.94f;
            float targetHeight = targetWidth / aspect;
            barRt.sizeDelta = new Vector2(targetWidth, targetHeight);
            barRt.anchoredPosition = new Vector2(0f, -targetHeight * 0.31f);

            var frameImg = barGo.AddComponent<RawImage>();
            frameImg.texture = barTex;
            frameImg.color = Color.white;
            frameImg.raycastTarget = false;

            Sprite circleSprite = CreateOrbSprite();
            float orbSize = targetHeight * 0.215f;

            // Left Orb = Health (Crimson Red)
            CreateOrbOverlay(
                barGo.transform,
                "HealthOrb",
                new Vector2(0.062f, 0.485f),
                orbSize,
                circleSprite,
                new Color(0.84f, 0.12f, 0.16f, 0.88f),
                out hpOrbFill,
                out hpOrbText
            );

            // Right Orb = Stamina / Energy (Arcane Cyan)
            CreateOrbOverlay(
                barGo.transform,
                "StaminaOrb",
                new Vector2(0.938f, 0.485f),
                orbSize,
                circleSprite,
                new Color(0.14f, 0.68f, 0.94f, 0.88f),
                out staminaOrbFill,
                out staminaOrbText
            );

            barGo.AddComponent<DragonBarController>().Initialize(barGo.transform, targetHeight);
        }

        private static void CreateOrbOverlay(
            Transform parent,
            string name,
            Vector2 anchorPos,
            float size,
            Sprite circleSprite,
            Color orbColor,
            out Image fillImg,
            out Text valueText)
        {
            var orbGo = new GameObject(name);
            orbGo.transform.SetParent(parent, false);
            var rt = orbGo.AddComponent<RectTransform>();
            rt.anchorMin = anchorPos;
            rt.anchorMax = anchorPos;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);

            fillImg = orbGo.AddComponent<Image>();
            fillImg.sprite = circleSprite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Vertical;
            fillImg.fillOrigin = (int)Image.OriginVertical.Bottom;
            fillImg.fillAmount = 1f;
            fillImg.color = orbColor;
            fillImg.raycastTarget = false;

            var txtGo = new GameObject("Value");
            txtGo.transform.SetParent(orbGo.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            valueText = txtGo.AddComponent<Text>();
            valueText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            valueText.fontSize = Mathf.Clamp(Mathf.RoundToInt(size * 0.22f), 14, 24);
            valueText.fontStyle = FontStyle.Bold;
            valueText.alignment = TextAnchor.MiddleCenter;
            valueText.color = Color.white;
            valueText.raycastTarget = false;

            var outline = txtGo.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.95f);
            outline.effectDistance = new Vector2(1.4f, -1.4f);
        }

        private static Sprite CreateOrbSprite()
        {
            const int res = 128;
            var tex = new Texture2D(res, res, TextureFormat.ARGB32, false);
            float center = (res - 1) * 0.5f;
            float radius = res * 0.48f;

            for (int y = 0; y < res; y++)
            {
                for (int x = 0; x < res; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = Mathf.Clamp01((radius - dist) * 0.7f);
                    float grad = 0.72f + 0.28f * (1f - Mathf.Clamp01(dist / radius));
                    tex.SetPixel(x, y, new Color(grad, grad, grad, edge));
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, res, res), new Vector2(0.5f, 0.5f), 100f);
        }

        private void OnPlayerDeath()
        {
            if (GameManager.Instance != null) GameManager.Instance.TriggerGameOver();
        }

        private void ShowGameOver()
        {
            if (gameOverPanel != null) gameOverPanel.SetActive(true);

            if (finalScoreText != null && GameManager.Instance != null)
            {
                int minutes = Mathf.FloorToInt(GameManager.Instance.SurvivalTimer / 60F);
                int seconds = Mathf.FloorToInt(GameManager.Instance.SurvivalTimer % 60F);
                finalScoreText.text = $"Sobreviveu: {minutes:00}:{seconds:00}\nPontuação Final: {GameManager.Instance.Score}\n\nPressione [R] para reiniciar";
            }
        }

        private void OnRestartClicked()
        {
            if (GameManager.Instance != null) GameManager.Instance.RestartGame();
        }
    }
}
