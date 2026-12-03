using UnityEngine;
using Survival2D.Inventory;

namespace Survival2D.World
{
    /// <summary>
    /// Collectible world-space Zen coin / loot orb dropped by defeated monsters.
    /// Magnetizes smoothly toward the player when within pickup range.
    /// </summary>
    public class LootDropPickup : MonoBehaviour
    {
        private long zenAmount;
        private string itemDropId;
        private Transform player;
        private float elapsed;
        private float startY;
        private Vector3 dropStartPos;
        private Vector3 dropEndPos;
        private bool hasDropArc;
        private bool playedLandVfx;

        private const float DropDuration = 0.55f;
        private const float MagnetRadius = 2.6f;
        private const float CollectRadius = 0.70f;
        private const float MagnetSpeed = 9.5f;

        private static Material sharedCoinMat;

        public static void SpawnBetaCoinBurst(Vector3 worldPos, int minCount = 1, int maxCount = 6, long valuePerCoin = 100)
        {
            int count = Random.Range(minCount, maxCount + 1);
            for (int i = 0; i < count; i++)
            {
                SpawnZen(worldPos, valuePerCoin);
            }
        }

        public static void SpawnZen(Vector3 worldPos, long amount)
        {
            if (amount <= 0) return;

            GameObject prefab = Resources.Load<GameObject>("Models/BetaCoin_Tripo");
            GameObject go = prefab != null
                ? Instantiate(prefab)
                : GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "BetaCoinDrop";
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);

            float groundY = worldPos.y;
            if (Physics.Raycast(worldPos + Vector3.up * 4f, Vector3.down, out RaycastHit hit, 12f, ~0, QueryTriggerInteraction.Ignore))
                groundY = hit.point.y;

            Vector3 startPos = new Vector3(worldPos.x, groundY + 0.9f, worldPos.z);
            Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(0.55f, 1.05f);
            Vector3 endPos = new Vector3(worldPos.x + offset.x, groundY + 0.34f, worldPos.z + offset.y);

            go.transform.position = startPos;
            go.transform.localScale = Vector3.one;

            if (prefab != null)
            {
                Bounds b = new Bounds(go.transform.position, Vector3.zero);
                bool hasB = false;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    if (!hasB) { b = r.bounds; hasB = true; }
                    else b.Encapsulate(r.bounds);
                }
                if (hasB && b.size.y > 0.001f)
                {
                    float s = 0.28f / Mathf.Max(b.size.y, Mathf.Max(b.size.x, b.size.z));
                    go.transform.localScale = Vector3.one * s;
                }
            }
            else
            {
                go.transform.localScale = new Vector3(0.32f, 0.045f, 0.32f);
                go.transform.rotation = Quaternion.Euler(75f, Random.Range(0f, 360f), 0f);
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = GetCoinMaterial();
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }

            var pickup = go.AddComponent<LootDropPickup>();
            pickup.zenAmount = amount;
            pickup.startY = endPos.y;
            pickup.dropStartPos = startPos;
            pickup.dropEndPos = endPos;
            pickup.hasDropArc = true;
        }

        public static void SpawnElixir(Vector3 worldPos)
        {
            SpawnPotionModel(worldPos, "BluePowerElixirDrop", "elixir_strength",
                new Color(0.35f, 0.72f, 1f, 1f), new Color(0.12f, 0.42f, 0.95f, 1f));
        }

        public static void SpawnHealthPotion(Vector3 worldPos)
        {
            SpawnPotionModel(worldPos, "RedHealthPotionDrop", "potion_health_small",
                new Color(1f, 0.20f, 0.22f, 1f), new Color(0.85f, 0.08f, 0.10f, 1f));
        }

        private static void SpawnPotionModel(Vector3 worldPos, string objName, string itemId, Color baseCol, Color emissiveCol)
        {
            GameObject prefab = Resources.Load<GameObject>("Models/ElixirPower_Tripo");
            GameObject go = prefab != null
                ? Instantiate(prefab)
                : GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = objName;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);

            Vector3 spawnPos = new Vector3(
                worldPos.x + Random.Range(-0.45f, 0.45f),
                0.52f,
                worldPos.z + Random.Range(-0.45f, 0.45f)
            );
            go.transform.position = spawnPos;
            go.transform.localScale = Vector3.one;
            if (prefab != null)
            {
                Bounds b = new Bounds(go.transform.position, Vector3.zero);
                bool hasB = false;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    if (!hasB) { b = r.bounds; hasB = true; }
                    else b.Encapsulate(r.bounds);
                }
                if (hasB && b.size.y > 0.001f)
                {
                    float s = 0.52f / b.size.y;
                    go.transform.localScale = Vector3.one * s;
                }
            }
            else
            {
                go.transform.localScale = new Vector3(0.28f, 0.36f, 0.28f);
            }

            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                foreach (var m in r.materials)
                {
                    if (m == null) continue;
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
                    if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", baseCol);
                    if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emissiveCol);
                    if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", emissiveCol);
                }
            }

            var pickup = go.AddComponent<LootDropPickup>();
            pickup.itemDropId = itemId;
            pickup.startY = spawnPos.y;
        }

        private static Material GetCoinMaterial()
        {
            if (sharedCoinMat != null) return sharedCoinMat;
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            sharedCoinMat = new Material(sh);
            Color gold = new Color(1f, 0.82f, 0.18f, 1f);
            sharedCoinMat.SetColor("_BaseColor", gold);
            sharedCoinMat.color = gold;
            return sharedCoinMat;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            transform.Rotate(0f, 140f * Time.deltaTime, 0f, Space.World);

            if (hasDropArc && elapsed < DropDuration)
            {
                float u = Mathf.Clamp01(elapsed / DropDuration);
                Vector3 pos = Vector3.Lerp(dropStartPos, dropEndPos, u);
                // Parabolic pop-up arc + small landing bounce
                float arc = u < 0.72f
                    ? Mathf.Sin((u / 0.72f) * Mathf.PI) * 1.15f
                    : Mathf.Sin(((u - 0.72f) / 0.28f) * Mathf.PI) * 0.28f;
                pos.y += arc;
                transform.position = pos;
                return;
            }

            if (hasDropArc && !playedLandVfx)
            {
                playedLandVfx = true;
                if (string.IsNullOrEmpty(itemDropId))
                {
                    BetaCoinDropVfxPool.SpawnAt(transform.position);
                }
            }

            if (player == null)
            {
                var pObj = GameObject.FindGameObjectWithTag("Player");
                if (pObj != null) player = pObj.transform;
            }

            if (player != null)
            {
                Vector3 toPlayer = (player.position + Vector3.up * 0.6f) - transform.position;
                float dist = toPlayer.magnitude;
                if (dist <= CollectRadius)
                {
                    if (!string.IsNullOrEmpty(itemDropId) && InventoryManager.Instance != null)
                    {
                        if (InventoryManager.Instance.TryAddItem(new InventoryItem(itemDropId, 1), out _))
                            InventoryManager.Instance.SaveAll();
                    }
                    else
                        CurrencyManager.Instance?.AddZen(zenAmount);
                    Destroy(gameObject);
                    return;
                }
                if (dist <= MagnetRadius)
                {
                    transform.position += toPlayer.normalized * (MagnetSpeed * Time.deltaTime);
                    return;
                }
            }

            Vector3 p = transform.position;
            p.y = startY + Mathf.Sin(elapsed * 3.5f) * 0.07f;
            transform.position = p;
        }
    }
}
