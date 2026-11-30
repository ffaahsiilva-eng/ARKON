using UnityEngine;

namespace Survival2D.UI
{
    /// <summary>
    /// Crisp world-space floating damage number with comic drop shadow (like 86, 120, 20 in the reference clip).
    /// </summary>
    public class FloatingDamageNumber : MonoBehaviour
    {
        private TextMesh mainText;
        private TextMesh shadowText;
        private float elapsed;
        private float duration = 0.65f;
        private Vector3 velocity;
        private Camera mainCamera;

        public static void Spawn(Vector3 worldPos, int damage, bool isCrit = false)
        {
            GameObject go = new GameObject("DamageNumber");
            go.transform.position = worldPos + new Vector3(Random.Range(-0.25f, 0.25f), 1.6f, Random.Range(-0.25f, 0.25f));
            var comp = go.AddComponent<FloatingDamageNumber>();
            comp.Initialize(damage, isCrit);
        }

        private void Initialize(int damage, bool isCrit)
        {
            mainCamera = Camera.main;
            velocity = new Vector3(Random.Range(-0.4f, 0.4f), 2.2f, Random.Range(-0.4f, 0.4f));

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Drop shadow text
            GameObject shadowObj = new GameObject("Shadow");
            shadowObj.transform.SetParent(transform, false);
            shadowObj.transform.localPosition = new Vector3(0.03f, -0.03f, 0.02f);
            shadowText = shadowObj.AddComponent<TextMesh>();
            shadowText.text = damage.ToString();
            shadowText.font = font;
            shadowText.fontSize = isCrit ? 46 : 36;
            shadowText.characterSize = 0.09f;
            shadowText.anchor = TextAnchor.MiddleCenter;
            shadowText.alignment = TextAlignment.Center;
            shadowText.fontStyle = FontStyle.Bold;
            shadowText.color = new Color(0.05f, 0.04f, 0.06f, 1f);

            // Foreground text
            mainText = gameObject.AddComponent<TextMesh>();
            mainText.text = damage.ToString();
            mainText.font = font;
            mainText.fontSize = isCrit ? 46 : 36;
            mainText.characterSize = 0.09f;
            mainText.anchor = TextAnchor.MiddleCenter;
            mainText.alignment = TextAlignment.Center;
            mainText.fontStyle = FontStyle.Bold;
            mainText.color = isCrit ? new Color(1f, 0.85f, 0.25f, 1f) : new Color(1f, 0.96f, 0.85f, 1f);

            if (mainCamera != null)
            {
                transform.rotation = mainCamera.transform.rotation;
            }
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= duration)
            {
                Destroy(gameObject);
                return;
            }

            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera != null) transform.rotation = mainCamera.transform.rotation;

            float t = elapsed / duration;
            transform.position += velocity * Time.deltaTime;
            velocity.y = Mathf.Lerp(2.2f, 0.2f, t);

            float alpha = 1f - Mathf.Pow(t, 2f);
            if (mainText != null)
            {
                Color c = mainText.color;
                c.a = alpha;
                mainText.color = c;
            }
            if (shadowText != null)
            {
                Color c = shadowText.color;
                c.a = alpha;
                shadowText.color = c;
            }
        }
    }
}
