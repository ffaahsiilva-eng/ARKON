using UnityEngine;
using UnityEngine.InputSystem;
using Survival2D.Core;
using Survival2D.Enemies;

namespace Survival2D.Player
{
    /// <summary>
    /// Isometric action-RPG player controller matching the movement, dash, and mouse-aim feel of the reference video.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public class IsometricPlayerController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float moveSpeed = 6.2f;
        [SerializeField] private float sprintSpeedMultiplier = 1.65f;
        [SerializeField] private float rotationSpeed = 24f;

        [Header("Dash & Stamina")]
        [SerializeField] private float dashSpeed = 20f;
        [SerializeField] private float dashDuration = 0.16f;
        [SerializeField] private float dashCooldown = 0.25f;
        [SerializeField] private float maxStamina = 100f;
        [SerializeField] private float dashStaminaCost = 50f;
        [SerializeField] private float staminaRegenRate = 45f;
        [SerializeField] private TrailRenderer dashTrail;

        private Rigidbody rb;
        private Camera mainCamera;
        private Health playerHealth;
        private MonsterProceduralAnimator heroAnim;
        private SegmentedCharacterAnimator segAnim;
        private Animator heroAnimator;
        private Renderer[] heroRenderers;
        private MaterialPropertyBlock flashMpb;
        private float hitFlashTimer;
        private int lastHealth = -1;

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int InSafeHash = Animator.StringToHash("InSafe");
        private static readonly int HasWeaponHash = Animator.StringToHash("HasWeapon");
        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int UnarmedAttackHash = Animator.StringToHash("UnarmedAttack");
        private static readonly int RunStateHash = Animator.StringToHash("Run");
        private static readonly int SafeWalkStateHash = Animator.StringToHash("SafeWalk");
        private static readonly int IdleStateHash = Animator.StringToHash("Idle");
        private static readonly int DashHash = Animator.StringToHash("Dash");
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private static readonly int DieHash = Animator.StringToHash("Die");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private Vector3 moveInput;
        private bool isDashing;
        private bool isSprinting;
        private bool isDead;
        private AudioSource safeFootstepSource;
        private AudioSource wildFootstepSource;
        private float dashTimer;
        private float dashCooldownTimer;
        private float attackFacingLockTimer;
        private float attackMoveLockTimer;
        private float currentStamina;
        private Vector3 dashDirection;
        private bool isAutoMoving;
        private Vector3 autoMoveTarget;
        private float autoMoveStopRadius = 2.0f;
        private System.Func<Vector3?> autoMoveTargetProvider;

        // Camera rotated 45° around Y: W -> (+X,+Z), D -> (+X,-Z)
        private static readonly Vector3 IsoForward = new Vector3(1f, 0f, 1f).normalized;
        private static readonly Vector3 IsoRight   = new Vector3(1f, 0f, -1f).normalized;

        public Vector3 MoveInput => moveInput;
        public bool IsDashing => isDashing;
        public bool IsAutoMoving => isAutoMoving;

        public void StartAutoMove(Vector3 targetPos, float stopRadius = 2.0f, System.Func<Vector3?> dynamicTarget = null)
        {
            autoMoveTarget = targetPos;
            autoMoveStopRadius = Mathf.Max(0.6f, stopRadius);
            autoMoveTargetProvider = dynamicTarget;
            isAutoMoving = true;
        }

        public void CancelAutoMove()
        {
            isAutoMoving = false;
            autoMoveTargetProvider = null;
        }
        public float StaminaNormalized => maxStamina > 0f ? currentStamina / maxStamina : 1f;
        public float StaminaPercent => Mathf.RoundToInt(StaminaNormalized * 100f);

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.useGravity = true;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            currentStamina = maxStamina;
            mainCamera = Camera.main;

            playerHealth = GetComponent<Health>();
            heroAnim = GetComponentInChildren<MonsterProceduralAnimator>();
            segAnim = GetComponentInChildren<SegmentedCharacterAnimator>();
            RefreshHeroVisualRefs();

