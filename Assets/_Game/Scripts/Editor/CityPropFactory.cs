using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Survival2D.Core;

namespace Survival2D.Editor
{
    /// <summary>
    /// Modular builder for cartoon houses, commercial shops, lush trees, stylized cars,
    /// traffic lights, fountains, streetlamps, and urban obstacles using shared instanced materials.
    /// </summary>
    internal sealed class CityPropFactory
    {
        private const string MatDir = "Assets/_Game/Materials/City";

        private readonly Shader comicShader;
        private readonly Shader liteShader;
        private readonly Shader unlitShader;

        private readonly Mesh smoothCube;
        private readonly Mesh smoothCyl;
        private readonly Mesh smoothCap;
        private readonly Mesh smoothSphere;
        private readonly Mesh smoothCone;
        private readonly Mesh smoothRoof;

        private readonly Texture2D brickTex;
        private readonly Texture2D roofTex;
        private readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();
        private GameObject tripoTreePrefab;
        private Material tripoTreeMat;
        private bool tripoTreeChecked;

        private GameObject tripoHousePrefab;
        private Material tripoHouseMat;
        private bool tripoHouseChecked;

        public CityPropFactory()
        {
            Directory.CreateDirectory(MatDir);

            comicShader = Shader.Find("Survival2D/ComicToonURP") ?? Shader.Find("Universal Render Pipeline/Lit");
            liteShader = Shader.Find("Survival2D/ComicToonLiteURP") ?? comicShader;
            unlitShader = Shader.Find("Universal Render Pipeline/Unlit");

            smoothCube = DungeonTextureGenerator.GetOrCreateSmoothCubeMesh();
            smoothCyl = DungeonTextureGenerator.GetOrCreateSmoothCylinderMesh();
            smoothCap = DungeonTextureGenerator.GetOrCreateSmoothCapsuleMesh();
            smoothSphere = CityTextureAndMeshFactory.GetOrCreateSmoothSphereMesh();
            smoothCone = CityTextureAndMeshFactory.GetOrCreateSmoothConeMesh();
            smoothRoof = CityTextureAndMeshFactory.GetOrCreateSmoothPrismRoofMesh();

            brickTex = CityTextureAndMeshFactory.GetOrCreateHouseBrickTexture();
            roofTex = CityTextureAndMeshFactory.GetOrCreateRoofShingleTexture();
        }

        public Material GetOrCreateToonMat(string key, Color color, Texture2D tex = null, float outlineWidth = 0.03f, Color? emission = null, Vector2? tiling = null, bool useLite = false)
        {
            if (matCache.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            string path = $"{MatDir}/Mat_{key}.mat";
            Material mat = new Material(useLite ? liteShader : comicShader);
            mat.SetColor("_BaseColor", color);
            mat.color = color;
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
            }
            if (tiling.HasValue)
            {
                mat.SetTextureScale("_BaseMap", tiling.Value);
                mat.mainTextureScale = tiling.Value;
            }

            mat.SetColor("_ShadowColor", new Color(0.42f, 0.47f, 0.63f, 1f));
            mat.SetFloat("_RampThreshold", 0.34f);
            mat.SetFloat("_RampSmooth", 0.08f);
            mat.SetFloat("_ColorLift", 0.02f);

            if (useLite)
            {
                mat.SetFloat("_Saturation", 1.32f);
                mat.SetFloat("_OutlineThreshold", 0.72f);
                mat.SetFloat("_OutlineSmooth", 0.045f);
                mat.SetFloat("_OutlineStrength", outlineWidth > 0.001f ? 0.88f : 0f);
                mat.SetColor("_OutlineColor", new Color(0.05f, 0.05f, 0.08f, 1f));
            }
            else
            {
                mat.SetFloat("_SpecStrength", 0.18f);
                mat.SetFloat("_OutlineWidth", outlineWidth);
                mat.SetColor("_OutlineColor", new Color(0.05f, 0.05f, 0.08f, 1f));
            }

            if (emission.HasValue)
            {
                mat.SetColor("_EmissionColor", emission.Value);
            }

            mat.enableInstancing = true;

            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mat, path);
            matCache[key] = mat;
            return mat;
        }

        public GameObject CreatePrimitivePart(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale, Quaternion? localRot = null, bool castShadows = true, bool staticObj = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot ?? Quaternion.identity;
            go.transform.localScale = localScale;
            go.isStatic = staticObj;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return go;
        }

        // ====================================================================
        // CARTOON HOUSES & SHOPS
        // ====================================================================
        public GameObject CreateCartoonHouse(
            Transform parent,
            string name,
            Vector3 pos,
            float yawDeg,
            Vector3 bodySize,
            Color wallColor,
            Color roofColor,
            bool hasChimney = true,
            bool isShop = false,
            Color? awningColor = null)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            root.tag = "Obstacle";
            root.isStatic = true;

