using UnityEngine;

namespace Survival2D.Enemies
{
    /// <summary>
    /// Procedural 3D animation controller for static sculpted character and monster meshes.
    /// Drives idle breathing, energetic running/walk cycles (transform + vertex leg/arm stride),
    /// forward lunge attacks, and hit recoil + flash.
    /// </summary>
    public class MonsterProceduralAnimator : MonoBehaviour
    {
        [Header("Orientation")]
        [SerializeField] private float modelYawOffset = 0f;

        [Header("Vertex Leg/Arm Run Animation")]
        [SerializeField] private bool enableVertexRunAnim = false;
        [SerializeField] private float runStrideFrequency = 14f;

        [Header("Walk / Run Cycle")]
        [SerializeField] private float walkCycleSpeed = 12f;
        [SerializeField] private float strideHopHeight = 0.14f;
        [SerializeField] private float waddleAngle = 7f;
        [SerializeField] private float strideYawSwing = 7f;
        [SerializeField] private float forwardLeanAngle = 14f;

        [Header("Idle Breathing")]
        [SerializeField] private float breathSpeed = 2.8f;
        [SerializeField] private float breathScaleAmount = 0.035f;
        [SerializeField] private float idleSwayAngle = 2.0f;

        [Header("Attack & Hit")]
        [SerializeField] private float attackDuration = 0.36f;
        [SerializeField] private float lungeDistance = 0.55f;
        [SerializeField] private float hitRecoilDuration = 0.20f;

        private Rigidbody parentRb;
        private Renderer[] childRenderers;
        private MaterialPropertyBlock mpb;

        private Vector3 baseLocalPos;
        private Vector3 baseLocalScale = Vector3.one;
        private float walkPhase;
        private float runWeight;
        private float attackTimer;
        private float hitTimer;
        private float hitFlashTimer;
        private float hitSideSign = 1f;
        private float meshMinY = -0.5f;
        private float meshHeight = 1.0f;

        private static readonly int AnimParamsId    = Shader.PropertyToID("_AnimParams");
        private static readonly int BaseColorId     = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            parentRb = GetComponentInParent<Rigidbody>();
            childRenderers = GetComponentsInChildren<Renderer>(true);
            mpb = new MaterialPropertyBlock();
            baseLocalPos = transform.localPosition;
            baseLocalScale = transform.localScale;
            walkPhase = Random.Range(0f, Mathf.PI * 2f);

            var mf = GetComponentInChildren<MeshFilter>(true);
            if (mf != null && mf.sharedMesh != null)
            {
                meshMinY = mf.sharedMesh.bounds.min.y;
                meshHeight = Mathf.Max(0.01f, mf.sharedMesh.bounds.size.y);
            }
        }

