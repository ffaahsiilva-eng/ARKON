using UnityEngine;
using Survival2D.Core;
using Survival2D.UI;

namespace Survival2D.Enemies
{
    /// <summary>
    /// Isometric dungeon enemy with procedural locomotion, lunge attacks, knockback, and shader-agnostic hit flash.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public class IsometricEnemy : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float moveSpeed = 2.8f;
        [SerializeField] private float stopDistance = 1.25f;
        [SerializeField] private float rotationSpeed = 12f;

        [Header("Detection & Aggro")]
        [Tooltip("Distance from the player at which this NPC detects and starts following.")]
        [SerializeField] private float aggroRadius = 11.5f;
        [Tooltip("Distance at which this NPC stops chasing if the player moves far away (0 = never loses aggro).")]
        [SerializeField] private float loseAggroDistance = 24f;

        [Header("Attack")]
        [SerializeField] private int contactDamage = 5;
        [SerializeField] private float attackCooldown = 1.15f;
        [SerializeField] private float attackRange = 1.55f;

        [Header("Score on Death")]
        [SerializeField] private int scoreValue = 100;

        [Header("VFX")]
        [SerializeField] private Renderer bodyRenderer;
        [SerializeField] private Color baseColor   = new Color(0.75f, 0.72f, 0.7f);
        [SerializeField] private Color damageColor = new Color(1f, 0.25f, 0.2f);

        private Rigidbody rb;
        private Transform playerTarget;
        private Health health;
        private MonsterProceduralAnimator proceduralAnim;
        private Animator enemyAnimator;
        private Renderer[] visualRenderers;

        private float nextAttackTime;
        private float flashTimer;
        private float knockbackTimer;
        private Vector3 knockbackVel;
        private MaterialPropertyBlock mpb;

        private static readonly int BaseColorId      = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId  = Shader.PropertyToID("_EmissionColor");
        private static readonly int GltfBaseColorId  = Shader.PropertyToID("baseColorFactor");
        private static readonly int GltfEmissiveId   = Shader.PropertyToID("emissiveFactor");
        private static readonly int SpeedHash        = Animator.StringToHash("Speed");
        private static readonly int AttackHash       = Animator.StringToHash("Attack");
        private static readonly int DieHash          = Animator.StringToHash("Die");

        private bool isDead;
        private bool hasAggro;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.useGravity = true;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            health = GetComponent<Health>();
            proceduralAnim = GetComponentInChildren<MonsterProceduralAnimator>();
            mpb = new MaterialPropertyBlock();

