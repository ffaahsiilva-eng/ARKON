using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using Survival2D.Core;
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

        private void Start()
        {
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
            if (restartButton != null) restartButton.onClick.AddListener(OnRestartClicked);

            ReplaceTimerWithLogo();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.onScoreChanged.AddListener(UpdateScore);
                GameManager.Instance.onTimerUpdated.AddListener(UpdateTimer);
                GameManager.Instance.onGameOver.AddListener(ShowGameOver);
                UpdateScore(GameManager.Instance.Score);
            }

            HookPlayer();
        }

        private void Update()
        {
            if (playerHealth == null) HookPlayer();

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
        }

        private void UpdateScore(int score)
        {
            if (scoreText != null) scoreText.text = $"Pontos: {score}";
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
