using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Survival2D.Editor
{
    /// <summary>
    /// Generates seamless cartoon textures and UV3-smoothed low-poly meshes for the expanded city.
    /// </summary>
    internal static class CityTextureAndMeshFactory
    {
        private const string CityTexDir = "Assets/_Game/Textures/City";
        private const string MeshDir = "Assets/_Game/Meshes";

        public static Texture2D GetOrCreateAsphaltTexture()
        {
            string path = $"{CityTexDir}/AsphaltRoad.png";
            Directory.CreateDirectory(CityTexDir);

            int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color baseAsphalt = new Color(0.24f, 0.26f, 0.32f, 1f);
            Color darkSpeck = new Color(0.18f, 0.20f, 0.26f, 1f);
            Color lightSpeck = new Color(0.30f, 0.32f, 0.39f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.14f, y * 0.14f);
                    float fine = Mathf.PerlinNoise(x * 0.45f + 13f, y * 0.45f + 7f);
                    Color c = n > 0.62f ? lightSpeck : (n < 0.35f ? darkSpeck : baseAsphalt);
                    c *= Mathf.Lerp(0.92f, 1.07f, fine);
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            return ImportTexture(tex, path, FilterMode.Bilinear, TextureWrapMode.Repeat);
        }

        public static Texture2D GetOrCreateGrassTexture()
        {
            string path = $"{CityTexDir}/GrassPark.png";
            Directory.CreateDirectory(CityTexDir);

            int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color grassMain = new Color(0.30f, 0.70f, 0.32f, 1f);
            Color grassBright = new Color(0.42f, 0.80f, 0.36f, 1f);
            Color grassDeep = new Color(0.23f, 0.58f, 0.27f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Tile-friendly periodic noise using sin/cos modulation + Perlin
                    float p1 = Mathf.PerlinNoise((x % size) * 0.05f, (y % size) * 0.05f);
                    float blades = Mathf.PerlinNoise(x * 0.25f + 5f, y * 0.18f + 9f);
                    Color c = p1 > 0.58f ? grassBright : (p1 < 0.36f ? grassDeep : grassMain);
                    if (blades > 0.73f && (x + y) % 3 == 0)
                    {
                        c = Color.Lerp(c, grassBright, 0.45f);
                    }
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            return ImportTexture(tex, path, FilterMode.Bilinear, TextureWrapMode.Repeat);
        }

        public static Texture2D GetOrCreateSidewalkTexture()
        {
            string path = $"{CityTexDir}/SidewalkTile.png";
            Directory.CreateDirectory(CityTexDir);

            int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color tileA = new Color(0.66f, 0.68f, 0.74f, 1f);
            Color tileB = new Color(0.60f, 0.63f, 0.69f, 1f);
            Color ink = new Color(0.16f, 0.17f, 0.22f, 1f);

            for (int y = 0; y < size; y++)
            {
                int row = y / 64;
                int ly = y % 64;
                for (int x = 0; x < size; x++)
                {
                    int col = x / 64;
                    int lx = x % 64;
                    if (lx < 3 || lx > 61 || ly < 3 || ly > 61)
                    {
                        tex.SetPixel(x, y, ink);
                        continue;
                    }

                    Color c = ((row + col) % 2 == 0) ? tileA : tileB;
                    float n = Mathf.PerlinNoise(x * 0.09f, y * 0.09f);
                    c *= Mathf.Lerp(0.94f, 1.06f, n);
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            return ImportTexture(tex, path, FilterMode.Bilinear, TextureWrapMode.Repeat);
        }

        public static Texture2D GetOrCreateHouseBrickTexture()
        {
            string path = $"{CityTexDir}/HouseFacade.png";
            Directory.CreateDirectory(CityTexDir);

            int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color baseCol = new Color(0.95f, 0.95f, 0.96f, 1f);
            Color accentCol = new Color(0.88f, 0.88f, 0.91f, 1f);
            Color seamCol = new Color(0.70f, 0.71f, 0.76f, 1f);

            for (int y = 0; y < size; y++)
            {
                int row = y / 32;
                int ly = y % 32;
                int offset = (row % 2 == 0) ? 0 : 32;
                for (int x = 0; x < size; x++)
                {
                    int sx = (x + offset) % size;
                    int col = sx / 64;
                    int lx = sx % 64;

                    if (ly < 2 || lx < 2)
                    {
                        tex.SetPixel(x, y, seamCol);
                        continue;
                    }

                    Color c = ((row + col) % 3 == 0) ? accentCol : baseCol;
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            return ImportTexture(tex, path, FilterMode.Bilinear, TextureWrapMode.Repeat);
        }

        public static Texture2D GetOrCreateRoofShingleTexture()
        {
            string path = $"{CityTexDir}/RoofShingles.png";
            Directory.CreateDirectory(CityTexDir);

            int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color tileA = new Color(0.96f, 0.96f, 0.98f, 1f);
            Color tileB = new Color(0.84f, 0.85f, 0.89f, 1f);
            Color ink = new Color(0.32f, 0.30f, 0.35f, 1f);

            for (int y = 0; y < size; y++)
            {
                int row = y / 32;
                int ly = y % 32;
                int offset = (row % 2 == 0) ? 0 : 16;
                for (int x = 0; x < size; x++)
                {
                    int sx = (x + offset) % size;
                    int col = sx / 32;
                    int lx = sx % 32;

                    if (ly < 3 || lx < 2)
                    {
                        tex.SetPixel(x, y, ink);
                        continue;
                    }

                    Color c = ((row + col) % 2 == 0) ? tileA : tileB;
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            return ImportTexture(tex, path, FilterMode.Bilinear, TextureWrapMode.Repeat);
        }

        public static Texture2D GetOrCreateSoftSparkTexture()
        {
            string path = $"{CityTexDir}/SoftFireflyDot.png";
            Directory.CreateDirectory(CityTexDir);

            int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }

            tex.Apply();
            return ImportTexture(tex, path, FilterMode.Bilinear, TextureWrapMode.Clamp);
        }

        public static Mesh GetOrCreateSmoothSphereMesh()
        {
            Directory.CreateDirectory(MeshDir);
            string path = $"{MeshDir}/SmoothSphere.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;

            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Mesh src = temp.GetComponent<MeshFilter>().sharedMesh;
            Mesh mesh = Object.Instantiate(src);
            mesh.name = "SmoothSphere";
            Object.DestroyImmediate(temp);

            BakeSmoothNormalsToUV3(mesh);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        public static Mesh GetOrCreateSmoothConeMesh()
        {
            Directory.CreateDirectory(MeshDir);
            string path = $"{MeshDir}/SmoothCone.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;

            const int sides = 12;
            const float radius = 0.5f;
            const float halfH = 0.5f;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3 apex = new Vector3(0f, halfH, 0f);
            Vector3 bottomCenter = new Vector3(0f, -halfH, 0f);

            // Side faces (flat triangles for faceted cartoon cone, smoothed UV3 handles crisp outline!)
            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, -halfH, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, -halfH, Mathf.Sin(a1) * radius);

                int idx = verts.Count;
                verts.Add(apex);
                verts.Add(p1);
                verts.Add(p0);
                uvs.Add(new Vector2(0.5f, 1f));
                uvs.Add(new Vector2((i + 1) / (float)sides, 0f));
                uvs.Add(new Vector2(i / (float)sides, 0f));
                tris.Add(idx);
                tris.Add(idx + 1);
                tris.Add(idx + 2);

                // Bottom cap
                int bIdx = verts.Count;
                verts.Add(bottomCenter);
                verts.Add(p0);
                verts.Add(p1);
                uvs.Add(new Vector2(0.5f, 0.5f));
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(1f, 0f));
                tris.Add(bIdx);
                tris.Add(bIdx + 1);
                tris.Add(bIdx + 2);
            }

            Mesh mesh = new Mesh { name = "SmoothCone" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            BakeSmoothNormalsToUV3(mesh);

            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        public static Mesh GetOrCreateSmoothPrismRoofMesh()
        {
            Directory.CreateDirectory(MeshDir);
            string path = $"{MeshDir}/SmoothPrismRoof.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;

            // Triangular pitched roof centered in [-0.5..0.5] along X, Y, Z. Ridge runs along Z axis.
            Vector3 fl = new Vector3(-0.5f, -0.5f, -0.5f);
            Vector3 fr = new Vector3(0.5f, -0.5f, -0.5f);
            Vector3 ft = new Vector3(0.0f, 0.5f, -0.5f);
            Vector3 bl = new Vector3(-0.5f, -0.5f, 0.5f);
            Vector3 br = new Vector3(0.5f, -0.5f, 0.5f);
            Vector3 bt = new Vector3(0.0f, 0.5f, 0.5f);

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                uvs.Add(new Vector2(0, 0));
                uvs.Add(new Vector2(1, 0));
                uvs.Add(new Vector2(1, 1));
                uvs.Add(new Vector2(0, 1));
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 1);
                tris.Add(i); tris.Add(i + 3); tris.Add(i + 2);
            }

            void AddTri(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                uvs.Add(new Vector2(0, 0));
                uvs.Add(new Vector2(1, 0));
                uvs.Add(new Vector2(0.5f, 1));
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }

            // Left slope, right slope, bottom, front gable, back gable (outward winding)
            AddQuad(fl, bl, bt, ft);
            AddQuad(br, fr, ft, bt);
            AddQuad(fr, br, bl, fl);
            AddTri(fl, ft, fr);
            AddTri(br, bt, bl);

            Mesh mesh = new Mesh { name = "SmoothPrismRoof" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            BakeSmoothNormalsToUV3(mesh);

            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static void BakeSmoothNormalsToUV3(Mesh mesh)
        {
            Vector3[] verts = mesh.vertices;
            Vector3[] norms = mesh.normals;
            var avgMap = new Dictionary<Vector3, Vector3>();

            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 key = new Vector3(
                    Mathf.Round(verts[i].x * 1000f) / 1000f,
                    Mathf.Round(verts[i].y * 1000f) / 1000f,
                    Mathf.Round(verts[i].z * 1000f) / 1000f
                );
                if (!avgMap.ContainsKey(key)) avgMap[key] = Vector3.zero;
                avgMap[key] += norms[i];
            }

            var smoothUV3 = new List<Vector3>(verts.Length);
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 key = new Vector3(
                    Mathf.Round(verts[i].x * 1000f) / 1000f,
                    Mathf.Round(verts[i].y * 1000f) / 1000f,
                    Mathf.Round(verts[i].z * 1000f) / 1000f
                );
                smoothUV3.Add(avgMap[key].normalized);
            }

            mesh.SetUVs(3, smoothUV3);
        }

        private static Texture2D ImportTexture(Texture2D tex, string path, FilterMode filter, TextureWrapMode wrap)
        {
            byte[] png = tex.EncodeToPNG();
            File.WriteAllBytes(path, png);
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path);
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.alphaIsTransparency = true;
                imp.filterMode = filter;
                imp.wrapMode = wrap;
                imp.mipmapEnabled = true;
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
