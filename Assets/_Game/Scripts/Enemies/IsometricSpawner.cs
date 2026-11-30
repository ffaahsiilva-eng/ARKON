using System.Collections.Generic;
using UnityEngine;
using Survival2D.Core;

namespace Survival2D.Enemies
{
    public class IsometricSpawner : MonoBehaviour
    {
        [Header("Spawn Settings")]
        [SerializeField] private GameObject[] enemyPrefabs;
        [SerializeField] private float initialInterval = 2.4f;
        [SerializeField] private float minInterval = 0.65f;
        [SerializeField] private float rampTime = 90f;
        [SerializeField] private float spawnRadius = 11f;
        [SerializeField] private float arenaHalfBounds = 17.5f;
        [SerializeField] private int maxEnemies = 30;

        private Transform player;
        private float timer = 1.5f; // Spawn first enemy quickly
        private List<GameObject> activeEnemies = new List<GameObject>();

        private void Start() => FindPlayer();

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;
            if (player == null) { FindPlayer(); return; }

            float progress = Mathf.Clamp01(Time.timeSinceLevelLoad / rampTime);
            float interval = Mathf.Lerp(initialInterval, minInterval, progress);
            timer += Time.deltaTime;
            if (timer >= interval)
            {
                activeEnemies.RemoveAll(e => e == null);
                if (activeEnemies.Count < maxEnemies)
                {
                    timer = 0f;
                    SpawnEnemy();
                }
            }
        }

        private void FindPlayer()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }

        private void SpawnEnemy()
        {
            if (enemyPrefabs == null || enemyPrefabs.Length == 0 || player == null) return;

            GameObject prefab = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
            if (prefab == null) return;

            Vector2 rand2D = Random.insideUnitCircle.normalized * spawnRadius;
            Vector3 pos = player.position + new Vector3(rand2D.x, 0f, rand2D.y);
            pos.x = Mathf.Clamp(pos.x, -arenaHalfBounds, arenaHalfBounds);
            pos.z = Mathf.Clamp(pos.z, -arenaHalfBounds, arenaHalfBounds);
            pos.y = 0.1f;

            var e = Instantiate(prefab, pos, Quaternion.identity);
            activeEnemies.Add(e);
        }

        public void SetPrefabs(params GameObject[] prefabs) => enemyPrefabs = prefabs;
        public void SetPrefab(GameObject prefab) => enemyPrefabs = new[] { prefab };
    }
}
