using System.Collections.Generic;
using UnityEngine;
using Survival2D.Core;
using Survival2D.UI;

namespace Survival2D.Weapons
{
    /// <summary>
    /// High-performance flipbook VFX player for 2D/3D cartoon combat effects.
    /// Drives 6x6 (33-36 frame) spritesheets with MaterialPropertyBlock to avoid GC and material leaks.
    /// Supports piercing projectile waves, camera billboarding, and animated impact effects.
    /// </summary>
    public class FlipbookVfxInstance : MonoBehaviour
    {
        [SerializeField] private Material material;
        [SerializeField] private int columns = 6;
        [SerializeField] private int rows = 6;
        [SerializeField] private int totalFrames = 33;
        [SerializeField] private float duration = 0.35f;
        [SerializeField] private bool billboardToCamera = false;
        [SerializeField] private Vector3 velocity = Vector3.zero;
        [SerializeField] private float damageRadius = 0f;
        [SerializeField] private int damage = 0;
        [SerializeField] private string targetTag = "Enemy";

        private MeshRenderer meshRenderer;
        private MeshFilter meshFilter;
        private MaterialPropertyBlock propBlock;
        private float elapsed = 0f;
        private static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");
        private static readonly int MainTexST = Shader.PropertyToID("_MainTex_ST");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private readonly HashSet<Collider> alreadyHit = new HashSet<Collider>();
        private static Mesh sharedQuadMesh;

        public static Mesh GetSharedQuad()
        {
            if (sharedQuadMesh != null) return sharedQuadMesh;
            sharedQuadMesh = new Mesh { name = "VFX_Flipbook_Quad" };
            sharedQuadMesh.vertices = new Vector3[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f)
            };
            sharedQuadMesh.uv = new Vector2[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            sharedQuadMesh.triangles = new int[] { 0, 2, 1, 2, 3, 1 };
            sharedQuadMesh.RecalculateNormals();
            sharedQuadMesh.RecalculateBounds();
            return sharedQuadMesh;
        }

        public void Initialize(
            Material mat,
            Vector2 size,
            float playDuration,
            int numFrames = 33,
            int cols = 6,
            int rws = 6,
            bool billboard = false,
            Vector3 initialVelocity = default,
            float hitRadius = 0f,
            int hitDamage = 0,
            string enemyTag = "Enemy")
        {
            material = mat;
            duration = playDuration;
            totalFrames = numFrames;
            columns = cols;
            rows = rws;
            billboardToCamera = billboard;
            velocity = initialVelocity;
            damageRadius = hitRadius;
            damage = hitDamage;
            targetTag = enemyTag;

            transform.localScale = new Vector3(size.x, size.y, 1f);

            meshFilter = GetComponent<MeshFilter>();
            if (meshFilter == null) meshFilter = gameObject.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = GetSharedQuad();

            meshRenderer = GetComponent<MeshRenderer>();
            if (meshRenderer == null) meshRenderer = gameObject.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = mat;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;

            propBlock = new MaterialPropertyBlock();
            UpdateFrame(0);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;

            if (velocity.sqrMagnitude > 0.001f)
            {
                transform.position += velocity * Time.deltaTime;
            }

            if (billboardToCamera && Camera.main != null)
            {
                transform.forward = Camera.main.transform.forward;
            }

            if (damageRadius > 0.01f && damage > 0)
            {
                CheckDamageCollisions();
            }

            if (elapsed >= duration)
            {
                Destroy(gameObject);
                return;
            }

            float progress = Mathf.Clamp01(elapsed / duration);
            int frame = Mathf.Clamp(Mathf.FloorToInt(progress * totalFrames), 0, totalFrames - 1);
            UpdateFrame(frame);
        }

        private void UpdateFrame(int frame)
        {
            int col = frame % columns;
            int row = frame / columns;

            float scaleX = 1f / columns;
            float scaleY = 1f / rows;
            float offsetX = col * scaleX;
            float offsetY = 1f - (row + 1) * scaleY;

            if (meshRenderer != null)
            {
                meshRenderer.GetPropertyBlock(propBlock);
                Vector4 st = new Vector4(scaleX, scaleY, offsetX, offsetY);
                propBlock.SetVector(BaseMapST, st);
                propBlock.SetVector(MainTexST, st);
                meshRenderer.SetPropertyBlock(propBlock);
            }
        }

        private void CheckDamageCollisions()
        {
            Collider[] hits = Physics.OverlapSphere(transform.position, damageRadius);
            foreach (Collider col in hits)
            {
                if (alreadyHit.Contains(col)) continue;
                if (!col.CompareTag(targetTag)) continue;

                alreadyHit.Add(col);
                if (col.TryGetComponent<Health>(out var health))
                {
                    health.TakeDamage(damage);
                    FloatingDamageNumber.Spawn(col.transform.position + Vector3.up * 1.5f, damage, isCrit: true);
                }
            }
        }

        /// <summary>
        /// Convenience factory method to spawn and launch a flipbook VFX.
        /// </summary>
        public static FlipbookVfxInstance Spawn(
            Material mat,
            Vector3 position,
            Quaternion rotation,
            Vector2 size,
            float duration,
            bool billboard = false,
            Vector3 velocity = default,
            float damageRadius = 0f,
            int damage = 0,
            string targetTag = "Enemy")
        {
            if (mat == null) return null;

            GameObject go = new GameObject("VFX_Flipbook");
            go.transform.position = position;
            go.transform.rotation = rotation;

            var instance = go.AddComponent<FlipbookVfxInstance>();
            instance.Initialize(mat, size, duration, 33, 6, 6, billboard, velocity, damageRadius, damage, targetTag);
            return instance;
        }
    }
}
