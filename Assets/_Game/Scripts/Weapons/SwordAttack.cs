using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Survival2D.Core;
using Survival2D.UI;

namespace Survival2D.Weapons
{
    /// <summary>
    /// Melee slash and piercing thrust combat system matching the reference video's cyan/white arc & thrust attacks.
    /// Left Click = Sweeping Arc Slash | Right Click = Piercing Thrust
    /// </summary>
    public class SwordAttack : MonoBehaviour
    {
        [Header("Slash Settings (Left Click)")]
        [SerializeField] private int slashDamage = 25;
        [SerializeField] private float attackRange = 2.4f;
        [SerializeField] private float attackArcAngle = 135f;
        [SerializeField] private float attackCooldown = 0.28f;
        [SerializeField] private string targetTag = "Enemy";

        [Header("Thrust Settings (Right Click)")]
        [SerializeField] private int thrustDamage = 86;
        [SerializeField] private float thrustRange = 5.2f;
        [SerializeField] private float thrustCooldown = 0.65f;

        [Header("VFX")]
        [SerializeField] private Transform weaponPivot;
        [SerializeField] private float slashDuration = 0.14f;
        [SerializeField] private int arcResolution = 24;
        [SerializeField] private float slashWidth = 0.26f;
        [SerializeField] private Color slashColorStart = new Color(0.75f, 0.97f, 1f, 1f);
        [SerializeField] private Color slashColorEnd   = new Color(0.15f, 0.65f, 1f, 0.2f);

        [Header("Animated VFX Flipbooks")]
        [SerializeField] private Material slashFlipbookMat;
        [SerializeField] private Material thrustFlipbookMat;

        private LineRenderer slashLineRenderer;
        private Animator heroAnimator;
        private float slashCooldownTimer;
        private float thrustCooldownTimer;
        private bool swingFlip;
        private Coroutine vfxRoutine;

        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int SlashHash  = Animator.StringToHash("Slash");
        private static readonly int ThrustHash = Animator.StringToHash("Thrust");

        private void Awake()
        {
            SetupLineRenderer();
            heroAnimator = GetComponentInChildren<Animator>();
            if (slashFlipbookMat == null)
                slashFlipbookMat = Resources.Load<Material>("VFX/Mat_VFX_CortePersonagem");
            if (thrustFlipbookMat == null)
                thrustFlipbookMat = Resources.Load<Material>("VFX/Mat_VFX_AtaqueLongo");
        }

        private void TriggerAttackVisuals(bool isThrust = false)
        {
            if (heroAnimator == null)
            {
                heroAnimator = GetComponentInChildren<Animator>();
            }
            if (heroAnimator != null)
            {
                if (isThrust)
                {
                    heroAnimator.SetTrigger(ThrustHash);
                }
                else
                {
                    heroAnimator.SetTrigger(SlashHash);
                    heroAnimator.SetTrigger(AttackHash);
                }
            }

            GetComponentInChildren<Survival2D.Player.DirectionalSpriteBillboard>()?.TriggerAttackPulse();
            GetComponentInChildren<Survival2D.Enemies.MonsterProceduralAnimator>()?.TriggerAttack();
        }

        private void Update()
        {
            slashCooldownTimer = Mathf.Max(0f, slashCooldownTimer - Time.deltaTime);
            thrustCooldownTimer = Mathf.Max(0f, thrustCooldownTimer - Time.deltaTime);

            bool leftPressed = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            if (!leftPressed && Keyboard.current != null)
            {
                leftPressed = Keyboard.current.jKey.wasPressedThisFrame || Keyboard.current.zKey.wasPressedThisFrame;
            }

            bool rightPressed = Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
            if (!rightPressed && Keyboard.current != null)
            {
                rightPressed = Keyboard.current.kKey.wasPressedThisFrame || Keyboard.current.xKey.wasPressedThisFrame || Keyboard.current.qKey.wasPressedThisFrame;
            }

            if (leftPressed && slashCooldownTimer <= 0f)
            {
                PerformSlash();
            }
            else if (rightPressed && thrustCooldownTimer <= 0f)
            {
                PerformThrust();
            }
        }

