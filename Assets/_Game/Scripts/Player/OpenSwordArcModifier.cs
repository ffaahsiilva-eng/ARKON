using UnityEngine;

namespace Survival2D.Player
{
    /// <summary>
    /// Post-Animator LateUpdate modifier for Humanoid rigs that keeps the Paladin upright,
    /// holds the sword upward/forward in guard, and widens/lifts the sword arm during Slash
    /// and Thrust attacks so strikes cleave in a wide, open horizontal arc instead of downward.
    /// </summary>
    public class OpenSwordArcModifier : MonoBehaviour
    {
        [Header("Guard & Posture")]
        [SerializeField] private float idleSpineLiftDegrees = 14f;
        [SerializeField] private float idleHandLiftDegrees = 34f;

        [Header("Slash Arc Opening")]
        [SerializeField] private float slashDuration = 0.34f;
        [SerializeField] private float slashSpineLiftDegrees = 38f;
        [SerializeField] private float armOpenOutDegrees = 44f;
        [SerializeField] private float armSweepYawDegrees = 58f;
        [SerializeField] private float slashHandLiftDegrees = 52f;

        [Header("Thrust Opening")]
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

                // Lift torso upright so he never hunches downward
                if (spine != null) spine.Rotate(pRight, -slashSpineLiftDegrees * 0.6f * env, Space.World);
                if (chest != null) chest.Rotate(pRight, -slashSpineLiftDegrees * 0.4f * env, Space.World);

                // Open right arm outward and sweep in a wide horizontal arc
                if (rightUpperArm != null)
                {
                    float sweep = Mathf.Lerp(-1f, 1f, p) * armSweepYawDegrees * dir;
                    rightUpperArm.Rotate(pFwd, -armOpenOutDegrees * env, Space.World);
                    rightUpperArm.Rotate(pUp, sweep, Space.World);
                    rightUpperArm.Rotate(pRight, -24f * env, Space.World);
                }

                if (rightLowerArm != null)
                {
                    rightLowerArm.Rotate(pFwd, -20f * env, Space.World);
                }

                // Keep sword blade lifted and horizontal through the entire cleave
                if (rightHand != null)
                {
                    rightHand.Rotate(pRight, -(idleHandLiftDegrees + slashHandLiftDegrees * env), Space.World);
                    rightHand.Rotate(pFwd, -(14f + 26f * env), Space.World);
                    rightHand.Rotate(pUp, 22f * dir * env, Space.World);
                }
            }
            else if (thrustTimer > 0f)
            {
                thrustTimer -= Time.deltaTime;
                float p = Mathf.Clamp01(1f - (thrustTimer / thrustDuration));
                float env = Mathf.Sin(p * Mathf.PI);

                if (spine != null) spine.Rotate(pRight, -22f * env, Space.World);
                if (rightUpperArm != null)
                {
                    rightUpperArm.Rotate(pRight, -28f * env, Space.World);
                    rightUpperArm.Rotate(pFwd, -18f * env, Space.World);
                }
                if (rightHand != null)
                {
                    rightHand.Rotate(pRight, -(idleHandLiftDegrees + 24f * env), Space.World);
                    rightHand.Rotate(pFwd, -14f, Space.World);
                }
            }
            else
            {
                // Heroic Idle/Run posture: keep torso less hunched & sword held forward-and-up
                if (spine != null) spine.Rotate(pRight, -idleSpineLiftDegrees, Space.World);
                if (rightHand != null)
                {
                    rightHand.Rotate(pRight, -idleHandLiftDegrees, Space.World);
                    rightHand.Rotate(pFwd, -14f, Space.World);
                }
            }
        }
    }
}
