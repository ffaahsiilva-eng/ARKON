using System.Collections.Generic;
using UnityEngine;

namespace Survival2D.Player
{
    /// <summary>
    /// Splits a single-mesh wing model into Left and Right hinged pivots at startup
    /// and animates them smoothly opening and closing on the hero's back.
    /// </summary>
    public class HeroWingFlapAnimator : MonoBehaviour
    {
        private readonly List<Transform> leftPivots = new List<Transform>();
        private readonly List<Transform> rightPivots = new List<Transform>();
        private float closedAngle = -24f;
        private float openAngle = 14f;
        private float flapSpeed = 1.85f;
        private Vector3 baseLocalPos;
        private Vector3 baseLocalScale;
        private Transform followBone;
        private Vector3 relPosOffset;
        private Quaternion relRotOffset;
        private bool hasFollowBone;
        private bool initialized;

        public void Initialize(bool wingspanAlongZ, Transform backBone = null)
        {
            if (initialized) return;
            initialized = true;
            baseLocalPos = transform.localPosition;
            baseLocalScale = transform.localScale;
            followBone = backBone;
            if (followBone != null)
            {
                relPosOffset = Quaternion.Inverse(followBone.rotation) * (transform.position - followBone.position);
                relRotOffset = Quaternion.Inverse(followBone.rotation) * transform.rotation;
                hasFollowBone = true;
            }

            var meshFilters = GetComponentsInChildren<MeshFilter>(true);
            for (int f = 0; f < meshFilters.Length; f++)
            {
                MeshFilter mf = meshFilters[f];
                if (mf == null || mf.sharedMesh == null) continue;
                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mr == null) continue;

                SplitMeshIntoHalves(mf, mr, wingspanAlongZ);
            }
        }

        private void SplitMeshIntoHalves(MeshFilter srcFilter, MeshRenderer srcRenderer, bool wingspanAlongZ)
        {
            Mesh src = srcFilter.sharedMesh;
            if (!src.isReadable)
            {
                // Keep original renderer enabled; Update() will animate a gentle wing-spread pulse
                return;
            }

            Vector3[] verts = src.vertices;
            Vector3[] norms = src.normals;
            Vector2[] uvs = src.uv;
            Material[] mats = srcRenderer.sharedMaterials;
            int subCount = src.subMeshCount;

            var leftTrisBySub = new List<int>[subCount];
            var rightTrisBySub = new List<int>[subCount];
            for (int s = 0; s < subCount; s++)
            {
                leftTrisBySub[s] = new List<int>();
                rightTrisBySub[s] = new List<int>();
                int[] tris = src.GetTriangles(s);
                for (int t = 0; t < tris.Length; t += 3)
                {
                    int i0 = tris[t];
                    int i1 = tris[t + 1];
                    int i2 = tris[t + 2];
                    Vector3 c = (verts[i0] + verts[i1] + verts[i2]) / 3f;
                    float axisVal = wingspanAlongZ ? c.z : c.x;
                    if (axisVal < 0f)
                    {
                        leftTrisBySub[s].Add(i0);
                        leftTrisBySub[s].Add(i1);
                        leftTrisBySub[s].Add(i2);
                    }
                    else
                    {
                        rightTrisBySub[s].Add(i0);
                        rightTrisBySub[s].Add(i1);
                        rightTrisBySub[s].Add(i2);
                    }
                }
            }

            var leftGo = new GameObject("LeftWingPivot");
            leftGo.transform.SetParent(srcFilter.transform, false);
            leftPivots.Add(leftGo.transform);

            var rightGo = new GameObject("RightWingPivot");
            rightGo.transform.SetParent(srcFilter.transform, false);
            rightPivots.Add(rightGo.transform);

            CreateHalfObject("LeftWingHalf", leftGo.transform, srcFilter.gameObject.layer, verts, norms, uvs, mats, leftTrisBySub);
            CreateHalfObject("RightWingHalf", rightGo.transform, srcFilter.gameObject.layer, verts, norms, uvs, mats, rightTrisBySub);

            srcRenderer.enabled = false;
        }

        private static void CreateHalfObject(
            string name,
            Transform pivot,
            int layer,
            Vector3[] verts,
            Vector3[] norms,
            Vector2[] uvs,
            Material[] mats,
            List<int>[] trisBySub)
        {
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(pivot, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var mesh = new Mesh { name = name + "_Mesh" };
            if (verts.Length > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            if (norms != null && norms.Length == verts.Length) mesh.normals = norms;
            if (uvs != null && uvs.Length == verts.Length) mesh.uv = uvs;
            mesh.subMeshCount = trisBySub.Length;
            for (int s = 0; s < trisBySub.Length; s++)
            {
                mesh.SetTriangles(trisBySub[s], s);
            }
            mesh.RecalculateBounds();

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Update()
        {
            if (!initialized) return;

            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * flapSpeed);
            float eased = Mathf.SmoothStep(0f, 1f, wave);
            float angle = Mathf.Lerp(closedAngle, openAngle, eased);

            if (leftPivots.Count > 0 || rightPivots.Count > 0)
            {
                for (int i = 0; i < leftPivots.Count; i++)
                {
                    if (leftPivots[i] != null) leftPivots[i].localRotation = Quaternion.Euler(0f, -angle, 0f);
                }
                for (int i = 0; i < rightPivots.Count; i++)
                {
                    if (rightPivots[i] != null) rightPivots[i].localRotation = Quaternion.Euler(0f, angle, 0f);
                }
            }
            else
            {
                float spread = Mathf.Lerp(0.84f, 1.08f, eased);
                transform.localScale = new Vector3(baseLocalScale.x * spread, baseLocalScale.y, baseLocalScale.z);
            }

            Vector3 lp = baseLocalPos;
            lp.y += (eased - 0.5f) * 0.04f;
            transform.localPosition = lp;
        }

        private void LateUpdate()
        {
            if (!initialized || !hasFollowBone || followBone == null) return;
            transform.rotation = followBone.rotation * relRotOffset;
            transform.position = followBone.position + followBone.rotation * relPosOffset;
        }
    }
}
