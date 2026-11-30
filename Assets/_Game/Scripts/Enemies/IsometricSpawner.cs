using System.Collections.Generic;
using UnityEngine;
using Survival2D.Core;

namespace Survival2D.Enemies
{
    public class IsometricSpawner : MonoBehaviour
    {
        [Header("Spawn Settings")]
        [SerializeField] private GameObject[] enemyPrefabs;
        [SerializeField] private float initialInterval = 2.2f;
        [SerializeField] private float minInterval = 0.65f;
        [SerializeField] private float rampTime = 90f;
        [SerializeField] private float spawnRadius = 12.5f;
        [SerializeField] private float arenaHalfBounds = 55f;
        [SerializeField] private int maxEnemies = 18;
        [SerializeField] private float relocateDistance = 36f;

        private Transform player;
        private float timer = 1.5f; // Spawn first enemy quickly
        private float relocateTimer = 1.5f;
        private readonly List<GameObject> activeEnemies = new List<GameObject>();
        private static readonly Collider[] overlapBuffer = new Collider[16];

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
                    if (SpawnEnemy())
                    {
                        timer = 0f;
                    }
                }
            }

            relocateTimer -= Time.deltaTime;
            if (relocateTimer <= 0f)
            {
                relocateTimer = 1.5f;
                RelocateFarEnemies();
            }
        }

        private void FindPlayer()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }

        private bool SpawnEnemy()
        {
            if (enemyPrefabs == null || enemyPrefabs.Length == 0 || player == null) return false;

            GameObject prefab = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
            if (prefab == null) return false;

            if (!TryFindValidSpawnPosition(out Vector3 pos)) return false;

            var e = Instantiate(prefab, pos, Quaternion.identity);
            activeEnemies.Add(e);
            return true;
        }

        private void RelocateFarEnemies()
        {
            if (player == null) return;
            float sqrLimit = relocateDistance * relocateDistance;

            for (int i = activeEnemies.Count - 1; i >= 0; i--)
            {
                GameObject enemy = activeEnemies[i];
                if (enemy == null)
                {
                    activeEnemies.RemoveAt(i);
                    continue;
                }

                if (enemy.TryGetComponent<Collider>(out var col) && !col.enabled)
                {
                    continue;
                }

                Vector3 diff = enemy.transform.position - player.position;
                diff.y = 0f;
                if (diff.sqrMagnitude > sqrLimit)
                {
                    if (TryFindValidSpawnPosition(out Vector3 newPos))
                    {
                        enemy.transform.position = newPos;
                    }
                }
            }
        }

        private bool TryFindValidSpawnPosition(out Vector3 validPos)
        {
            for (int attempt = 0; attempt < 14; attempt++)
            {
                float radius = Random.Range(spawnRadius * 0.85f, spawnRadius * 1.15f);
                Vector2 rand2D = Random.insideUnitCircle.normalized * radius;
                if (rand2D.sqrMagnitude < 0.01f) rand2D = Vector2.right * radius;

                Vector3 candidate = player.position + new Vector3(rand2D.x, 0f, rand2D.y);
                candidate.x = Mathf.Clamp(candidate.x, -arenaHalfBounds, arenaHalfBounds);
                candidate.z = Mathf.Clamp(candidate.z, -arenaHalfBounds, arenaHalfBounds);
                candidate.y = 0.08f;

                if (IsPositionClearOfObstacles(candidate))
                {
                    validPos = candidate;
                    return true;
                }
            }

            validPos = Vector3.zero;
            return false;
        }

        private static bool IsPositionClearOfObstacles(Vector3 groundPos)
        {
            int count = Physics.OverlapSphereNonAlloc(
                groundPos + Vector3.up * 0.95f,
                0.78f,
                overlapBuffer,
                ~0,
                QueryTriggerInteraction.Ignore
            );

            for (int i = 0; i < count; i++)
            {
                Collider col = overlapBuffer[i];
                if (col == null) continue;
                if (col.CompareTag("Obstacle") || col.CompareTag("Enemy") || col.CompareTag("Player"))
                {
                    return false;
                }
            }

            return true;
        }

        public void SetPrefabs(params GameObject[] prefabs) => enemyPrefabs = prefabs;
        public void SetPrefab(GameObject prefab) => enemyPrefabs = new[] { prefab };
    }
}
