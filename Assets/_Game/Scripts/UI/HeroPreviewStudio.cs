using UnityEngine;
using Survival2D.Player;

namespace Survival2D.UI
{
    /// <summary>
    /// Renders a live 3D preview of the actual in-game Player character (with Animator in UnscaledTime)
    /// and a 3D icon of the equipped sword into transparent ARGB32 RenderTextures.
    /// </summary>
    public class HeroPreviewStudio : MonoBehaviour
    {
        public RenderTexture HeroTexture { get; private set; }
        public RenderTexture SwordTexture { get; private set; }

        private GameObject stageRoot;
        private GameObject heroClone;
        private Transform heroSwordPivot;
        private Transform playerSwordPivot;
        private Animator cloneAnim;
        private HumanPoseHandler poseHandler;
        private HumanPose uprightPose;
        private int leftArmDownIdx = -1;
        private int rightArmDownIdx = -1;
        private int rightForearmStretchIdx = -1;
        private int leftForearmStretchIdx = -1;
        private Vector3 heroBaseCamOffset;
        private Vector3 heroCenterTarget;
        private float zoomFactor = 1f;

        private Camera heroCam;
        private Camera swordCam;
        private Transform swordShowcase;
        private GameObject swordIconClone;
        private Quaternion swordBaseLocalRot;
        private Vector3 swordCenterWorld;
        private bool isSwordHoverSpinning;

        public static HeroPreviewStudio Create(Vector3 stageOffset, int heroWidth = 512, int heroHeight = 768)
        {
            var go = new GameObject("HeroPreviewStudio");
            var studio = go.AddComponent<HeroPreviewStudio>();
            studio.Initialize(stageOffset, heroWidth, heroHeight);
            return studio;
        }

        private void Initialize(Vector3 stageOffset, int heroWidth, int heroHeight)
        {
            stageRoot = new GameObject("PreviewStageRoot");
            stageRoot.transform.SetParent(transform, false);
            stageRoot.transform.position = stageOffset;

            HeroTexture = new RenderTexture(heroWidth, heroHeight, 24, RenderTextureFormat.ARGB32);
            HeroTexture.Create();

            SwordTexture = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32);
            SwordTexture.Create();

            // Studio lighting
            var keyLightGo = new GameObject("StudioKeyLight");
            keyLightGo.transform.SetParent(stageRoot.transform, false);
            keyLightGo.transform.rotation = Quaternion.Euler(28f, 155f, 0f);
            var keyLight = keyLightGo.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.intensity = 0.55f;
            keyLight.color = new Color(1f, 0.94f, 0.86f);

            // Hero Camera (isolated far from main arena)
            var hCamGo = new GameObject("HeroPreviewCam");
            hCamGo.transform.SetParent(stageRoot.transform, false);
            heroCam = hCamGo.AddComponent<Camera>();
            heroCam.clearFlags = CameraClearFlags.SolidColor;
            heroCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            heroCam.nearClipPlane = 0.1f;
            heroCam.farClipPlane = 18f;
            heroCam.fieldOfView = 30f;
            heroCam.targetTexture = HeroTexture;

            // Sword Icon Camera
            var sCamGo = new GameObject("SwordPreviewCam");
            sCamGo.transform.SetParent(stageRoot.transform, false);
            swordCam = sCamGo.AddComponent<Camera>();
            swordCam.clearFlags = CameraClearFlags.SolidColor;
            swordCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            swordCam.nearClipPlane = 0.05f;
            swordCam.farClipPlane = 12f;
            swordCam.fieldOfView = 28f;
            swordCam.targetTexture = SwordTexture;
            swordCam.enabled = false; // Rendered on demand / once

            CloneFromPlayer();
        }

        public void CloneFromPlayer()
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;

            var playerAnim = player.GetComponentInChildren<Animator>(true);
            if (playerAnim == null) return;

            playerSwordPivot = FindSwordPivot(playerAnim.transform);

            if (heroClone != null) Destroy(heroClone);

            heroClone = Instantiate(playerAnim.gameObject, stageRoot.transform);
            heroClone.name = "HeroPreviewClone";
            heroClone.transform.localPosition = Vector3.zero;
            heroClone.transform.localRotation = Quaternion.identity;

