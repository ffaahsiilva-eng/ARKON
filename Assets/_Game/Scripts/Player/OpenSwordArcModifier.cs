using UnityEngine;

namespace Survival2D.Player
{
    /// <summary>
    /// Post-Animator LateUpdate modifier for Humanoid rigs that uses the Player root's world axes
    /// (right, up, forward) to lift the hunched Mixamo torso upright and open the right arm/sword
    /// into a wide, high horizontal arc instead of chopping downward.
    /// </summary>
    public class OpenSwordArcModifier : MonoBehaviour
    {
        [Header("Slash Arc Opening")]
        [SerializeField] private float slashDuration = 0.34f;
        [SerializeField] private float spineLiftDegrees = 32f;
        [SerializeField] private float armOpenOutDegrees = 38f;
        [SerializeField] private float armSweepYawDegrees = 48f;

        private Animator anim;
        private Transform playerRoot;
        private Transform spine;
        private Transform chest;
        private Transform rightUpperArm;
        private Transform rightLowerArm;
        private Transform rightHand;

        private float slashTimer;
        private bool slashFlip;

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

        private void LateUpdate()
        {
            if (anim == null || playerRoot == null) CacheBones();
            if (slashTimer <= 0f || playerRoot == null) return;

            slashTimer -= Time.deltaTime;
            float p = Mathf.Clamp01(1f - (slashTimer / slashDuration));
            float env = Mathf.Sin(p * Mathf.PI); // Smooth 0 -> 1 -> 0 over the slash
            float dir = slashFlip ? -1f : 1f;

            Vector3 pRight = playerRoot.right;
            Vector3 pUp = playerRoot.up;
            Vector3 pFwd = playerRoot.forward;

            // 1. Lift torso upright around Player's Right axis so he never hunches down
            if (spine != null)
            {
                spine.Rotate(pRight, -spineLiftDegrees * 0.6f * env, Space.World);
            }
            if (chest != null)
            {
                chest.Rotate(pRight, -spineLiftDegrees * 0.4f * env, Space.World);
            }

            // 2. Open Right Arm outward (around Forward) and sweep wide horizontally (around Up)
            if (rightUpperArm != null)
            {
                float sweep = Mathf.Lerp(-1f, 1f, p) * armSweepYawDegrees * dir;
                rightUpperArm.Rotate(pFwd, -armOpenOutDegrees * env, Space.World);
                rightUpperArm.Rotate(pUp, sweep, Space.World);
                rightUpperArm.Rotate(pRight, -14f * env, Space.World);
            }

            if (rightLowerArm != null)
            {
                rightLowerArm.Rotate(pFwd, -16f * env, Space.World);
            }

            // 3. Keep sword tip high and level through the arc
            if (rightHand != null)
            {
                rightHand.Rotate(pFwd, -24f * env, Space.World);
                rightHand.Rotate(pUp, 18f * dir * env, Space.World);
            }
        }
    }
}
