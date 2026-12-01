using UnityEngine;

namespace Survival2D.Player
{
    /// <summary>
    /// Procedural skeletal-pivot animator for segmented Tripo3D character models (such as Player_TripoSeg.glb).
    /// Drives separate Hip/Leg, Torso, Head, Arm/Weapon, and Body pivots for Idle breathing,
    /// full leg-swing Running, Dash/Slide, Slash Attack, Long Attack, Hit recoil, and Death fall.
    /// </summary>
    public class SegmentedCharacterAnimator : MonoBehaviour
    {
        [Header("Pivot References (Auto-populated by Setup)")]
        [SerializeField] private Transform bodyPivot;
        [SerializeField] private Transform torsoPivot;
        [SerializeField] private Transform headPivot;
        [SerializeField] private Transform armPivot;
        [SerializeField] private Transform handWeaponPivot;
        [SerializeField] private Transform legLeftPivot;
        [SerializeField] private Transform legRightPivot;

        [Header("Locomotion Tuning")]
        [SerializeField] private float runCycleSpeed = 12.5f;
        [SerializeField] private float legSwingAngle = 36f;
        [SerializeField] private float armSwingAngle = 24f;
        [SerializeField] private float strideHopHeight = 0.10f;
        [SerializeField] private float forwardLeanAngle = 12f;

        [Header("Idle Breathing")]
        [SerializeField] private float breathSpeed = 2.6f;
        [SerializeField] private float breathAmount = 0.025f;

        private Rigidbody parentRb;
        private Renderer[] renderers;
        private MaterialPropertyBlock mpb;

        private Vector3 bodyBaseLocalPos;
        private Vector3 bodyBaseLocalScale = Vector3.one;
        private Quaternion bodyBaseLocalRot = Quaternion.identity;

        private float walkPhase;
        private float currentLegBlend;
        private float dashTimer;
        private float slashTimer;
        private float slashDuration = 0.28f;
        private bool slashFlip;
        private float thrustTimer;
        private float thrustDuration = 0.34f;
        private float hitTimer;
        private float hitFlashTimer;
        private bool isDead;
        private float deathProgress;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            parentRb = GetComponentInParent<Rigidbody>();
            renderers = GetComponentsInChildren<Renderer>(true);
            mpb = new MaterialPropertyBlock();

            if (bodyPivot == null) bodyPivot = transform;
            bodyBaseLocalPos = bodyPivot.localPosition;
            bodyBaseLocalScale = bodyPivot.localScale;
            bodyBaseLocalRot = bodyPivot.localRotation;
        }

        public void SetPivots(
            Transform body,
            Transform torso,
            Transform head,
            Transform arm,
            Transform handWeapon,
            Transform legLeft,
            Transform legRight)
        {
            bodyPivot = body;
            torsoPivot = torso;
            headPivot = head;
            armPivot = arm;
            handWeaponPivot = handWeapon;
            legLeftPivot = legLeft;
            legRightPivot = legRight;

            if (bodyPivot != null)
            {
                bodyBaseLocalPos = bodyPivot.localPosition;
                bodyBaseLocalScale = bodyPivot.localScale;
                bodyBaseLocalRot = bodyPivot.localRotation;
            }
        }

        public void TriggerDash(float duration = 0.20f)
        {
            if (isDead) return;
            dashTimer = Mathf.Max(dashTimer, duration);
        }

        public void TriggerSlash(bool flip = false)
        {
            if (isDead) return;
            slashFlip = flip;
            slashTimer = slashDuration;
        }

        public void TriggerThrust()
        {
            if (isDead) return;
            thrustTimer = thrustDuration;
        }

        public void TriggerHit()
        {
            if (isDead) return;
            hitTimer = 0.18f;
            hitFlashTimer = 0.12f;
        }

        public void TriggerDeath()
        {
            isDead = true;
            deathProgress = 0f;
        }

