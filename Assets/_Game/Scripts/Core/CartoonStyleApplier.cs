using System.Collections.Generic;
using UnityEngine;
using Survival2D.Enemies;

namespace Survival2D.Core
{
    /// <summary>
    /// Applies a unified cartoon cel-shaded look (Survival2D/ComicToonURP with crisp ink outlines)
    /// to the Player, all Monsters, Houses, and Trees, and places a soft round shadow under the Player's feet.
    /// </summary>
    public class CartoonStyleApplier : MonoBehaviour
    {
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int GltfTexId = Shader.PropertyToID("baseColorTexture");

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int GltfColorId = Shader.PropertyToID("baseColorFactor");

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int GltfEmissiveId = Shader.PropertyToID("emissiveFactor");

        private static readonly int ShadowColorId = Shader.PropertyToID("_ShadowColor");
        private static readonly int RampThresholdId = Shader.PropertyToID("_RampThreshold");
        private static readonly int RampSmoothId = Shader.PropertyToID("_RampSmooth");
        private static readonly int SpecStrengthId = Shader.PropertyToID("_SpecStrength");
        private static readonly int ColorLiftId = Shader.PropertyToID("_ColorLift");
        private static readonly int SaturationId = Shader.PropertyToID("_Saturation");
        private static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");
        private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");

        private Shader comicToonShader;
        private Material shadowMat;
        private Transform playerTransform;
        private Transform playerShadow;
        private readonly HashSet<GameObject> stylizedObjects = new HashSet<GameObject>();
        private float rescanTimer = 1.0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (FindAnyObjectByType<CartoonStyleApplier>() != null) return;
            var go = new GameObject("CartoonStyleApplier");
            DontDestroyOnLoad(go);
            go.AddComponent<CartoonStyleApplier>();
        }

