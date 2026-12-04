using UnityEngine;

namespace Survival2D.Player
{
    /// <summary>
    /// Drives the 19-bone SkinnedMeshRenderer skeleton of Player_TripoSeg directly without Mixamo
    /// two-handed arm-crossing distortion, preserving the broad coat silhouette while animating
    /// legs, knees, torso, head, arms, and sword cleanly for Idle, Run, Dash, Slash, Thrust, Hit, and Death.
    /// </summary>
    public class SegmentedCharacterAnimator : MonoBehaviour
    {
        [Header("Skeleton Bone References")]
        [SerializeField] private Transform hipsBone;
        [SerializeField] private Transform spineBone;
        [SerializeField] private Transform chestBone;
        [SerializeField] private Transform headBone;

        [SerializeField] private Transform leftUpperArm;
        [SerializeField] private Transform leftLowerArm;
        [SerializeField] private Transform rightUpperArm;
        [SerializeField] private Transform rightLowerArm;
        [SerializeField] private Transform rightHand;

        [SerializeField] private Transform leftUpperLeg;
        [SerializeField] private Transform leftLowerLeg;
        [SerializeField] private Transform rightUpperLeg;
        [SerializeField] private Transform rightLowerLeg;

        [Header("Locomotion Tuning")]
        [SerializeField] private float runCycleSpeed = 12.5f;
        [SerializeField] private float legSwingAngle = 36f;
        [SerializeField] private float kneeBendAngle = 42f;
        [SerializeField] private float armSwingAngle = 22f;
        [SerializeField] private float strideHopHeight = 0.09f;
        [SerializeField] private float forwardLeanAngle = 11f;

        private Rigidbody parentRb;
        private Renderer[] renderers;
        private MaterialPropertyBlock mpb;

        private Vector3 hipsBaseLocalPos;
        private float walkPhase;
        private float runBlend;
        private float dashTimer;
        private float slashTimer;
        private float slashDuration = 0.28f;
        private bool slashFlip;
        private float thrustTimer;
        private float thrustDuration = 0.32f;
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
            if (hipsBone != null) hipsBaseLocalPos = hipsBone.localPosition;
        }

