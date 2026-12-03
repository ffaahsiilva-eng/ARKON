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
        [SerializeField] private float idleSpineLiftDegrees = 0f;
        [SerializeField] private float idleHandLiftDegrees = 18f;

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
        private Transform swordPivot;
        private Vector3 localBladeDir = Vector3.down;
        private Vector3 localGripInPivot = Vector3.zero;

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

            CacheSwordPivot();
        }

        private void CacheSwordPivot()
        {
            swordPivot = null;
            if (rightHand != null)
            {
                swordPivot = rightHand.Find("SwordAttachPivot");
            }
            if (swordPivot == null)
            {
                foreach (Transform t in GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "SwordAttachPivot")
                    {
                        swordPivot = t;
                        break;
                    }
                }
            }

            if (swordPivot == null) return;

            var mf = swordPivot.GetComponentInChildren<MeshFilter>(true);
            if (mf == null || mf.sharedMesh == null) return;

            Vector3[] verts = mf.sharedMesh.vertices;
            if (verts == null || verts.Length == 0) return;

            float minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < verts.Length; i++)
            {
                if (verts[i].y < minY) minY = verts[i].y;
                if (verts[i].y > maxY) maxY = verts[i].y;
            }

            float height = Mathf.Max(0.01f, maxY - minY);
            float gripLow = maxY - height * 0.22f;
            float gripHigh = maxY - height * 0.06f;
            float tipCut = minY + height * 0.12f;

            Vector3 gripSum = Vector3.zero; int gripCount = 0;
            Vector3 tipSum = Vector3.zero; int tipCount = 0;
            for (int i = 0; i < verts.Length; i++)
            {
                if (verts[i].y >= gripLow && verts[i].y <= gripHigh) { gripSum += verts[i]; gripCount++; }
                else if (verts[i].y <= tipCut) { tipSum += verts[i]; tipCount++; }
            }

            Vector3 gripMesh = gripCount > 0 ? gripSum / gripCount : new Vector3(0f, maxY - height * 0.14f, 0f);
            Vector3 tipMesh = tipCount > 0 ? tipSum / tipCount : new Vector3(0f, minY, 0f);

            // Convert from mesh local space into swordPivot local space
            Matrix4x4 meshToPivot = swordPivot.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            Vector3 gripPivot = meshToPivot.MultiplyPoint3x4(gripMesh);
            Vector3 tipPivot = meshToPivot.MultiplyPoint3x4(tipMesh);
            Vector3 bladeVec = tipPivot - gripPivot;

            localGripInPivot = gripPivot;
            if (bladeVec.sqrMagnitude > 0.0001f)
            {
                localBladeDir = bladeVec.normalized;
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
            if (!Survival2D.UI.ArkonInventoryWindow.IsSwordEquipped) return;
            if (anim == null || playerRoot == null) CacheBones();
            if (playerRoot == null) return;

            Vector3 pRight = playerRoot.right;
            Vector3 pUp = playerRoot.up;
            Vector3 pFwd = playerRoot.forward;

            if (Survival2D.Core.SafeZone.IsInsideSafePlaza(playerRoot.position, -0.15f))
            {
                slashTimer = 0f;
                thrustTimer = 0f;
                SheatheSwordOnBack(pRight, pUp, pFwd);
                return;
            }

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

                // 3. Keep hand & sword lifted and aimed along the horizontal slash arc
                if (rightHand != null)
                {
                    rightHand.Rotate(pRight, -52f * env, Space.World);
                    rightHand.Rotate(pFwd, -24f * env, Space.World);
                }

                Vector3 slashBladeDir = (Quaternion.AngleAxis(theta, pUp) * pFwd + pUp * 0.10f).normalized;
                AimSwordBlade(slashBladeDir);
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

                AimSwordBlade((pFwd * 0.96f + pUp * 0.16f).normalized);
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

                Vector3 guardBladeDir = (pFwd * 0.88f + pUp * 0.42f + pRight * 0.20f).normalized;
                AimSwordBlade(guardBladeDir);
            }
        }

        private void SheatheSwordOnBack(Vector3 pRight, Vector3 pUp, Vector3 pFwd)
        {
            if (swordPivot == null) return;
            Transform backAnchor = chest != null ? chest : spine;
            if (backAnchor == null) return;

            Vector3 backBladeDir = (-pUp * 0.82f - pRight * 0.52f - pFwd * 0.18f).normalized;
            Vector3 currentWorldDir = swordPivot.TransformDirection(localBladeDir).normalized;
            if (currentWorldDir.sqrMagnitude > 0.001f)
            {
                swordPivot.rotation = Quaternion.FromToRotation(currentWorldDir, backBladeDir) * swordPivot.rotation;
            }

            Vector3 hiltBackPos = backAnchor.position - pFwd * 0.18f + pUp * 0.18f + pRight * 0.14f;
            swordPivot.position = hiltBackPos - swordPivot.TransformVector(localGripInPivot);
        }

        private void AimSwordBlade(Vector3 desiredWorldDir)
        {
            if (swordPivot == null || rightHand == null || desiredWorldDir.sqrMagnitude < 0.001f) return;

            Vector3 currentWorldDir = swordPivot.TransformDirection(localBladeDir).normalized;
            if (currentWorldDir.sqrMagnitude > 0.001f)
            {
                swordPivot.rotation = Quaternion.FromToRotation(currentWorldDir, desiredWorldDir) * swordPivot.rotation;
                swordPivot.position = rightHand.position - swordPivot.TransformVector(localGripInPivot);
            }
        }

        public void CancelAttack()
        {
            slashTimer = 0f;
            thrustTimer = 0f;
        }

        public void SetCustomSwordAxis(Transform customPivot, Vector3 gripLocalInPivot, Vector3 bladeDirLocalInPivot)
        {
            swordPivot = customPivot;
            localGripInPivot = gripLocalInPivot;
            localBladeDir = bladeDirLocalInPivot.sqrMagnitude > 0.001f ? bladeDirLocalInPivot.normalized : Vector3.down;
        }
    }
}
