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
        [SerializeField] private float arenaHalfBounds = 25f;
        [SerializeField] private int maxEnemies = 14;
        [SerializeField] private float relocateDistance = 36f;

        [Header("Outer Gate Spawns")]
        [SerializeField] private int outerSpawnGroups = 10;
        [SerializeField] private int monstersPerGroup = 5;
        [SerializeField] private float outerSpawnMinEdge = 36.0f;
        [SerializeField] private float outerSpawnMaxEdge = 45.5f;
        [SerializeField] private float minGroupCenterSpacing = 8.5f;
        [SerializeField] private float groupSpreadRadius = 5.5f;
        [SerializeField] private float minMonsterSpacingInGroup = 2.0f;

        private Transform player;
        private float timer = 1.5f;
        private float relocateTimer = 1.5f;
        private bool initialCitySpawnDone;
        private int pendingRespawns;
        private readonly List<GameObject> activeEnemies = new List<GameObject>();
        private static readonly Collider[] overlapBuffer = new Collider[16];

        // Curated medieval village anchor points inside the compact 64x64 arena
        private static readonly Vector3[] CityZoneAnchors =
        {
            new Vector3(  0f, 0f,  17f), // North Stone Path
            new Vector3(  0f, 0f, -17f), // South Stone Path
            new Vector3( 17f, 0f,   0f), // East Stone Path
            new Vector3(-17f, 0f,   0f), // West Stone Path
            new Vector3(-14f, 0f,  12f), // NW House yard
            new Vector3(-21f, 0f,  18f), // NW Woods
            new Vector3( 14f, 0f,  16f), // NE Pond edge
            new Vector3( 22f, 0f,  12f), // NE Woods
            new Vector3( 15f, 0f, -18f), // SE House yard
            new Vector3( 22f, 0f, -12f), // SE Woods
            new Vector3(-14f, 0f, -18f), // SW House yard
            new Vector3(-22f, 0f, -12f), // SW Woods
            new Vector3(  0f, 0f,  24f), // North Moat Gate
            new Vector3(  0f, 0f, -24f), // South Moat Gate
        };

        private void OnEnable()
        {
            IsometricEnemy.OnAnyEnemyKilled += HandleEnemyKilled;
        }

        private void OnDisable()
        {
            IsometricEnemy.OnAnyEnemyKilled -= HandleEnemyKilled;
        }

        private void HandleEnemyKilled()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;
            if (!TrySpawnOneOuterEnemy())
            {
                pendingRespawns++;
            }
        }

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
                while (pendingRespawns > 0 && TrySpawnOneOuterEnemy())
                {
                    pendingRespawns--;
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

            var groupCenters = new List<Vector3>(outerSpawnGroups);
            for (int g = 0; g < outerSpawnGroups; g++)
            {
                Vector3 center = PickRandomOuterGroupCenter(groupCenters);
                groupCenters.Add(center);

                for (int m = 0; m < monstersPerGroup; m++)
                {
                    if (TryFindValidOuterClusterPosition(center, out Vector3 pos))
                    {
                        GameObject prefab = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
                        if (prefab == null) continue;

                        Quaternion rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                        var e = Instantiate(prefab, pos, rot);
                        activeEnemies.Add(e);
                    }
                }
            }
        }

        private Vector3 PickRandomOuterGroupCenter(List<Vector3> existingCenters)
        {
            float minEdge = Mathf.Max(SafeZone.CityGateHalfExtent + 1.8f, outerSpawnMinEdge);
            float maxEdge = Mathf.Max(minEdge + 2f, outerSpawnMaxEdge);
            float minSqrGroupDist = minGroupCenterSpacing * minGroupCenterSpacing;

            Vector3 bestCandidate = new Vector3(0f, 0.08f, minEdge + 4f);
            for (int attempt = 0; attempt < 40; attempt++)
            {
                Vector3 candidate = SampleRandomPointOutsideGates(minEdge, maxEdge);
                bool tooClose = false;
                for (int i = 0; i < existingCenters.Count; i++)
                {
                    Vector3 d = candidate - existingCenters[i];
                    d.y = 0f;
                    if (d.sqrMagnitude < minSqrGroupDist)
                    {
                        tooClose = true;
                        break;
                    }
                }

                if (!tooClose && IsPositionClearOfObstacles(candidate))
                {
                    return candidate;
                }
                bestCandidate = candidate;
            }

            return bestCandidate;
        }

        private Vector3 SampleRandomPointOutsideGates(float minEdge, float maxEdge)
        {
            int side = Random.Range(0, 6);
            float depth = Random.Range(minEdge, maxEdge);
            float along = Random.Range(-maxEdge, maxEdge);

            return side switch
            {
                0 => new Vector3(along, 0.08f, depth),                           // North outside gate
                1 => new Vector3(along, 0.08f, -depth),                          // South outside gate
                2 => new Vector3(depth, 0.08f, along),                           // East outside gate
                3 => new Vector3(-depth, 0.08f, along),                          // West outside gate
                4 => new Vector3(Random.Range(-23f, 23f), 0.08f, Random.Range(-80f, -38f)), // Bosque de Aurelia
                _ => new Vector3(Random.Range(-23f, 23f), 0.08f, Random.Range(38f, 80f)),   // Terras Ermas
            };
        }

        private bool TryFindValidOuterClusterPosition(Vector3 groupCenter, out Vector3 validPos)
        {
            Vector3 playerPos = player != null ? player.position : Vector3.zero;
            float minSqrPlayerDist = minDistanceFromPlayerAtStart * minDistanceFromPlayerAtStart;
            float minSqrMonsterDist = minMonsterSpacingInGroup * minMonsterSpacingInGroup;
            float outerLimit = SafeZone.OuterWildernessHalfBounds;

            for (int attempt = 0; attempt < 36; attempt++)
            {
                float angle = (attempt * 137.5f + Random.Range(0f, 45f)) * Mathf.Deg2Rad;
                float dist = Random.Range(minMonsterSpacingInGroup * 0.9f, groupSpreadRadius);
                Vector3 candidate = groupCenter + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);
                candidate.x = Mathf.Clamp(candidate.x, -outerLimit, outerLimit);
                candidate.z = Mathf.Clamp(candidate.z, -82f, 82f);
                candidate.y = 0.08f;

                if (Physics.Raycast(new Vector3(candidate.x, 12f, candidate.z), Vector3.down, out RaycastHit groundHit, 25f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (groundHit.point.y > 1.35f) continue; // Avoid spawning on top of walls/cliffs/roofs
                    candidate.y = groundHit.point.y + 0.08f;
                }

                if (SafeZone.IsInsideCityWalls(candidate, 1.4f)) continue;
                if (SafeZone.IsInsideSafePlaza(candidate, 1.0f)) continue;

                Vector3 diffPlayer = candidate - playerPos;
                diffPlayer.y = 0f;
                if (diffPlayer.sqrMagnitude < minSqrPlayerDist) continue;

                bool tooCloseToOtherMonster = false;
                for (int i = 0; i < activeEnemies.Count; i++)
                {
                    if (activeEnemies[i] == null) continue;
                    Vector3 d = candidate - activeEnemies[i].transform.position;
                    d.y = 0f;
                    if (d.sqrMagnitude < minSqrMonsterDist)
                    {
                        tooCloseToOtherMonster = true;
                        break;
                    }
                }
                if (tooCloseToOtherMonster) continue;

                if (IsPositionClearOfObstacles(candidate))
                {
                    validPos = candidate;
                    return true;
                }
            }

            // Fallback: clamp outside gates without strict spacing if crowded
            for (int attempt = 0; attempt < 16; attempt++)
            {
                Vector3 candidate = SampleRandomPointOutsideGates(outerSpawnMinEdge, outerSpawnMaxEdge);
                if (!SafeZone.IsInsideCityWalls(candidate, 1.2f) && IsPositionClearOfObstacles(candidate))
                {
                    validPos = candidate;
                    return true;
                }
            }

            validPos = Vector3.zero;
            return false;
        }

        private bool TrySpawnOneOuterEnemy()
        {
            if (enemyPrefabs == null || enemyPrefabs.Length == 0) return false;
            activeEnemies.RemoveAll(e => e == null);

            Vector3 center = SampleRandomPointOutsideGates(outerSpawnMinEdge, outerSpawnMaxEdge);
            if (!TryFindValidOuterClusterPosition(center, out Vector3 pos)) return false;

            GameObject prefab = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
            if (prefab == null) return false;

            Quaternion rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var e = Instantiate(prefab, pos, rot);
            activeEnemies.Add(e);
            return true;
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
                float outerLimit = Mathf.Max(arenaHalfBounds, SafeZone.OuterWildernessHalfBounds);
                candidate.x = Mathf.Clamp(candidate.x, -outerLimit, outerLimit);
                candidate.z = Mathf.Clamp(candidate.z, -82f, 82f);
                candidate.y = 0.08f;

                if (Physics.Raycast(new Vector3(candidate.x, 12f, candidate.z), Vector3.down, out RaycastHit groundHit, 25f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (groundHit.point.y > 1.35f) continue; // Avoid spawning on top of walls/cliffs/roofs
                    candidate.y = groundHit.point.y + 0.08f;
                }

                if (SafeZone.IsInsideCityWalls(candidate, 1.4f)) continue;
                if (SafeZone.IsInsideSafePlaza(candidate, 1.0f)) continue;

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
