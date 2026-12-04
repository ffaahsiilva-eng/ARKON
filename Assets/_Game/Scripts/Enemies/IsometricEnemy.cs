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
        [SerializeField] private float moveSpeed = 1.55f;
        [SerializeField] private float stopDistance = 1.25f;
        [SerializeField] private float rotationSpeed = 12f;

        [Header("Detection & Aggro")]
        [Tooltip("Distance from the player at which this NPC detects and starts following.")]
        [SerializeField] private float aggroRadius = 6.5f;
        [Tooltip("Distance at which this NPC stops chasing if the player moves far away (0 = uses aggroRadius).")]
        [SerializeField] private float loseAggroDistance = 6.5f;

        [Header("Patrol")]
        [SerializeField] private float patrolSpeedMultiplier = 1.0f;
        [SerializeField] private float patrolPauseMin = 0.6f;
        [SerializeField] private float patrolPauseMax = 2.0f;
        [SerializeField] private float patrolWaypointTimeout = 6.5f;

        [Header("Attack")]
        [SerializeField] private int contactDamage = 2;
        [SerializeField] private float attackCooldown = 1.15f;
        [SerializeField] private float attackRange = 1.55f;

        [Header("Score & Rewards on Death")]
        [SerializeField] private int scoreValue = 100;
        [SerializeField] private int xpReward = 45;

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
        private Vector3 enemyVisualBaseLocalPos;
        private bool hasVisualBaseLocalPos;
        private Transform[] trackedBodyBones;

        // Submersão na água do fosso (igual ao jogador): afunda o visual até a
        // cintura ficar na linha da água; da cintura para baixo o corpo some na água.
        private Transform waterVisualTarget;
        private float waterVisualBaseLocalY;
        private float currentWaterOffsetY;
        private float enemyWaistHeight = 1.0f;
        private CapsuleCollider enemyCapsule;
        private const float MoatWaterSurfaceY = 0.038f;
        private const float WaistHeightFraction = 0.52f;

        private float nextAttackTime;
        private float flashTimer;
        private float knockbackTimer;
        private Vector3 knockbackVel;
        private MaterialPropertyBlock mpb;

        private static readonly int BaseColorId      = Shader.PropertyToID("_BaseColor");
        private static readonly int FadeAlphaId      = Shader.PropertyToID("_FadeAlpha");
        private static readonly int EmissionColorId  = Shader.PropertyToID("_EmissionColor");
        private static readonly int GltfBaseColorId  = Shader.PropertyToID("baseColorFactor");
        private static readonly int GltfEmissiveId   = Shader.PropertyToID("emissiveFactor");
        private static readonly int SpeedHash        = Animator.StringToHash("Speed");
        private static readonly int AttackHash       = Animator.StringToHash("Attack");
        private static readonly int DieHash          = Animator.StringToHash("Die");

        private bool isDead;
        private bool hasAggro;
        private Vector3 patrolTarget;
        private bool hasPatrolTarget;
        private float patrolWaitTimer;
        private float patrolTimeoutTimer;
        private float enemyRerouteCooldown;
        private static readonly Collider[] patrolOverlapBuffer = new Collider[8];
        private static readonly System.Collections.Generic.List<IsometricEnemy> ActiveEnemies = new System.Collections.Generic.List<IsometricEnemy>();
        public static event System.Action OnAnyEnemyKilled;

        private const float EnemyAvoidRadius = 2.8f;
        private const float EnemyRerouteDistance = 2.2f;
        private const float EnemySeparationWeight = 1.6f;

        private void OnEnable()
        {
            if (!ActiveEnemies.Contains(this)) ActiveEnemies.Add(this);
        }

        private void OnDisable()
        {
            ActiveEnemies.Remove(this);
        }

        private void Awake()
        {
            if (SafeZone.IsInsideCityWalls(transform.position, 0.5f))
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            moveSpeed = Mathf.Min(moveSpeed, 1.55f);
            aggroRadius = Mathf.Min(aggroRadius, 6.5f);
            loseAggroDistance = Mathf.Min(loseAggroDistance > 0f ? loseAggroDistance : 6.5f, 6.5f);
            patrolSpeedMultiplier = 1.0f;
            contactDamage = Mathf.Min(contactDamage, 2);
            rb = GetComponent<Rigidbody>();
            rb.useGravity = true;
            enemyCapsule = GetComponent<CapsuleCollider>();
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            health = GetComponent<Health>();
            if (health != null) health.SetMaxHealth(40, true);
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
                if (enemyAnimator.transform != transform && !hasVisualBaseLocalPos)
                {
                    enemyVisualBaseLocalPos = enemyAnimator.transform.localPosition;
                    hasVisualBaseLocalPos = true;
                }
                if (enemyAnimator.isHuman)
                {
                    var boneIds = new[]
                    {
                        HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Head,
                        HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
                        HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg
                    };
                    var list = new System.Collections.Generic.List<Transform>(boneIds.Length);
                    for (int i = 0; i < boneIds.Length; i++)
                    {
                        var b = enemyAnimator.GetBoneTransform(boneIds[i]);
                        if (b != null) list.Add(b);
                    }
                    trackedBodyBones = list.ToArray();
                }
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
            if (SafeZone.IsInsideCityWalls(transform.position, 0.5f))
            {
                transform.position = SafeZone.ClampOutsideCityWalls(transform.position, 1.0f);
            }
            if (SafeZone.IsInsideSafePlaza(transform.position, 0.5f))
            {
                transform.position = SafeZone.ClampOutsideSafePlaza(transform.position, 0.85f);
            }
            patrolWaitTimer = Random.Range(0.2f, 1.4f);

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

            UpdateWaterSubmersion();

            if (enemyAnimator != null && rb != null)
            {
                Vector3 v = rb.linearVelocity;
                float horizSpeed = knockbackTimer > 0f ? 0f : new Vector2(v.x, v.z).magnitude;
                enemyAnimator.SetFloat(SpeedHash, horizSpeed, 0.08f, Time.deltaTime);
                enemyAnimator.speed = horizSpeed > 0.1f ? Mathf.Clamp(horizSpeed / 1.45f, 0.85f, 1.25f) : 1.0f;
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
                if (rb != null && !rb.isKinematic) rb.linearVelocity = Vector3.zero;
                return;
            }

            if (knockbackTimer > 0f)
            {
                knockbackTimer -= Time.fixedDeltaTime;
                rb.linearVelocity = new Vector3(knockbackVel.x, rb.linearVelocity.y, knockbackVel.z);
                return;
            }

            if (SafeZone.IsInsideCityWalls(transform.position, 0.25f))
            {
                rb.position = SafeZone.ClampOutsideCityWalls(rb.position, 0.85f);
            }
            if (SafeZone.IsInsideSafePlaza(transform.position, 0.25f))
            {
                rb.position = SafeZone.ClampOutsideSafePlaza(rb.position, 0.7f);
            }

            if (playerTarget == null)
            {
                FindPlayer();
                UpdatePatrol();
                return;
            }

            Vector3 toPlayer = playerTarget.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            bool playerInSafe = IsPlayerInSafeArea();

            if (playerInSafe)
            {
                if (hasAggro)
                {
                    hasAggro = false;
                    PickNextPatrolPoint(Vector3.zero);
                }
            }
            else if (!hasAggro)
            {
                if (dist <= aggroRadius && !IsPlayerInSafeArea())
                {
                    hasAggro = true;
                }
            }
            else if (dist > aggroRadius || (loseAggroDistance > 0f && dist > loseAggroDistance))
            {
                hasAggro = false;
                PickNextPatrolPoint(playerTarget.position);
            }

            if (!hasAggro)
            {
                UpdatePatrol();
                return;
            }

            if (dist > stopDistance)
            {
                Vector3 desiredDir = toPlayer.normalized;
                Vector3 moveDir = SteerAroundObstacles(desiredDir);
                moveDir = SteerAwayFromEnemies(moveDir, allowReroute: false);
                moveDir = SteerOutsideSafeZone(moveDir);
                MoveAndRotate(moveDir, moveSpeed);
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

        private void MoveAndRotate(Vector3 moveDir, float speed)
        {
            if (moveDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                rb.rotation = Quaternion.Slerp(rb.rotation, targetRot, rotationSpeed * Time.fixedDeltaTime);
            }
            rb.linearVelocity = new Vector3(moveDir.x * speed, rb.linearVelocity.y, moveDir.z * speed);
        }

        private void UpdatePatrol()
        {
            if (enemyRerouteCooldown > 0f) enemyRerouteCooldown -= Time.fixedDeltaTime;

            if (patrolWaitTimer > 0f)
            {
                patrolWaitTimer -= Time.fixedDeltaTime;
                rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
                return;
            }

            if (!hasPatrolTarget || patrolTimeoutTimer <= 0f)
            {
                PickNextPatrolPoint();
                if (!hasPatrolTarget)
                {
                    rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
                    return;
                }
            }

            patrolTimeoutTimer -= Time.fixedDeltaTime;
            Vector3 toTarget = patrolTarget - transform.position;
            toTarget.y = 0f;

            if (toTarget.sqrMagnitude <= 0.81f)
            {
                hasPatrolTarget = false;
                patrolWaitTimer = Random.Range(patrolPauseMin, patrolPauseMax);
                rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
                return;
            }

            Vector3 desiredDir = toTarget.normalized;
            Vector3 moveDir = SteerAroundObstacles(desiredDir);
            moveDir = SteerAwayFromEnemies(moveDir, allowReroute: true);
            moveDir = SteerOutsideSafeZone(moveDir);
            MoveAndRotate(moveDir, moveSpeed * patrolSpeedMultiplier);
        }

        private Vector3 SteerAwayFromEnemies(Vector3 moveDir, bool allowReroute)
        {
            Vector3 myPos = transform.position;
            Vector3 separation = Vector3.zero;
            float closestSqrDist = float.MaxValue;
            Vector3 closestPos = Vector3.zero;
            float avoidSqr = EnemyAvoidRadius * EnemyAvoidRadius;

            for (int i = 0; i < ActiveEnemies.Count; i++)
            {
                IsometricEnemy other = ActiveEnemies[i];
                if (other == null || other == this || other.isDead) continue;

                Vector3 diff = myPos - other.transform.position;
                diff.y = 0f;
                float sqrDist = diff.sqrMagnitude;
                if (sqrDist > avoidSqr) continue;

                if (sqrDist < closestSqrDist)
                {
                    closestSqrDist = sqrDist;
                    closestPos = other.transform.position;
                }

                float dist = Mathf.Sqrt(Mathf.Max(0.0001f, sqrDist));
                Vector3 pushDir = dist > 0.01f
                    ? diff / dist
                    : new Vector3(Mathf.Cos(i * 1.37f), 0f, Mathf.Sin(i * 1.37f)).normalized;
                float weight = 1f - (dist / EnemyAvoidRadius);
                separation += pushDir * weight;
            }

            if (allowReroute && enemyRerouteCooldown <= 0f && closestSqrDist <= EnemyRerouteDistance * EnemyRerouteDistance)
            {
                enemyRerouteCooldown = 1.25f;
                PickNextPatrolPoint(closestPos);
                if (hasPatrolTarget)
                {
                    Vector3 newDir = patrolTarget - myPos;
                    newDir.y = 0f;
                    if (newDir.sqrMagnitude > 0.001f) moveDir = newDir.normalized;
                }
            }

            if (separation.sqrMagnitude > 0.0001f)
            {
                moveDir = (moveDir + separation * EnemySeparationWeight).normalized;
            }

            return moveDir;
        }

        private void PickNextPatrolPoint(Vector3? avoidPos = null)
        {
            bool customDim = IsometricSpawner.Instance != null && IsometricSpawner.Instance.IsInCustomDimension;
            Vector3 patrolOrigin = customDim ? IsometricSpawner.Instance.DimensionCenter : Vector3.zero;
            float half = customDim ? IsometricSpawner.Instance.DimensionHalfExtent : SafeZone.MapPatrolHalfBounds;
            Vector3 awayFromObstacle = Vector3.zero;
            if (avoidPos.HasValue)
            {
                awayFromObstacle = transform.position - avoidPos.Value;
                awayFromObstacle.y = 0f;
            }

            for (int attempt = 0; attempt < 22; attempt++)
            {
                Vector3 candidate = patrolOrigin + new Vector3(
                    Random.Range(-half, half),
                    0f,
                    Random.Range(-half, half)
                );
                candidate.y = transform.position.y;

                if (SafeZone.IsInsideCityWalls(candidate, 1.2f)) continue;
                if (SafeZone.SegmentIntersectsCityWalls(transform.position, candidate, 0.9f)) continue;
                if (SafeZone.IsInsideSafePlaza(candidate, 1.0f)) continue;
                if (SafeZone.SegmentIntersectsSafePlaza(transform.position, candidate, 0.8f)) continue;

                Vector3 diff = candidate - transform.position;
                diff.y = 0f;
                if (diff.sqrMagnitude < 16f && attempt < 14) continue;
                if (avoidPos.HasValue && attempt < 16 && Vector3.Dot(diff, awayFromObstacle) <= 0f) continue;

                if (IsPatrolPointClear(candidate))
                {
                    patrolTarget = candidate;
                    hasPatrolTarget = true;
                    patrolTimeoutTimer = patrolWaypointTimeout;
                    return;
                }
            }

            hasPatrolTarget = false;
            patrolWaitTimer = 0.8f;
        }

        private static bool IsPatrolPointClear(Vector3 worldPos)
        {
            int count = Physics.OverlapSphereNonAlloc(
                worldPos + Vector3.up * 0.9f,
                0.7f,
                patrolOverlapBuffer,
                ~0,
                QueryTriggerInteraction.Ignore
            );

            for (int i = 0; i < count; i++)
            {
                Collider col = patrolOverlapBuffer[i];
                if (col != null && col.CompareTag("Obstacle")) return false;
            }
            return true;
        }

        private bool IsPlayerInSafeArea()
        {
            if (playerTarget == null) return false;
            return SafeZone.IsInsideCityWalls(playerTarget.position, 0.35f)
                || SafeZone.IsInsideSafePlaza(playerTarget.position, 0.35f);
        }

        private Vector3 SteerOutsideSafeZone(Vector3 moveDir)
        {
            Vector3 probePos = transform.position + moveDir * 1.15f;
            if (!SafeZone.IsInsideCityWalls(probePos, 0.85f) && !SafeZone.IsInsideSafePlaza(probePos, 0.85f))
            {
                return moveDir;
            }

            Vector3 normal = SafeZone.GetOutwardNormal(transform.position);
            Vector3 tangent = Vector3.Cross(Vector3.up, normal).normalized;
            if (Vector3.Dot(tangent, moveDir) < 0f) tangent = -tangent;
            return (tangent * 0.85f + normal * 0.45f).normalized;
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
            if (IsPlayerInSafeArea()) return;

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

            if (!IsPlayerInSafeArea())
            {
                hasAggro = true;
            }
            if (current > 0)
            {
                ApplyDamageFlash();
            }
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

            flashTimer = 0f;
            ClearDamageFlash();

            if (enemyAnimator == null && proceduralAnim == null) RefreshVisualRefs();
            if (enemyAnimator != null)
            {
                enemyAnimator.ResetTrigger(AttackHash);
                enemyAnimator.SetFloat(SpeedHash, 0f);
                enemyAnimator.speed = 1f;
                enemyAnimator.SetTrigger(DieHash);
            }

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

            GameManager.Instance?.AddScore(scoreValue);
            Survival2D.Inventory.CharacterStats.Instance?.AddXP(xpReward);
            Survival2D.World.LootDropPickup.SpawnBetaCoinBurst(transform.position, 1, 6, 100);
            float potRoll = Random.value;
            if (potRoll <= 0.25f)
                Survival2D.World.LootDropPickup.SpawnElixir(transform.position);
            else if (potRoll <= 0.50f)
                Survival2D.World.LootDropPickup.SpawnHealthPotion(transform.position);
            OnAnyEnemyKilled?.Invoke();
            EnemyDeathSkullPool.SpawnAt(transform.position);
            StartCoroutine(EnemyDeathRoutine());
        }

        private System.Collections.IEnumerator EnemyDeathRoutine()
        {
            const float solidDuration = 7.0f;
            const float fadeDuration = 3.0f;

            yield return new WaitForSeconds(solidDuration);

            Renderer[] allRenderers = GetComponentsInChildren<Renderer>(true);
            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                float alpha = Mathf.Clamp01(1f - (elapsed / fadeDuration));

                for (int i = 0; i < allRenderers.Length; i++)
                {
                    var r = allRenderers[i];
                    if (r == null) continue;
                    r.GetPropertyBlock(mpb);
                    Material mat = r.sharedMaterial;
                    if (mat != null && mat.HasProperty(FadeAlphaId))
                    {
                        mpb.SetFloat(FadeAlphaId, alpha);
                    }
                    else if (mat != null && mat.HasProperty(BaseColorId))
                    {
                        Color c = mat.GetColor(BaseColorId);
                        c.a *= alpha;
                        mpb.SetColor(BaseColorId, c);
                    }
                    r.SetPropertyBlock(mpb);
                }

                yield return null;
            }

            EnemyDeathDustPool.SpawnAt(transform.position);
            Destroy(gameObject);
        }

        private void UpdateWaterSubmersion()
        {
            Transform visual = enemyAnimator != null
                ? enemyAnimator.transform
                : (proceduralAnim != null ? proceduralAnim.transform : null);
            if (visual == null || visual == transform) return;

            if (waterVisualTarget != visual)
            {
                waterVisualTarget = visual;
                waterVisualBaseLocalY = visual.localPosition.y;
            }

            if (enemyCapsule != null && enemyCapsule.height > 0.1f)
            {
                enemyWaistHeight = enemyCapsule.height * WaistHeightFraction;
            }

            // O teste barato primeiro: o raycast da ponte testa TODOS os colliders
            // das pontes (MeshColliders) e, com dezenas de monstros fazendo isso
            // todo frame, trava o jogo. Só faz o raycast se o monstro estiver
            // na área do fosso — fora dela ele não está na água nem na ponte.
            // O resultado é o mesmo de antes, só muito mais rápido.
            bool inMoatRing = SafeZone.IsInMoatWater(transform.position);
            bool onBridge = false;
            if (inMoatRing)
            {
                onBridge = SafeZone.TrySampleBridgeHeight(transform.position, out float bridgeY);
            }
            bool inWater = inMoatRing && !onBridge;

            // Cintura na linha da água: afunda o visual até a cintura ficar na
            // superfície do fosso. Usa a altura atual do monstro, então cada
            // tamanho de monstro afunda o tanto certo.
            float targetOffset = inWater
                ? (MoatWaterSurfaceY - transform.position.y - enemyWaistHeight) + Mathf.Sin(Time.time * 4.2f) * 0.03f
                : 0f;
            currentWaterOffsetY = Mathf.MoveTowards(currentWaterOffsetY, targetOffset, Time.deltaTime * 5.2f);
        }

        private void LateUpdate()
        {
            // Afundado na água: o visual (Animator ou animador procedural) desce até
            // a cintura ficar na linha da água. O LateUpdate roda depois do Update,
            // então é a posição afundada que aparece na tela.
            bool sunkInWater = currentWaterOffsetY < -0.01f;

            if (enemyAnimator == null || enemyAnimator.transform == transform)
            {
                if (sunkInWater && proceduralAnim != null && waterVisualTarget != null && waterVisualTarget != transform)
                {
                    Vector3 lp = waterVisualTarget.localPosition;
                    lp.y = waterVisualBaseLocalY + currentWaterOffsetY;
                    waterVisualTarget.localPosition = lp;
                }
                return;
            }

            if (hasVisualBaseLocalPos)
            {
                enemyAnimator.transform.localPosition = enemyVisualBaseLocalPos;
            }

            if (sunkInWater)
            {
                Vector3 sunk = enemyAnimator.transform.localPosition;
                sunk.y += currentWaterOffsetY;
                enemyAnimator.transform.localPosition = sunk;
            }

            // Enquanto afundado, não levanta o visual: os pés ficam debaixo d'água
            // de propósito. Fora da água, o comportamento antigo continua igual.
            if (sunkInWater) return;

            float minY = float.MaxValue;
            if (trackedBodyBones != null && trackedBodyBones.Length > 0)
            {
                for (int i = 0; i < trackedBodyBones.Length; i++)
                {
                    if (trackedBodyBones[i] != null)
                    {
                        minY = Mathf.Min(minY, trackedBodyBones[i].position.y);
                    }
                }
            }
            else if (visualRenderers != null)
            {
                for (int i = 0; i < visualRenderers.Length; i++)
                {
                    var r = visualRenderers[i];
                    if (r != null && r.enabled) minY = Mathf.Min(minY, r.bounds.min.y);
                }
            }

            float targetMinY = transform.position.y + 0.16f;
            if (minY < targetMinY)
            {
                enemyAnimator.transform.position += Vector3.up * (targetMinY - minY);
            }
        }

        public void SetVisualConfig(Renderer rend, Color col, float speed)
        {
            bodyRenderer = rend;
            baseColor = col;
            moveSpeed = speed;
        }
    }
}