            // Main collision box covering house footprint
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, bodySize.y * 0.5f, 0f);
            col.size = new Vector3(bodySize.x + 0.25f, bodySize.y + 1.2f, bodySize.z + 0.25f);

            string wallKey = $"HouseWall_{ColorUtility.ToHtmlStringRGB(wallColor)}";
            Material wallMat = GetOrCreateToonMat(wallKey, wallColor, brickTex, 0.032f, null, new Vector2(2f, 1.5f));
            string roofKey = $"HouseRoof_{ColorUtility.ToHtmlStringRGB(roofColor)}";
            Material roofMat = GetOrCreateToonMat(roofKey, roofColor, roofTex, 0.032f, null, new Vector2(3f, 2f));
            Material plinthMat = GetOrCreateToonMat("HousePlinth", new Color(0.32f, 0.34f, 0.40f), null, 0.025f);
            Material woodDoorMat = GetOrCreateToonMat("HouseDoor", new Color(0.45f, 0.25f, 0.14f), null, 0.025f);
            Material frameMat = GetOrCreateToonMat("WindowFrame", new Color(0.20f, 0.18f, 0.22f), null, 0.02f);
            Material glowWinMat = GetOrCreateToonMat("HouseWarmWindow", new Color(1.0f, 0.86f, 0.46f), null, 0f, new Color(1.55f, 1.15f, 0.45f));

            // 1. Stone Foundation Plinth
            float plinthH = 0.4f;
            CreatePrimitivePart(root.transform, "Plinth", smoothCube, plinthMat,
                new Vector3(0f, plinthH * 0.5f, 0f),
                new Vector3(bodySize.x + 0.18f, plinthH, bodySize.z + 0.18f));

            // 2. Main House Body
            CreatePrimitivePart(root.transform, "Body", smoothCube, wallMat,
                new Vector3(0f, bodySize.y * 0.5f + plinthH * 0.3f, 0f),
                new Vector3(bodySize.x, bodySize.y, bodySize.z));

            float topY = bodySize.y + plinthH * 0.3f;

            // 3. Roof
            if (isShop)
            {
                // Flat commercial cornice roof + rooftop detail
                CreatePrimitivePart(root.transform, "CorniceTrim", smoothCube, roofMat,
                    new Vector3(0f, topY + 0.2f, 0f),
                    new Vector3(bodySize.x + 0.35f, 0.42f, bodySize.z + 0.35f));

                Material acMat = GetOrCreateToonMat("RooftopAC", new Color(0.68f, 0.72f, 0.78f), null, 0.02f);
                CreatePrimitivePart(root.transform, "RooftopUnit", smoothCube, acMat,
                    new Vector3(bodySize.x * 0.22f, topY + 0.65f, bodySize.z * 0.18f),
                    new Vector3(1.1f, 0.6f, 0.9f));

                // Neon/Emissive sign panel above storefront
                Color signCol = awningColor ?? new Color(0.2f, 0.85f, 1f);
                Material signMat = GetOrCreateToonMat($"ShopSign_{ColorUtility.ToHtmlStringRGB(signCol)}", signCol, null, 0.015f, signCol * 1.4f);
                CreatePrimitivePart(root.transform, "ShopSign", smoothCube, signMat,
                    new Vector3(0f, topY + 0.65f, bodySize.z * 0.5f + 0.08f),
                    new Vector3(bodySize.x * 0.58f, 0.68f, 0.18f));
            }
            else
            {
                // Pitched gable roof!
                float roofH = Mathf.Clamp(bodySize.x * 0.34f, 1.5f, 2.3f);
                CreatePrimitivePart(root.transform, "GableRoof", smoothRoof, roofMat,
                    new Vector3(0f, topY + roofH * 0.5f - 0.05f, 0f),
                    new Vector3(bodySize.x + 0.55f, roofH, bodySize.z + 0.5f));

                if (hasChimney)
                {
                    Material chimneyMat = GetOrCreateToonMat("HouseChimney", new Color(0.62f, 0.28f, 0.24f), brickTex, 0.025f);
                    CreatePrimitivePart(root.transform, "Chimney", smoothCube, chimneyMat,
                        new Vector3(bodySize.x * 0.25f, topY + roofH * 0.78f, -bodySize.z * 0.22f),
                        new Vector3(0.75f, 1.3f, 0.75f));
                }
            }

            // 4. Front Door (+Z face is front)
            float frontZ = bodySize.z * 0.5f;
            CreatePrimitivePart(root.transform, "Door", smoothCube, woodDoorMat,
                new Vector3(0f, 1.1f, frontZ + 0.06f),
                new Vector3(1.15f, 2.0f, 0.14f), castShadows: false);
            CreatePrimitivePart(root.transform, "DoorStep", smoothCube, plinthMat,
                new Vector3(0f, 0.14f, frontZ + 0.42f),
                new Vector3(1.6f, 0.28f, 0.75f), castShadows: false);

            // 5. Striped Awning (for shops) or cozy Porch Canopy
            if (isShop)
            {
                Color stripeCol = awningColor ?? new Color(0.92f, 0.26f, 0.25f);
                Material stripeMatA = GetOrCreateToonMat($"Awning_{ColorUtility.ToHtmlStringRGB(stripeCol)}", stripeCol, null, 0.015f);
                Material stripeMatB = GetOrCreateToonMat("AwningWhite", new Color(0.96f, 0.96f, 0.98f), null, 0.015f);

                int stripes = 6;
                float totalW = bodySize.x * 0.85f;
                float sw = totalW / stripes;
                for (int s = 0; s < stripes; s++)
                {
                    float sx = -totalW * 0.5f + sw * (s + 0.5f);
                    CreatePrimitivePart(root.transform, $"AwningStripe_{s}", smoothCube,
                        (s % 2 == 0) ? stripeMatA : stripeMatB,
                        new Vector3(sx, 2.55f, frontZ + 0.58f),
                        new Vector3(sw * 0.98f, 0.18f, 1.15f),
                        Quaternion.Euler(18f, 0f, 0f), castShadows: false);
                }
            }

            // 6. Glowing Cartoon Windows (Front, Back, Left, Right)
            void AddWindow(string wName, Vector3 wPos, Vector3 wScale)
            {
                CreatePrimitivePart(root.transform, wName + "_Frame", smoothCube, frameMat, wPos, wScale + new Vector3(0.16f, 0.16f, 0.04f), castShadows: false);
                CreatePrimitivePart(root.transform, wName + "_Glass", smoothCube, glowWinMat, wPos + new Vector3(0f, 0f, 0f), wScale + new Vector3(0f, 0f, 0.07f), castShadows: false);
            }

            float winY = bodySize.y > 4.6f ? 1.85f : 1.75f;
            float sideOffX = bodySize.x * 0.30f;

            // Front windows flanking door
            AddWindow("WinFrontL", new Vector3(-sideOffX, winY, frontZ + 0.03f), new Vector3(0.95f, 0.95f, 0.08f));
            AddWindow("WinFrontR", new Vector3(sideOffX, winY, frontZ + 0.03f), new Vector3(0.95f, 0.95f, 0.08f));

            // Side windows (Left/Right)
            float halfX = bodySize.x * 0.5f;
            CreatePrimitivePart(root.transform, "WinLeft_Frame", smoothCube, frameMat,
                new Vector3(-halfX - 0.03f, winY, 0f), new Vector3(0.10f, 1.1f, 1.15f), castShadows: false);
            CreatePrimitivePart(root.transform, "WinLeft_Glass", smoothCube, glowWinMat,
                new Vector3(-halfX - 0.05f, winY, 0f), new Vector3(0.08f, 0.92f, 0.96f), castShadows: false);

            CreatePrimitivePart(root.transform, "WinRight_Frame", smoothCube, frameMat,
                new Vector3(halfX + 0.03f, winY, 0f), new Vector3(0.10f, 1.1f, 1.15f), castShadows: false);
            CreatePrimitivePart(root.transform, "WinRight_Glass", smoothCube, glowWinMat,
                new Vector3(halfX + 0.05f, winY, 0f), new Vector3(0.08f, 0.92f, 0.96f), castShadows: false);

            // Second floor windows on tall buildings
            if (bodySize.y >= 4.8f)
            {
                float upperY = 3.85f;
                AddWindow("WinUpperL", new Vector3(-sideOffX, upperY, frontZ + 0.03f), new Vector3(0.95f, 0.95f, 0.08f));
                AddWindow("WinUpperM", new Vector3(0f, upperY, frontZ + 0.03f), new Vector3(0.95f, 0.95f, 0.08f));
                AddWindow("WinUpperR", new Vector3(sideOffX, upperY, frontZ + 0.03f), new Vector3(0.95f, 0.95f, 0.08f));

                CreatePrimitivePart(root.transform, "WinUpperSideL_Frame", smoothCube, frameMat,
                    new Vector3(-halfX - 0.03f, upperY, 0f), new Vector3(0.10f, 1.05f, 1.15f), castShadows: false);
                CreatePrimitivePart(root.transform, "WinUpperSideL_Glass", smoothCube, glowWinMat,
                    new Vector3(-halfX - 0.05f, upperY, 0f), new Vector3(0.08f, 0.88f, 0.95f), castShadows: false);

                CreatePrimitivePart(root.transform, "WinUpperSideR_Frame", smoothCube, frameMat,
                    new Vector3(halfX + 0.03f, upperY, 0f), new Vector3(0.10f, 1.05f, 1.15f), castShadows: false);
                CreatePrimitivePart(root.transform, "WinUpperSideR_Glass", smoothCube, glowWinMat,
                    new Vector3(halfX + 0.05f, upperY, 0f), new Vector3(0.08f, 0.88f, 0.95f), castShadows: false);
            }

            return root;
        }

        // ====================================================================
        // CARTOON TREES & BUSHES
        // ====================================================================
        public GameObject CreateCartoonTree(
            Transform parent,
            string name,
            Vector3 pos,
            float scale,
            Color foliageColor,
            bool isPine,
            CartoonCityAmbientLife ambientLife)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * scale;
            root.tag = "Obstacle";

            // Solid trunk collider so player & enemies collide cleanly with the trunk
            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 0.45f;
            col.height = 3.5f;
            col.center = new Vector3(0f, 1.75f, 0f);

            if (EnsureTripoTreeAssets())
            {
                var swayPivot = new GameObject("Canopy");
                swayPivot.transform.SetParent(root.transform, false);
                float yaw = Mathf.Abs(pos.x * 37f + pos.z * 53f) % 360f;
                swayPivot.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

                GameObject treeInst = (GameObject)PrefabUtility.InstantiatePrefab(tripoTreePrefab, swayPivot.transform);
                if (treeInst == null) treeInst = Object.Instantiate(tripoTreePrefab, swayPivot.transform);
                treeInst.name = "CartoonTree_Tripo";
                treeInst.transform.localPosition = Vector3.zero;
                treeInst.transform.localRotation = Quaternion.identity;
                treeInst.transform.localScale = Vector3.one;

                var mfs = treeInst.GetComponentsInChildren<MeshFilter>(true);
                foreach (var mf in mfs)
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr != null && tripoTreeMat != null)
                    {
                        mr.sharedMaterial = tripoTreeMat;
                    }

                    Bounds b = mf.sharedMesh.bounds;
                    if (b.size.y > 0.001f)
                    {
                        float targetH = 5.4f;
                        float s = targetH / b.size.y;
                        treeInst.transform.localScale = Vector3.one * s;
                        treeInst.transform.localPosition = new Vector3(-b.center.x * s, -b.min.y * s, -b.center.z * s);
                    }
                }

                if (ambientLife != null)
                {
                    float phase = pos.x * 0.43f + pos.z * 0.37f;
                    ambientLife.RegisterTreeCanopy(swayPivot.transform, phase, 1.35f);
                }

                return root;
            }

            Material trunkMat = GetOrCreateToonMat("TreeTrunk", new Color(0.45f, 0.28f, 0.16f), null, 0.03f, useLite: true);
            string folKey = $"Foliage_{ColorUtility.ToHtmlStringRGB(foliageColor)}";
            Material folMat = GetOrCreateToonMat(folKey, foliageColor, null, 0.032f, useLite: true);
            Color tipColor = Color.Lerp(foliageColor, Color.white, 0.16f);
            string tipKey = $"FoliageTip_{ColorUtility.ToHtmlStringRGB(tipColor)}";
            Material tipMat = GetOrCreateToonMat(tipKey, tipColor, null, 0.03f, useLite: true);

            // Trunk
            CreatePrimitivePart(root.transform, "Trunk", smoothCyl, trunkMat,
                new Vector3(0f, 1.15f, 0f), new Vector3(0.55f, 1.25f, 0.55f), staticObj: false);

            // Swaying canopy pivot
            var canopy = new GameObject("Canopy");
            canopy.transform.SetParent(root.transform, false);
            canopy.transform.localPosition = new Vector3(0f, 2.2f, 0f);

            if (isPine)
            {
                CreatePrimitivePart(canopy.transform, "ConeBottom", smoothCone, folMat,
                    new Vector3(0f, 0.45f, 0f), new Vector3(2.4f, 1.85f, 2.4f), staticObj: false);
                CreatePrimitivePart(canopy.transform, "ConeMid", smoothCone, folMat,
                    new Vector3(0f, 1.45f, 0f), new Vector3(1.85f, 1.65f, 1.85f), staticObj: false);
                CreatePrimitivePart(canopy.transform, "ConeTop", smoothCone, tipMat,
                    new Vector3(0f, 2.35f, 0f), new Vector3(1.25f, 1.45f, 1.25f), staticObj: false);
            }
            else
            {
                // Multi-puff cartoon cloud canopy
                CreatePrimitivePart(canopy.transform, "CrownMain", smoothSphere, folMat,
                    new Vector3(0f, 0.9f, 0f), new Vector3(2.3f, 1.95f, 2.3f), staticObj: false);
                CreatePrimitivePart(canopy.transform, "CrownLeft", smoothSphere, folMat,
                    new Vector3(-0.75f, 0.55f, 0.35f), new Vector3(1.55f, 1.35f, 1.55f), staticObj: false);
                CreatePrimitivePart(canopy.transform, "CrownRight", smoothSphere, folMat,
                    new Vector3(0.72f, 0.62f, -0.32f), new Vector3(1.50f, 1.35f, 1.50f), staticObj: false);
                CreatePrimitivePart(canopy.transform, "CrownTop", smoothSphere, tipMat,
                    new Vector3(0.12f, 1.65f, 0.1f), new Vector3(1.45f, 1.25f, 1.45f), staticObj: false);
            }

            if (ambientLife != null)
            {
                float phase = pos.x * 0.43f + pos.z * 0.37f;
                ambientLife.RegisterTreeCanopy(canopy.transform, phase, isPine ? 1.5f : 2.1f);
            }

            return root;
        }

        private bool EnsureTripoTreeAssets()
        {
            if (tripoTreeChecked) return tripoTreePrefab != null;
            tripoTreeChecked = true;

            const string glbPath = "Assets/_Game/Models/CartoonTree_Tripo.glb";
            if (!File.Exists(glbPath)) return false;

            tripoTreePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (tripoTreePrefab == null)
            {
                AssetDatabase.ImportAsset(glbPath, ImportAssetOptions.ForceUpdate);
                tripoTreePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            }
            if (tripoTreePrefab == null) return false;

            const string matPath = MatDir + "/Mat_CartoonTree_Tripo.mat";
            tripoTreeMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (tripoTreeMat == null)
            {
                var mr = tripoTreePrefab.GetComponentInChildren<MeshRenderer>(true);
                Texture baseTex = null;
                if (mr != null && mr.sharedMaterial != null)
                {
                    var srcMat = mr.sharedMaterial;
                    if (srcMat.HasProperty("baseColorTexture")) baseTex = srcMat.GetTexture("baseColorTexture");
                    else if (srcMat.HasProperty("_BaseMap")) baseTex = srcMat.GetTexture("_BaseMap");
                    else if (srcMat.HasProperty("_MainTex")) baseTex = srcMat.GetTexture("_MainTex");
                }

                tripoTreeMat = new Material(liteShader);
                tripoTreeMat.name = "Mat_CartoonTree_Tripo";
                if (baseTex != null) tripoTreeMat.SetTexture("_BaseMap", baseTex);
                tripoTreeMat.SetColor("_BaseColor", new Color(1.06f, 1.06f, 1.06f, 1f));
                tripoTreeMat.SetColor("_ShadowColor", new Color(0.54f, 0.62f, 0.78f, 1f));
                tripoTreeMat.SetFloat("_RampThreshold", 0.30f);
                tripoTreeMat.SetFloat("_RampSmooth", 0.10f);
                tripoTreeMat.SetFloat("_Saturation", 1.38f);
                tripoTreeMat.SetFloat("_OutlineThreshold", 0.72f);
                tripoTreeMat.SetFloat("_OutlineSmooth", 0.045f);
                tripoTreeMat.SetFloat("_OutlineStrength", 0.85f);
                tripoTreeMat.SetColor("_OutlineColor", new Color(0.05f, 0.04f, 0.08f, 1f));
                AssetDatabase.CreateAsset(tripoTreeMat, matPath);
            }

            return true;
        }

        public GameObject CreateTripoHouse(
            Transform parent,
            string name,
            Vector3 pos,
            float yawDeg,
            float targetHeight = 6.2f)
        {
            if (!EnsureTripoHouseAssets())
            {
                return CreateCartoonHouse(parent, name, pos, yawDeg, new Vector3(6.6f, 3.8f, 5.4f),
                    new Color(0.96f, 0.90f, 0.80f), new Color(0.84f, 0.30f, 0.24f), true, false);
            }

            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            root.tag = "Obstacle";
            root.isStatic = true;

            GameObject houseInst = (GameObject)PrefabUtility.InstantiatePrefab(tripoHousePrefab, root.transform);
            if (houseInst == null) houseInst = Object.Instantiate(tripoHousePrefab, root.transform);
            houseInst.name = "CartoonHouse_Tripo";
            houseInst.transform.localPosition = Vector3.zero;
            houseInst.transform.localRotation = Quaternion.identity;
            houseInst.transform.localScale = Vector3.one;
            houseInst.isStatic = true;

            var mfs = houseInst.GetComponentsInChildren<MeshFilter>(true);
            Bounds totalBounds = new Bounds();
            bool hasBounds = false;

            foreach (var mf in mfs)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    if (tripoHouseMat != null) mr.sharedMaterial = tripoHouseMat;
                    mr.gameObject.isStatic = true;
                }

                if (!hasBounds) { totalBounds = mf.sharedMesh.bounds; hasBounds = true; }
                else totalBounds.Encapsulate(mf.sharedMesh.bounds);
            }

            if (hasBounds && totalBounds.size.y > 0.001f)
            {
                float s = targetHeight / totalBounds.size.y;
                houseInst.transform.localScale = Vector3.one * s;
                houseInst.transform.localPosition = new Vector3(-totalBounds.center.x * s, -totalBounds.min.y * s, -totalBounds.center.z * s);

                var col = root.AddComponent<BoxCollider>();
                col.size = new Vector3(totalBounds.size.x * s * 0.92f, targetHeight * 0.85f, totalBounds.size.z * s * 0.92f);
                col.center = new Vector3(0f, targetHeight * 0.425f, 0f);
            }

            return root;
        }

        private bool EnsureTripoHouseAssets()
        {
            if (tripoHouseChecked) return tripoHousePrefab != null;
            tripoHouseChecked = true;

            const string glbPath = "Assets/_Game/Models/CartoonHouse_Tripo.glb";
            if (!File.Exists(glbPath)) return false;

            tripoHousePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            if (tripoHousePrefab == null)
            {
                AssetDatabase.ImportAsset(glbPath, ImportAssetOptions.ForceUpdate);
                tripoHousePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            }
            if (tripoHousePrefab == null) return false;

            const string matPath = MatDir + "/Mat_CartoonHouse_Tripo.mat";
            tripoHouseMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (tripoHouseMat == null)
            {
                var mr = tripoHousePrefab.GetComponentInChildren<MeshRenderer>(true);
                Texture baseTex = null;
                if (mr != null && mr.sharedMaterial != null)
                {
                    var srcMat = mr.sharedMaterial;
                    if (srcMat.HasProperty("baseColorTexture")) baseTex = srcMat.GetTexture("baseColorTexture");
                    else if (srcMat.HasProperty("_BaseMap")) baseTex = srcMat.GetTexture("_BaseMap");
                    else if (srcMat.HasProperty("_MainTex")) baseTex = srcMat.GetTexture("_MainTex");
                }

                tripoHouseMat = new Material(liteShader);
                tripoHouseMat.name = "Mat_CartoonHouse_Tripo";
                if (baseTex != null) tripoHouseMat.SetTexture("_BaseMap", baseTex);
                tripoHouseMat.SetColor("_BaseColor", new Color(1.06f, 1.06f, 1.06f, 1f));
                tripoHouseMat.SetColor("_ShadowColor", new Color(0.56f, 0.62f, 0.78f, 1f));
                tripoHouseMat.SetFloat("_RampThreshold", 0.30f);
                tripoHouseMat.SetFloat("_RampSmooth", 0.10f);
                tripoHouseMat.SetFloat("_Saturation", 1.35f);
                tripoHouseMat.SetFloat("_OutlineThreshold", 0.74f);
                tripoHouseMat.SetFloat("_OutlineSmooth", 0.045f);
                tripoHouseMat.SetFloat("_OutlineStrength", 0.85f);
                tripoHouseMat.SetColor("_OutlineColor", new Color(0.05f, 0.04f, 0.08f, 1f));
                AssetDatabase.CreateAsset(tripoHouseMat, matPath);
            }

            return true;
        }

        public GameObject CreateCartoonBush(Transform parent, string name, Vector3 pos, float scale, Color color, bool hasFlowers = true)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * scale;
            root.tag = "Obstacle";
            root.isStatic = true;

            var col = root.AddComponent<SphereCollider>();
            col.radius = 0.62f;
            col.center = new Vector3(0f, 0.45f, 0f);

            Material bushMat = GetOrCreateToonMat($"Bush_{ColorUtility.ToHtmlStringRGB(color)}", color, null, 0.025f, useLite: true);
            CreatePrimitivePart(root.transform, "PuffA", smoothSphere, bushMat, new Vector3(0f, 0.42f, 0f), new Vector3(1.1f, 0.85f, 1.1f));
            CreatePrimitivePart(root.transform, "PuffB", smoothSphere, bushMat, new Vector3(-0.42f, 0.32f, 0.15f), new Vector3(0.75f, 0.65f, 0.75f));
            CreatePrimitivePart(root.transform, "PuffC", smoothSphere, bushMat, new Vector3(0.38f, 0.34f, -0.18f), new Vector3(0.75f, 0.65f, 0.75f));

            if (hasFlowers)
            {
                Material flowerMat = GetOrCreateToonMat("BushFlowerYellow", new Color(1.0f, 0.85f, 0.22f), null, 0.01f, new Color(0.45f, 0.32f, 0.05f), useLite: true);
                CreatePrimitivePart(root.transform, "Fl1", smoothSphere, flowerMat, new Vector3(-0.18f, 0.75f, 0.25f), Vector3.one * 0.18f, castShadows: false);
                CreatePrimitivePart(root.transform, "Fl2", smoothSphere, flowerMat, new Vector3(0.28f, 0.66f, -0.05f), Vector3.one * 0.16f, castShadows: false);
                CreatePrimitivePart(root.transform, "Fl3", smoothSphere, flowerMat, new Vector3(-0.35f, 0.52f, -0.22f), Vector3.one * 0.16f, castShadows: false);
            }

            return root;
        }

        // ====================================================================
        // CARTOON VEHICLES (SEDAN, TAXI, POLICE, VAN / PICKUP)
        // ====================================================================
        public enum VehicleStyle { Sedan, Taxi, Police, DeliveryVan }

        public GameObject CreateCartoonVehicle(
            Transform parent,
            string name,
            Vector3 pos,
            float yawDeg,
            VehicleStyle style,
            Color bodyColor)
        {
            return CreateCartoonVehicle(parent, name, pos, yawDeg, style, bodyColor, null, false, out _, out _);
        }

        public GameObject CreateCartoonVehicle(
            Transform parent,
            string name,
            Vector3 pos,
            float yawDeg,
            VehicleStyle style,
            Color bodyColor,
            CartoonCityAmbientLife ambientLife,
            bool isDynamicTraffic,
            out Transform visualBodyOut,
            out Transform[] wheelsOut)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            root.tag = "Obstacle";
            root.isStatic = !isDynamicTraffic;

            bool isVan = style == VehicleStyle.DeliveryVan;
            float carLen = isVan ? 4.45f : 4.05f;
            float carWidth = 1.92f;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.82f, 0f);
            col.size = new Vector3(carWidth + 0.12f, 1.55f, carLen + 0.12f);

            var bodyPivot = new GameObject("VisualBody");
            bodyPivot.transform.SetParent(root.transform, false);
            bodyPivot.isStatic = !isDynamicTraffic;
            visualBodyOut = bodyPivot.transform;

            Color paint = style == VehicleStyle.Taxi
                ? new Color(1.0f, 0.78f, 0.12f)
                : (style == VehicleStyle.Police ? new Color(0.14f, 0.25f, 0.56f) : bodyColor);

            Material paintMat = GetOrCreateToonMat($"CarPaint_{ColorUtility.ToHtmlStringRGB(paint)}", paint, null, 0.028f);
            Material whiteRoofMat = GetOrCreateToonMat("CarWhiteRoof", new Color(0.94f, 0.96f, 0.98f), null, 0.026f);
            Material glassMat = GetOrCreateToonMat("CarGlass", new Color(0.22f, 0.36f, 0.52f), null, 0.015f, new Color(0.08f, 0.14f, 0.22f));
            Material bumperMat = GetOrCreateToonMat("CarBumper", new Color(0.22f, 0.23f, 0.27f), null, 0.02f);
            Material tireMat = GetOrCreateToonMat("CarTire", new Color(0.10f, 0.10f, 0.12f), null, 0.02f, useLite: true);
            Material rimMat = GetOrCreateToonMat("CarRim", new Color(0.78f, 0.82f, 0.88f), null, 0.01f, useLite: true);
            Material headlightMat = GetOrCreateToonMat("CarHeadlight", new Color(1.0f, 0.94f, 0.7f), null, 0f, new Color(2.2f, 1.9f, 1.1f));
            Material taillightMat = GetOrCreateToonMat("CarTaillight", new Color(1.0f, 0.2f, 0.18f), null, 0f, new Color(1.6f, 0.22f, 0.18f));

            // 1. Lower Chassis
            CreatePrimitivePart(bodyPivot.transform, "Chassis", smoothCube, paintMat,
                new Vector3(0f, 0.62f, 0f), new Vector3(carWidth, 0.66f, carLen), staticObj: !isDynamicTraffic);

            // 2. Bumpers
            CreatePrimitivePart(bodyPivot.transform, "FrontBumper", smoothCube, bumperMat,
                new Vector3(0f, 0.36f, carLen * 0.5f + 0.04f), new Vector3(carWidth + 0.06f, 0.22f, 0.18f), staticObj: !isDynamicTraffic);
            CreatePrimitivePart(bodyPivot.transform, "RearBumper", smoothCube, bumperMat,
                new Vector3(0f, 0.36f, -carLen * 0.5f - 0.04f), new Vector3(carWidth + 0.06f, 0.22f, 0.18f), staticObj: !isDynamicTraffic);

            // 3. Cabin
            if (isVan)
            {
                CreatePrimitivePart(bodyPivot.transform, "CargoCabin", smoothCube, paintMat,
                    new Vector3(0f, 1.28f, -0.35f), new Vector3(carWidth - 0.08f, 0.82f, 3.35f), staticObj: !isDynamicTraffic);
                CreatePrimitivePart(bodyPivot.transform, "Windshield", smoothCube, glassMat,
                    new Vector3(0f, 1.24f, 1.35f), new Vector3(carWidth - 0.26f, 0.58f, 0.10f), Quaternion.Euler(-16f, 0f, 0f), castShadows: false, staticObj: !isDynamicTraffic);
            }
            else
            {
                Material cabinMat = style == VehicleStyle.Police ? whiteRoofMat : paintMat;
                CreatePrimitivePart(bodyPivot.transform, "Cabin", smoothCube, cabinMat,
                    new Vector3(0f, 1.18f, -0.18f), new Vector3(carWidth - 0.22f, 0.60f, 2.05f), staticObj: !isDynamicTraffic);

                // Windshields & Side Glass
                CreatePrimitivePart(bodyPivot.transform, "WindshieldF", smoothCube, glassMat,
                    new Vector3(0f, 1.16f, 0.85f), new Vector3(carWidth - 0.36f, 0.48f, 0.12f), Quaternion.Euler(-22f, 0f, 0f), castShadows: false, staticObj: !isDynamicTraffic);
                CreatePrimitivePart(bodyPivot.transform, "WindshieldR", smoothCube, glassMat,
                    new Vector3(0f, 1.16f, -1.21f), new Vector3(carWidth - 0.36f, 0.46f, 0.12f), Quaternion.Euler(22f, 0f, 0f), castShadows: false, staticObj: !isDynamicTraffic);
                CreatePrimitivePart(bodyPivot.transform, "SideGlass", smoothCube, glassMat,
                    new Vector3(0f, 1.20f, -0.18f), new Vector3(carWidth - 0.18f, 0.38f, 1.68f), castShadows: false, staticObj: !isDynamicTraffic);
            }

            // 4. Special Roof Accents (Taxi / Police)
            if (style == VehicleStyle.Taxi)
            {
                Material taxiSignMat = GetOrCreateToonMat("TaxiSign", new Color(1f, 0.95f, 0.55f), null, 0.015f, new Color(1.6f, 1.4f, 0.4f));
                CreatePrimitivePart(bodyPivot.transform, "TaxiRoofSign", smoothCube, taxiSignMat,
                    new Vector3(0f, 1.58f, -0.15f), new Vector3(0.62f, 0.22f, 0.32f), castShadows: false, staticObj: !isDynamicTraffic);
            }
            else if (style == VehicleStyle.Police)
            {
                Material redSirene = GetOrCreateToonMat("PoliceRedSiren", new Color(1f, 0.2f, 0.2f), null, 0f, new Color(2.4f, 0.25f, 0.25f));
                Material blueSirene = GetOrCreateToonMat("PoliceBlueSiren", new Color(0.2f, 0.55f, 1f), null, 0f, new Color(0.25f, 1.0f, 2.6f));
                var rLight = CreatePrimitivePart(bodyPivot.transform, "SirenR", smoothCube, redSirene,
                    new Vector3(-0.24f, 1.56f, -0.15f), new Vector3(0.42f, 0.16f, 0.26f), castShadows: false, staticObj: !isDynamicTraffic);
                var bLight = CreatePrimitivePart(bodyPivot.transform, "SirenB", smoothCube, blueSirene,
                    new Vector3(0.24f, 1.56f, -0.15f), new Vector3(0.42f, 0.16f, 0.26f), castShadows: false, staticObj: !isDynamicTraffic);

                if (ambientLife != null)
                {
                    ambientLife.RegisterBlinkingAccent(rLight.GetComponent<Renderer>(), Color.red, new Color(2.4f, 0.25f, 0.25f), 7f, 0f);
                    ambientLife.RegisterBlinkingAccent(bLight.GetComponent<Renderer>(), Color.blue, new Color(0.25f, 1.0f, 2.6f), 7f, 3.14f);
                }
            }

            // 5. Headlights & Taillights
            float frontLightZ = carLen * 0.5f + 0.01f;
            float rearLightZ = -carLen * 0.5f - 0.01f;
            CreatePrimitivePart(bodyPivot.transform, "HL_L", smoothCube, headlightMat, new Vector3(-0.66f, 0.66f, frontLightZ), new Vector3(0.32f, 0.20f, 0.08f), castShadows: false, staticObj: !isDynamicTraffic);
            CreatePrimitivePart(bodyPivot.transform, "HL_R", smoothCube, headlightMat, new Vector3(0.66f, 0.66f, frontLightZ), new Vector3(0.32f, 0.20f, 0.08f), castShadows: false, staticObj: !isDynamicTraffic);
            CreatePrimitivePart(bodyPivot.transform, "TL_L", smoothCube, taillightMat, new Vector3(-0.66f, 0.66f, rearLightZ), new Vector3(0.32f, 0.18f, 0.08f), castShadows: false, staticObj: !isDynamicTraffic);
            CreatePrimitivePart(bodyPivot.transform, "TL_R", smoothCube, taillightMat, new Vector3(0.66f, 0.66f, rearLightZ), new Vector3(0.32f, 0.18f, 0.08f), castShadows: false, staticObj: !isDynamicTraffic);

            // 6. 4 Wheels
            Vector3[] wOffsets =
            {
                new Vector3(-carWidth * 0.5f - 0.02f, 0.34f, carLen * 0.31f),
                new Vector3( carWidth * 0.5f + 0.02f, 0.34f, carLen * 0.31f),
                new Vector3(-carWidth * 0.5f - 0.02f, 0.34f, -carLen * 0.31f),
                new Vector3( carWidth * 0.5f + 0.02f, 0.34f, -carLen * 0.31f),
            };
            wheelsOut = new Transform[4];
            for (int w = 0; w < 4; w++)
            {
                var wPivot = new GameObject($"Wheel_{w}");
                wPivot.transform.SetParent(root.transform, false);
                wPivot.transform.localPosition = wOffsets[w];
                wPivot.isStatic = !isDynamicTraffic;

                CreatePrimitivePart(wPivot.transform, "Tire", smoothCyl, tireMat,
                    Vector3.zero, new Vector3(0.68f, 0.16f, 0.68f), Quaternion.Euler(0f, 0f, 90f), staticObj: !isDynamicTraffic);
                CreatePrimitivePart(wPivot.transform, "Rim", smoothCyl, rimMat,
                    Vector3.zero, new Vector3(0.38f, 0.18f, 0.38f), Quaternion.Euler(0f, 0f, 90f), castShadows: false, staticObj: !isDynamicTraffic);
                wheelsOut[w] = wPivot.transform;
            }

            return root;
        }

        // ====================================================================
        // TRAFFIC LIGHTS, STREETLAMPS, FOUNTAIN & URBAN OBSTACLES
        // ====================================================================
        public GameObject CreateTrafficLight(Transform parent, string name, Vector3 pos, float yawDeg, bool eastWestPhase, CartoonCityAmbientLife ambientLife)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            root.tag = "Obstacle";

            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 0.25f;
            col.height = 3.5f;
            col.center = new Vector3(0f, 1.75f, 0f);

            Material poleMat = GetOrCreateToonMat("TrafficPole", new Color(0.22f, 0.24f, 0.28f), null, 0.025f);
            Material boxMat = GetOrCreateToonMat("TrafficHousing", new Color(0.14f, 0.15f, 0.18f), null, 0.025f);
            Material bulbBaseMat = GetOrCreateToonMat("TrafficBulbShared", Color.white, null, 0f, Color.black, useLite: true);

            CreatePrimitivePart(root.transform, "Post", smoothCyl, poleMat, new Vector3(0f, 1.75f, 0f), new Vector3(0.18f, 1.75f, 0.18f));
            CreatePrimitivePart(root.transform, "Arm", smoothCube, poleMat, new Vector3(0.45f, 3.35f, 0f), new Vector3(1.1f, 0.14f, 0.14f));
            CreatePrimitivePart(root.transform, "SignalBox", smoothCube, boxMat, new Vector3(0.85f, 2.95f, 0f), new Vector3(0.42f, 1.05f, 0.42f));

            var red = CreatePrimitivePart(root.transform, "BulbRed", smoothSphere, bulbBaseMat, new Vector3(0.85f, 3.28f, 0.20f), Vector3.one * 0.24f, castShadows: false, staticObj: false);
            var yel = CreatePrimitivePart(root.transform, "BulbYellow", smoothSphere, bulbBaseMat, new Vector3(0.85f, 2.95f, 0.20f), Vector3.one * 0.24f, castShadows: false, staticObj: false);
            var grn = CreatePrimitivePart(root.transform, "BulbGreen", smoothSphere, bulbBaseMat, new Vector3(0.85f, 2.62f, 0.20f), Vector3.one * 0.24f, castShadows: false, staticObj: false);

            // Second bulb set on opposite/side face so visible from isometric camera
            CreatePrimitivePart(root.transform, "BulbRedBack", smoothSphere, bulbBaseMat, new Vector3(0.85f, 3.28f, -0.20f), Vector3.one * 0.22f, castShadows: false, staticObj: false);

            if (ambientLife != null)
            {
                ambientLife.RegisterTrafficLight(red.GetComponent<Renderer>(), yel.GetComponent<Renderer>(), grn.GetComponent<Renderer>(), eastWestPhase);
            }

            return root;
        }

        public GameObject CreateStreetLamp(Transform parent, string name, Vector3 pos, bool spawnPointLight = true)
        {
            var lamp = new GameObject(name);
            lamp.transform.SetParent(parent, false);
            lamp.transform.position = pos;
            lamp.tag = "Obstacle";

            Material ironMat = GetOrCreateToonMat("WroughtIron", new Color(0.18f, 0.19f, 0.24f), null, 0.025f);
            Material glassMat = GetOrCreateToonMat("LanternGlass", new Color(1f, 0.88f, 0.48f), null, 0.02f, new Color(2.3f, 1.45f, 0.45f));

            CreatePrimitivePart(lamp.transform, "Pole", smoothCyl, ironMat, new Vector3(0f, 1.45f, 0f), new Vector3(0.16f, 1.45f, 0.16f));
            CreatePrimitivePart(lamp.transform, "LanternHead", smoothCube, glassMat, new Vector3(0f, 2.95f, 0f), new Vector3(0.44f, 0.54f, 0.44f), castShadows: false);
            CreatePrimitivePart(lamp.transform, "LanternCap", smoothCube, ironMat, new Vector3(0f, 3.28f, 0f), new Vector3(0.58f, 0.14f, 0.58f));

            var col = lamp.AddComponent<CapsuleCollider>();
            col.radius = 0.24f;
            col.height = 2.8f;
            col.center = new Vector3(0f, 1.4f, 0f);

            if (spawnPointLight)
            {
                var lightObj = new GameObject("LampLight");
                lightObj.transform.SetParent(lamp.transform, false);
                lightObj.transform.localPosition = new Vector3(0f, 2.65f, 0f);
                var light = lightObj.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1.0f, 0.74f, 0.36f);
                light.intensity = 9.5f;
                light.range = 9.5f;
                light.shadows = LightShadows.None;
            }

            return lamp;
        }

        public GameObject CreateParkFountain(Transform parent, string name, Vector3 pos, CartoonCityAmbientLife ambientLife)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.tag = "Obstacle";

            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 2.55f;
            col.height = 2.0f;
            col.center = new Vector3(0f, 1.0f, 0f);

            Material stoneMat = GetOrCreateToonMat("FountainStone", new Color(0.74f, 0.76f, 0.82f), null, 0.03f);
            Material waterMat = GetOrCreateToonMat("FountainWater", new Color(0.28f, 0.84f, 1.0f), null, 0.015f, new Color(0.35f, 1.15f, 1.55f), useLite: true);

            CreatePrimitivePart(root.transform, "BasinRim", smoothCyl, stoneMat, new Vector3(0f, 0.25f, 0f), new Vector3(5.2f, 0.25f, 5.2f));
            var water = CreatePrimitivePart(root.transform, "WaterPool", smoothCyl, waterMat, new Vector3(0f, 0.45f, 0f), new Vector3(4.35f, 0.12f, 4.35f), castShadows: false, staticObj: false);
            CreatePrimitivePart(root.transform, "CenterSpire", smoothCyl, stoneMat, new Vector3(0f, 1.15f, 0f), new Vector3(1.1f, 0.9f, 1.1f));
            CreatePrimitivePart(root.transform, "UpperBowl", smoothCyl, stoneMat, new Vector3(0f, 1.85f, 0f), new Vector3(2.2f, 0.22f, 2.2f));
            CreatePrimitivePart(root.transform, "TopSpout", smoothSphere, waterMat, new Vector3(0f, 2.25f, 0f), new Vector3(0.75f, 0.65f, 0.75f), castShadows: false, staticObj: false);

            var lightObj = new GameObject("FountainGlow");
            lightObj.transform.SetParent(root.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            var light = lightObj.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.32f, 0.86f, 1.0f);
            light.intensity = 10f;
            light.range = 10f;
            light.shadows = LightShadows.None;

            if (ambientLife != null)
            {
                ambientLife.RegisterFountainWater(water.transform);
            }

            return root;
        }

        public GameObject CreateParkBench(Transform parent, string name, Vector3 pos, float yawDeg)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            root.tag = "Obstacle";
            root.isStatic = true;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.55f, 0f);
            col.size = new Vector3(2.1f, 1.1f, 0.85f);

            Material woodMat = GetOrCreateToonMat("BenchWood", new Color(0.64f, 0.39f, 0.20f), null, 0.025f);
            Material legMat = GetOrCreateToonMat("WroughtIron", new Color(0.18f, 0.19f, 0.24f), null, 0.025f);

            CreatePrimitivePart(root.transform, "Seat", smoothCube, woodMat, new Vector3(0f, 0.48f, 0.05f), new Vector3(2.0f, 0.14f, 0.62f));
            CreatePrimitivePart(root.transform, "Backrest", smoothCube, woodMat, new Vector3(0f, 0.90f, -0.26f), new Vector3(2.0f, 0.45f, 0.12f), Quaternion.Euler(-12f, 0f, 0f));
            CreatePrimitivePart(root.transform, "LegL", smoothCube, legMat, new Vector3(-0.82f, 0.25f, 0f), new Vector3(0.14f, 0.50f, 0.65f));
            CreatePrimitivePart(root.transform, "LegR", smoothCube, legMat, new Vector3(0.82f, 0.25f, 0f), new Vector3(0.14f, 0.50f, 0.65f));

            return root;
        }

        public GameObject CreatePicketFence(Transform parent, string name, Vector3 pos, float yawDeg, float length)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            root.tag = "Obstacle";
            root.isStatic = true;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.5f, 0f);
            col.size = new Vector3(length, 1.0f, 0.3f);

            Material fenceMat = GetOrCreateToonMat("PicketWhite", new Color(0.92f, 0.91f, 0.86f), null, 0.02f);
            CreatePrimitivePart(root.transform, "RailTop", smoothCube, fenceMat, new Vector3(0f, 0.72f, 0f), new Vector3(length, 0.10f, 0.12f));
            CreatePrimitivePart(root.transform, "RailBot", smoothCube, fenceMat, new Vector3(0f, 0.28f, 0f), new Vector3(length, 0.10f, 0.12f));

            int posts = Mathf.Max(2, Mathf.RoundToInt(length / 0.58f));
            for (int i = 0; i < posts; i++)
            {
                float x = Mathf.Lerp(-length * 0.46f, length * 0.46f, i / (float)(posts - 1));
                CreatePrimitivePart(root.transform, $"Post_{i}", smoothCube, fenceMat, new Vector3(x, 0.48f, 0f), new Vector3(0.16f, 0.96f, 0.14f), castShadows: false);
            }

            return root;
        }

        public GameObject CreateFireHydrant(Transform parent, string name, Vector3 pos)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.tag = "Obstacle";
            root.isStatic = true;

            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 0.26f;
            col.height = 1.0f;
            col.center = new Vector3(0f, 0.5f, 0f);

            Material redMat = GetOrCreateToonMat("HydrantRed", new Color(0.92f, 0.18f, 0.18f), null, 0.022f, useLite: true);
            Material capMat = GetOrCreateToonMat("HydrantSilver", new Color(0.80f, 0.84f, 0.90f), null, 0.015f, useLite: true);

            CreatePrimitivePart(root.transform, "Body", smoothCyl, redMat, new Vector3(0f, 0.40f, 0f), new Vector3(0.36f, 0.40f, 0.36f));
            CreatePrimitivePart(root.transform, "Dome", smoothSphere, redMat, new Vector3(0f, 0.80f, 0f), new Vector3(0.38f, 0.26f, 0.38f), castShadows: false);
            CreatePrimitivePart(root.transform, "Nozzle", smoothCyl, capMat, new Vector3(0f, 0.56f, 0f), new Vector3(0.14f, 0.28f, 0.14f), Quaternion.Euler(0f, 0f, 90f), castShadows: false);

            return root;
        }

        public GameObject CreateTrafficCone(Transform parent, string name, Vector3 pos)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.tag = "Obstacle";
            root.isStatic = true;

            var col = root.AddComponent<CapsuleCollider>();
            col.radius = 0.28f;
            col.height = 0.85f;
            col.center = new Vector3(0f, 0.42f, 0f);

            Material orangeMat = GetOrCreateToonMat("ConeOrange", new Color(1.0f, 0.42f, 0.08f), null, 0.02f, useLite: true);
            Material stripeMat = GetOrCreateToonMat("ConeWhite", new Color(0.96f, 0.97f, 0.99f), null, 0.01f, useLite: true);

            CreatePrimitivePart(root.transform, "Base", smoothCube, orangeMat, new Vector3(0f, 0.06f, 0f), new Vector3(0.56f, 0.12f, 0.56f), castShadows: false);
            CreatePrimitivePart(root.transform, "Cone", smoothCone, orangeMat, new Vector3(0f, 0.46f, 0f), new Vector3(0.42f, 0.72f, 0.42f));
            CreatePrimitivePart(root.transform, "Reflector", smoothCyl, stripeMat, new Vector3(0f, 0.48f, 0f), new Vector3(0.28f, 0.08f, 0.28f), castShadows: false);

            return root;
        }

        public GameObject CreateRoadBarrier(Transform parent, string name, Vector3 pos, float yawDeg)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            root.tag = "Obstacle";
            root.isStatic = true;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.55f, 0f);
            col.size = new Vector3(2.2f, 1.1f, 0.5f);

            Material yellowMat = GetOrCreateToonMat("BarrierYellow", new Color(1.0f, 0.76f, 0.12f), null, 0.025f);
            Material darkMat = GetOrCreateToonMat("BarrierDark", new Color(0.16f, 0.16f, 0.20f), null, 0.02f);

            CreatePrimitivePart(root.transform, "Board", smoothCube, yellowMat, new Vector3(0f, 0.75f, 0f), new Vector3(2.15f, 0.55f, 0.18f));
            CreatePrimitivePart(root.transform, "Stripe1", smoothCube, darkMat, new Vector3(-0.55f, 0.75f, 0f), new Vector3(0.28f, 0.56f, 0.22f), Quaternion.Euler(0f, 0f, -20f), castShadows: false);
            CreatePrimitivePart(root.transform, "Stripe2", smoothCube, darkMat, new Vector3(0.15f, 0.75f, 0f), new Vector3(0.28f, 0.56f, 0.22f), Quaternion.Euler(0f, 0f, -20f), castShadows: false);
            CreatePrimitivePart(root.transform, "Stripe3", smoothCube, darkMat, new Vector3(0.75f, 0.75f, 0f), new Vector3(0.28f, 0.56f, 0.22f), Quaternion.Euler(0f, 0f, -20f), castShadows: false);
            CreatePrimitivePart(root.transform, "LegL", smoothCube, darkMat, new Vector3(-0.85f, 0.35f, 0f), new Vector3(0.16f, 0.70f, 0.45f));
            CreatePrimitivePart(root.transform, "LegR", smoothCube, darkMat, new Vector3(0.85f, 0.35f, 0f), new Vector3(0.16f, 0.70f, 0.45f));

            return root;
        }

        public GameObject CreateDumpsterOrContainer(Transform parent, string name, Vector3 pos, float yawDeg, Vector3 size, Color color)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            root.tag = "Obstacle";
            root.isStatic = true;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, size.y * 0.5f, 0f);
            col.size = size;

            Material bodyMat = GetOrCreateToonMat($"Cargo_{ColorUtility.ToHtmlStringRGB(color)}", color, null, 0.03f);
            Material lidMat = GetOrCreateToonMat("CargoLid", new Color(0.18f, 0.19f, 0.23f), null, 0.025f);

            CreatePrimitivePart(root.transform, "Box", smoothCube, bodyMat, new Vector3(0f, size.y * 0.5f, 0f), size);
            CreatePrimitivePart(root.transform, "TrimTop", smoothCube, lidMat, new Vector3(0f, size.y + 0.06f, 0f), new Vector3(size.x + 0.1f, 0.14f, size.z + 0.1f));

            return root;
        }

        public GameObject CreateWoodenCrate(Transform parent, string name, Vector3 pos, float size = 1.0f, float yawDeg = 0f)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            root.tag = "Obstacle";
            root.isStatic = true;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, size * 0.5f, 0f);
            col.size = new Vector3(size, size, size);

            Material woodMat = GetOrCreateToonMat("CrateWood", new Color(0.68f, 0.45f, 0.24f), null, 0.026f);
            Material trimMat = GetOrCreateToonMat("CrateFrame", new Color(0.45f, 0.28f, 0.14f), null, 0.02f);

            CreatePrimitivePart(root.transform, "Inner", smoothCube, woodMat, new Vector3(0f, size * 0.5f, 0f), Vector3.one * (size * 0.94f));
            CreatePrimitivePart(root.transform, "BandTop", smoothCube, trimMat, new Vector3(0f, size * 0.88f, 0f), new Vector3(size * 1.02f, size * 0.16f, size * 1.02f), castShadows: false);
            CreatePrimitivePart(root.transform, "BandBot", smoothCube, trimMat, new Vector3(0f, size * 0.12f, 0f), new Vector3(size * 1.02f, size * 0.16f, size * 1.02f), castShadows: false);

            return root;
        }

        public GameObject CreateParkRock(Transform parent, string name, Vector3 pos, float scale = 1.0f)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.localScale = new Vector3(scale * 1.25f, scale * 0.85f, scale * 1.1f);
            root.tag = "Obstacle";
            root.isStatic = true;

            var col = root.AddComponent<SphereCollider>();
            col.radius = 0.5f;
            col.center = new Vector3(0f, 0.35f, 0f);

            Material rockMat = GetOrCreateToonMat("ParkRock", new Color(0.50f, 0.53f, 0.60f), null, 0.025f, useLite: true);
            CreatePrimitivePart(root.transform, "BoulderMain", smoothSphere, rockMat, new Vector3(0f, 0.38f, 0f), new Vector3(1.1f, 0.85f, 1.0f));
            CreatePrimitivePart(root.transform, "BoulderSide", smoothSphere, rockMat, new Vector3(0.42f, 0.24f, 0.22f), new Vector3(0.65f, 0.52f, 0.65f), castShadows: false);

            return root;
        }
    }
}
