using UnityEngine;

namespace Survival2D.Player
{
    /// <summary>
    /// Post-Animator LateUpdate modifier for Humanoid rigs that keeps the Paladin upright
    /// and overrides Mixamo's downward chop with a wide, chest-height horizontal sword cleave.
    /// </summary>
    public class OpenSwordArcModifier : MonoBehaviour
    {
        [Header("Posture & Guard")]
        [SerializeField] private float idleSpineLiftDegrees = 18f;
        [SerializeField] private float idleHandLiftDegrees = 36f;

        [Header("Wide Horizontal Slash")]
        [SerializeField] private float slashDuration = 0.34f;
        [SerializeField] private float slashStartAngle = 78f;
        [SerializeField] private float slashEndAngle = -78f;

        [Header("Thrust")]
        [SerializeField] private float thrustDuration = 0.34f;

        private Animator anim;
        private Transform playerRoot;
        private Transform spine;
        private Transform chest;
        private Transform rightUpperArm;
        private Transform rightLowerArm;
        private Transform rightHand;

        private float slashTimer;
        private bool slashFlip;
        private float thrustTimer;

        private void Awake()
        {
            CacheBones();
        }

        public void CacheBones()
        {
            playerRoot = transform.parent != null ? transform.parent : transform;
            if (anim == null) anim = GetComponent<Animator>();
            if (anim != null && anim.isHuman)
            {
                spine = anim.GetBoneTransform(HumanBodyBones.Spine);
                chest = anim.GetBoneTransform(HumanBodyBones.Chest);
                rightUpperArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                rightLowerArm = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                rightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            }
        }

        public void TriggerSlash(bool flip)
        {
            slashFlip = flip;
            slashTimer = slashDuration;
        }

        public void TriggerThrust()
        {
            thrustTimer = thrustDuration;
        }

        private void LateUpdate()
        {
            if (anim == null || playerRoot == null) CacheBones();
            if (playerRoot == null) return;

            Vector3 pRight = playerRoot.right;
            Vector3 pUp = playerRoot.up;
            Vector3 pFwd = playerRoot.forward;

            if (slashTimer > 0f)
            {
                slashTimer -= Time.deltaTime;
                float p = Mathf.Clamp01(1f - (slashTimer / slashDuration));
                float env = Mathf.Sin(p * Mathf.PI);
                float dir = slashFlip ? -1f : 1f;

                // Smooth ease across the horizontal arc
                float smoothP = p * p * (3f - 2f * p);
                float theta = Mathf.Lerp(slashStartAngle * dir, slashEndAngle * dir, smoothP);

                // 1. Keep torso upright & twist slightly into the horizontal cleave
                if (spine != null)
                {
                    spine.Rotate(pRight, -28f * env, Space.World);
                    spine.Rotate(pUp, theta * 0.25f * env, Space.World);
                }
                if (chest != null)
                {
                    chest.Rotate(pRight, -14f * env, Space.World);
                    chest.Rotate(pUp, theta * 0.25f * env, Space.World);
                }

                // 2. Aim RightUpperArm & RightLowerArm horizontally at shoulder height (never downward!)
                Vector3 desiredArmDir = (Quaternion.AngleAxis(theta, pUp) * pFwd + pUp * 0.14f).normalized;
                if (rightUpperArm != null && rightLowerArm != null)
                {
                    Vector3 curUpperDir = (rightLowerArm.position - rightUpperArm.position).normalized;
                    if (curUpperDir.sqrMagnitude > 0.001f)
                    {
                        Quaternion targetRot = Quaternion.FromToRotation(curUpperDir, desiredArmDir) * rightUpperArm.rotation;
                        rightUpperArm.rotation = Quaternion.Slerp(rightUpperArm.rotation, targetRot, Mathf.Clamp01(env * 1.4f));
                    }
                }

                Vector3 desiredForearmDir = (Quaternion.AngleAxis(theta - 12f * dir, pUp) * pFwd + pUp * 0.20f).normalized;
                if (rightLowerArm != null && rightHand != null)
                {
                    Vector3 curLowerDir = (rightHand.position - rightLowerArm.position).normalized;
                    if (curLowerDir.sqrMagnitude > 0.001f)
                    {
                        Quaternion targetRot = Quaternion.FromToRotation(curLowerDir, desiredForearmDir) * rightLowerArm.rotation;
                        rightLowerArm.rotation = Quaternion.Slerp(rightLowerArm.rotation, targetRot, Mathf.Clamp01(env * 1.4f));
                    }
                }

                // 3. Keep hand & sword lifted and open horizontally
                if (rightHand != null)
                {
                    rightHand.Rotate(pRight, -52f * env, Space.World);
                    rightHand.Rotate(pFwd, -24f * env, Space.World);
                }
            }
            else if (thrustTimer > 0f)
            {
                thrustTimer -= Time.deltaTime;
                float p = Mathf.Clamp01(1f - (thrustTimer / thrustDuration));
                float env = Mathf.Sin(p * Mathf.PI);

                if (spine != null) spine.Rotate(pRight, -24f * env, Space.World);

                Vector3 desiredThrustDir = (pFwd + pUp * 0.12f).normalized;
                if (rightUpperArm != null && rightLowerArm != null)
                {
                    Vector3 curUpperDir = (rightLowerArm.position - rightUpperArm.position).normalized;
                    if (curUpperDir.sqrMagnitude > 0.001f)
                    {
                        Quaternion targetRot = Quaternion.FromToRotation(curUpperDir, desiredThrustDir) * rightUpperArm.rotation;
                        rightUpperArm.rotation = Quaternion.Slerp(rightUpperArm.rotation, targetRot, Mathf.Clamp01(env * 1.4f));
                    }
                }
                if (rightHand != null)
                {
                    rightHand.Rotate(pRight, -45f * env, Space.World);
                }
            }
            else
            {
                // Upright Idle/Run guard posture with sword held forward & up
                if (spine != null) spine.Rotate(pRight, -idleSpineLiftDegrees, Space.World);
                if (rightHand != null)
                {
                    rightHand.Rotate(pRight, -idleHandLiftDegrees, Space.World);
                    rightHand.Rotate(pFwd, -16f, Space.World);
                }
            }
        }
    }
}