        private void Start()
        {
            comicToonShader = Shader.Find("Survival2D/ComicToonURP");
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.52f, 0.68f);
            CreateRoundShadowMaterial();
            ApplyToAllSceneEntities();
        }

        private void Update()
        {
            rescanTimer -= Time.deltaTime;
            if (rescanTimer <= 0f)
            {
                rescanTimer = 1.25f;
                ApplyToEnemies();
            }
        }

        private void LateUpdate()
        {
            if (playerTransform == null)
            {
                var p = GameObject.FindGameObjectWithTag("Player");
                if (p != null)
                {
                    playerTransform = p.transform;
                    EnsureRoundShadow(playerTransform, "PlayerRoundShadow", 1.65f, ref playerShadow);
                }
            }

            if (playerTransform != null && playerShadow != null)
            {
                Vector3 pos = playerTransform.position;
                float groundY = pos.y;
                if (Physics.Raycast(pos + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (!hit.collider.CompareTag("Player")) groundY = hit.point.y;
                }
                playerShadow.position = new Vector3(pos.x, groundY + 0.035f, pos.z);
            }
        }

        private void ApplyToAllSceneEntities()
        {
            // 1. Player + Round Shadow
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                playerTransform = player.transform;
                EnsureRoundShadow(playerTransform, "PlayerRoundShadow", 1.65f, ref playerShadow);
                foreach (Transform pt in player.GetComponentsInChildren<Transform>(true))
                {
                    if (pt.name == "SwordAttachPivot") pt.gameObject.SetActive(false);
                }
                foreach (var occ in player.GetComponentsInChildren<CharacterOcclusionSilhouette>(true))
                {
                    Destroy(occ);
                }
                RestoreOriginalOpaqueLit(player);
            }

            // 2. All Monsters
            ApplyToEnemies();

            // 3. Unify outer ground with the stone tile texture, build elevated 3D plaza + 4 stairs, walls, and grass
            UnifyGroundToStoneTiles();
            BuildElevatedPlazaAndStairs();
            ApplyWallTexture();
            EnsureRuntimeGrassNearTrees();
            ShrinkAmbientParticles();

            // 4. All Houses & Trees
            var allTransforms = FindObjectsByType<Transform>();
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null) continue;
                string n = t.name;
                if (n.StartsWith("MedievalHouse") || n.StartsWith("BackdropHouse") || n.Contains("CartoonHouse"))
                {
                    StylizeHierarchy(t.gameObject, colorTint: new Color(1.18f, 1.04f, 0.88f, 1f), saturation: 1.55f, outlineWidth: 0.026f, rampSmooth: 0.035f);
                }
                else if (n.StartsWith("MedievalTree") || n.StartsWith("OuterTree") || n.Contains("CartoonTree") || n.Contains("CartoonGrass"))
                {
                    StylizeHierarchy(t.gameObject, colorTint: new Color(1.08f, 1.02f, 0.94f, 1f), saturation: 1.50f, outlineWidth: 0.026f, rampSmooth: 0.035f);
                }
            }
        }

        private void UnifyGroundToStoneTiles()
        {
            var plazaFloor = GameObject.Find("CentralPlazaFloor");
            if (plazaFloor == null) plazaFloor = GameObject.Find("StonePath_North");
            if (plazaFloor == null) return;

            var plazaRend = plazaFloor.GetComponent<Renderer>();
            if (plazaRend == null || plazaRend.sharedMaterial == null) return;

            Material plazaMat = plazaRend.sharedMaterial;
            Texture stoneTex = plazaMat.HasProperty(BaseMapId) ? plazaMat.GetTexture(BaseMapId) : plazaMat.mainTexture;
            if (stoneTex == null) return;

            string[] groundNames = { "VillageMeadow", "DungeonFloor", "ArenaFloor", "Ground" };
            for (int i = 0; i < groundNames.Length; i++)
            {
                var groundObj = GameObject.Find(groundNames[i]);
                if (groundObj == null) continue;

                var rend = groundObj.GetComponent<Renderer>();
                if (rend == null) continue;

                Material newMat = new Material(plazaMat);
                newMat.name = groundNames[i] + "_StoneTiles";
                if (newMat.HasProperty(BaseMapId)) newMat.SetTexture(BaseMapId, stoneTex);
                newMat.mainTexture = stoneTex;
                if (newMat.HasProperty(BaseColorId)) newMat.SetColor(BaseColorId, new Color(0.88f, 0.90f, 0.96f, 1f));

                // Match tile density to CentralPlazaFloor (20m = 6 tiles)
                float sx = groundObj.transform.lossyScale.x;
                float sy = groundObj.transform.lossyScale.y;
                float tileScaleX = Mathf.Max(1f, Mathf.Round(sx * 0.3f));
                float tileScaleY = Mathf.Max(1f, Mathf.Round(sy * 0.3f));
                newMat.mainTextureScale = new Vector2(tileScaleX, tileScaleY);

                rend.sharedMaterial = newMat;
            }
        }

        private void BuildElevatedPlazaAndStairs()
        {
            const float plazaHeight = 0.65f;
            if (GameObject.Find("ElevatedPlazaRoot") != null) return;

            GameObject floorPrefab = Resources.Load<GameObject>("Models/PlazaFloor_Tripo");
            GameObject stairsPrefab = Resources.Load<GameObject>("Models/PlazaStairs_Tripo");
            if (floorPrefab == null) return;

            var root = new GameObject("ElevatedPlazaRoot");

            // 1. Hide old flat CentralPlazaFloor quad
            var oldFloor = GameObject.Find("CentralPlazaFloor");
            if (oldFloor != null) oldFloor.SetActive(false);

            // 2. Measure and spawn elevated 20.6x20.6 plaza floor with top at y = plazaHeight
            Bounds fb = MeasureBounds(floorPrefab);
            GameObject floorInst = Instantiate(floorPrefab, root.transform);
            floorInst.name = "ElevatedPlazaFloor_3D";
            float sx = 20.6f / Mathf.Max(0.1f, fb.size.x);
            float sz = 20.6f / Mathf.Max(0.1f, fb.size.z);
            float sy = plazaHeight / Mathf.Max(0.1f, fb.size.y);
            floorInst.transform.localScale = new Vector3(sx, sy, sz);
            floorInst.transform.position = new Vector3(
                -fb.center.x * sx,
                plazaHeight - fb.max.y * sy,
                -fb.center.z * sz
            );
            foreach (var col in floorInst.GetComponentsInChildren<Collider>(true)) Destroy(col);
            var floorCol = floorInst.AddComponent<BoxCollider>();
            floorCol.center = new Vector3(fb.center.x, fb.max.y - (plazaHeight * 0.5f) / sy, fb.center.z);
            floorCol.size = new Vector3(fb.size.x, plazaHeight / sy, fb.size.z);
            StylizeHierarchy(floorInst, Color.white, 1.35f, 0.012f, 0.05f);

            // 3. Elevate all CentralPlaza props (walls, braziers, crates, benches, magic circle)
            var plazaObj = GameObject.Find("CentralPlaza");
            if (plazaObj != null)
            {
                Vector3 p = plazaObj.transform.position;
                plazaObj.transform.position = new Vector3(p.x, plazaHeight, p.z);
            }

            // 4. Elevate Player if starting inside the safe plaza
            if (playerTransform != null && SafeZone.IsInsideSafePlaza(playerTransform.position, 0.2f))
            {
                playerTransform.position = new Vector3(playerTransform.position.x, plazaHeight + 0.08f, playerTransform.position.z);
            }

            // 5. Spawn 4 walkable stairs at North, South, East, West gateways
            if (stairsPrefab != null)
            {
                Bounds sb = MeasureBounds(stairsPrefab);
                float stairWidth = 7.4f;
                float stairDepth = 2.6f;

                // Determine which local axis is the climb direction (usually Z, or X if rotated)
                bool climbAlongX = sb.size.x > sb.size.z * 1.1f && sb.size.z > 0.1f;
                float modelWidth = climbAlongX ? sb.size.z : sb.size.x;
                float modelDepth = climbAlongX ? sb.size.x : sb.size.z;
                float stScaleW = stairWidth / Mathf.Max(0.1f, modelWidth);
                float stScaleD = stairDepth / Mathf.Max(0.1f, modelDepth);
                float stScaleH = plazaHeight / Mathf.Max(0.1f, sb.size.y);

                // Detect whether high end is +Z or -Z (or +X/-X)
                bool highAtPositive = DetectHighEndPositive(stairsPrefab, climbAlongX);

                (string name, Vector3 pos, float yaw)[] gateways =
                {
                    ("PlazaStairs_North", new Vector3(  0f, 0f,  11.55f), 180f),
                    ("PlazaStairs_South", new Vector3(  0f, 0f, -11.55f),   0f),
                    ("PlazaStairs_East",  new Vector3( 11.55f, 0f,   0f), -90f),
                    ("PlazaStairs_West",  new Vector3(-11.55f, 0f,   0f),  90f),
                };

                for (int i = 0; i < gateways.Length; i++)
                {
                    var gw = gateways[i];
                    var stairHolder = new GameObject(gw.name);
                    stairHolder.transform.SetParent(root.transform, false);
                    stairHolder.transform.position = gw.pos;
                    stairHolder.transform.rotation = Quaternion.Euler(0f, gw.yaw, 0f);

                    GameObject st = Instantiate(stairsPrefab, stairHolder.transform);
                    float baseYaw = climbAlongX ? 90f : 0f;
                    if (!highAtPositive) baseYaw += 180f;
                    st.transform.localRotation = Quaternion.Euler(0f, baseYaw, 0f);
                    st.transform.localScale = climbAlongX
                        ? new Vector3(stScaleD, stScaleH, stScaleW)
                        : new Vector3(stScaleW, stScaleH, stScaleD);
                    st.transform.localPosition = new Vector3(0f, -sb.min.y * stScaleH, 0f);

                    foreach (var col in st.GetComponentsInChildren<Collider>(true)) Destroy(col);
                    StylizeHierarchy(st, Color.white, 1.35f, 0.015f, 0.05f);

                    // Smooth walkable ramp collider (high at +Z local = toward plaza, low at -Z local = outward)
                    var rampGo = new GameObject("WalkRampCollider");
                    rampGo.transform.SetParent(stairHolder.transform, false);
                    float slopeDeg = Mathf.Atan2(plazaHeight, stairDepth) * Mathf.Rad2Deg;
                    float rampLen = Mathf.Sqrt(stairDepth * stairDepth + plazaHeight * plazaHeight) + 0.35f;
                    rampGo.transform.localPosition = new Vector3(0f, plazaHeight * 0.5f - 0.08f, 0f);
                    rampGo.transform.localRotation = Quaternion.Euler(-slopeDeg, 0f, 0f);
                    var rampCol = rampGo.AddComponent<BoxCollider>();
                    rampCol.size = new Vector3(stairWidth, 0.18f, rampLen);
                }
            }
        }

        private static Bounds MeasureBounds(GameObject prefab)
        {
            var probe = Instantiate(prefab);
            probe.transform.position = Vector3.zero;
            probe.transform.rotation = Quaternion.identity;
            probe.transform.localScale = Vector3.one;
            Bounds b = new Bounds(Vector3.zero, Vector3.one);
            bool hasB = false;
            foreach (var r in probe.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!hasB) { b = r.bounds; hasB = true; }
                else b.Encapsulate(r.bounds);
            }
            Destroy(probe);
            return b;
        }

        private static bool DetectHighEndPositive(GameObject prefab, bool alongX)
        {
            var mfs = prefab.GetComponentsInChildren<MeshFilter>(true);
            float posSumY = 0f, negSumY = 0f;
            int posC = 0, negC = 0;
            for (int i = 0; i < mfs.Length; i++)
            {
                if (mfs[i] == null || mfs[i].sharedMesh == null) continue;
                Vector3[] verts = mfs[i].sharedMesh.vertices;
                for (int v = 0; v < verts.Length; v += 4)
                {
                    float axis = alongX ? verts[v].x : verts[v].z;
                    if (axis > 0.05f) { posSumY += verts[v].y; posC++; }
                    else if (axis < -0.05f) { negSumY += verts[v].y; negC++; }
                }
            }
            float posAvg = posC > 0 ? posSumY / posC : 0f;
            float negAvg = negC > 0 ? negSumY / negC : 0f;
            return posAvg >= negAvg;
        }

        private void ApplySafePlazaFloorTexture()
        {
            Texture2D safeTex = Resources.Load<Texture2D>("Textures/PlazaSafeFloor");
            if (safeTex == null) return;

            safeTex.wrapMode = TextureWrapMode.Repeat;
            var plazaFloor = GameObject.Find("CentralPlazaFloor");
            if (plazaFloor == null) return;

            var rend = plazaFloor.GetComponent<Renderer>();
            if (rend == null || rend.sharedMaterial == null) return;

            Material newMat = new Material(rend.sharedMaterial);
            newMat.name = "PlazaSafeFloor_Custom";
            if (newMat.HasProperty(BaseMapId)) newMat.SetTexture(BaseMapId, safeTex);
            newMat.mainTexture = safeTex;
            if (newMat.HasProperty(BaseColorId)) newMat.SetColor(BaseColorId, new Color(0.95f, 0.95f, 0.95f, 1f));
            newMat.mainTextureScale = new Vector2(6f, 6f);
            rend.sharedMaterial = newMat;
        }

        private void ApplyWallTexture()
        {
            Texture2D wallTex = Resources.Load<Texture2D>("Textures/WallShingle");
            if (wallTex == null) return;

            wallTex.wrapMode = TextureWrapMode.Repeat;
            var allTransforms = FindObjectsByType<Transform>();
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null) continue;
                string n = t.name;
                if (!n.StartsWith("CourtyardWall_") && !n.StartsWith("CastleWall_") && !n.StartsWith("Wall_")) continue;

                var rend = t.GetComponent<Renderer>();
                if (rend == null || rend.sharedMaterial == null) continue;

                Material newMat = new Material(rend.sharedMaterial);
                newMat.name = n + "_WoodShingle";
                if (newMat.HasProperty(BaseMapId)) newMat.SetTexture(BaseMapId, wallTex);
                newMat.mainTexture = wallTex;
                if (newMat.HasProperty(BaseColorId)) newMat.SetColor(BaseColorId, new Color(0.95f, 0.92f, 0.90f, 1f));

                float longest = Mathf.Max(t.lossyScale.x, t.lossyScale.z);
                float tileX = Mathf.Max(1f, Mathf.Round(longest * 0.45f));
                newMat.mainTextureScale = new Vector2(tileX, 1f);
                rend.sharedMaterial = newMat;
            }
        }

        private void EnsureRuntimeGrassNearTrees()
        {
            if (GameObject.Find("CartoonGrassClusters") != null) return;

            GameObject grassPrefab = Resources.Load<GameObject>("Models/CartoonGrass_Tripo");
            if (grassPrefab == null) return;

            var grassRoot = new GameObject("CartoonGrassClusters");
            var rng = new System.Random(20261202);

            // Measure prefab bounds once
            var probe = Instantiate(grassPrefab);
            probe.transform.position = Vector3.zero;
            probe.transform.rotation = Quaternion.identity;
            probe.transform.localScale = Vector3.one;
            Bounds b = new Bounds(Vector3.zero, Vector3.one);
            bool hasB = false;
            foreach (var r in probe.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!hasB) { b = r.bounds; hasB = true; }
                else b.Encapsulate(r.bounds);
            }
            Destroy(probe);

            float baseWidth = Mathf.Max(0.1f, Mathf.Max(b.size.x, b.size.z));
            float baseScale = 1.15f / baseWidth;

            var allTransforms = FindObjectsByType<Transform>();
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null || !t.name.StartsWith("MedievalTree_")) continue;

                Vector3 treePos = t.position;
                const int tufts = 5;
                for (int k = 0; k < tufts; k++)
                {
                    float angle = (k * (360f / tufts) + (float)rng.NextDouble() * 40f) * Mathf.Deg2Rad;
                    float dist = 1.45f + (float)rng.NextDouble() * 2.15f;
                    Vector3 pos = new Vector3(
                        treePos.x + Mathf.Cos(angle) * dist,
                        0.014f,
                        treePos.z + Mathf.Sin(angle) * dist
                    );
                    if (SafeZone.IsInsideSafePlaza(pos, 0.9f)) continue;

                    GameObject inst = Instantiate(grassPrefab, grassRoot.transform);
                    inst.name = $"CartoonGrass_{i}_{k}";
                    float s = baseScale * (0.80f + (float)rng.NextDouble() * 0.45f);
                    inst.transform.localScale = Vector3.one * s;
                    inst.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    inst.transform.position = new Vector3(pos.x, 0.014f - b.min.y * s, pos.z);

                    foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                    {
                        Destroy(col);
                    }

                    StylizeHierarchy(inst, colorTint: new Color(1.04f, 1.12f, 0.94f, 1f), saturation: 1.55f, outlineWidth: 0.024f, rampSmooth: 0.035f);
                }
            }
        }

        private void ShrinkAmbientParticles()
        {
            var systems = FindObjectsByType<ParticleSystem>();
            for (int i = 0; i < systems.Length; i++)
            {
                var ps = systems[i];
                if (ps == null) continue;
                string n = ps.gameObject.name;
                if (n.Contains("Ambient") || n.Contains("Firefl") || n.Contains("Spark"))
                {
                    var main = ps.main;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.065f);
                }
            }
        }

        private void RestoreOriginalOpaqueLit(GameObject root)
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) return;

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || r is ParticleSystemRenderer || r is LineRenderer) continue;
                if (r.gameObject.name.Contains("RoundShadow")) continue;

                Material[] mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    if (src == null) continue;

                    Texture tex = src.HasProperty(BaseMapId) ? src.GetTexture(BaseMapId)
                                : (src.HasProperty(MainTexId) ? src.GetTexture(MainTexId)
                                : (src.HasProperty(GltfTexId) ? src.GetTexture(GltfTexId) : src.mainTexture));

                    var lit = new Material(litShader);
                    lit.name = src.name + "_OriginalOpaque";
                    if (tex != null)
                    {
                        lit.SetTexture(BaseMapId, tex);
                        lit.mainTexture = tex;
                    }
                    lit.SetColor(BaseColorId, Color.white);
                    lit.SetFloat("_Surface", 0f);
                    lit.SetFloat("_AlphaClip", 0f);
                    lit.SetInt("_ZWrite", 1);
                    lit.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Back);
                    lit.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    lit.DisableKeyword("_ALPHATEST_ON");
                    lit.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
                    if (src.HasProperty(EmissionColorId))
                    {
                        Color emis = src.GetColor(EmissionColorId);
                        if (emis.maxColorComponent > 0.01f)
                        {
                            lit.EnableKeyword("_EMISSION");
                            lit.SetColor(EmissionColorId, emis);
                        }
                    }
                    mats[m] = lit;
                }
                r.sharedMaterials = mats;
            }
        }

        private void ApplyToEnemies()
        {
            var enemies = FindObjectsByType<IsometricEnemy>();
            for (int i = 0; i < enemies.Length; i++)
            {
                var e = enemies[i];
                if (e == null) continue;
                if (stylizedObjects.Contains(e.gameObject)) continue;

                StylizeHierarchy(e.gameObject, colorTint: new Color(1.12f, 1.02f, 1.06f, 1f), saturation: 1.58f, outlineWidth: 0.034f, rampSmooth: 0.030f);
                Transform dummy = null;
                if (e.transform.Find("EnemyRoundShadow") == null)
                {
                    EnsureRoundShadow(e.transform, "EnemyRoundShadow", 1.35f, ref dummy, parentToTarget: true);
                }
            }
        }

        private void StylizeHierarchy(GameObject root, Color colorTint, float saturation, float outlineWidth, float rampSmooth)
        {
            if (root == null || comicToonShader == null) return;
            stylizedObjects.Add(root);

            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                if (r is ParticleSystemRenderer || r is LineRenderer) continue;
                if (r.gameObject.name.Contains("RoundShadow")) continue;

                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material src = mats[m];
                    if (src == null) continue;

                    if (src.shader == comicToonShader)
                    {
                        src.SetFloat(ColorLiftId, 0f);
                        src.SetFloat(SaturationId, saturation);
                        src.SetFloat(OutlineWidthId, Mathf.Max(src.GetFloat(OutlineWidthId), outlineWidth));
                        src.SetFloat(RampSmoothId, Mathf.Min(src.GetFloat(RampSmoothId), rampSmooth));
                        continue;
                    }

                    // Convert PBR / Lit / glTF material into vibrant ComicToonURP preserving texture & color
                    Material toon = ConvertToComicToon(src, colorTint, saturation, outlineWidth, rampSmooth);
                    if (toon != null)
                    {
                        mats[m] = toon;
                        changed = true;
                    }
                }

                if (changed)
                {
                    r.sharedMaterials = mats;
                }
            }
        }

        private Material ConvertToComicToon(Material src, Color colorTint, float saturation, float outlineWidth, float rampSmooth)
        {
            var mat = new Material(comicToonShader);
            mat.name = src.name + "_Cartoon";

            Texture tex = null;
            if (src.HasProperty(BaseMapId)) tex = src.GetTexture(BaseMapId);
            if (tex == null && src.HasProperty(MainTexId)) tex = src.GetTexture(MainTexId);
            if (tex == null && src.HasProperty(GltfTexId)) tex = src.GetTexture(GltfTexId);
            if (tex != null) mat.SetTexture(BaseMapId, tex);

            Color col = Color.white;
            if (src.HasProperty(BaseColorId)) col = src.GetColor(BaseColorId);
            else if (src.HasProperty(ColorId)) col = src.GetColor(ColorId);
            else if (src.HasProperty(GltfColorId)) col = src.GetColor(GltfColorId);
            col = new Color(col.r * colorTint.r, col.g * colorTint.g, col.b * colorTint.b, 1f);
            mat.SetColor(BaseColorId, col);

            Color emis = Color.black;
            if (src.HasProperty(EmissionColorId)) emis = src.GetColor(EmissionColorId);
            else if (src.HasProperty(GltfEmissiveId)) emis = src.GetColor(GltfEmissiveId);
            mat.SetColor(EmissionColorId, emis);

            mat.SetColor(ShadowColorId, new Color(0.30f, 0.36f, 0.56f, 1f));
            mat.SetFloat(RampThresholdId, 0.42f);
            mat.SetFloat(RampSmoothId, rampSmooth);
            mat.SetFloat(SpecStrengthId, 0.30f);
            mat.SetFloat(ColorLiftId, 0f);
            mat.SetFloat(SaturationId, saturation);
            mat.SetFloat(OutlineWidthId, outlineWidth);
            mat.SetColor(OutlineColorId, new Color(0.03f, 0.03f, 0.05f, 1f));

            return mat;
        }

        private void CreateRoundShadowMaterial()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float ny = (y / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    // Crisp dark cartoon contact shadow (solid center, tight soft rim)
                    float alpha = Mathf.Clamp01(1f - Mathf.SmoothStep(0.68f, 0.98f, r)) * 0.82f;
                    tex.SetPixel(x, y, new Color(0.02f, 0.02f, 0.03f, alpha));
                }
            }
            tex.Apply();

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Unlit/Transparent");
            shadowMat = new Material(unlitShader);
            shadowMat.name = "Mat_CartoonRoundShadow";
            shadowMat.SetFloat("_Surface", 1f);
            shadowMat.SetFloat("_Blend", 0f);
            shadowMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            shadowMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            shadowMat.SetInt("_ZWrite", 0);
            shadowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            shadowMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
            shadowMat.SetTexture("_BaseMap", tex);
            shadowMat.SetColor("_BaseColor", Color.white);
            shadowMat.mainTexture = tex;
            shadowMat.color = Color.white;
        }

        private void EnsureRoundShadow(Transform target, string shadowName, float diameter, ref Transform shadowOut, bool parentToTarget = false)
        {
            if (target == null || shadowMat == null) return;
            if (shadowOut != null) return;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = shadowName;
            if (quad.TryGetComponent<Collider>(out var col)) Destroy(col);

            if (parentToTarget)
            {
                quad.transform.SetParent(target, false);
                quad.transform.localPosition = new Vector3(0f, 0.042f, 0f);
            }
            else
            {
                quad.transform.position = new Vector3(target.position.x, 0.042f, target.position.z);
                DontDestroyOnLoad(quad);
            }

            quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(diameter, diameter * 0.82f, 1f);

            var rend = quad.GetComponent<MeshRenderer>();
            if (rend != null)
            {
                rend.sharedMaterial = shadowMat;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }

            shadowOut = quad.transform;
        }
    }
}