            // Remove any physics/audio/occlusion/combat-pose components if present
            foreach (var col in heroClone.GetComponentsInChildren<Collider>(true)) Destroy(col);
            foreach (var rb in heroClone.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
            foreach (var occ in heroClone.GetComponentsInChildren<Survival2D.Core.CharacterOcclusionSilhouette>(true)) Destroy(occ);
            foreach (var arc in heroClone.GetComponentsInChildren<OpenSwordArcModifier>(true)) Destroy(arc);

            cloneAnim = heroClone.GetComponent<Animator>();
            if (cloneAnim != null)
            {
                cloneAnim.applyRootMotion = false;
                cloneAnim.updateMode = AnimatorUpdateMode.UnscaledTime;
                cloneAnim.SetFloat("Speed", 0f);
                if (cloneAnim.isHuman && cloneAnim.avatar != null)
                {
                    poseHandler = new HumanPoseHandler(cloneAnim.avatar, cloneAnim.transform);
                    poseHandler.GetHumanPose(ref uprightPose);
                    for (int i = 0; i < uprightPose.muscles.Length; i++)
                    {
                        uprightPose.muscles[i] = 0f;
                    }

                    string[] names = HumanTrait.MuscleName;
                    leftArmDownIdx = System.Array.IndexOf(names, "Left Arm Down-Up");
                    rightArmDownIdx = System.Array.IndexOf(names, "Right Arm Down-Up");
                    leftForearmStretchIdx = System.Array.IndexOf(names, "Left Forearm Stretch");
                    rightForearmStretchIdx = System.Array.IndexOf(names, "Right Forearm Stretch");

                    // Straighten legs & spine completely (+1.0 = fully straight for Stretch muscles!)
                    SetMuscle(names, "Left Lower Leg Stretch", 1.0f);
                    SetMuscle(names, "Right Lower Leg Stretch", 1.0f);
                    SetMuscle(names, "Left Upper Leg Front-Back", -0.22f);
                    SetMuscle(names, "Right Upper Leg Front-Back", -0.22f);
                    SetMuscle(names, "Left Upper Leg In-Out", -0.10f);
                    SetMuscle(names, "Right Upper Leg In-Out", -0.10f);
                    SetMuscle(names, "Left Foot Up-Down", 0.05f);
                    SetMuscle(names, "Right Foot Up-Down", 0.05f);
                    SetMuscle(names, "Spine Front-Back", 0.14f);
                    SetMuscle(names, "Chest Front-Back", 0.10f);
                    SetMuscle(names, "Neck Nod Down-Up", 0.05f);

                    if (leftArmDownIdx >= 0) uprightPose.muscles[leftArmDownIdx] = -0.62f;
                    if (rightArmDownIdx >= 0) uprightPose.muscles[rightArmDownIdx] = -0.54f;
                    if (leftForearmStretchIdx >= 0) uprightPose.muscles[leftForearmStretchIdx] = 0.85f;
                    if (rightForearmStretchIdx >= 0) uprightPose.muscles[rightForearmStretchIdx] = 0.72f;

                    cloneAnim.enabled = false;
                    poseHandler.SetHumanPose(ref uprightPose);
                }
            }

            heroSwordPivot = FindSwordPivot(heroClone.transform);
            if (playerSwordPivot != null && heroSwordPivot != null)
            {
                heroSwordPivot.gameObject.SetActive(playerSwordPivot.gameObject.activeSelf);
            }

            FrameHeroCamera();
            BuildSwordIconSnapshot();
        }

        private void FrameHeroCamera()
        {
            if (heroClone == null || heroCam == null) return;

            Bounds b = CalculateBounds(heroClone);
            Vector3 center = b.center;
            float height = Mathf.Max(1.4f, b.size.y);
            float dist = (height * 0.66f) / Mathf.Tan(heroCam.fieldOfView * 0.5f * Mathf.Deg2Rad);

            heroCenterTarget = center + new Vector3(-0.08f, 0.02f, 0f);
            heroBaseCamOffset = new Vector3(0f, 0.03f, dist);
            ApplyHeroCameraTransform();
        }

        public void AdjustZoom(float scrollDelta)
        {
            zoomFactor = Mathf.Clamp(zoomFactor - scrollDelta * 0.12f, 0.65f, 1.45f);
            ApplyHeroCameraTransform();
        }

        private void ApplyHeroCameraTransform()
        {
            if (heroCam == null) return;
            heroCam.transform.position = heroCenterTarget + heroBaseCamOffset * zoomFactor;
            heroCam.transform.LookAt(heroCenterTarget);
        }

