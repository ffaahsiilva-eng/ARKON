using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Survival2D.Player
{
    /// <summary>Hinges the two wing halves at the shoulders and animates a broad opening/closing sweep.</summary>
    public class HeroWingFlapAnimator : MonoBehaviour
    {
        public static float CurrentFlapEased { get; private set; }
        public static bool IsBlockingPose { get; set; }
        public static bool IsMovingForward { get; set; }

        private readonly List<Transform> leftPivots = new List<Transform>();
        private readonly List<Transform> rightPivots = new List<Transform>();
        private const float FoldedYaw = 76f;
        private const float FlapSpeed = 1.25f;
        private float flapPhase = Mathf.PI * 0.5f;
        private float currentEased = 1f;
        private Vector3 baseLocalPos;
        private Vector3 baseLocalScale;
        private Transform heroRoot;
        private Transform leftShoulderBone;
        private Transform rightShoulderBone;
        private bool initialized;

        public void Initialize(bool wingspanAlongZ, Transform playerRoot = null, Transform leftShoulder = null, Transform rightShoulder = null)
        {
            if (initialized) return;
            initialized = true;
            baseLocalPos = transform.localPosition;
            baseLocalScale = transform.localScale;
            heroRoot = playerRoot;
            leftShoulderBone = leftShoulder;
            rightShoulderBone = rightShoulder;

            var meshFilters = GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter filter = meshFilters[i];
                if (filter == null || filter.sharedMesh == null) continue;
                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                if (renderer != null) SplitMeshIntoHalves(filter, renderer, wingspanAlongZ);
            }
        }

        private void SplitMeshIntoHalves(MeshFilter sourceFilter, MeshRenderer sourceRenderer, bool wingspanAlongZ)
        {
            Mesh source = sourceFilter.sharedMesh;
            if (!source.isReadable)
            {
                Debug.LogWarning("[HeroWingFlapAnimator] Cosmic wing mesh is not readable; enable Read/Write on its model import settings.");
                return;
            }

            Vector3[] vertices = source.vertices;
            Vector3[] normals = source.normals;
            Vector2[] uvs = source.uv;
            Material[] materials = sourceRenderer.sharedMaterials;
            int submeshCount = source.subMeshCount;
            var leftTriangles = new List<int>[submeshCount];
            var rightTriangles = new List<int>[submeshCount];

            for (int submesh = 0; submesh < submeshCount; submesh++)
            {
                leftTriangles[submesh] = new List<int>();
                rightTriangles[submesh] = new List<int>();
                int[] triangles = source.GetTriangles(submesh);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = triangles[i];
                    int b = triangles[i + 1];
                    int c = triangles[i + 2];
                    Vector3 center = (vertices[a] + vertices[b] + vertices[c]) / 3f;
                    float axis = wingspanAlongZ ? center.z : center.x;
                    List<int> target = axis < 0f ? leftTriangles[submesh] : rightTriangles[submesh];
                    target.Add(a);
                    target.Add(b);
                    target.Add(c);
                }
            }

            Vector3 leftHinge = wingspanAlongZ ? new Vector3(0f, 0.12f, -0.14f) : new Vector3(-0.16f, 0.12f, 0f);
            Vector3 rightHinge = wingspanAlongZ ? new Vector3(0f, 0.12f, 0.14f) : new Vector3(0.16f, 0.12f, 0f);
            Transform left = CreateHinge("LeftWingPivot", sourceFilter.transform, leftHinge);
            Transform right = CreateHinge("RightWingPivot", sourceFilter.transform, rightHinge);
            leftPivots.Add(left);
            rightPivots.Add(right);

            CreateHalfObject("LeftWingHalf", left, sourceFilter.gameObject.layer, vertices, normals, uvs, materials, leftTriangles, leftHinge);
            CreateHalfObject("RightWingHalf", right, sourceFilter.gameObject.layer, vertices, normals, uvs, materials, rightTriangles, rightHinge);
            sourceRenderer.enabled = false;
        }

        private static Transform CreateHinge(string name, Transform parent, Vector3 localPosition)
        {
            var hinge = new GameObject(name).transform;
            hinge.SetParent(parent, false);
            hinge.localPosition = localPosition;
            hinge.localRotation = Quaternion.identity;
            hinge.localScale = Vector3.one;
            return hinge;
        }

        private static void CreateHalfObject(string name, Transform hinge, int layer, Vector3[] sourceVertices,
            Vector3[] normals, Vector2[] uvs, Material[] materials, List<int>[] trianglesBySubmesh, Vector3 hingeOffset)
        {
            var child = new GameObject(name);
            child.layer = layer;
            child.transform.SetParent(hinge, false);
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;

            var vertices = new Vector3[sourceVertices.Length];
            for (int i = 0; i < vertices.Length; i++) vertices[i] = sourceVertices[i] - hingeOffset;
            var mesh = new Mesh { name = name + "_Mesh" };
            if (vertices.Length > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = vertices;
            if (normals != null && normals.Length == vertices.Length) mesh.normals = normals;
            if (uvs != null && uvs.Length == vertices.Length) mesh.uv = uvs;
            mesh.subMeshCount = trianglesBySubmesh.Length;
            for (int i = 0; i < trianglesBySubmesh.Length; i++) mesh.SetTriangles(trianglesBySubmesh[i], i);
            mesh.RecalculateBounds();

            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void Update()
        {
            if (!initialized) return;

            if (IsBlockingPose)
            {
                currentEased = Mathf.MoveTowards(currentEased, 1f, Time.deltaTime * 5f);
            }
            else
            {
                flapPhase += Time.deltaTime * FlapSpeed;
                float cycle = 0.5f + 0.5f * Mathf.Sin(flapPhase);
                currentEased = Mathf.SmoothStep(0f, 1f, cycle);
            }

            CurrentFlapEased = currentEased;
            float fold = Mathf.Lerp(FoldedYaw, 0f, currentEased);
            float lift = Mathf.Lerp(17f, 4f, currentEased);

            for (int i = 0; i < leftPivots.Count; i++)
                if (leftPivots[i] != null) leftPivots[i].localRotation = Quaternion.Euler(-lift, -fold, 0f);
            for (int i = 0; i < rightPivots.Count; i++)
                if (rightPivots[i] != null) rightPivots[i].localRotation = Quaternion.Euler(lift, fold, 0f);

            // Keep the model scale fixed; articulation comes from the shoulder hinges above.
            transform.localScale = baseLocalScale;
            Vector3 position = baseLocalPos;
            position.y += (currentEased - 0.5f) * 0.025f;
            position.z += IsMovingForward ? 0.08f : -0.08f;
            transform.localPosition = position;
        }

        private void LateUpdate()
        {
            if (!initialized || heroRoot == null || leftShoulderBone == null || rightShoulderBone == null) return;

            Vector3 shoulderRight = rightShoulderBone.position - leftShoulderBone.position;
            if (shoulderRight.sqrMagnitude < 0.0001f) return;
            shoulderRight.Normalize();
            Vector3 flatRight = Vector3.ProjectOnPlane(shoulderRight, heroRoot.up);
            float yaw = flatRight.sqrMagnitude > 0.0001f
                ? Vector3.SignedAngle(heroRoot.right, flatRight.normalized, heroRoot.up) : 0f;
            float roll = flatRight.sqrMagnitude > 0.0001f
                ? Vector3.SignedAngle(flatRight.normalized, shoulderRight, heroRoot.forward) : 0f;
            float pitch = IsMovingForward ? 12f : -22f;
            Quaternion target = Quaternion.Euler(pitch, Mathf.Clamp(yaw, -45f, 45f), Mathf.Clamp(roll, -22f, 22f));
            transform.localRotation = Quaternion.Slerp(transform.localRotation, target, Time.deltaTime * 18f);
        }
    }
}
