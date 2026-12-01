using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Survival2D.Core;
using Survival2D.Enemies;

namespace Survival2D.Editor
{
    /// <summary>
    /// Builds a compact, atmospheric 64x64 Medieval Village arena using only the user's
    /// CartoonHouse_Tripo.glb and CartoonTree_Tripo.glb, cobblestone paths, stone courtyard,
    /// flickering fire braziers, wooden crates, village pond, and a surrounding castle moat with bridges.
    /// </summary>
    [InitializeOnLoad]
    public static class CartoonCityExpansion
    {
        private const string ScenePath = "Assets/_Game/Scenes/HadesStyle.unity";
        private const string SettingsDir = "Assets/_Game/Settings";
        private const string CityRootName = "DungeonArena";
        private const string AutoOrganizeKey = "Survival2D_MedievalMap_v1";

        static CartoonCityExpansion()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (EditorPrefs.GetBool(AutoOrganizeKey, false)) return;
                EditorPrefs.SetBool(AutoOrganizeKey, true);
                ExpandCityInCurrentOrDefaultScene(showDialog: false);
            };
        }

        [MenuItem("Survival Game/10. Gerar Mapa Medieval Compacto (Casas e Árvores GLB)")]
        public static void ExpandCityMenu()
        {
            ExpandCityInCurrentOrDefaultScene(showDialog: true);
        }

        public static void ExpandCityBatch()
        {
            ExpandCityInCurrentOrDefaultScene(showDialog: false);
        }

        public static void ExpandCityInCurrentOrDefaultScene(bool showDialog)
        {
            if (File.Exists(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            RegisterRequiredTags();
            UpdateURPShadowAndBatching();
            EnsureLightingAndPostProcessing();

            RemoveExistingByName(CityRootName);
            RemoveExistingByName("CartoonCity");
            RemoveExistingByName("CityAmbientLife");
            RemoveExistingByName("AmbientCityParticles");

            var cityRoot = new GameObject(CityRootName);
            var ambientObj = new GameObject("CityAmbientLife");
            var ambientLife = ambientObj.AddComponent<CartoonCityAmbientLife>();

            var factory = new CityPropFactory();

            BuildMedievalGroundAndPaths(cityRoot.transform, factory);
            BuildMedievalCourtyard(cityRoot.transform, factory);
            BuildMedievalVillageHousesAndTrees(cityRoot.transform, factory, ambientLife);
            BuildMedievalMoatAndPerimeter(cityRoot.transform, factory, ambientLife);
            BuildAmbientFireflyParticles(cityRoot.transform);

            UpdateSpawnerForMedievalMap();
            UpdateCameraForMedievalMap();
            EnsureCharacterOcclusionSilhouettes();

            EditorUtility.SetDirty(cityRoot);
            EditorUtility.SetDirty(ambientObj);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[CartoonCityExpansion] Mapa Medieval compacto (64x64) construído com sucesso em HadesStyle.unity!");

            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "Mapa Medieval Construído!",
                    "Mapa reduzido e transformado em Vila Medieval (64x64):\n" +
                    "• Apenas suas casas (CartoonHouse_Tripo) e árvores (CartoonTree_Tripo)\n" +
                    "• Praça central de pedra, caminhos medievais, tocheiros e caixotes\n" +
                    "• Lagoa com água cartoon e fosso/rio ao redor com 4 pontes\n\n" +
                    "Aperte PLAY para explorar!",
                    "Explorar Agora!"
                );
            }
        }

        // ====================================================================
        // MEDIEVAL GROUND, COURTYARD & COBBLESTONE PATHS
        // ====================================================================
        private static void BuildMedievalGroundAndPaths(Transform parent, CityPropFactory factory)
        {
            var groundColliderObj = new GameObject("CityGroundCollider");
            groundColliderObj.transform.SetParent(parent, false);
            var box = groundColliderObj.AddComponent<BoxCollider>();
            box.size = new Vector3(110f, 2f, 110f);
            box.center = new Vector3(0f, -1f, 0f);

            Texture2D stoneTex = DungeonTextureGenerator.GetOrCreateStoneFloorTexture();
            Texture2D grassTex = CityTextureAndMeshFactory.GetOrCreateGrassTexture();

            Material outerEarthMat = factory.GetOrCreateToonMat("OuterEarth", new Color(0.16f, 0.24f, 0.16f), grassTex, 0f, null, new Vector2(22f, 22f), useLite: true);
            Material meadowMat = factory.GetOrCreateToonMat("MedievalMeadow", new Color(0.88f, 0.96f, 0.84f), grassTex, 0f, null, new Vector2(14f, 14f), useLite: true);
            Material courtyardMat = factory.GetOrCreateToonMat("PlazaStoneFloor", new Color(0.92f, 0.90f, 0.88f), stoneTex, 0f, null, new Vector2(6f, 6f), useLite: true);
            Material pathNSMat = factory.GetOrCreateToonMat("MedievalPathNS", new Color(0.86f, 0.84f, 0.80f), stoneTex, 0f, null, new Vector2(2f, 8f), useLite: true);
            Material pathEWMat = factory.GetOrCreateToonMat("MedievalPathEW", new Color(0.86f, 0.84f, 0.80f), stoneTex, 0f, null, new Vector2(8f, 2f), useLite: true);

            // Outer grass backdrop
            CreateFlatQuad(groundColliderObj.transform, "BackdropBase", outerEarthMat, Vector3.zero, new Vector2(110f, 110f));

            // Playable 57x57 medieval village meadow
            CreateFlatQuad(parent, "VillageMeadow", meadowMat, new Vector3(0f, 0.006f, 0f), new Vector2(58f, 58f));

            // Central 20x20 cobblestone courtyard
            CreateFlatQuad(parent, "CentralPlazaFloor", courtyardMat, new Vector3(0f, 0.010f, 0f), new Vector2(20f, 20f));

            // 4 Cobblestone village paths radiating N/S/E/W to the moat bridges
            CreateFlatQuad(parent, "StonePath_North", pathNSMat, new Vector3(0f, 0.011f, 19.2f), new Vector2(6.2f, 19.2f));
            CreateFlatQuad(parent, "StonePath_South", pathNSMat, new Vector3(0f, 0.011f, -19.2f), new Vector2(6.2f, 19.2f));
            CreateFlatQuad(parent, "StonePath_East", pathEWMat, new Vector3(19.2f, 0.011f, 0f), new Vector2(19.2f, 6.2f));
            CreateFlatQuad(parent, "StonePath_West", pathEWMat, new Vector3(-19.2f, 0.011f, 0f), new Vector2(19.2f, 6.2f));
        }

        // ====================================================================
        // MEDIEVAL CENTRAL COURTYARD
        // ====================================================================
        private static void BuildMedievalCourtyard(Transform parent, CityPropFactory factory)
        {
            var plaza = new GameObject("CentralPlaza");
            plaza.transform.SetParent(parent, false);

            Texture2D circleTex = DungeonTextureGenerator.GetOrCreateMagicCircleTexture();
            Texture2D wallTex = DungeonTextureGenerator.GetOrCreateStoneWallTexture();
            Mesh cube = DungeonTextureGenerator.GetOrCreateSmoothCubeMesh();

            CreateFloorDecal(plaza.transform, "MagicCircle_Decal", circleTex, new Vector3(0f, 0.015f, 0f), 6.8f, true, new Color(0.35f, 0.85f, 1.3f));

            Material wallMat = factory.GetOrCreateToonMat("PlazaStoneWall", new Color(0.84f, 0.82f, 0.86f), wallTex, 0.030f, null, new Vector2(2.5f, 1f));

            // Low medieval stone courtyard corner walls leaving wide 8.6m gateways (-4.3..+4.3)
            float pEdge = 10.2f;
            float segLen = 5.9f;
            float segOffset = 7.3f;
            CreateObstacleBlock(plaza.transform, "CourtyardWall_NW_N", cube, wallMat, new Vector3(-segOffset, 0.65f, pEdge), new Vector3(segLen, 1.3f, 0.85f));
            CreateObstacleBlock(plaza.transform, "CourtyardWall_NE_N", cube, wallMat, new Vector3(segOffset, 0.65f, pEdge), new Vector3(segLen, 1.3f, 0.85f));
            CreateObstacleBlock(plaza.transform, "CourtyardWall_SW_S", cube, wallMat, new Vector3(-segOffset, 0.65f, -pEdge), new Vector3(segLen, 1.3f, 0.85f));
            CreateObstacleBlock(plaza.transform, "CourtyardWall_SE_S", cube, wallMat, new Vector3(segOffset, 0.65f, -pEdge), new Vector3(segLen, 1.3f, 0.85f));
            CreateObstacleBlock(plaza.transform, "CourtyardWall_NW_W", cube, wallMat, new Vector3(-pEdge, 0.65f, segOffset), new Vector3(0.85f, 1.3f, segLen));
            CreateObstacleBlock(plaza.transform, "CourtyardWall_SW_W", cube, wallMat, new Vector3(-pEdge, 0.65f, -segOffset), new Vector3(0.85f, 1.3f, segLen));
            CreateObstacleBlock(plaza.transform, "CourtyardWall_NE_E", cube, wallMat, new Vector3(pEdge, 0.65f, segOffset), new Vector3(0.85f, 1.3f, segLen));
            CreateObstacleBlock(plaza.transform, "CourtyardWall_SE_E", cube, wallMat, new Vector3(pEdge, 0.65f, -segOffset), new Vector3(0.85f, 1.3f, segLen));

            // Flickering Medieval Fire Braziers framing the 4 gateways
            CreateBrazier(plaza.transform, factory, new Vector3(-4.4f, 0f, 9.4f));
            CreateBrazier(plaza.transform, factory, new Vector3( 4.4f, 0f, 9.4f));
            CreateBrazier(plaza.transform, factory, new Vector3(-4.4f, 0f, -9.4f));
            CreateBrazier(plaza.transform, factory, new Vector3( 4.4f, 0f, -9.4f));

            // Wooden crates & benches in courtyard corners
            factory.CreateWoodenCrate(plaza.transform, "CourtyardCrate_NW", new Vector3(-8.4f, 0f, 8.2f), 1.05f, 14f);
            factory.CreateWoodenCrate(plaza.transform, "CourtyardCrate_SE", new Vector3(8.4f, 0f, -8.2f), 1.05f, -18f);
            factory.CreateParkBench(plaza.transform, "CourtyardBench_NE", new Vector3(7.5f, 0f, 8.6f), 0f);
            factory.CreateParkBench(plaza.transform, "CourtyardBench_SW", new Vector3(-7.5f, 0f, -8.6f), 180f);
        }

        // ====================================================================
        // MEDIEVAL VILLAGE: ONLY USER'S HOUSE (Tripo) & TREE (Tripo) + WATER POND
        // ====================================================================
        private static void BuildMedievalVillageHousesAndTrees(Transform parent, CityPropFactory factory, CartoonCityAmbientLife ambientLife)
        {
            var root = new GameObject("MedievalVillage");
            root.transform.SetParent(parent, false);

            // 6 Houses using ONLY the user's CartoonHouse_Tripo.glb around the 4 quadrants
            factory.CreateTripoHouse(root.transform, "MedievalHouse_NW_1", new Vector3(-13.5f, 0f, 16.5f), 145f, 6.2f);
            factory.CreateTripoHouse(root.transform, "MedievalHouse_NW_2", new Vector3(-22.5f, 0f, 11.5f), 90f, 6.4f);
            factory.CreateTripoHouse(root.transform, "MedievalHouse_NE_1", new Vector3( 13.5f, 0f, 12.5f), -135f, 6.2f);
            factory.CreateTripoHouse(root.transform, "MedievalHouse_SE_1", new Vector3( 14.5f, 0f, -14.5f), -45f, 6.4f);
            factory.CreateTripoHouse(root.transform, "MedievalHouse_SE_2", new Vector3( 22.5f, 0f, -21.5f), 0f, 6.0f);
            factory.CreateTripoHouse(root.transform, "MedievalHouse_SW_1", new Vector3(-15.5f, 0f, -15.5f), 45f, 6.4f);

            // Medieval Wooden Crates & Braziers near houses
            factory.CreateWoodenCrate(root.transform, "VillageCrate_1", new Vector3(-10.2f, 0f, 14.5f), 1.0f, 12f);
            factory.CreateWoodenCrate(root.transform, "VillageCrate_2", new Vector3(-11.4f, 0f, 14.0f), 0.85f, -20f);
            factory.CreateWoodenCrate(root.transform, "VillageCrate_3", new Vector3(11.5f, 0f, -12.5f), 1.1f, 8f);
            CreateBrazier(root.transform, factory, new Vector3(-18.5f, 0f, -12.0f));
            CreateBrazier(root.transform, factory, new Vector3( 18.5f, 0f, -12.0f));

            // Scenic Medieval Pond in NE Quadrant with stone curb + CartoonWaterURP + bench
            Texture2D wallTex = DungeonTextureGenerator.GetOrCreateStoneWallTexture();
            Mesh cube = DungeonTextureGenerator.GetOrCreateSmoothCubeMesh();
            Material curbMat = factory.GetOrCreateToonMat("ParkLakeCurb", new Color(0.84f, 0.84f, 0.88f), wallTex, 0.025f, null, new Vector2(3f, 1f));
            Material waterMat = GetOrCreateCartoonWaterMaterial(factory);
            CreateRimmedWaterPool(root.transform, "MedievalVillagePond", new Vector3(19.5f, 0f, 21.0f), new Vector2(7.6f, 7.2f), cube, curbMat, waterMat, 0.34f);
            factory.CreateParkBench(root.transform, "PondBench_S", new Vector3(19.5f, 0f, 16.0f), 0f);
            factory.CreateParkBench(root.transform, "PondBench_W", new Vector3(14.4f, 0f, 21.0f), 90f);

            // Trees using ONLY the user's CartoonTree_Tripo.glb arranged around the village & woods
            Vector3[] treePositions =
            {
                // NW grove
                new Vector3(-8.5f, 0f, 22.5f),
                new Vector3(-22.5f, 0f, 22.5f),
                new Vector3(-25.5f, 0f, 17.5f),
                new Vector3(-18.5f, 0f, 8.5f),
                // NE park woods around pond
                new Vector3(9.5f, 0f, 23.5f),
                new Vector3(25.5f, 0f, 24.5f),
                new Vector3(25.5f, 0f, 14.5f),
                new Vector3(18.5f, 0f, 8.5f),
                // SE woods
                new Vector3(9.5f, 0f, -21.5f),
                new Vector3(15.5f, 0f, -24.5f),
                new Vector3(25.0f, 0f, -10.5f),
                new Vector3(25.0f, 0f, -15.5f),
                // SW woods
                new Vector3(-9.5f, 0f, -22.5f),
                new Vector3(-22.5f, 0f, -22.5f),
                new Vector3(-25.0f, 0f, -14.5f),
                new Vector3(-22.0f, 0f, -7.5f),
            };

            for (int i = 0; i < treePositions.Length; i++)
            {
                float s = 0.92f + (i % 3) * 0.12f;
                factory.CreateCartoonTree(root.transform, $"MedievalTree_{i}", treePositions[i], s, Color.white, false, ambientLife);
            }
        }

        // ====================================================================
        // MEDIEVAL MOAT / RIVER, BRIDGES & OUTER WOODS
        // ====================================================================
        private static void BuildMedievalMoatAndPerimeter(Transform parent, CityPropFactory factory, CartoonCityAmbientLife ambientLife)
        {
            var outerRoot = new GameObject("CityPerimeterAndBackdrop");
            outerRoot.transform.SetParent(parent, false);

            Texture2D wallTex = DungeonTextureGenerator.GetOrCreateStoneWallTexture();
            Texture2D stoneTex = DungeonTextureGenerator.GetOrCreateStoneFloorTexture();
            Mesh cube = DungeonTextureGenerator.GetOrCreateSmoothCubeMesh();
            Material wallMat = factory.GetOrCreateToonMat("CityBorderWall", new Color(0.80f, 0.80f, 0.86f), wallTex, 0.025f, null, new Vector2(12f, 1f));
            Material waterMat = GetOrCreateCartoonWaterMaterial(factory);
            Material bridgeMat = factory.GetOrCreateToonMat("MedievalBridgeDeck", new Color(0.86f, 0.84f, 0.80f), stoneTex, 0.02f, null, new Vector2(2f, 2f), useLite: true);

            // Low castle seawall / battlements at +-28.8m (spanning 58.6m)
            float edge = 28.8f;
            float span = 58.6f;
            CreateObstacleBlock(outerRoot.transform, "CastleWall_North", cube, wallMat, new Vector3(0f, 0.65f, edge), new Vector3(span, 1.3f, 1.1f));
            CreateObstacleBlock(outerRoot.transform, "CastleWall_South", cube, wallMat, new Vector3(0f, 0.65f, -edge), new Vector3(span, 1.3f, 1.1f));
            CreateObstacleBlock(outerRoot.transform, "CastleWall_East", cube, wallMat, new Vector3(edge, 0.65f, 0f), new Vector3(1.1f, 1.3f, span));
            CreateObstacleBlock(outerRoot.transform, "CastleWall_West", cube, wallMat, new Vector3(-edge, 0.65f, 0f), new Vector3(1.1f, 1.3f, span));

            // Sparkling Castle Moat / River wrapping all 4 sides (29.5..42.5)
            float riverCenter = 36.0f;
            float riverWidth = 13.0f;
            float riverLength = 86f;
            CreateFlatQuad(outerRoot.transform, "MoatRiver_North", waterMat, new Vector3(0f, 0.03f, riverCenter), new Vector2(riverLength, riverWidth));
            CreateFlatQuad(outerRoot.transform, "MoatRiver_South", waterMat, new Vector3(0f, 0.03f, -riverCenter), new Vector2(riverLength, riverWidth));
            CreateFlatQuad(outerRoot.transform, "MoatRiver_East", waterMat, new Vector3(riverCenter, 0.03f, 0f), new Vector2(riverWidth, riverLength));
            CreateFlatQuad(outerRoot.transform, "MoatRiver_West", waterMat, new Vector3(-riverCenter, 0.03f, 0f), new Vector2(riverWidth, riverLength));

            // 4 Medieval Stone Bridges spanning the moat
            CreateFlatQuad(outerRoot.transform, "MoatBridge_N", bridgeMat, new Vector3(0f, 0.10f, riverCenter), new Vector2(7.0f, riverWidth + 1.0f));
            CreateFlatQuad(outerRoot.transform, "MoatBridge_S", bridgeMat, new Vector3(0f, 0.10f, -riverCenter), new Vector2(7.0f, riverWidth + 1.0f));
            CreateFlatQuad(outerRoot.transform, "MoatBridge_E", bridgeMat, new Vector3(riverCenter, 0.10f, 0f), new Vector2(riverWidth + 1.0f, 7.0f));
            CreateFlatQuad(outerRoot.transform, "MoatBridge_W", bridgeMat, new Vector3(-riverCenter, 0.10f, 0f), new Vector2(riverWidth + 1.0f, 7.0f));

            // Outer Forest Trees & Backdrop Houses on the far riverbank (+-45.5m)
            float[] along = { -32f, -18f, 18f, 32f };
            for (int i = 0; i < along.Length; i++)
            {
                float p = along[i];
                factory.CreateCartoonTree(outerRoot.transform, $"OuterTree_N_{i}", new Vector3(p, 0f, 45.0f), 1.15f, Color.white, false, ambientLife);
                factory.CreateCartoonTree(outerRoot.transform, $"OuterTree_S_{i}", new Vector3(p, 0f, -45.0f), 1.15f, Color.white, false, ambientLife);
                factory.CreateCartoonTree(outerRoot.transform, $"OuterTree_E_{i}", new Vector3(45.0f, 0f, p), 1.15f, Color.white, false, ambientLife);
                factory.CreateCartoonTree(outerRoot.transform, $"OuterTree_W_{i}", new Vector3(-45.0f, 0f, p), 1.15f, Color.white, false, ambientLife);
            }

            factory.CreateTripoHouse(outerRoot.transform, "OuterHouse_N", new Vector3(-10f, 0f, 46.5f), 180f, 6.4f);
            factory.CreateTripoHouse(outerRoot.transform, "OuterHouse_S", new Vector3( 10f, 0f, -46.5f), 0f, 6.4f);
            factory.CreateTripoHouse(outerRoot.transform, "OuterHouse_E", new Vector3( 46.5f, 0f, 10f), -90f, 6.4f);
            factory.CreateTripoHouse(outerRoot.transform, "OuterHouse_W", new Vector3(-46.5f, 0f, -10f), 90f, 6.4f);
        }

        // ====================================================================
        // AMBIENT FIREFLY PARTICLES
        // ====================================================================
        private static void BuildAmbientFireflyParticles(Transform parent)
        {
            var psObj = new GameObject("AmbientCityParticles");
            psObj.transform.SetParent(parent, false);
            psObj.transform.position = new Vector3(0f, 1.4f, 0f);

            var ps = psObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.70f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.90f, 0.45f, 0.85f),
                new Color(0.45f, 0.92f, 1.0f, 0.85f)
            );

            var emission = ps.emission;
            emission.rateOverTime = 12f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(56f, 2.2f, 56f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.55f;
            noise.frequency = 0.45f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.2f), new GradientAlphaKey(0.85f, 0.78f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = grad;

            var psRend = psObj.GetComponent<ParticleSystemRenderer>();
            if (psRend != null)
            {
                Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
                if (pShader != null)
                {
                    const string matPath = "Assets/_Game/Materials/City/Mat_CityFireflies.mat";
                    Material pMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (pMat == null)
                    {
                        pMat = new Material(pShader);
                        pMat.name = "Mat_CityFireflies";
                        AssetDatabase.CreateAsset(pMat, matPath);
                    }
                    Texture2D dotTex = CityTextureAndMeshFactory.GetOrCreateSoftSparkTexture();
                    pMat.SetTexture("_BaseMap", dotTex);
                    pMat.mainTexture = dotTex;
                    pMat.SetFloat("_Surface", 1f);
                    pMat.SetFloat("_Blend", 1f);
                    pMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    pMat.renderQueue = (int)RenderQueue.Transparent;
                    EditorUtility.SetDirty(pMat);
                    psRend.sharedMaterial = pMat;
                }
            }
        }

        // ====================================================================
        // LIGHTING, URP, SPAWNER & CAMERA UPDATES
        // ====================================================================
        private static void UpdateURPShadowAndBatching()
        {
            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>($"{SettingsDir}/Hades3D_URP.asset");
            if (urpAsset != null)
            {
                urpAsset.shadowDistance = 75f;
                urpAsset.useSRPBatcher = true;
                EditorUtility.SetDirty(urpAsset);
            }
        }

        private static void EnsureLightingAndPostProcessing()
        {
            var dirLight = Object.FindAnyObjectByType<Light>();
            if (dirLight != null && dirLight.type == LightType.Directional)
            {
                dirLight.color = new Color(0.92f, 0.94f, 1.0f);
                dirLight.intensity = 1.45f;
                dirLight.shadowStrength = 0.58f;
                EditorUtility.SetDirty(dirLight);
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.42f, 0.56f);
            RenderSettings.ambientEquatorColor = new Color(0.28f, 0.30f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.20f, 0.24f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.16f, 0.20f, 0.28f);
            RenderSettings.fogStartDistance = 65f;
            RenderSettings.fogEndDistance = 130f;
        }

        private static void UpdateSpawnerForMedievalMap()
        {
            var spawner = Object.FindAnyObjectByType<IsometricSpawner>();
            if (spawner == null) return;

            var so = new SerializedObject(spawner);
            var arenaProp = so.FindProperty("arenaHalfBounds");
            if (arenaProp != null) arenaProp.floatValue = 25.0f;
            var maxProp = so.FindProperty("maxEnemies");
            if (maxProp != null) maxProp.intValue = 14;

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(spawner);
        }

        private static void UpdateCameraForMedievalMap()
        {
            var camCtrl = Object.FindAnyObjectByType<IsometricCameraController>();
            if (camCtrl == null) return;

            var so = new SerializedObject(camCtrl);
            var maxZoom = so.FindProperty("maxZoom");
            if (maxZoom != null) maxZoom.floatValue = 16.0f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(camCtrl);

            if (camCtrl.TryGetComponent<Camera>(out var cam))
            {
                cam.farClipPlane = 180f;
                EditorUtility.SetDirty(cam);
            }
        }

        private static void EnsureCharacterOcclusionSilhouettes()
        {
            OcclusionSetupUtility.ApplyOcclusionPipelineSetup(false);

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                CharacterOcclusionSilhouette.AddOrUpdate(player, Color.cyan, Color.cyan, 0.024f);
                EditorUtility.SetDirty(player);
            }

            var enemies = Object.FindObjectsByType<IsometricEnemy>();
            foreach (var e in enemies)
            {
                if (e != null)
                {
                    CharacterOcclusionSilhouette.AddOrUpdate(e.gameObject, Color.red, Color.red, 0.020f);
                    EditorUtility.SetDirty(e.gameObject);
                }
            }
        }

        // ====================================================================
        // HELPERS
        // ====================================================================
        private static void CreateFlatQuad(Transform parent, string name, Material mat, Vector3 pos, Vector2 sizeXZ)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.SetParent(parent, false);
            quad.transform.position = pos;
            quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(sizeXZ.x, sizeXZ.y, 1f);
            quad.isStatic = true;

            if (quad.TryGetComponent<Collider>(out var col)) Object.DestroyImmediate(col);
            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void CreateFloorDecal(Transform parent, string name, Texture2D tex, Vector3 pos, float size, bool emissive, Color tint)
        {
            var decal = GameObject.CreatePrimitive(PrimitiveType.Quad);
            decal.name = name;
            decal.transform.SetParent(parent, false);
            decal.transform.position = pos;
            decal.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            decal.transform.localScale = new Vector3(size, size, 1f);
            if (decal.TryGetComponent<Collider>(out var col)) Object.DestroyImmediate(col);

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            var mat = new Material(unlitShader);
            mat.name = $"Mat_{name}";
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", tint);
            mat.mainTexture = tex;
            mat.color = tint;

            Directory.CreateDirectory("Assets/_Game/Materials/City");
            string mPath = $"Assets/_Game/Materials/City/Mat_{name}.mat";
            if (File.Exists(mPath)) AssetDatabase.DeleteAsset(mPath);
            AssetDatabase.CreateAsset(mat, mPath);

            var mr = decal.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            if (emissive)
            {
                var lightObj = new GameObject("RunicGlow");
                lightObj.transform.SetParent(decal.transform, false);
                lightObj.transform.localPosition = new Vector3(0, 0, -0.5f);
                var light = lightObj.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(0.25f, 0.78f, 1f);
                light.intensity = 3.0f;
                light.range = 6.5f;
                light.shadows = LightShadows.None;
            }
        }

        private static void CreateObstacleBlock(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.tag = "Obstacle";
            go.isStatic = true;

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<BoxCollider>();
        }

        private static void CreateBrazier(Transform parent, CityPropFactory factory, Vector3 pos)
        {
            var brazier = new GameObject("Brazier");
            brazier.transform.SetParent(parent, false);
            brazier.transform.position = pos;

            Mesh cyl = DungeonTextureGenerator.GetOrCreateSmoothCylinderMesh();
            Mesh sphere = CityTextureAndMeshFactory.GetOrCreateSmoothSphereMesh();

            Material ironMat = factory.GetOrCreateToonMat("BrazierIron", new Color(0.20f, 0.21f, 0.25f), null, 0.03f);
            Material fireMat = factory.GetOrCreateToonMat("BrazierFire", new Color(1.0f, 0.65f, 0.12f), null, 0f, new Color(1.8f, 0.72f, 0.08f));

            CreateObstacleBlock(brazier.transform, "Stand", cyl, ironMat, pos + new Vector3(0, 0.55f, 0), new Vector3(0.65f, 0.55f, 0.65f));
            var flame = new GameObject("Flame");
            flame.transform.SetParent(brazier.transform, false);
            flame.transform.position = pos + new Vector3(0, 1.32f, 0);
            flame.transform.localScale = new Vector3(0.42f, 0.55f, 0.42f);
            flame.AddComponent<MeshFilter>().sharedMesh = sphere;
            flame.AddComponent<MeshRenderer>().sharedMaterial = fireMat;

            var lightObj = new GameObject("FireLight");
            lightObj.transform.SetParent(brazier.transform, false);
            lightObj.transform.localPosition = new Vector3(0, 1.5f, 0);
            var light = lightObj.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.58f, 0.18f);
            light.intensity = 11f;
            light.range = 8.5f;
            light.shadows = LightShadows.None;
            lightObj.AddComponent<TorchFlicker>();
        }

        private static Material GetOrCreateCartoonWaterMaterial(CityPropFactory factory)
        {
            const string matPath = "Assets/_Game/Materials/City/Mat_CartoonWater.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader waterShader = Shader.Find("Survival2D/CartoonWaterURP");
            if (existing != null)
            {
                if (waterShader != null && existing.shader != waterShader)
                {
                    existing.shader = waterShader;
                    EditorUtility.SetDirty(existing);
                }
                return existing;
            }

            if (waterShader == null)
            {
                return factory.GetOrCreateToonMat("CartoonWaterFallback", new Color(0.18f, 0.76f, 0.98f), null, 0f, new Color(0.05f, 0.25f, 0.4f), useLite: true);
            }

            var mat = new Material(waterShader);
            mat.name = "Mat_CartoonWater";
            AssetDatabase.CreateAsset(mat, matPath);
            return mat;
        }

        private static void CreateRimmedWaterPool(
            Transform parent,
            string name,
            Vector3 center,
            Vector2 size,
            Mesh cube,
            Material curbMat,
            Material waterMat,
            float curbHeight = 0.35f)
        {
            var pool = new GameObject(name);
            pool.transform.SetParent(parent, false);
            pool.transform.position = center;

            CreateFlatQuad(pool.transform, "WaterSurface", waterMat, center + new Vector3(0f, 0.035f, 0f), size);

            float rimT = 0.36f;
            float halfX = size.x * 0.5f + rimT * 0.4f;
            float halfZ = size.y * 0.5f + rimT * 0.4f;
            float y = curbHeight * 0.5f;

            CreateObstacleBlock(pool.transform, "Rim_N", cube, curbMat, center + new Vector3(0f, y, halfZ), new Vector3(size.x + rimT * 1.8f, curbHeight, rimT));
            CreateObstacleBlock(pool.transform, "Rim_S", cube, curbMat, center + new Vector3(0f, y, -halfZ), new Vector3(size.x + rimT * 1.8f, curbHeight, rimT));
            CreateObstacleBlock(pool.transform, "Rim_E", cube, curbMat, center + new Vector3(halfX, y, 0f), new Vector3(rimT, curbHeight, size.y));
            CreateObstacleBlock(pool.transform, "Rim_W", cube, curbMat, center + new Vector3(-halfX, y, 0f), new Vector3(rimT, curbHeight, size.y));
        }

        private static void RemoveExistingByName(string objName)
        {
            GameObject existing = GameObject.Find(objName);
            while (existing != null)
            {
                Object.DestroyImmediate(existing);
                existing = GameObject.Find(objName);
            }
        }

        private static void RegisterRequiredTags()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var tagsProp = so.FindProperty("tags");
            foreach (var t in new[] { "Enemy", "Obstacle", "Bullet" })
            {
                bool found = false;
                for (int i = 0; i < tagsProp.arraySize; i++)
                {
                    if (tagsProp.GetArrayElementAtIndex(i).stringValue == t) { found = true; break; }
                }
                if (!found)
                {
                    tagsProp.InsertArrayElementAtIndex(tagsProp.arraySize);
                    tagsProp.GetArrayElementAtIndex(tagsProp.arraySize - 1).stringValue = t;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