        private void LateUpdate()
        {
            float speed = 0f;
            if (parentRb != null)
            {
                Vector3 v = parentRb.linearVelocity;
                speed = Mathf.Sqrt(v.x * v.x + v.z * v.z);
            }

            float targetRun = speed > 0.35f ? Mathf.Clamp01(speed / 5.5f) : 0f;
            runWeight = Mathf.Lerp(runWeight, targetRun, 14f * Time.deltaTime);

            Vector3 targetPos = baseLocalPos;
            Vector3 targetScale = baseLocalScale;
            float pitch = 0f;
            float yaw = modelYawOffset;
            float roll = 0f;

            // 1. Locomotion (Run / Walk vs Idle)
            if (speed > 0.25f)
            {
                float speedNorm = Mathf.Clamp01(speed / 4.5f);
                float freq = enableVertexRunAnim ? runStrideFrequency : walkCycleSpeed;
                walkPhase += Time.deltaTime * freq * Mathf.Lerp(0.8f, 1.35f, speedNorm);

                float sinW = Mathf.Sin(walkPhase);
                // 2x frequency vertical bounce for crisp footfalls on both left & right steps
                float stepBounce = Mathf.Abs(Mathf.Cos(walkPhase));

                targetPos.y += stepBounce * strideHopHeight * Mathf.Max(0.35f, speedNorm);
                pitch += forwardLeanAngle * Mathf.Max(0.4f, speedNorm) + stepBounce * 3.5f;
                roll  += sinW * waddleAngle * speedNorm;
                yaw   += sinW * strideYawSwing * speedNorm;

                float squash = 1f - stepBounce * 0.045f;
                targetScale = new Vector3(
                    baseLocalScale.x * (1f + (1f - squash) * 0.5f),
                    baseLocalScale.y * squash,
                    baseLocalScale.z * (1f + (1f - squash) * 0.5f)
                );
            }
            else
            {
                float b = Mathf.Sin(Time.time * breathSpeed + walkPhase);
                float sy = 1f + b * breathScaleAmount;
                float sxz = 1f - b * (breathScaleAmount * 0.5f);
                targetScale = new Vector3(baseLocalScale.x * sxz, baseLocalScale.y * sy, baseLocalScale.z * sxz);
                roll += Mathf.Sin(Time.time * (breathSpeed * 0.5f) + walkPhase) * idleSwayAngle;
            }

            // 2. Attack Lunge Overlay
            if (attackTimer > 0f)
            {
                attackTimer -= Time.deltaTime;
                float progress = 1f - Mathf.Clamp01(attackTimer / attackDuration);

                if (progress < 0.25f)
                {
                    float t = progress / 0.25f;
                    pitch -= Mathf.Sin(t * Mathf.PI * 0.5f) * 14f;
                    targetPos.z -= t * 0.18f;
                }
                else if (progress < 0.65f)
                {
                    float t = (progress - 0.25f) / 0.40f;
                    float lungeCurve = Mathf.Sin(t * Mathf.PI);
                    targetPos.z += lungeCurve * lungeDistance;
                    targetPos.y += lungeCurve * 0.18f;
                    pitch += lungeCurve * 24f;
                    targetScale = new Vector3(baseLocalScale.x * 0.94f, baseLocalScale.y * 0.96f, baseLocalScale.z * 1.12f);
                }
                else
                {
                    float t = (progress - 0.65f) / 0.35f;
                    pitch += Mathf.Lerp(8f, 0f, t);
                }
            }

            // 3. Hit Recoil Overlay
            if (hitTimer > 0f)
            {
                hitTimer -= Time.deltaTime;
                float t = Mathf.Clamp01(hitTimer / hitRecoilDuration);
                pitch -= t * 20f;
                roll += hitSideSign * t * 14f;
                targetScale = new Vector3(baseLocalScale.x * (1f + t * 0.12f), baseLocalScale.y * (1f - t * 0.16f), baseLocalScale.z * (1f + t * 0.12f));
            }

            transform.localPosition = Vector3.Lerp(transform.localPosition, targetPos, 18f * Time.deltaTime);
            transform.localScale = Vector3.Lerp(transform.localScale, targetScale, 16f * Time.deltaTime);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.Euler(pitch, yaw, roll), 18f * Time.deltaTime);

            UpdateShaderProperties();
        }

        private void UpdateShaderProperties()
        {
            if (childRenderers == null || childRenderers.Length == 0) return;

            bool flashing = hitFlashTimer > 0f;
            if (flashing) hitFlashTimer -= Time.deltaTime;

            if (!enableVertexRunAnim && !flashing) return;

            for (int i = 0; i < childRenderers.Length; i++)
            {
                var r = childRenderers[i];
                if (r == null) continue;

                if (flashing)
                {
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor(BaseColorId, new Color(1f, 0.35f, 0.35f, 1f));
                    mpb.SetColor(EmissionColorId, new Color(0.75f, 0.1f, 0.1f, 1f));
                    if (enableVertexRunAnim)
                    {
                        mpb.SetVector(AnimParamsId, new Vector4(walkPhase, runWeight, meshMinY, meshHeight));
                    }
                    r.SetPropertyBlock(mpb);
                }
                else if (enableVertexRunAnim)
                {
                    r.GetPropertyBlock(mpb);
                    // Restore material base color if flash just ended
                    if (r.sharedMaterial != null && r.sharedMaterial.HasProperty(BaseColorId))
                    {
                        mpb.SetColor(BaseColorId, r.sharedMaterial.GetColor(BaseColorId));
                    }
                    mpb.SetColor(EmissionColorId, Color.black);
                    mpb.SetVector(AnimParamsId, new Vector4(walkPhase, runWeight, meshMinY, meshHeight));
                    r.SetPropertyBlock(mpb);
                }
            }
        }

        public void EnableVertexRunAnimation(bool enabled, float strideFreq = 14f)
        {
            enableVertexRunAnim = enabled;
            runStrideFrequency = strideFreq;
        }

        public void TriggerAttack()
        {
            attackTimer = attackDuration;
        }

        public void TriggerHit(bool flash = false)
        {
            hitTimer = hitRecoilDuration;
            hitSideSign = Random.value > 0.5f ? 1f : -1f;
            if (flash) hitFlashTimer = 0.12f;
        }

        public void SetYawOffset(float yaw) => modelYawOffset = yaw;
    }
}