        private void LateUpdate()
        {
            if (bodyPivot == null) return;

            if (isDead)
            {
                UpdateDeathPose();
                return;
            }

            float speed = 0f;
            if (parentRb != null)
            {
                Vector3 v = parentRb.linearVelocity;
                speed = Mathf.Sqrt(v.x * v.x + v.z * v.z);
            }

            bool isMoving = speed > 0.30f;
            float speedNorm = Mathf.Clamp01(speed / 6.2f);
            currentLegBlend = Mathf.Lerp(currentLegBlend, isMoving ? 1f : 0f, 14f * Time.deltaTime);

            if (isMoving)
            {
                walkPhase += Time.deltaTime * runCycleSpeed * Mathf.Lerp(0.75f, 1.25f, speedNorm);
            }

            float sinW = Mathf.Sin(walkPhase);
            float stepBounce = Mathf.Abs(Mathf.Cos(walkPhase));

            // 1. Body Pivot (Root breathing / run hop / dash slide / lunge)
            Vector3 targetBodyPos = bodyBaseLocalPos;
            Vector3 targetBodyScale = bodyBaseLocalScale;
            float bodyPitch = 0f; // Forward tilt (around local Z when +X is model forward)
            float bodyRoll = 0f;
            float bodyYaw = 0f;

            if (currentLegBlend > 0.01f)
            {
                targetBodyPos.y += stepBounce * strideHopHeight * currentLegBlend * Mathf.Max(0.4f, speedNorm);
                bodyPitch -= forwardLeanAngle * currentLegBlend * Mathf.Max(0.45f, speedNorm);
                bodyRoll += sinW * 3.5f * currentLegBlend;
            }
            else
            {
                float breath = Mathf.Sin(Time.time * breathSpeed);
                targetBodyScale.y = bodyBaseLocalScale.y * (1f + breath * breathAmount);
                targetBodyScale.x = bodyBaseLocalScale.x * (1f - breath * breathAmount * 0.4f);
                targetBodyScale.z = bodyBaseLocalScale.z * (1f - breath * breathAmount * 0.4f);
            }

            // 2. Legs (Opposite swing around hip pivot)
            float leftLegAngle = sinW * legSwingAngle * currentLegBlend;
            float rightLegAngle = -sinW * legSwingAngle * currentLegBlend;

            // 3. Arm & Torso
            float armSwing = -sinW * armSwingAngle * currentLegBlend;
            float torsoYaw = sinW * 6f * currentLegBlend;
            float torsoPitch = 0f;
            float handAngle = 0f;

            // Dash / Slide overlay
            if (dashTimer > 0f)
            {
                dashTimer -= Time.deltaTime;
                bodyPitch -= 26f;
                targetBodyPos.y -= 0.12f;
                leftLegAngle = 38f;
                rightLegAngle = -28f;
                armSwing = 32f;
            }

            // Slash Attack overlay
            if (slashTimer > 0f)
            {
                slashTimer -= Time.deltaTime;
                float p = 1f - (slashTimer / slashDuration);
                float dir = slashFlip ? -1f : 1f;
                float swing = Mathf.Lerp(-48f * dir, 52f * dir, Mathf.SmoothStep(0f, 1f, p));
                torsoYaw += swing * 0.65f;
                armSwing += swing;
                handAngle += swing * 0.8f;
                bodyPitch -= Mathf.Sin(p * Mathf.PI) * 14f;
                targetBodyPos.x += Mathf.Sin(p * Mathf.PI) * 0.14f;
            }

            // Long Attack / Thrust overlay
            if (thrustTimer > 0f)
            {
                thrustTimer -= Time.deltaTime;
                float p = 1f - (thrustTimer / thrustDuration);
                float lunge = Mathf.Sin(p * Mathf.PI);
                torsoPitch -= lunge * 16f;
                armSwing -= lunge * 58f;
                handAngle -= lunge * 35f;
                targetBodyPos.x += lunge * 0.22f;
            }

            // Hit Recoil overlay
            if (hitTimer > 0f)
            {
                hitTimer -= Time.deltaTime;
                float recoil = hitTimer / 0.18f;
                bodyPitch += recoil * 18f;
            }

            // Apply transforms smoothly
            bodyPivot.localPosition = Vector3.Lerp(bodyPivot.localPosition, targetBodyPos, 18f * Time.deltaTime);
            bodyPivot.localScale = Vector3.Lerp(bodyPivot.localScale, targetBodyScale, 14f * Time.deltaTime);
            bodyPivot.localRotation = Quaternion.Slerp(
                bodyPivot.localRotation,
                bodyBaseLocalRot * Quaternion.Euler(bodyRoll, bodyYaw, bodyPitch),
                18f * Time.deltaTime
            );

            if (legLeftPivot != null)
            {
                legLeftPivot.localRotation = Quaternion.Euler(0f, 0f, leftLegAngle);
            }
            if (legRightPivot != null)
            {
                legRightPivot.localRotation = Quaternion.Euler(0f, 0f, rightLegAngle);
            }
            if (torsoPivot != null)
            {
                torsoPivot.localRotation = Quaternion.Euler(0f, torsoYaw, torsoPitch);
            }
            if (headPivot != null)
            {
                float headLook = Mathf.Sin(Time.time * 1.4f) * 3.5f;
                headPivot.localRotation = Quaternion.Euler(0f, -torsoYaw * 0.45f + headLook, -bodyPitch * 0.35f);
            }
            if (armPivot != null)
            {
                armPivot.localRotation = Quaternion.Euler(0f, 0f, armSwing);
            }
            if (handWeaponPivot != null)
            {
                handWeaponPivot.localRotation = Quaternion.Euler(0f, handAngle, 0f);
            }

            UpdateHitFlash();
        }

        private void UpdateDeathPose()
        {
            deathProgress = Mathf.Min(1f, deathProgress + Time.deltaTime * 2.1f);
            float ease = 1f - Mathf.Pow(1f - deathProgress, 3f);
            bodyPivot.localRotation = bodyBaseLocalRot * Quaternion.Euler(0f, 0f, ease * 88f);
            Vector3 fallPos = bodyBaseLocalPos + new Vector3(0f, -ease * 0.18f, 0f);
            bodyPivot.localPosition = Vector3.Lerp(bodyPivot.localPosition, fallPos, 12f * Time.deltaTime);
        }

        private void UpdateHitFlash()
        {
            if (hitFlashTimer <= 0f || renderers == null) return;
            hitFlashTimer -= Time.deltaTime;
            bool clear = hitFlashTimer <= 0f;

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (clear)
                {
                    r.SetPropertyBlock(null);
                }
                else
                {
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor(BaseColorId, new Color(1.5f, 0.55f, 0.55f, 1f));
                    mpb.SetColor(EmissionColorId, new Color(0.75f, 0.12f, 0.12f, 1f));
                    r.SetPropertyBlock(mpb);
                }
            }
        }
    }
}