            RefreshVisualRefs();
        }

        private void RefreshVisualRefs()
        {
            enemyAnimator = GetComponentInChildren<Animator>();
            if (enemyAnimator != null)
            {
                enemyAnimator.applyRootMotion = false;
                enemyAnimator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                visualRenderers = enemyAnimator.GetComponentsInChildren<Renderer>(true);
            }
            else if (proceduralAnim != null)
            {
                visualRenderers = proceduralAnim.GetComponentsInChildren<Renderer>(true);
            }
            else if (bodyRenderer != null)
            {
                visualRenderers = new[] { bodyRenderer };
            }
        }

        private void Start()
        {
            CharacterOcclusionSilhouette.AddOrUpdate(
                gameObject,
                new Color(1f, 0.22f, 0.22f, 1f),
                new Color(1f, 0.45f, 0.2f, 1f),
                0.020f
            );

            FindPlayer();
            if (health != null)
            {
                health.SetDestroyOnDeath(false);
                health.onDeath.AddListener(OnDeath);
                health.onHealthChanged.AddListener(OnDamaged);
            }
        }

        private void FindPlayer()
        {
            var pObj = GameObject.FindGameObjectWithTag("Player");
            if (pObj != null) playerTarget = pObj.transform;
        }

        private void Update()
        {
            if (isDead) return;

            if (enemyAnimator == null && proceduralAnim == null)
            {
                RefreshVisualRefs();
            }

            if (enemyAnimator != null && rb != null)
            {
                Vector3 v = rb.linearVelocity;
                float horizSpeed = knockbackTimer > 0f ? 0f : new Vector2(v.x, v.z).magnitude;
                enemyAnimator.SetFloat(SpeedHash, horizSpeed, 0.08f, Time.deltaTime);
            }

            if (flashTimer > 0f)
            {
                flashTimer -= Time.deltaTime;
                if (flashTimer <= 0f)
                {
                    ClearDamageFlash();
                }
            }
        }

        private void FixedUpdate()
        {
            if (isDead)
            {
                rb.linearVelocity = Vector3.zero;
                return;
            }

            if (knockbackTimer > 0f)
            {
                knockbackTimer -= Time.fixedDeltaTime;
                rb.linearVelocity = new Vector3(knockbackVel.x, rb.linearVelocity.y, knockbackVel.z);
                return;
            }

            if (playerTarget == null) { FindPlayer(); return; }

            Vector3 toPlayer = playerTarget.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            if (!hasAggro)
            {
                if (dist <= aggroRadius)
                {
                    hasAggro = true;
                }
                else
                {
                    rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
                    return;
                }
            }
            else if (loseAggroDistance > 0f && dist > loseAggroDistance)
            {
                hasAggro = false;
                rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
                return;
            }

            if (dist > stopDistance)
            {
                Vector3 desiredDir = toPlayer.normalized;
                Vector3 moveDir = SteerAroundObstacles(desiredDir);

                if (moveDir.sqrMagnitude > 0.001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                    rb.rotation = Quaternion.Slerp(rb.rotation, targetRot, rotationSpeed * Time.fixedDeltaTime);
                }

                rb.linearVelocity = new Vector3(moveDir.x * moveSpeed, rb.linearVelocity.y, moveDir.z * moveSpeed);
            }
            else
            {
                if (toPlayer.sqrMagnitude > 0.001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
                    rb.rotation = Quaternion.Slerp(rb.rotation, targetRot, rotationSpeed * Time.fixedDeltaTime);
                }
                rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
                TryAttack();
            }
        }

        private Vector3 SteerAroundObstacles(Vector3 desiredDir)
        {
            Vector3 origin = transform.position + Vector3.up * 0.6f;
            if (Physics.SphereCast(origin, 0.38f, desiredDir, out RaycastHit hit, 1.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.CompareTag("Obstacle"))
                {
                    Vector3 normal = hit.normal;
                    normal.y = 0f;
                    if (normal.sqrMagnitude > 0.001f)
                    {
                        normal.Normalize();
                        Vector3 tangent = Vector3.Cross(Vector3.up, normal).normalized;
                        if (Vector3.Dot(tangent, desiredDir) < 0f) tangent = -tangent;
                        return (tangent * 0.9f + normal * 0.25f).normalized;
                    }
                }
            }
            return desiredDir;
        }

        private void TryAttack()
        {
            if (Time.time < nextAttackTime || playerTarget == null) return;

            Vector3 a = transform.position; a.y = 0f;
            Vector3 b = playerTarget.position; b.y = 0f;
            if (Vector3.Distance(a, b) <= attackRange)
            {
                if (playerTarget.TryGetComponent<Health>(out var ph))
                {
                    ph.TakeDamage(contactDamage);
                    nextAttackTime = Time.time + attackCooldown;
                    proceduralAnim?.TriggerAttack();
                    if (enemyAnimator == null) RefreshVisualRefs();
                    enemyAnimator?.SetTrigger(AttackHash);
                }
            }
        }

        private void OnDamaged(int current, int max)
        {
            if (isDead) return;
            if (current >= max) return;

            hasAggro = true;
            ApplyDamageFlash();
            proceduralAnim?.TriggerHit();

            if (playerTarget != null)
            {
                Vector3 away = transform.position - playerTarget.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.001f)
                {
                    knockbackVel = away.normalized * 5.5f;
                    knockbackTimer = 0.08f;
                }
            }
        }

        private void ApplyDamageFlash()
        {
            if (visualRenderers == null || visualRenderers.Length == 0) return;

            for (int i = 0; i < visualRenderers.Length; i++)
            {
                var r = visualRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor(BaseColorId, damageColor);
                mpb.SetColor(EmissionColorId, damageColor * 0.8f);
                mpb.SetColor(GltfBaseColorId, damageColor);
                mpb.SetColor(GltfEmissiveId, damageColor * 0.8f);
                r.SetPropertyBlock(mpb);
            }
            flashTimer = 0.12f;
        }

        private void ClearDamageFlash()
        {
            if (visualRenderers == null) return;
            for (int i = 0; i < visualRenderers.Length; i++)
            {
                if (visualRenderers[i] != null)
                {
                    visualRenderers[i].SetPropertyBlock(null);
                }
            }
        }

        private void OnDeath()
        {
            if (isDead) return;
            isDead = true;

            if (enemyAnimator == null && proceduralAnim == null) RefreshVisualRefs();
            enemyAnimator?.SetTrigger(DieHash);

            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.isKinematic = true;
            }

            if (TryGetComponent<Collider>(out var col))
            {
                col.enabled = false;
            }

            var hpBar = GetComponentInChildren<WorldHealthBar>();
            if (hpBar != null) hpBar.gameObject.SetActive(false);

            Material deathMat = Resources.Load<Material>("VFX/Mat_VFX_MorteNPC");
            if (deathMat != null)
            {
                Survival2D.Weapons.FlipbookVfxInstance.Spawn(
                    deathMat,
                    transform.position + Vector3.up * 1.35f,
                    Quaternion.identity,
                    new Vector2(2.5f, 2.5f),
                    duration: 0.85f,
                    billboard: true,
                    velocity: Vector3.up * 0.45f
                );
            }

            GameManager.Instance?.AddScore(scoreValue);
            StartCoroutine(EnemyDeathRoutine());
        }

        private System.Collections.IEnumerator EnemyDeathRoutine()
        {
            yield return new WaitForSeconds(1.85f);
            EnemyDeathDustPool.SpawnAt(transform.position);
            Destroy(gameObject);
        }

        public void SetVisualConfig(Renderer rend, Color col, float speed)
        {
            bodyRenderer = rend;
            baseColor = col;
            moveSpeed = speed;
        }
    }
}