        private void PerformSlash()
        {
            slashCooldownTimer = attackCooldown;
            swingFlip = !swingFlip;

            Vector3 forward = ResolveAttackForward();
            TriggerAttackVisuals(false);

            Vector3 origin = transform.position + Vector3.up * 1.15f;

            Collider[] hits = Physics.OverlapSphere(origin, attackRange);
            bool hitAny = false;
            foreach (Collider col in hits)
            {
                if (!col.CompareTag(targetTag)) continue;
                Vector3 toTarget = col.transform.position - origin;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude < 0.001f || Vector3.Angle(forward, toTarget.normalized) <= attackArcAngle * 0.5f)
                {
                    if (col.TryGetComponent<Health>(out var h))
                    {
                        int dmg = slashDamage + Random.Range(-4, 6);
                        h.TakeDamage(dmg);
                        FloatingDamageNumber.Spawn(col.transform.position, dmg, false);
                        hitAny = true;
                    }
                }
            }

            if (hitAny && IsometricCameraController.Instance != null)
            {
                IsometricCameraController.Instance.Shake(0.08f, 0.08f);
            }

            Material slashMat = slashFlipbookMat != null ? slashFlipbookMat : Resources.Load<Material>("VFX/Mat_VFX_CortePersonagem");
            if (slashMat != null)
            {
                float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                Quaternion slashRot = Quaternion.Euler(45f, yaw, swingFlip ? 180f : 0f);
                FlipbookVfxInstance.Spawn(
                    slashMat,
                    origin + forward * 1.35f,
                    slashRot,
                    new Vector2(3.2f, 3.2f),
                    duration: 0.22f,
                    billboard: false
                );
            }

            if (vfxRoutine != null) StopCoroutine(vfxRoutine);
            vfxRoutine = StartCoroutine(DrawSlashArc(forward, origin));
        }

        private void PerformThrust()
        {
            thrustCooldownTimer = thrustCooldown;

            Vector3 forward = ResolveAttackForward();
            TriggerAttackVisuals(true);

            Vector3 origin = transform.position + Vector3.up * 1.15f;

            // Kinetic forward impulse lunge
            if (TryGetComponent<Rigidbody>(out var rb))
            {
                Vector3 vel = forward * 5.8f;
                vel.y = rb.linearVelocity.y;
                rb.linearVelocity = vel;
            }

            // Piercing energy wave projectile (from AtaqueLongo.mp4)
            Material thrustMat = thrustFlipbookMat != null ? thrustFlipbookMat : Resources.Load<Material>("VFX/Mat_VFX_AtaqueLongo");
            if (thrustMat != null)
            {
                float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                FlipbookVfxInstance.Spawn(
                    thrustMat,
                    origin + forward * 0.9f,
                    Quaternion.Euler(45f, yaw, 0f),
                    new Vector2(2.8f, 2.8f),
                    duration: 0.52f,
                    billboard: false,
                    velocity: forward * 13.5f,
                    damageRadius: 1.35f,
                    damage: thrustDamage,
                    targetTag: targetTag
                );
            }

            RaycastHit[] hits = Physics.SphereCastAll(origin, 0.55f, forward, thrustRange);
            bool hitAny = false;
            foreach (var hit in hits)
            {
                if (!hit.collider.CompareTag(targetTag)) continue;
                if (hit.collider.TryGetComponent<Health>(out var h))
                {
                    int dmg = thrustDamage + Random.Range(0, 35);
                    h.TakeDamage(dmg);
                    FloatingDamageNumber.Spawn(hit.collider.transform.position, dmg, true);
                    hitAny = true;
                }
            }

            if (hitAny && IsometricCameraController.Instance != null)
            {
                IsometricCameraController.Instance.Shake(0.14f, 0.12f);
            }

            if (vfxRoutine != null) StopCoroutine(vfxRoutine);
            vfxRoutine = StartCoroutine(DrawThrustBeam(forward, origin));
        }

        private Vector3 ResolveAttackForward()
        {
            if (Survival2D.Player.IsometricPlayerController.TryGetMouseAimDirection(transform, Camera.main, out Vector3 aimDir, 1.15f))
            {
                transform.rotation = Quaternion.LookRotation(aimDir, Vector3.up);
                return aimDir;
            }
            Vector3 f = transform.forward;
            f.y = 0f;
            return f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward;
        }

