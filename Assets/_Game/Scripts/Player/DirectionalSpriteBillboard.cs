using UnityEngine;
using Survival2D.Core;

namespace Survival2D.Player
{
    /// <summary>
    /// Billboards a 2D pixel-art character sprite toward the isometric camera and switches
    /// between 8 directional sprites (E, NE, N, NW, W, SW, S, SE) as the parent rotates.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class DirectionalSpriteBillboard : MonoBehaviour
    {
        [Header("8-Direction Sprites")]
        [SerializeField] private Sprite spriteE;
        [SerializeField] private Sprite spriteNE;
        [SerializeField] private Sprite spriteN;
        [SerializeField] private Sprite spriteNW;
        [SerializeField] private Sprite spriteW;
        [SerializeField] private Sprite spriteSW;
        [SerializeField] private Sprite spriteS;
        [SerializeField] private Sprite spriteSE;

        [Header("Animation Feel")]
        [SerializeField] private float baseYOffset = 0.05f;
        [SerializeField] private float walkBobHeight = 0.08f;
        [SerializeField] private float walkBobSpeed = 14f;
        [SerializeField] private float walkTiltAngle = 4f;
        [SerializeField] private Vector3 baseScale = Vector3.one;

        private SpriteRenderer spriteRenderer;
        private Camera mainCamera;
        private Rigidbody parentRb;
        private Health parentHealth;

        private float flashTimer;
        private float attackPulseTimer;
        private int lastHealth = -1;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            mainCamera = Camera.main;
            parentRb = GetComponentInParent<Rigidbody>();
            parentHealth = GetComponentInParent<Health>();
            if (baseScale == Vector3.zero) baseScale = transform.localScale;
        }

        private void Start()
        {
            if (parentHealth != null)
            {
                lastHealth = parentHealth.CurrentHealth;
                parentHealth.onHealthChanged.AddListener(OnHealthChanged);
            }
        }

        private void LateUpdate()
        {
            if (mainCamera == null) mainCamera = Camera.main;
            if (mainCamera == null || transform.parent == null) return;

            UpdateFacingSprite();
            UpdateAnimationAndBillboard();
            UpdateDamageFlash();
        }

        private void UpdateFacingSprite()
        {
            Vector3 facing = transform.parent.forward;
            facing.y = 0f;
            if (facing.sqrMagnitude < 0.0001f) return;
            facing.Normalize();

            Vector3 camForwardXZ = mainCamera.transform.forward;
            camForwardXZ.y = 0f;
            camForwardXZ = camForwardXZ.sqrMagnitude > 0.001f ? camForwardXZ.normalized : Vector3.forward;

            Vector3 camRightXZ = mainCamera.transform.right;
            camRightXZ.y = 0f;
            camRightXZ = camRightXZ.sqrMagnitude > 0.001f ? camRightXZ.normalized : Vector3.right;

            float x = Vector3.Dot(facing, camRightXZ);
            float y = Vector3.Dot(facing, camForwardXZ);
            float angleDeg = Mathf.Atan2(y, x) * Mathf.Rad2Deg;

            // Octants: 0=E, 1=NE, 2=N, 3=NW, 4=W, 5=SW, 6=S, 7=SE
            int octant = ((Mathf.RoundToInt(angleDeg / 45f) % 8) + 8) % 8;
            Sprite chosen = GetSpriteForOctant(octant);
            if (chosen != null && spriteRenderer.sprite != chosen)
            {
                spriteRenderer.sprite = chosen;
            }
        }

        private Sprite GetSpriteForOctant(int octant)
        {
            switch (octant)
            {
                case 0: return spriteE;
                case 1: return spriteNE;
                case 2: return spriteN;
                case 3: return spriteNW;
                case 4: return spriteW;
                case 5: return spriteSW;
                case 6: return spriteS;
                case 7: return spriteSE;
                default: return spriteS;
            }
        }

        private void UpdateAnimationAndBillboard()
        {
            float speed = 0f;
            if (parentRb != null)
            {
                Vector3 v = parentRb.linearVelocity;
                speed = Mathf.Sqrt(v.x * v.x + v.z * v.z);
            }

            float yBob = 0f;
            float zTilt = 0f;
            Vector3 animScale = baseScale;

            if (speed > 0.25f)
            {
                float wave = Mathf.Sin(Time.time * walkBobSpeed);
                yBob = Mathf.Abs(wave) * walkBobHeight;
                zTilt = wave * walkTiltAngle;
            }
            else
            {
                float breathe = 1f + Mathf.Sin(Time.time * 2.8f) * 0.025f;
                animScale = new Vector3(baseScale.x, baseScale.y * breathe, baseScale.z);
            }

            if (attackPulseTimer > 0f)
            {
                attackPulseTimer -= Time.deltaTime;
                float p = Mathf.Clamp01(attackPulseTimer / 0.14f);
                animScale *= 1f + Mathf.Sin(p * Mathf.PI) * 0.16f;
            }

            transform.localPosition = new Vector3(0f, baseYOffset + yBob, 0f);
            transform.localScale = animScale;
            transform.rotation = mainCamera.transform.rotation * Quaternion.Euler(0f, 0f, zTilt);
        }

        private void UpdateDamageFlash()
        {
            if (flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                if (flashTimer <= 0f)
                {
                    spriteRenderer.color = Color.white;
                }
            }
        }

        private void OnHealthChanged(int current, int max)
        {
            if (lastHealth >= 0 && current < lastHealth)
            {
                spriteRenderer.color = new Color(1f, 0.35f, 0.35f, 1f);
                flashTimer = 0.12f;
            }
            lastHealth = current;
        }

        public void TriggerAttackPulse()
        {
            attackPulseTimer = 0.14f;
        }

        public void SetSprites(Sprite e, Sprite ne, Sprite n, Sprite nw, Sprite w, Sprite sw, Sprite s, Sprite se)
        {
            spriteE = e;
            spriteNE = ne;
            spriteN = n;
            spriteNW = nw;
            spriteW = w;
            spriteSW = sw;
            spriteS = s;
            spriteSE = se;

            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null && spriteS != null)
            {
                spriteRenderer.sprite = spriteS;
            }
        }
    }
}