        public void SetSkeletonBones(
            Transform hips, Transform spine, Transform chest, Transform head,
            Transform lUpperArm, Transform lLowerArm,
            Transform rUpperArm, Transform rLowerArm, Transform rHand,
            Transform lUpperLeg, Transform lLowerLeg,
            Transform rUpperLeg, Transform rLowerLeg)
        {
            hipsBone = hips;
            spineBone = spine;
            chestBone = chest;
            headBone = head;
            leftUpperArm = lUpperArm;
            leftLowerArm = lLowerArm;
            rightUpperArm = rUpperArm;
            rightLowerArm = rLowerArm;
            rightHand = rHand;
            leftUpperLeg = lUpperLeg;
            leftLowerLeg = lLowerLeg;
            rightUpperLeg = rUpperLeg;
            rightLowerLeg = rLowerLeg;

            if (hipsBone != null) hipsBaseLocalPos = hipsBone.localPosition;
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

        public void Revive()
        {
            isDead = false;
            deathProgress = 0f;
        }

        private void LateUpdate()
        {
            if (hipsBone == null) return;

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
            runBlend = Mathf.Lerp(runBlend, isMoving ? 1f : 0f, 14f * Time.deltaTime);

            if (isMoving)
            {
                walkPhase += Time.deltaTime * runCycleSpeed * Mathf.Lerp(0.75f, 1.25f, speedNorm);
            }

            float sinW = Mathf.Sin(walkPhase);
            float cosW = Mathf.Cos(walkPhase);
            float bounce = Mathf.Abs(cosW);

            // In +Z forward, +Y up, +X right space:
            // Positive X-rotation tilts forward / swings leg back; Negative X-rotation swings leg/arm forward!
            Vector3 hipsPos = hipsBaseLocalPos;
            float hipsPitch = 0f;
            float hipsYaw = 0f;
            float spinePitch = 0f;
            float chestYaw = 0f;

            float lLegX = 0f, lKneeX = 0f;
            float rLegX = 0f, rKneeX = 0f;
            float lArmX = 0f, lElbowX = 0f;
            float rArmX = -10f, rArmY = 0f, rArmZ = 0f;
            float rElbowX = -18f, rHandX = 0f, rHandY = 0f, rHandZ = 0f;

            if (runBlend > 0.01f)
            {
                hipsPos.y += bounce * strideHopHeight * runBlend * Mathf.Max(0.4f, speedNorm);
                hipsPitch += forwardLeanAngle * runBlend * Mathf.Max(0.45f, speedNorm);

                // Opposite leg swing (-X = forward, +X = back)
                lLegX = -sinW * legSwingAngle * runBlend;
                rLegX = sinW * legSwingAngle * runBlend;

                // Knee bends backward (+X) when leg swings forward or lifts
                lKneeX = Mathf.Max(0f, sinW * 0.7f + 0.3f) * kneeBendAngle * runBlend;
                rKneeX = Mathf.Max(0f, -sinW * 0.7f + 0.3f) * kneeBendAngle * runBlend;

                // Arms counter-swing naturally at sides (never crossing into the coat!)
                lArmX = sinW * armSwingAngle * runBlend;
                lElbowX = -14f * runBlend;
                rArmX = Mathf.Lerp(rArmX, -sinW * armSwingAngle * 0.8f, runBlend);
                chestYaw = -sinW * 7f * runBlend;
            }
            else
            {
                float breath = Mathf.Sin(Time.time * 2.5f);
                hipsPos.y += breath * 0.014f;
                spinePitch = breath * 1.5f;
                rArmX = -12f + breath * 2.5f;
                rElbowX = -20f;
            }

            // Dash / Slide
            if (dashTimer > 0f)
            {
                dashTimer -= Time.deltaTime;
                hipsPos.y -= 0.14f;
                hipsPitch += 24f;
                lLegX = -38f; lKneeX = 28f;
                rLegX = 32f;  rKneeX = 38f;
                lArmX = 28f;
                rArmX = 30f;
            }

            // Slash Attack (Clean one-handed horizontal/diagonal cleave)
            if (slashTimer > 0f)
            {
                slashTimer -= Time.deltaTime;
                float p = Mathf.Clamp01(1f - (slashTimer / slashDuration));
                float dir = slashFlip ? -1f : 1f;
                float sweep;
                if (p < 0.22f) sweep = Mathf.Lerp(0f, -1f, p / 0.22f);
                else if (p < 0.65f)
                {
                    float s = (p - 0.22f) / 0.43f;
                    sweep = Mathf.Lerp(-1f, 1.15f, s * s * (3f - 2f * s));
                }
                else sweep = Mathf.Lerp(1.15f, 0f, (p - 0.65f) / 0.35f);

                float env = Mathf.Sin(p * Mathf.PI);
                hipsYaw += sweep * 18f * dir;
                chestYaw += sweep * 26f * dir;
                hipsPitch += env * 10f;

                // Swing right arm outward & across front without clipping chest
                rArmX = Mathf.Lerp(rArmX, -48f, env);
                rArmY = -sweep * 48f * dir;
                rArmZ = env * -18f; // Lift arm slightly out from side
                rElbowX = -15f;
                rHandY = -sweep * 32f * dir;
                rHandZ = env * 65f * dir; // Tilt blade flat for horizontal cleave
            }

            // Long Attack / Thrust
            if (thrustTimer > 0f)
            {
                thrustTimer -= Time.deltaTime;
                float p = Mathf.Clamp01(1f - (thrustTimer / thrustDuration));
                float env = p < 0.20f
                    ? Mathf.Lerp(0f, -0.35f, p / 0.20f)
                    : (p < 0.58f
                        ? Mathf.Lerp(-0.35f, 1f, 1f - Mathf.Pow(1f - (p - 0.20f) / 0.38f, 3f))
                        : Mathf.Lerp(1f, 0f, (p - 0.58f) / 0.42f));

                float fwd = Mathf.Max(0f, env);
                hipsPitch += fwd * 14f;
                hipsPos.z += fwd * 0.16f;
                rArmX = -env * 68f;
                rArmZ = -fwd * 10f;
                rElbowX = -fwd * 8f;
                rHandX = fwd * 22f; // Point blade straight forward along +Z
            }

            // Hit Recoil
            if (hitTimer > 0f)
            {
                hitTimer -= Time.deltaTime;
                hipsPitch -= (hitTimer / 0.18f) * 18f;
            }

            // Apply bone transforms cleanly
            hipsBone.localPosition = Vector3.Lerp(hipsBone.localPosition, hipsPos, 18f * Time.deltaTime);
            hipsBone.localRotation = Quaternion.Slerp(hipsBone.localRotation, Quaternion.Euler(hipsPitch, hipsYaw, 0f), 18f * Time.deltaTime);

            if (spineBone != null) spineBone.localRotation = Quaternion.Euler(spinePitch, 0f, 0f);
            if (chestBone != null) chestBone.localRotation = Quaternion.Euler(0f, chestYaw, 0f);
            if (headBone != null) headBone.localRotation = Quaternion.Euler(-hipsPitch * 0.4f, -chestYaw * 0.5f, 0f);

            if (leftUpperLeg != null) leftUpperLeg.localRotation = Quaternion.Euler(lLegX, 0f, 0f);
            if (leftLowerLeg != null) leftLowerLeg.localRotation = Quaternion.Euler(lKneeX, 0f, 0f);
            if (rightUpperLeg != null) rightUpperLeg.localRotation = Quaternion.Euler(rLegX, 0f, 0f);
            if (rightLowerLeg != null) rightLowerLeg.localRotation = Quaternion.Euler(rKneeX, 0f, 0f);

            if (leftUpperArm != null) leftUpperArm.localRotation = Quaternion.Euler(lArmX, 0f, 0f);
            if (leftLowerArm != null) leftLowerArm.localRotation = Quaternion.Euler(lElbowX, 0f, 0f);

            if (rightUpperArm != null) rightUpperArm.localRotation = Quaternion.Euler(rArmX, rArmY, rArmZ);
            if (rightLowerArm != null) rightLowerArm.localRotation = Quaternion.Euler(rElbowX, 0f, 0f);
            if (rightHand != null) rightHand.localRotation = Quaternion.Euler(rHandX, rHandY, rHandZ);

            UpdateHitFlash();
        }

        private void UpdateDeathPose()
        {
            deathProgress = Mathf.Min(1f, deathProgress + Time.deltaTime * 2.2f);
            float ease = 1f - Mathf.Pow(1f - deathProgress, 3f);
            hipsBone.localRotation = Quaternion.Euler(-ease * 86f, 0f, 0f);
            hipsBone.localPosition = Vector3.Lerp(hipsBone.localPosition, hipsBaseLocalPos + new Vector3(0f, -ease * 0.95f, 0f), 12f * Time.deltaTime);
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
                if (clear) r.SetPropertyBlock(null);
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