            safeFootstepSource = CreateLoopAudioSource("Audio/SafeFootsteps", 0.72f);
            wildFootstepSource = CreateLoopAudioSource("Audio/WildFootsteps", 0.72f);
        }

        private AudioSource CreateLoopAudioSource(string resourcePath, float volume)
        {
            AudioClip clip = Resources.Load<AudioClip>(resourcePath);
            if (clip == null) return null;
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = volume;
            return src;
        }

        private void RefreshHeroVisualRefs()
        {
            segAnim = GetComponentInChildren<SegmentedCharacterAnimator>();
            heroAnimator = GetComponentInChildren<Animator>();
            if (heroAnimator != null)
            {
                heroAnimator.applyRootMotion = false;
                heroAnimator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                heroRenderers = heroAnimator.GetComponentsInChildren<Renderer>(true);
                if (heroAnimator.GetComponent<OpenSwordArcModifier>() == null)
                {
                    heroAnimator.gameObject.AddComponent<OpenSwordArcModifier>();
                }
            }
            else if (heroAnim != null)
            {
                heroRenderers = heroAnim.GetComponentsInChildren<Renderer>(true);
            }
        }

        private void Start()
        {
            CharacterOcclusionSilhouette.AddOrUpdate(
                gameObject,
                new Color(0f, 0.95f, 1f, 1f),
                new Color(0.1f, 0.85f, 1f, 1f),
                0.024f
            );

            if (playerHealth != null)
            {
                lastHealth = playerHealth.CurrentHealth;
                playerHealth.onHealthChanged.AddListener(OnPlayerHealthChanged);
                playerHealth.onDeath.AddListener(OnPlayerDeath);
                playerHealth.SetDestroyOnDeath(false);
            }
        }

        private void Update()
        {
            if (isDead) return;

            if (attackFacingLockTimer > 0f) attackFacingLockTimer -= Time.deltaTime;
            if (attackMoveLockTimer > 0f) attackMoveLockTimer -= Time.deltaTime;
            ReadMoveInput();
            CancelAttackIfMoving();
            HandleDash();
            HandleFacing();

            if (heroAnimator == null && heroAnim == null)
            {
                RefreshHeroVisualRefs();
            }

            if (heroAnimator != null && rb != null)
            {
                bool inSafe = SafeZone.IsInsideSafePlaza(transform.position, -0.15f);
                heroAnimator.SetBool(InSafeHash, inSafe);
                heroAnimator.SetBool(HasWeaponHash, Survival2D.UI.ArkonInventoryWindow.IsSwordEquipped);
                Vector3 v = rb.linearVelocity;
                bool isBlocking = playerHealth != null && playerHealth.IsBlocking;
                float horizSpeed = (attackMoveLockTimer > 0f || isBlocking) ? 0f : new Vector2(v.x, v.z).magnitude;
                heroAnimator.SetFloat(SpeedHash, horizSpeed, (attackMoveLockTimer > 0f || isBlocking) ? 0.01f : 0.08f, Time.deltaTime);

                bool isWalking = horizSpeed > 0.25f && !isDashing && !isBlocking && Time.timeScale > 0f;
                UpdateFootstepSource(safeFootstepSource, isWalking && inSafe);
                UpdateFootstepSource(wildFootstepSource, isWalking && !inSafe);

                if (inSafe && horizSpeed > 0.25f && !isDashing && heroAnimator.HasState(0, SafeWalkStateHash))
                {
                    var cur = heroAnimator.GetCurrentAnimatorStateInfo(0);
                    var nxt = heroAnimator.GetNextAnimatorStateInfo(0);
                    if (!cur.IsName("SafeWalk") && !nxt.IsName("SafeWalk"))
                    {
                        heroAnimator.CrossFadeInFixedTime(SafeWalkStateHash, 0.10f, 0);
                    }
                }
            }

            if (hitFlashTimer > 0f)
            {
                hitFlashTimer -= Time.deltaTime;
                if (hitFlashTimer <= 0f)
                {
                    ClearHitFlash();
                }
            }

            dashCooldownTimer = Mathf.Max(0f, dashCooldownTimer - Time.deltaTime);
            if (!isDashing && currentStamina < maxStamina)
            {
                currentStamina = Mathf.Min(maxStamina, currentStamina + staminaRegenRate * Time.deltaTime);
            }
        }

        private void OnPlayerHealthChanged(int current, int max)
        {
            if (isDead) return;

            if (lastHealth >= 0 && current < lastHealth)
            {
                if (heroAnimator == null && heroAnim == null && segAnim == null) RefreshHeroVisualRefs();
                heroAnimator?.SetTrigger(HitHash);
                segAnim?.TriggerHit();
                if (heroAnim != null)
                {
                    heroAnim.TriggerHit(true);
                }
                else
                {
                    ApplyHitFlash();
                }
            }
            lastHealth = current;
        }

        private void OnPlayerDeath()
        {
            if (isDead) return;
            isDead = true;

            if (heroAnimator == null && heroAnim == null && segAnim == null) RefreshHeroVisualRefs();
            heroAnimator?.SetTrigger(DieHash);
            segAnim?.TriggerDeath();

            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
            }
            if (dashTrail != null) dashTrail.emitting = false;
            UpdateFootstepSource(safeFootstepSource, false);
            UpdateFootstepSource(wildFootstepSource, false);

            PlayGameOverAudio();
            StartCoroutine(DeathGameOverRoutine());
        }

        private static void PlayGameOverAudio()
        {
            AudioClip clip = Resources.Load<AudioClip>("Audio/GameOver");
            if (clip == null) return;

            var audioGo = new GameObject("PlayerGameOverAudio");
            var src = audioGo.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = 0f;
            src.volume = 1f;
            src.Play();
            Destroy(audioGo, clip.length + 0.1f);
        }

        private static void UpdateFootstepSource(AudioSource src, bool shouldPlay)
        {
            if (src == null) return;
            if (shouldPlay)
            {
                if (!src.isPlaying)
                {
                    src.time = 0f;
                    src.Play();
                }
            }
            else if (src.isPlaying)
            {
                src.Stop();
                src.time = 0f;
            }
        }

        private System.Collections.IEnumerator DeathGameOverRoutine()
        {
            yield return new WaitForSeconds(2.4f);
            Survival2D.Core.GameManager.Instance?.TriggerGameOver();
        }

        private void ApplyHitFlash()
        {
            if (heroRenderers == null || heroRenderers.Length == 0) return;
            if (flashMpb == null) flashMpb = new MaterialPropertyBlock();

            flashMpb.SetColor(BaseColorId, new Color(1.6f, 0.35f, 0.35f, 1f));
            flashMpb.SetColor(EmissionColorId, new Color(0.95f, 0.12f, 0.12f, 1f));
            for (int i = 0; i < heroRenderers.Length; i++)
            {
                if (heroRenderers[i] != null) heroRenderers[i].SetPropertyBlock(flashMpb);
            }
            hitFlashTimer = 0.14f;
        }

        private void ClearHitFlash()
        {
            if (heroRenderers == null) return;
            for (int i = 0; i < heroRenderers.Length; i++)
            {
                if (heroRenderers[i] != null) heroRenderers[i].SetPropertyBlock(null);
            }
        }

        private void FixedUpdate()
        {
            if (isDead)
            {
                rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
                return;
            }

            if (isDashing)
            {
                dashTimer -= Time.fixedDeltaTime;
                rb.linearVelocity = new Vector3(dashDirection.x * dashSpeed, rb.linearVelocity.y, dashDirection.z * dashSpeed);
                if (dashTimer <= 0f)
                {
                    isDashing = false;
                    if (dashTrail != null) dashTrail.emitting = false;
                }
                return;
            }

            bool isPlayingAttackAnim = heroAnimator != null &&
                (heroAnimator.GetCurrentAnimatorStateInfo(0).IsName("UnarmedAttack") ||
                 heroAnimator.GetNextAnimatorStateInfo(0).IsName("UnarmedAttack"));

            if (moveInput.sqrMagnitude <= 0.01f && (attackMoveLockTimer > 0f || isPlayingAttackAnim))
            {
                rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
                return;
            }

            bool inSafe = SafeZone.IsInsideSafePlaza(transform.position, -0.15f);
            float activeSpeed = inSafe
                ? moveSpeed * 0.56f
                : moveSpeed * (isSprinting ? sprintSpeedMultiplier : 1f);
            if (playerHealth != null && playerHealth.IsBlocking)
            {
                rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
                return;
            }
            rb.linearVelocity = new Vector3(moveInput.x * activeSpeed, rb.linearVelocity.y, moveInput.z * activeSpeed);
        }

        private void ReadMoveInput()
        {
            if (isDashing) return;

            isSprinting = false;

            Vector2 rawInput = Vector2.zero;
            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) rawInput.y += 1f;
                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) rawInput.y -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) rawInput.x += 1f;
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) rawInput.x -= 1f;
            }
            if (Gamepad.current != null && rawInput == Vector2.zero)
            {
                rawInput = Gamepad.current.leftStick.ReadValue();
            }

            if (rawInput.sqrMagnitude > 0.01f)
            {
                if (isAutoMoving) CancelAutoMove();
                rawInput = rawInput.normalized;
                moveInput = IsoForward * rawInput.y + IsoRight * rawInput.x;
                if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();
                return;
            }

            if (isAutoMoving)
            {
                if (autoMoveTargetProvider != null)
                {
                    Vector3? liveTarget = autoMoveTargetProvider();
                    if (liveTarget.HasValue) autoMoveTarget = liveTarget.Value;
                }

                Vector3 toTarget = autoMoveTarget - transform.position;
                toTarget.y = 0f;
                if (toTarget.magnitude <= autoMoveStopRadius)
                {
                    CancelAutoMove();
                    moveInput = Vector3.zero;
                }
                else
                {
                    moveInput = toTarget.normalized;
                }
                return;
            }

            moveInput = Vector3.zero;
        }

        private void HandleDash()
        {
            if (SafeZone.IsInsideSafePlaza(transform.position, -0.15f)) return;
            if (attackMoveLockTimer > 0f) return;
            if (heroAnimator != null && heroAnimator.GetCurrentAnimatorStateInfo(0).IsName("UnarmedAttack")) return;

            bool dashPressed = false;
            if (Keyboard.current != null)
            {
                dashPressed = Keyboard.current.spaceKey.wasPressedThisFrame;
            }
            if (Gamepad.current != null && !dashPressed)
            {
                dashPressed = Gamepad.current.buttonSouth.wasPressedThisFrame;
            }

            if (dashPressed && !isDashing && dashCooldownTimer <= 0f && currentStamina >= dashStaminaCost)
            {
                currentStamina -= dashStaminaCost;
                dashDirection = moveInput.sqrMagnitude > 0.01f ? moveInput : transform.forward;
                dashDirection.y = 0f;
                dashDirection.Normalize();

                isDashing = true;
                dashTimer = dashDuration;
                dashCooldownTimer = dashCooldown;
                if (heroAnimator == null && segAnim == null) RefreshHeroVisualRefs();
                heroAnimator?.SetTrigger(DashHash);
                segAnim?.TriggerDash(dashDuration);

                if (dashTrail != null) dashTrail.emitting = true;
            }
        }

        private void HandleFacing()
        {
            if (isDashing && dashDirection.sqrMagnitude > 0.01f)
            {
                Quaternion dashRot = Quaternion.LookRotation(dashDirection, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, dashRot, rotationSpeed * 1.5f * Time.deltaTime);
                if (rb != null) rb.rotation = transform.rotation;
                return;
            }

            if (playerHealth != null && playerHealth.IsBlocking)
            {
                if (TryGetMouseAimDirection(transform, mainCamera != null ? mainCamera : Camera.main, out Vector3 aimDir, 1.15f))
                {
                    Quaternion blockRot = Quaternion.LookRotation(aimDir, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, blockRot, rotationSpeed * 1.4f * Time.deltaTime);
                    if (rb != null) rb.rotation = transform.rotation;
                }
                return;
            }

            if (attackFacingLockTimer > 0f) return;

            if (moveInput.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(new Vector3(moveInput.x, 0f, moveInput.z), Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
                if (rb != null) rb.rotation = transform.rotation;
            }
        }

        public void LockFacingForAttack(float duration = 0.24f)
        {
            attackFacingLockTimer = Mathf.Max(attackFacingLockTimer, duration);
        }

        public void LockMovementForAttack(float duration = 0.36f)
        {
            if (moveInput.sqrMagnitude > 0.01f) return;
            attackMoveLockTimer = Mathf.Max(attackMoveLockTimer, duration);
            if (rb != null)
            {
                rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            }
            if (heroAnimator != null)
            {
                heroAnimator.SetFloat(SpeedHash, 0f);
            }
        }

        private void CancelAttackIfMoving()
        {
            if (moveInput.sqrMagnitude <= 0.01f) return;
            if (playerHealth != null && playerHealth.IsBlocking) return;

            bool wasAttackLocked = attackMoveLockTimer > 0f || attackFacingLockTimer > 0f;
            bool inAttackState = false;
            if (heroAnimator != null)
            {
                var cur = heroAnimator.GetCurrentAnimatorStateInfo(0);
                var nxt = heroAnimator.GetNextAnimatorStateInfo(0);
                inAttackState = cur.IsName("UnarmedAttack") || cur.IsName("SlashAttack") || cur.IsName("ThrustAttack") || cur.IsName("Attack")
                             || nxt.IsName("UnarmedAttack") || nxt.IsName("SlashAttack") || nxt.IsName("ThrustAttack") || nxt.IsName("Attack");
            }

            if (!wasAttackLocked && !inAttackState) return;

            attackMoveLockTimer = 0f;
            attackFacingLockTimer = 0f;

            var arcMod = GetComponentInChildren<OpenSwordArcModifier>(true);
            if (arcMod != null) arcMod.CancelAttack();

            if (heroAnimator != null)
            {
                heroAnimator.ResetTrigger(AttackHash);
                heroAnimator.ResetTrigger(UnarmedAttackHash);
                heroAnimator.SetFloat(SpeedHash, moveSpeed);
                if (inAttackState)
                {
                    bool inSafe = SafeZone.IsInsideSafePlaza(transform.position, -0.15f);
                    int targetHash = inSafe && heroAnimator.HasState(0, SafeWalkStateHash) ? SafeWalkStateHash : RunStateHash;
                    if (heroAnimator.HasState(0, targetHash)) heroAnimator.CrossFadeInFixedTime(targetHash, 0.02f, 0);
                    else if (heroAnimator.HasState(0, IdleStateHash)) heroAnimator.CrossFadeInFixedTime(IdleStateHash, 0.02f, 0);
                }
            }
        }

        public static bool TryGetMouseAimDirection(Transform targetTransform, Camera cam, out Vector3 aimDir, float heightOffset = 0.85f)
        {
            aimDir = targetTransform.forward;
            if (cam == null || Mouse.current == null) return false;

            Vector2 screenPos = Mouse.current.position.ReadValue();
            Ray ray = cam.ScreenPointToRay(new Vector3(screenPos.x, screenPos.y, 0f));
            Plane aimPlane = new Plane(Vector3.up, targetTransform.position + Vector3.up * heightOffset);
            if (aimPlane.Raycast(ray, out float enter))
            {
                Vector3 hitPoint = ray.GetPoint(enter);
                Vector3 dir = hitPoint - targetTransform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f)
                {
                    aimDir = dir.normalized;
                    return true;
                }
            }
            return false;
        }

        public void SetDashTrail(TrailRenderer trail) => dashTrail = trail;
    }
}
