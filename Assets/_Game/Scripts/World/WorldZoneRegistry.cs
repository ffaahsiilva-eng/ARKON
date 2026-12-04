using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival2D.World
{
    public enum WorldZoneType
    {
        SafeVillage,
        Wilderness,
        Ruin,
        Dungeon
    }

    [Serializable]
    public class WorldZoneInfo
    {
        public string zoneId;
        public string displayName;
        public string subtitle;
        public WorldZoneType zoneType;
        public int recommendedLevel = 1;
        public bool isSafeZone;
        public Vector3 center;
        public Vector2 halfExtents;

        public bool Contains(Vector3 worldPos, float margin = 0f)
        {
            return Mathf.Abs(worldPos.x - center.x) <= (halfExtents.x + margin)
                && Mathf.Abs(worldPos.z - center.z) <= (halfExtents.y + margin);
        }
    }

    /// <summary>
    /// Open-world zone registry managing safe villages, hunting fields, ruins, and level regions.
    /// Preserves Pedra-Clara's central SafeZone while enabling seamless expansion to new regions.
    /// </summary>
    public class WorldZoneRegistry : MonoBehaviour
    {
        public static WorldZoneRegistry Instance { get; private set; }
        public static event Action<WorldZoneInfo> OnPlayerZoneChanged;

        private static readonly List<WorldZoneInfo> Zones = new List<WorldZoneInfo>();
        private static bool defaultsRegistered;

        public WorldZoneInfo CurrentPlayerZone { get; private set; }
        private Transform playerTransform;
        private float checkTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            EnsureDefaultsRegistered();
            if (FindAnyObjectByType<WorldZoneRegistry>() != null) return;
            var go = new GameObject("ArkonWorldZoneRegistry");
            DontDestroyOnLoad(go);
            go.AddComponent<WorldZoneRegistry>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            EnsureDefaultsRegistered();
        }

        private static void EnsureDefaultsRegistered()
        {
            if (defaultsRegistered) return;
            defaultsRegistered = true;

            Zones.Add(new WorldZoneInfo
            {
                zoneId = "pedra_clara",
                displayName = "Pedra-Clara",
                subtitle = "Zona Segura • Terras Livres do Centro",
                zoneType = WorldZoneType.SafeVillage,
                recommendedLevel = 1,
                isSafeZone = true,
                center = Vector3.zero,
                halfExtents = new Vector2(10.4f, 10.4f)
            });

            Zones.Add(new WorldZoneInfo
            {
                zoneId = "norte_kaldor",
                displayName = "Fronteira Norte",
                subtitle = "Rumo a Kaldor • Nv. Recomendado 1",
                zoneType = WorldZoneType.Wilderness,
                recommendedLevel = 1,
                isSafeZone = false,
                center = new Vector3(0f, 0f, 22f),
                halfExtents = new Vector2(14f, 11.6f)
            });

            Zones.Add(new WorldZoneInfo
            {
                zoneId = "oeste_valenfort",
                displayName = "Estrada de Valenfort",
                subtitle = "Fronteira Oeste • Nv. Recomendado 1",
                zoneType = WorldZoneType.Wilderness,
                recommendedLevel = 1,
                isSafeZone = false,
                center = new Vector3(-22f, 0f, 0f),
                halfExtents = new Vector2(11.6f, 14f)
            });

            Zones.Add(new WorldZoneInfo
            {
                zoneId = "leste_lago",
                displayName = "Margem do Lago",
                subtitle = "Fronteira Leste • Nv. Recomendado 2",
                zoneType = WorldZoneType.Wilderness,
                recommendedLevel = 2,
                isSafeZone = false,
                center = new Vector3(22f, 0f, 0f),
                halfExtents = new Vector2(11.6f, 14f)
            });

            Zones.Add(new WorldZoneInfo
            {
                zoneId = "sul_aurelia",
                displayName = "Bosque de Aurelia",
                subtitle = "Fronteira Sul • Nv. Recomendado 2",
                zoneType = WorldZoneType.Wilderness,
                recommendedLevel = 2,
                isSafeZone = false,
                center = new Vector3(0f, 0f, -58f),
                halfExtents = new Vector2(28f, 26f)
            });

            Zones.Add(new WorldZoneInfo
            {
                zoneId = "terras_ermas",
                displayName = "Terras Ermas de Arkon",
                subtitle = "Território Selvagem • Nv. Recomendado 3+",
                zoneType = WorldZoneType.Wilderness,
                recommendedLevel = 3,
                isSafeZone = false,
                center = new Vector3(0f, 0f, 58f),
                halfExtents = new Vector2(28f, 26f)
            });
        }

        public static void RegisterZone(WorldZoneInfo zone)
        {
            if (zone == null || string.IsNullOrEmpty(zone.zoneId)) return;
            EnsureDefaultsRegistered();
            for (int i = 0; i < Zones.Count; i++)
            {
                if (Zones[i].zoneId == zone.zoneId)
                {
                    Zones[i] = zone;
                    return;
                }
            }
            Zones.Add(zone);
        }

        public static bool IsPositionInExtraSafeZone(Vector3 worldPos, float extraMargin = 0f)
        {
            if (!defaultsRegistered) return false;
            for (int i = 0; i < Zones.Count; i++)
            {
                var z = Zones[i];
                if (!z.isSafeZone || z.zoneId == "pedra_clara") continue;
                if (z.Contains(worldPos, extraMargin)) return true;
            }
            return false;
        }

        public static WorldZoneInfo ResolveZoneAt(Vector3 worldPos)
        {
            EnsureDefaultsRegistered();

            // Prioritize SafeVillages first when overlapping borders
            for (int i = 0; i < Zones.Count; i++)
            {
                if (Zones[i].isSafeZone && Zones[i].Contains(worldPos))
                    return Zones[i];
            }
            for (int i = 0; i < Zones.Count; i++)
            {
                if (!Zones[i].isSafeZone && Zones[i].Contains(worldPos))
                    return Zones[i];
            }

            return new WorldZoneInfo
            {
                zoneId = "terras_ermidas",
                displayName = "Terras Ermas de Arkon",
                subtitle = "Território Selvagem • Nv. Recomendado 3+",
                zoneType = WorldZoneType.Wilderness,
                recommendedLevel = 3,
                isSafeZone = false
            };
        }

        private void Update()
        {
            checkTimer -= Time.deltaTime;
            if (checkTimer > 0f) return;
            checkTimer = 0.25f;

            if (playerTransform == null)
            {
                var p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) playerTransform = p.transform;
                if (playerTransform == null) return;
            }

            WorldZoneInfo resolved = ResolveZoneAt(playerTransform.position);
            if (CurrentPlayerZone == null || CurrentPlayerZone.zoneId != resolved.zoneId)
            {
                CurrentPlayerZone = resolved;
                OnPlayerZoneChanged?.Invoke(resolved);
            }
        }
    }
}