        private void BuildSwordIconSnapshot()
        {
            if (heroSwordPivot == null || swordCam == null) return;

            if (swordShowcase != null) Destroy(swordShowcase.gameObject);

            var holder = new GameObject("SwordShowcase");
            holder.transform.SetParent(stageRoot.transform, false);
            holder.transform.localPosition = new Vector3(32f, 0f, 0f);
            swordShowcase = holder.transform;

            var swordMesh = heroSwordPivot.Find("HeroSwordMesh");
            GameObject src = swordMesh != null ? swordMesh.gameObject : heroSwordPivot.gameObject;
            swordIconClone = Instantiate(src, swordShowcase);
            swordIconClone.SetActive(true);
            swordIconClone.transform.localPosition = Vector3.zero;
            swordBaseLocalRot = Quaternion.Euler(0f, 0f, 170f);
            swordIconClone.transform.localRotation = swordBaseLocalRot;
            swordIconClone.transform.localScale = Vector3.one;

            // Ensure the broadest face of the blade faces the camera (+Z)
            Bounds testB = CalculateBounds(swordIconClone);
            if (testB.size.x < testB.size.z)
            {
                swordBaseLocalRot = Quaternion.Euler(0f, 90f, 170f);
                swordIconClone.transform.localRotation = swordBaseLocalRot;
            }

            Bounds sb = CalculateBounds(swordIconClone);
            swordCenterWorld = sb.center;
            float halfHeight = Mathf.Max(0.22f, sb.extents.y);
            float dist = (halfHeight * 0.80f) / Mathf.Tan(swordCam.fieldOfView * 0.5f * Mathf.Deg2Rad);

            swordCam.transform.position = sb.center + new Vector3(0f, 0f, dist);
            swordCam.transform.LookAt(sb.center);
            swordCam.Render();
        }

        public void SetSwordHoverSpin(bool hovering)
        {
            if (isSwordHoverSpinning == hovering) return;
            isSwordHoverSpinning = hovering;
            if (!hovering && swordIconClone != null && swordCam != null)
            {
                swordIconClone.transform.localPosition = Vector3.zero;
                swordIconClone.transform.localRotation = swordBaseLocalRot;
                swordCam.Render();
            }
        }

        private void Update()
        {
            if (isSwordHoverSpinning && swordIconClone != null && swordCam != null)
            {
                swordIconClone.transform.RotateAround(swordCenterWorld, Vector3.up, Time.unscaledDeltaTime * 55f);
                swordCam.Render();
            }
        }

        private void SetMuscle(string[] muscleNames, string muscleName, float value)
        {
            int idx = System.Array.IndexOf(muscleNames, muscleName);
            if (idx >= 0 && idx < uprightPose.muscles.Length)
            {
                uprightPose.muscles[idx] = value;
            }
        }

        private void LateUpdate()
        {
            if (heroClone == null || poseHandler == null) return;

            // Subtle breathing in a straight, upright standing pose
            float breath = Mathf.Sin(Time.unscaledTime * 2.2f) * 0.015f;
            if (leftArmDownIdx >= 0) uprightPose.muscles[leftArmDownIdx] = -0.62f + breath;
            if (rightArmDownIdx >= 0) uprightPose.muscles[rightArmDownIdx] = -0.54f + breath;
            poseHandler.SetHumanPose(ref uprightPose);
        }

        public void SetSwordEquipped(bool equipped)
        {
            if (playerSwordPivot != null)
            {
                playerSwordPivot.gameObject.SetActive(equipped);
            }
            if (heroSwordPivot != null)
            {
                heroSwordPivot.gameObject.SetActive(equipped);
            }
        }

        public bool IsSwordEquipped()
        {
            if (playerSwordPivot != null) return playerSwordPivot.gameObject.activeSelf;
            return true;
        }

        public void RotatePreview(float deltaYaw)
        {
            if (heroClone != null)
            {
                heroClone.transform.Rotate(Vector3.up, deltaYaw, Space.World);
            }
        }

        private static Transform FindSwordPivot(Transform root)
        {
            if (root == null) return null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "SwordAttachPivot") return t;
            }
            return null;
        }

        private static Bounds CalculateBounds(GameObject target)
        {
            var rends = target.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds total = new Bounds(target.transform.position, Vector3.one);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (!hasBounds) { total = rends[i].bounds; hasBounds = true; }
                else total.Encapsulate(rends[i].bounds);
            }
            return total;
        }

        private void OnDestroy()
        {
            if (HeroTexture != null)
            {
                HeroTexture.Release();
                Destroy(HeroTexture);
            }
            if (SwordTexture != null)
            {
                SwordTexture.Release();
                Destroy(SwordTexture);
            }
        }
    }
}
