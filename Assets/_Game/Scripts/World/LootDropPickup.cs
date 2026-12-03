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

        private const float MagnetRadius = 2.6f;
        private const float CollectRadius = 0.65f;
        private const float MagnetSpeed = 9.5f;
        private const float Lifetime = 45f;

        private static Material sharedCoinMat;

        public static void SpawnZen(Vector3 worldPos, long amount)
        {
            if (amount <= 0) return;

            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "ZenCoinDrop";
            Destroy(go.GetComponent<Collider>());

            Vector3 spawnPos = new Vector3(
                worldPos.x + Random.Range(-0.35f, 0.35f),
                0.35f,
                worldPos.z + Random.Range(-0.35f, 0.35f)
            );
            go.transform.position = spawnPos;
            go.transform.localScale = new Vector3(0.32f, 0.045f, 0.32f);
            go.transform.rotation = Quaternion.Euler(75f, Random.Range(0f, 360f), 0f);

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = GetCoinMaterial();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            var pickup = go.AddComponent<LootDropPickup>();
            pickup.zenAmount = amount;
            pickup.startY = spawnPos.y;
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
            if (elapsed >= Lifetime)
            {
                Destroy(gameObject);
                return;
            }

            transform.Rotate(0f, 140f * Time.deltaTime, 0f, Space.World);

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
