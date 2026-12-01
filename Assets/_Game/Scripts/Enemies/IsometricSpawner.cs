using System.Collections.Generic;
using UnityEngine;
using Survival2D.Core;

namespace Survival2D.Enemies
{
    public class IsometricSpawner : MonoBehaviour
    {
        [Header("Spawn Mode")]
        [Tooltip("When enabled, spawns all NPCs once at Start across fixed city locations instead of spawning over time around the player.")]
        [SerializeField] private bool spawnAllAtStartInCity = true;
        [SerializeField] private float minDistanceFromPlayerAtStart = 13.5f;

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
        private float timer = 1.5f;
        private float relocateTimer = 1.5f;
        private bool initialCitySpawnDone;
        private readonly List<GameObject> activeEnemies = new List<GameObject>();
        private static readonly Collider[] overlapBuffer = new Collider[16];

        // Curated district/avenue anchor points across the 120x120 city
        private static readonly Vector3[] CityZoneAnchors =
        {
            new Vector3(  0f, 0f,  25f), // North Avenue
            new Vector3(  0f, 0f, -25f), // South Avenue
            new Vector3( 25f, 0f,   0f), // East Avenue
            new Vector3(-25f, 0f,   0f), // West Avenue
            new Vector3(-22f, 0f,  24f), // Residential NW inner
            new Vector3(-38f, 0f,  36f), // Residential NW outer
            new Vector3(-18f, 0f,  42f), // Residential NW north
            new Vector3( 22f, 0f,  24f), // Park NE inner
            new Vector3( 38f, 0f,  34f), // Park NE fountain/grove
            new Vector3( 28f, 0f,  44f), // Park NE north
            new Vector3( 24f, 0f, -22f), // Commercial SE inner
            new Vector3( 42f, 0f, -26f), // Commercial SE parking
            new Vector3( 26f, 0f, -42f), // Commercial SE south
            new Vector3(-24f, 0f, -22f), // Suburb SW inner
            new Vector3(-40f, 0f, -28f), // Suburb SW cargo yard
            new Vector3(-26f, 0f, -42f), // Suburb SW south
            new Vector3( 34f, 0f,  14f), // Ring road NE
            new Vector3(-34f, 0f, -14f), // Ring road SW
            new Vector3( 14f, 0f, -34f), // Ring road SE
            new Vector3(-14f, 0f,  34f), // Ring road NW
        };

        private void Start()
        {
            FindPlayer();
            if (spawnAllAtStartInCity)
            {
                SpawnAllCityNpcsAtStart();
            }
        }

        private void Update()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;
            if (player == null) { FindPlayer(); return; }

            if (spawnAllAtStartInCity)
            {
                if (!initialCitySpawnDone)
                {
                    SpawnAllCityNpcsAtStart();
                }
                return;
            }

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

        private void SpawnAllCityNpcsAtStart()
        {
            if (enemyPrefabs == null || enemyPrefabs.Length == 0) return;
            initialCitySpawnDone = true;

            int targetCount = Mathf.Max(maxEnemies, CityZoneAnchors.Length);
            for (int i = 0; i < targetCount; i++)
            {
                Vector3 anchor = CityZoneAnchors[i % CityZoneAnchors.Length];
                if (TryFindValidCityPositionNearAnchor(anchor, out Vector3 pos))
                {
                    GameObject prefab = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
                    if (prefab == null) continue;

                    Quaternion rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                    var e = Instantiate(prefab, pos, rot);
                    activeEnemies.Add(e);
                }
            }
        }

        private bool TryFindValidCityPositionNearAnchor(Vector3 anchor, out Vector3 validPos)
        {
            Vector3 playerPos = player != null ? player.position : Vector3.zero;
            float minSqrPlayerDist = minDistanceFromPlayerAtStart * minDistanceFromPlayerAtStart;

            for (int attempt = 0; attempt < 20; attempt++)
            {
                Vector2 jitter = attempt == 0 ? Vector2.zero : Random.insideUnitCircle * 6.5f;
                Vector3 candidate = anchor + new Vector3(jitter.x, 0f, jitter.y);
                candidate.x = Mathf.Clamp(candidate.x, -arenaHalfBounds, arenaHalfBounds);
                candidate.z = Mathf.Clamp(candidate.z, -arenaHalfBounds, arenaHalfBounds);
                candidate.y = 0.08f;

                Vector3 diff = candidate - playerPos;
                diff.y = 0f;
                if (diff.sqrMagnitude < minSqrPlayerDist) continue;

                if (IsPositionClearOfObstacles(candidate))
                {
                    validPos = candidate;
                    return true;
                }
            }

            validPos = Vector3.zero;
            return false;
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
