using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Survival2D.Core
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Game State")]
        [SerializeField] private bool isGameOver = false;

        public UnityEvent<int> onScoreChanged;
        public UnityEvent<float> onTimerUpdated;
        public UnityEvent onGameOver;

        private int score = 0;
        private float survivalTimer = 0f;

        public int Score => score;
        public float SurvivalTimer => survivalTimer;
        public bool IsGameOver => isGameOver;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // Limita a 60 FPS para aliviar a GPU: a 240 FPS a placa trabalha à toa
            // num monitor de 60 Hz e o jogo trava. 60 FPS continua liso.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
        }

        private void Update()
        {
            if (!isGameOver)
            {
                survivalTimer += Time.deltaTime;
                onTimerUpdated?.Invoke(survivalTimer);
            }
        }

        public void AddScore(int points)
        {
            if (isGameOver) return;
            score += points;
            onScoreChanged?.Invoke(score);
        }

        public void TriggerGameOver()
        {
            if (isGameOver) return;
            isGameOver = true;
            onGameOver?.Invoke();
        }

        public void RestartGame()
        {
            Time.timeScale = 1f;
            Scene currentScene = SceneManager.GetActiveScene();
            SceneManager.LoadScene(currentScene.buildIndex);
        }
    }
}
