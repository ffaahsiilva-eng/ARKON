using UnityEngine;

namespace Survival2D.Core
{
    /// <summary>
    /// Stylized cartoon brush-stroke tornado VFX that swirls up around the player on level-up.
    /// </summary>
    public class LevelUpBrushTornado : MonoBehaviour
    {
        private const float Duration = 1.45f;
        private static Texture2D sharedBrushTex;

        private float elapsed;
        private readonly Transform[] ribbons = new Transform[4];
        private readonly Material[] ribbonMats = new Material[4];
        private readonly float[] ribbonSpeeds = { 460f, -540f, 620f, 380f };
        private Light pulseLight;

        public static void SpawnOnPlayer(int newLevel = 1)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) return;

            var go = new GameObject($"LevelUpBrushTornado_Lv{newLevel}");
            go.transform.SetParent(player.transform, false);
            go.transform.localPosition = Vector3.zero;
            go.AddComponent<LevelUpBrushTornado>();
        }

        private void Awake()
        {
            EnsureBrushTexture();
            BuildTornadoRibbons();
            BuildPulseLight();
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Duration);

            // Fade in fast (0..0.15), hold, then fade out smoothly (0.65..1.0)
            float alphaIn = Mathf.Clamp01(t / 0.14f);
            float alphaOut = 1f - Mathf.SmoothStep(0.62f, 1.0f, t);
            float alpha = alphaIn * alphaOut;

            float rise = Mathf.Lerp(-0.15f, 1.65f, Mathf.SmoothStep(0f, 1f, t));
            float funnelScale = Mathf.Lerp(0.88f, 1.18f, t);

            for (int i = 0; i < ribbons.Length; i++)
            {
                if (ribbons[i] == null) continue;
                ribbons[i].Rotate(0f, ribbonSpeeds[i] * Time.deltaTime, 0f, Space.Self);
                ribbons[i].localPosition = new Vector3(0f, rise * (0.65f + i * 0.14f), 0f);
                ribbons[i].localScale = new Vector3(funnelScale, 1f + t * 0.35f, funnelScale);

                if (ribbonMats[i] != null)
                {
                    Color c = ribbonMats[i].color;
                    c.a = alpha * (i == 0 ? 0.95f : 0.82f);
                    ribbonMats[i].SetColor("_BaseColor", c);
                    ribbonMats[i].color = c;
                }
            }

            if (pulseLight != null)
            {
                pulseLight.intensity = 10f * alpha;
            }

            if (elapsed >= Duration)
            {
                for (int i = 0; i < ribbonMats.Length; i++)
                {
                    if (ribbonMats[i] != null) Destroy(ribbonMats[i]);
                }
                Destroy(gameObject);
            }
        }

        private void BuildTornadoRibbons()
        {
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Unlit/Transparent");

            Color[] palette =
            {
                new Color(1.00f, 0.86f, 0.28f, 1f), // Bright golden yellow
                new Color(1.00f, 0.96f, 0.72f, 1f), // Warm cream-white highlight
                new Color(0.45f, 0.88f, 1.00f, 1f), // Cartoon sky-cyan accent
                new Color(1.00f, 0.68f, 0.15f, 1f), // Amber orange stroke
            };

            for (int i = 0; i < ribbons.Length; i++)
            {
                var rGo = new GameObject($"BrushRibbon_{i}");
                rGo.transform.SetParent(transform, false);
                rGo.transform.localRotation = Quaternion.Euler(0f, i * 90f, 0f);

                Mesh m = BuildSpiralRibbonMesh(
                    turns: 1.35f + i * 0.12f,
                    minRadius: 0.75f + i * 0.08f,
                    maxRadius: 1.35f + i * 0.14f,
                    height: 1.55f + i * 0.18f,
                    bandWidth: 0.36f - i * 0.03f,
                    segments: 36
                );

                rGo.AddComponent<MeshFilter>().sharedMesh = m;
                var mr = rGo.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;

                var mat = new Material(unlitShader) { name = $"Mat_BrushTornado_{i}" };
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 2f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                mat.SetInt("_ZWrite", 0);
                mat.SetInt("_Cull", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 40;
                mat.SetTexture("_BaseMap", sharedBrushTex);
                mat.mainTexture = sharedBrushTex;
                mat.SetColor("_BaseColor", palette[i]);
                mat.color = palette[i];

                mr.sharedMaterial = mat;
                ribbons[i] = rGo.transform;
                ribbonMats[i] = mat;
            }
        }

        private void BuildPulseLight()
        {
            var lGo = new GameObject("LevelUpLight");
            lGo.transform.SetParent(transform, false);
            lGo.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            pulseLight = lGo.AddComponent<Light>();
            pulseLight.type = LightType.Point;
            pulseLight.color = new Color(1f, 0.84f, 0.35f);
            pulseLight.intensity = 10f;
            pulseLight.range = 7.5f;
            pulseLight.shadows = LightShadows.None;
        }

        private static Mesh BuildSpiralRibbonMesh(float turns, float minRadius, float maxRadius, float height, float bandWidth, int segments)
        {
            int vertCount = (segments + 1) * 2;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float angle = u * turns * Mathf.PI * 2f;
                float radius = Mathf.Lerp(minRadius, maxRadius, u);
                float y = u * height;

                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);
                float halfW = bandWidth * Mathf.Sin(u * Mathf.PI); // tapered brush ends

                verts[i * 2] = new Vector3(cos * radius, y - halfW, sin * radius);
                verts[i * 2 + 1] = new Vector3(cos * radius, y + halfW, sin * radius);

                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
            }

            for (int i = 0; i < segments; i++)
            {
                int b = i * 2;
                int t = i * 6;
                tris[t] = b;
                tris[t + 1] = b + 1;
                tris[t + 2] = b + 2;
                tris[t + 3] = b + 1;
                tris[t + 4] = b + 3;
                tris[t + 5] = b + 2;
            }

            var mesh = new Mesh { name = "BrushTornadoRibbon" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void EnsureBrushTexture()
        {
            if (sharedBrushTex != null) return;
            const int w = 128;
            const int h = 32;
            sharedBrushTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                float edgeMask = Mathf.Sin(v * Mathf.PI);
                // Painted brush bristle streaks along U
                float bristle = 0.65f + 0.35f * Mathf.Sin(v * 26f) * Mathf.Cos(v * 11f);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    float taper = Mathf.Sin(u * Mathf.PI);
                    float streak = 0.78f + 0.22f * Mathf.Sin(u * 18f + v * 14f);
                    float a = Mathf.Clamp01(edgeMask * taper * bristle * streak * 1.25f);
                    sharedBrushTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            sharedBrushTex.Apply();
        }
    }
}
