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