        private IEnumerator DrawSlashArc(Vector3 forward, Vector3 origin)
        {
            slashLineRenderer.enabled = true;
            slashLineRenderer.widthCurve = new AnimationCurve(
                new Keyframe(0f, slashWidth * 0.3f),
                new Keyframe(0.5f, slashWidth * 2.2f),
                new Keyframe(1f, slashWidth * 0.3f)
            );
            slashLineRenderer.startWidth = 1f;
            slashLineRenderer.endWidth = 1f;

            float halfArc = attackArcAngle * 0.5f;
            Vector3[] points = new Vector3[arcResolution + 1];
            for (int i = 0; i <= arcResolution; i++)
            {
                float t = (float)i / arcResolution;
                float angle = swingFlip ? Mathf.Lerp(-halfArc, halfArc, t) : Mathf.Lerp(halfArc, -halfArc, t);
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * forward;
                points[i] = origin + dir * (attackRange * 0.88f);
            }

            slashLineRenderer.positionCount = points.Length;
            slashLineRenderer.SetPositions(points);

            float elapsed = 0f;
            while (elapsed < slashDuration)
            {
                float progress = elapsed / slashDuration;
                float alpha = 1f - progress;
                slashLineRenderer.startColor = new Color(slashColorStart.r, slashColorStart.g, slashColorStart.b, alpha);
                slashLineRenderer.endColor = new Color(slashColorEnd.r, slashColorEnd.g, slashColorEnd.b, alpha * 0.4f);

                if (weaponPivot != null)
                {
                    float swingAngle = swingFlip ? Mathf.Lerp(-65f, 65f, progress) : Mathf.Lerp(65f, -65f, progress);
                    weaponPivot.localRotation = Quaternion.Euler(0f, swingAngle, 0f);
                }

                elapsed += Time.deltaTime;
                yield return null;
            }

            if (weaponPivot != null) weaponPivot.localRotation = Quaternion.identity;
            slashLineRenderer.enabled = false;
        }

        private IEnumerator DrawThrustBeam(Vector3 forward, Vector3 origin)
        {
            slashLineRenderer.enabled = true;
            slashLineRenderer.widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.18f),
                new Keyframe(0.4f, 0.45f),
                new Keyframe(0.85f, 0.32f),
                new Keyframe(1f, 0.05f)
            );
            slashLineRenderer.startWidth = 1f;
            slashLineRenderer.endWidth = 1f;

            slashLineRenderer.positionCount = 3;
            slashLineRenderer.SetPosition(0, origin + forward * 0.3f);
            slashLineRenderer.SetPosition(1, origin + forward * (thrustRange * 0.6f));
            slashLineRenderer.SetPosition(2, origin + forward * thrustRange);

            float elapsed = 0f;
            float dur = 0.30f;
            while (elapsed < dur)
            {
                float alpha = 1f - (elapsed / dur);
                slashLineRenderer.startColor = new Color(1f, 0.98f, 0.85f, alpha);
                slashLineRenderer.endColor = new Color(0.2f, 0.85f, 1f, alpha * 0.8f);
                if (weaponPivot != null)
                {
                    weaponPivot.localPosition = new Vector3(0f, 0f, Mathf.Sin((elapsed / dur) * Mathf.PI) * 0.7f);
                }
                elapsed += Time.deltaTime;
                yield return null;
            }

            if (weaponPivot != null) weaponPivot.localPosition = Vector3.zero;
            slashLineRenderer.enabled = false;
        }

        private void SetupLineRenderer()
        {
            slashLineRenderer = gameObject.AddComponent<LineRenderer>();
            slashLineRenderer.useWorldSpace = true;
            slashLineRenderer.numCapVertices = 4;
            slashLineRenderer.numCornerVertices = 4;

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");

            var mat = new Material(unlitShader);
            mat.SetColor("_BaseColor", slashColorStart * 1.8f);
            mat.color = slashColorStart * 1.8f;
            slashLineRenderer.material = mat;
            slashLineRenderer.enabled = false;
        }

        public void SetWeaponPivot(Transform pivot) => weaponPivot = pivot;
    }
}
