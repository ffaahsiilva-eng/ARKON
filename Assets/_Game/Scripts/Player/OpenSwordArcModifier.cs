using UnityEngine;

namespace Survival2D.Player
{
    /// <summary>
    /// Post-Animator LateUpdate modifier for Humanoid rigs that lifts the hunched Mixamo torso
    /// and widens the RightUpperArm / RightLowerArm / RightHand sweep during sword slashes
    /// so attacks cleave in a wide, open horizontal arc instead of chopping downward.
    /// </summary>
    public class OpenSwordArcModifier : MonoBehaviour
    {
        [Header("Slash Arc Opening")]
        [SerializeField] private float slashDuration = 0.34f;
        [SerializeField] private float spineLiftDegrees = 20f;
        [SerializeField] private float armOpenOutDegrees = 26f;
        [SerializeField] private float armSweepYawDegrees = 32f;

        private Animator anim;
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
            if (anim == null) CacheBones();
            if (slashTimer <= 0f) return;

            slashTimer -= Time.deltaTime;
            float p = Mathf.Clamp01(1f - (slashTimer / slashDuration));
            float env = Mathf.Sin(p * Mathf.PI); // Smooth 0 -> 1 -> 0 over the slash
            float dir = slashFlip ? -1f : 1f;

            // Lift torso upright so he doesn't hunch down into the ground
            if (spine != null)
            {
                spine.Rotate(Vector3.right, -spineLiftDegrees * 0.6f * env, Space.Self);
            }
            if (chest != null)
            {
                chest.Rotate(Vector3.right, -spineLiftDegrees * 0.4f * env, Space.Self);
            }

            // Open right arm outward & sweep wider horizontally
            if (rightUpperArm != null)
            {
                float sweep = Mathf.Lerp(-1f, 1f, p) * armSweepYawDegrees * dir;
                rightUpperArm.localRotation *= Quaternion.Euler(-12f * env, sweep, -armOpenOutDegrees * env);
            }
            if (rightLowerArm != null)
            {
                rightLowerArm.localRotation *= Quaternion.Euler(0f, 0f, -15f * env);
            }
            if (rightHand != null)
            {
                rightHand.localRotation *= Quaternion.Euler(0f, 18f * dir * env, -20f * env);
            }
        }
    }
}
