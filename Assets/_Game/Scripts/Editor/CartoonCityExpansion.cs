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
    /// Expands the HadesStyle arena into a vibrant 120x120 cartoon city with 4 distinct districts
    /// (Residential, Urban Park, Commercial Center, Cargo Suburb), asphalt streets, crosswalks,
    /// houses with glowing windows, shops with striped awnings, swaying trees, parked & cruising cars,
    /// cycling traffic lights, and urban obstacles.
    /// </summary>
    [InitializeOnLoad]
    public static class CartoonCityExpansion
    {
        private const string ScenePath = "Assets/_Game/Scenes/HadesStyle.unity";
        private const string SettingsDir = "Assets/_Game/Settings";
        private const string CityRootName = "DungeonArena";
        private const string AutoOrganizeKey = "Survival2D_CityWaterOrganize_v1";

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

        [MenuItem("Survival Game/10. Expandir Cidade Cartoon (Ruas, Casas, Árvores e Carros)")]
        public static void ExpandCityMenu()
        {
            ExpandCityInCurrentOrDefaultScene(showDialog: true);
        }

        /// <summary>
        /// Batch-mode entry point invoked non-interactively to expand and save HadesStyle.unity.
        /// </summary>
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

            // Clean up any previous arena / city / ambient life roots cleanly
            RemoveExistingByName(CityRootName);
            RemoveExistingByName("CartoonCity");
            RemoveExistingByName("CityAmbientLife");
            RemoveExistingByName("AmbientCityParticles");

            var cityRoot = new GameObject(CityRootName);
            var ambientObj = new GameObject("CityAmbientLife");
            var ambientLife = ambientObj.AddComponent<CartoonCityAmbientLife>();

            var factory = new CityPropFactory();

            BuildBaseGroundAndDistricts(cityRoot.transform, factory);
            BuildStreetNetworkAndCrosswalks(cityRoot.transform, factory);
            BuildCentralPlaza(cityRoot.transform, factory);
            BuildResidentialDistrictNW(cityRoot.transform, factory, ambientLife);
            BuildParkAndForestNE(cityRoot.transform, factory, ambientLife);
            BuildCommercialAndTrafficSE(cityRoot.transform, factory, ambientLife);
            BuildSuburbAndCargoSW(cityRoot.transform, factory, ambientLife);
            BuildIntersectionSignalsAndTrafficCars(cityRoot.transform, factory, ambientLife);
            BuildAvenueParkedCarsAndStreetlamps(cityRoot.transform, factory, ambientLife);
            BuildOuterPerimeterAndBackdrop(cityRoot.transform, factory, ambientLife);
            BuildAmbientFireflyParticles(cityRoot.transform);

            UpdateSpawnerForExpandedCity();
            UpdateCameraForExpandedCity();
            EnsureCharacterOcclusionSilhouettes();

            EditorUtility.SetDirty(cityRoot);
            EditorUtility.SetDirty(ambientObj);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveOpenScenes();

            Debug.Log("[CartoonCityExpansion] Cidade Cartoon 120x120 construída e salva com sucesso em HadesStyle.unity!");

            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "Cidade Cartoon Expandida!",
                    "Mapa expandido para 120x120 com sucesso:\n" +
                    "• Praça Central clássica mantida no centro e aberta em 4 avenidas\n" +
                    "• Bairro Residencial (NO) com casas coloridas, cercas e jardins\n" +
                    "• Parque Urbano (NE) com bosque de árvores, chafariz luminoso e bancos\n" +
                    "• Centro Comercial (SE) com lojas de toldo, estacionamento e semáforos\n" +
                    "• Subúrbio & Pátio de Cargas (SO) com contêineres, galpão e obstáculos\n" +
                    "• Carros estacionados + táxi/viatura circulando com segurança\n\n" +
                    "Aperte PLAY para explorar a nova cidade!",
                    "Explorar Agora!"
                );
            }
        }

        // ====================================================================
        // GROUND, DISTRICTS & STREETS
        // ====================================================================
        private static void BuildBaseGroundAndDistricts(Transform parent, CityPropFactory factory)
        {
            // Solid 160x160 collision floor with top surface strictly at Y = 0
            var groundColliderObj = new GameObject("CityGroundCollider");
            groundColliderObj.transform.SetParent(parent, false);
            var box = groundColliderObj.AddComponent<BoxCollider>();
            box.size = new Vector3(160f, 2f, 160f);
            box.center = new Vector3(0f, -1f, 0f);

            Mesh cube = DungeonTextureGenerator.GetOrCreateSmoothCubeMesh();
            Material backdropMat = factory.GetOrCreateToonMat("OuterEarth", new Color(0.18f, 0.21f, 0.26f), null, 0f, useLite: true);
            CreateFlatQuad(groundColliderObj.transform, "BackdropBase", backdropMat, new Vector3(0f, 0.0f, 0f), new Vector2(160f, 160f));

            Texture2D stoneTex = DungeonTextureGenerator.GetOrCreateStoneFloorTexture();
            Texture2D grassTex = CityTextureAndMeshFactory.GetOrCreateGrassTexture();
            Texture2D sidewalkTex = CityTextureAndMeshFactory.GetOrCreateSidewalkTexture();

            Material stoneMat = factory.GetOrCreateToonMat("PlazaStoneFloor", Color.white, stoneTex, 0f, null, new Vector2(7f, 7f), useLite: true);
            Material grassMat = factory.GetOrCreateToonMat("CityGrass", Color.white, grassTex, 0f, null, new Vector2(18f, 18f), useLite: true);
            Material commPavingMat = factory.GetOrCreateToonMat("CityCommPaving", new Color(0.86f, 0.88f, 0.94f), sidewalkTex, 0f, null, new Vector2(18f, 18f), useLite: true);
            Material suburbMat = factory.GetOrCreateToonMat("CitySuburbFloor", new Color(0.76f, 0.78f, 0.84f), stoneTex, 0f, null, new Vector2(15f, 15f), useLite: true);

            // Central Plaza base 28x28
            CreateFlatQuad(parent, "CentralPlazaFloor", stoneMat, new Vector3(0f, 0.008f, 0f), new Vector2(28f, 28f));

            // 4 large quadrant pads extending out to +-76 so outer backdrop never shows void
            CreateFlatQuad(parent, "Zone_NW_ResidentialGrass", grassMat, new Vector3(-43f, 0.008f, 43f), new Vector2(66f, 66f));
            CreateFlatQuad(parent, "Zone_NE_UrbanParkGrass", grassMat, new Vector3(43f, 0.008f, 43f), new Vector2(66f, 66f));
            CreateFlatQuad(parent, "Zone_SE_CommercialPaving", commPavingMat, new Vector3(43f, 0.008f, -43f), new Vector2(66f, 66f));
            CreateFlatQuad(parent, "Zone_SW_SuburbFloor", suburbMat, new Vector3(-43f, 0.008f, -43f), new Vector2(66f, 66f));
            _ = cube;
        }

        private static void BuildStreetNetworkAndCrosswalks(Transform parent, CityPropFactory factory)
        {
            var streetsRoot = new GameObject("StreetNetwork");
            streetsRoot.transform.SetParent(parent, false);

            Texture2D sidewalkTex = CityTextureAndMeshFactory.GetOrCreateSidewalkTexture();
            Texture2D asphaltTex = CityTextureAndMeshFactory.GetOrCreateAsphaltTexture();

            Material sidewalkMat = factory.GetOrCreateToonMat("SidewalkPaver", new Color(0.95f, 0.96f, 1.0f), sidewalkTex, 0f, null, new Vector2(14f, 4f), useLite: true);
            Material sidewalkRingMat = factory.GetOrCreateToonMat("SidewalkRingPaver", new Color(0.95f, 0.96f, 1.0f), sidewalkTex, 0f, null, new Vector2(28f, 4f), useLite: true);
            Material asphaltAvMat = factory.GetOrCreateToonMat("AsphaltAvenue", Color.white, asphaltTex, 0f, null, new Vector2(3f, 14f), useLite: true);
            Material asphaltRingMat = factory.GetOrCreateToonMat("AsphaltRing", Color.white, asphaltTex, 0f, null, new Vector2(26f, 2.5f), useLite: true);
            Material whitePaintMat = factory.GetOrCreateToonMat("RoadPaintWhite", new Color(0.94f, 0.95f, 0.98f), null, 0f, new Color(0.08f, 0.08f, 0.1f), useLite: true);
            Material yellowPaintMat = factory.GetOrCreateToonMat("RoadPaintYellow", new Color(1.0f, 0.80f, 0.18f), null, 0f, new Color(0.18f, 0.12f, 0.02f), useLite: true);

            // Sidewalk under-strips (Y = 0.013f)
            CreateFlatQuad(streetsRoot.transform, "Sidewalk_N", sidewalkMat, new Vector3(0f, 0.013f, 42f), new Vector2(17f, 56f));
            CreateFlatQuad(streetsRoot.transform, "Sidewalk_S", sidewalkMat, new Vector3(0f, 0.013f, -42f), new Vector2(17f, 56f));
            CreateFlatQuad(streetsRoot.transform, "Sidewalk_E", sidewalkMat, new Vector3(42f, 0.013f, 0f), new Vector2(56f, 17f));
            CreateFlatQuad(streetsRoot.transform, "Sidewalk_W", sidewalkMat, new Vector3(-42f, 0.013f, 0f), new Vector2(56f, 17f));

            CreateFlatQuad(streetsRoot.transform, "Sidewalk_RingN", sidewalkRingMat, new Vector3(0f, 0.014f, 34f), new Vector2(118f, 13.8f));
            CreateFlatQuad(streetsRoot.transform, "Sidewalk_RingS", sidewalkRingMat, new Vector3(0f, 0.014f, -34f), new Vector2(118f, 13.8f));
            CreateFlatQuad(streetsRoot.transform, "Sidewalk_RingE", sidewalkRingMat, new Vector3(34f, 0.014f, 0f), new Vector2(13.8f, 118f));
            CreateFlatQuad(streetsRoot.transform, "Sidewalk_RingW", sidewalkRingMat, new Vector3(-34f, 0.014f, 0f), new Vector2(13.8f, 118f));

            // Main Asphalt Avenues (Y = 0.018f)
            CreateFlatQuad(streetsRoot.transform, "Road_North", asphaltAvMat, new Vector3(0f, 0.018f, 41f), new Vector2(12f, 54f));
            CreateFlatQuad(streetsRoot.transform, "Road_South", asphaltAvMat, new Vector3(0f, 0.018f, -41f), new Vector2(12f, 54f));
            CreateFlatQuad(streetsRoot.transform, "Road_East", asphaltAvMat, new Vector3(41f, 0.018f, 0f), new Vector2(54f, 12f));
            CreateFlatQuad(streetsRoot.transform, "Road_West", asphaltAvMat, new Vector3(-41f, 0.018f, 0f), new Vector2(54f, 12f));

            // Outer Ring Boulevard (centerlines +-34, width 9m -> spans 29.5..38.5)
            CreateFlatQuad(streetsRoot.transform, "RingRoad_N", asphaltRingMat, new Vector3(0f, 0.019f, 34f), new Vector2(110f, 9f));
            CreateFlatQuad(streetsRoot.transform, "RingRoad_S", asphaltRingMat, new Vector3(0f, 0.019f, -34f), new Vector2(110f, 9f));
            CreateFlatQuad(streetsRoot.transform, "RingRoad_E", asphaltRingMat, new Vector3(34f, 0.019f, 0f), new Vector2(9f, 110f));
            CreateFlatQuad(streetsRoot.transform, "RingRoad_W", asphaltRingMat, new Vector3(-34f, 0.019f, 0f), new Vector2(9f, 110f));

            // Crosswalks at Central Plaza gates
            CreateCrosswalk(streetsRoot.transform, whitePaintMat, new Vector3(0f, 0.023f, 15.6f), horizontalBars: false, spanWidth: 9.5f);
            CreateCrosswalk(streetsRoot.transform, whitePaintMat, new Vector3(0f, 0.023f, -15.6f), horizontalBars: false, spanWidth: 9.5f);
            CreateCrosswalk(streetsRoot.transform, whitePaintMat, new Vector3(15.6f, 0.023f, 0f), horizontalBars: true, spanWidth: 9.5f);
            CreateCrosswalk(streetsRoot.transform, whitePaintMat, new Vector3(-15.6f, 0.023f, 0f), horizontalBars: true, spanWidth: 9.5f);

            // Crosswalks around the 4 main Avenue x Ring intersections
            float[] ringCoords = { -34f, 34f };
            foreach (float rc in ringCoords)
            {
                // N/S avenue crossings into ring road
                CreateCrosswalk(streetsRoot.transform, whitePaintMat, new Vector3(0f, 0.023f, rc - Mathf.Sign(rc) * 6.0f), false, 9.5f);
                CreateCrosswalk(streetsRoot.transform, whitePaintMat, new Vector3(0f, 0.023f, rc + Mathf.Sign(rc) * 6.0f), false, 9.5f);
                // E/W avenue crossings into ring road
                CreateCrosswalk(streetsRoot.transform, whitePaintMat, new Vector3(rc - Mathf.Sign(rc) * 6.0f, 0.023f, 0f), true, 9.5f);
                CreateCrosswalk(streetsRoot.transform, whitePaintMat, new Vector3(rc + Mathf.Sign(rc) * 6.0f, 0.023f, 0f), true, 9.5f);
            }

            // Yellow Dashed Centerlines along Main Avenues (avoiding intersections +-29..39 and +-14)
            for (float z = 19f; z <= 55f; z += 4.2f)
            {
                if (z > 28f && z < 40f) continue;
                CreateFlatQuad(streetsRoot.transform, "DashN", yellowPaintMat, new Vector3(0f, 0.022f, z), new Vector2(0.28f, 2.0f));
                CreateFlatQuad(streetsRoot.transform, "DashS", yellowPaintMat, new Vector3(0f, 0.022f, -z), new Vector2(0.28f, 2.0f));
            }
            for (float x = 19f; x <= 55f; x += 4.2f)
            {
                if (x > 28f && x < 40f) continue;
                CreateFlatQuad(streetsRoot.transform, "DashE", yellowPaintMat, new Vector3(x, 0.022f, 0f), new Vector2(2.0f, 0.28f));
                CreateFlatQuad(streetsRoot.transform, "DashW", yellowPaintMat, new Vector3(-x, 0.022f, 0f), new Vector2(2.0f, 0.28f));
            }

            // Ring road dashed white lane lines
            for (float d = -50f; d <= 50f; d += 4.4f)
            {
                if (Mathf.Abs(d) < 7.5f || (Mathf.Abs(d) > 28.5f && Mathf.Abs(d) < 39.5f)) continue;
                CreateFlatQuad(streetsRoot.transform, "RingDashN", whitePaintMat, new Vector3(d, 0.022f, 34f), new Vector2(2.1f, 0.22f));
                CreateFlatQuad(streetsRoot.transform, "RingDashS", whitePaintMat, new Vector3(d, 0.022f, -34f), new Vector2(2.1f, 0.22f));
                CreateFlatQuad(streetsRoot.transform, "RingDashE", whitePaintMat, new Vector3(34f, 0.022f, d), new Vector2(0.22f, 2.1f));
                CreateFlatQuad(streetsRoot.transform, "RingDashW", whitePaintMat, new Vector3(-34f, 0.022f, d), new Vector2(0.22f, 2.1f));
            }
        }

        private static void CreateCrosswalk(Transform parent, Material paintMat, Vector3 center, bool horizontalBars, float spanWidth)
        {
            int count = 5;
            for (int i = 0; i < count; i++)
            {
                float offset = Mathf.Lerp(-spanWidth * 0.42f, spanWidth * 0.42f, i / (float)(count - 1));
                Vector3 pos = horizontalBars
                    ? center + new Vector3(0f, 0f, offset)
                    : center + new Vector3(offset, 0f, 0f);
                Vector2 size = horizontalBars ? new Vector2(2.4f, 0.85f) : new Vector2(0.85f, 2.4f);
                CreateFlatQuad(parent, "CrosswalkStripe", paintMat, pos, size);
            }
        }

        // ====================================================================
        // CENTRAL PLAZA (CLEAN, SYMMETRICAL & ORNAMENTAL WATER POOLS)
        // ====================================================================
        private static void BuildCentralPlaza(Transform parent, CityPropFactory factory)
        {
            var plaza = new GameObject("CentralPlaza");
            plaza.transform.SetParent(parent, false);

            Texture2D circleTex = DungeonTextureGenerator.GetOrCreateMagicCircleTexture();
            Texture2D wallTex = DungeonTextureGenerator.GetOrCreateStoneWallTexture();
            Mesh cube = DungeonTextureGenerator.GetOrCreateSmoothCubeMesh();

            // Clean centered magic circle medallion right in the heart of the plaza
            CreateFloorDecal(plaza.transform, "MagicCircle_Decal", circleTex, new Vector3(0f, 0.015f, 0f), 7.5f, true, new Color(0.35f, 0.85f, 1.3f));

            Material wallMat = factory.GetOrCreateToonMat("PlazaStoneWall", new Color(0.88f, 0.88f, 0.94f), wallTex, 0.032f, null, new Vector2(3f, 1f));
            Material waterMat = GetOrCreateCartoonWaterMaterial(factory);

            // Corner plaza parapet walls leaving wide 12m open gateways (-6..+6) on all 4 sides
            float pEdge = 13.8f;
            float segLen = 7.4f;
            float segOffset = 10.2f; // spans 6.5..13.9
            CreateObstacleBlock(plaza.transform, "PlazaCorner_NW_N", cube, wallMat, new Vector3(-segOffset, 0.7f, pEdge), new Vector3(segLen, 1.4f, 0.85f));
            CreateObstacleBlock(plaza.transform, "PlazaCorner_NE_N", cube, wallMat, new Vector3(segOffset, 0.7f, pEdge), new Vector3(segLen, 1.4f, 0.85f));
            CreateObstacleBlock(plaza.transform, "PlazaCorner_SW_S", cube, wallMat, new Vector3(-segOffset, 0.7f, -pEdge), new Vector3(segLen, 1.4f, 0.85f));
            CreateObstacleBlock(plaza.transform, "PlazaCorner_SE_S", cube, wallMat, new Vector3(segOffset, 0.7f, -pEdge), new Vector3(segLen, 1.4f, 0.85f));
            CreateObstacleBlock(plaza.transform, "PlazaCorner_NW_W", cube, wallMat, new Vector3(-pEdge, 0.7f, segOffset), new Vector3(0.85f, 1.4f, segLen));
            CreateObstacleBlock(plaza.transform, "PlazaCorner_SW_W", cube, wallMat, new Vector3(-pEdge, 0.7f, -segOffset), new Vector3(0.85f, 1.4f, segLen));
            CreateObstacleBlock(plaza.transform, "PlazaCorner_NE_E", cube, wallMat, new Vector3(pEdge, 0.7f, segOffset), new Vector3(0.85f, 1.4f, segLen));
            CreateObstacleBlock(plaza.transform, "PlazaCorner_SE_E", cube, wallMat, new Vector3(pEdge, 0.7f, -segOffset), new Vector3(0.85f, 1.4f, segLen));

            // 4 symmetrical ornamental corner water pools framing the open central arena
            Vector3[] poolCenters =
            {
                new Vector3(-9.8f, 0f,  9.8f),
                new Vector3( 9.8f, 0f,  9.8f),
                new Vector3(-9.8f, 0f, -9.8f),
                new Vector3( 9.8f, 0f, -9.8f),
            };
            for (int i = 0; i < poolCenters.Length; i++)
            {
                CreateRimmedWaterPool(plaza.transform, $"PlazaPool_{i}", poolCenters[i], new Vector2(3.4f, 3.4f), cube, wallMat, waterMat, 0.38f);
            }

            // Symmetrical benches and gateway streetlamps
            factory.CreateParkBench(plaza.transform, "PlazaBench_NW", new Vector3(-9.8f, 0f, 7.2f), 0f);
            factory.CreateParkBench(plaza.transform, "PlazaBench_NE", new Vector3( 9.8f, 0f, 7.2f), 0f);
            factory.CreateParkBench(plaza.transform, "PlazaBench_SW", new Vector3(-9.8f, 0f, -7.2f), 180f);
            factory.CreateParkBench(plaza.transform, "PlazaBench_SE", new Vector3( 9.8f, 0f, -7.2f), 180f);

            factory.CreateStreetLamp(plaza.transform, "PlazaLamp_GateN", new Vector3(-6.8f, 0f, 12.8f), true);
            factory.CreateStreetLamp(plaza.transform, "PlazaLamp_GateS", new Vector3(6.8f, 0f, -12.8f), true);
            factory.CreateStreetLamp(plaza.transform, "PlazaLamp_GateE", new Vector3(12.8f, 0f, 6.8f), true);
            factory.CreateStreetLamp(plaza.transform, "PlazaLamp_GateW", new Vector3(-12.8f, 0f, -6.8f), true);
        }

        // ====================================================================
        // AREA A: BAIRRO RESIDENCIAL COLORIDO (NOROESTE: X < -9, Z > 9)
        // ====================================================================
        private static void BuildResidentialDistrictNW(Transform parent, CityPropFactory factory, CartoonCityAmbientLife ambientLife)
        {
            var root = new GameObject("Area_NW_Residential");
            root.transform.SetParent(parent, false);

            // Inner NW Block (X: -28..-9, Z: 9..28)
            factory.CreateCartoonHouse(root.transform, "House_RedCottage", new Vector3(-17.5f, 0f, 21.5f), 180f,
                new Vector3(6.6f, 3.6f, 5.4f), new Color(0.98f, 0.90f, 0.80f), new Color(0.88f, 0.28f, 0.24f), true, false);
            factory.CreateCartoonHouse(root.transform, "House_PastelBlue", new Vector3(-22.5f, 0f, 12.8f), 90f,
                new Vector3(6.0f, 5.0f, 5.2f), new Color(0.68f, 0.84f, 0.98f), new Color(0.24f, 0.36f, 0.58f), true, false);

            // Fences & yard details in Inner NW
            factory.CreatePicketFence(root.transform, "Fence_NW_1", new Vector3(-12.2f, 0f, 18.2f), 0f, 5.2f);
            factory.CreatePicketFence(root.transform, "Fence_NW_2", new Vector3(-16.2f, 0f, 12.0f), 90f, 4.4f);
            factory.CreateParkBench(root.transform, "Bench_NW_1", new Vector3(-11.5f, 0f, 25.0f), 90f);
            factory.CreateFireHydrant(root.transform, "Hydrant_NW_1", new Vector3(-9.5f, 0f, 16.5f));

            // Outer NW-North Block (X: -28..-9, Z: 41..55)
            factory.CreateCartoonHouse(root.transform, "House_MustardVilla", new Vector3(-15.5f, 0f, 48.0f), 180f,
                new Vector3(7.0f, 4.0f, 5.6f), new Color(1.0f, 0.84f, 0.42f), new Color(0.72f, 0.34f, 0.22f), true, false);
            factory.CreateCartoonHouse(root.transform, "House_MintHome", new Vector3(-25.0f, 0f, 48.5f), 180f,
                new Vector3(5.8f, 3.6f, 5.2f), new Color(0.66f, 0.92f, 0.78f), new Color(0.22f, 0.54f, 0.46f), true, false);

            // Driveway car parked outside Mustard Villa
            factory.CreateCartoonVehicle(root.transform, "ParkedCar_NW_SedanBlue", new Vector3(-20.2f, 0f, 43.2f), 0f,
                CityPropFactory.VehicleStyle.Sedan, new Color(0.22f, 0.58f, 0.94f), ambientLife, false, out _, out _);

            // Outer NW-West Block (X: -54..-41, Z: 10..27)
            factory.CreateCartoonHouse(root.transform, "House_Lavender", new Vector3(-47.5f, 0f, 21.5f), 90f,
                new Vector3(6.4f, 3.8f, 5.5f), new Color(0.84f, 0.74f, 0.98f), new Color(0.44f, 0.30f, 0.62f), true, false);
            factory.CreateCartoonHouse(root.transform, "House_Coral", new Vector3(-47.5f, 0f, 12.2f), 90f,
                new Vector3(5.8f, 3.6f, 5.2f), new Color(0.98f, 0.64f, 0.56f), new Color(0.68f, 0.26f, 0.22f), true, false);
            factory.CreatePicketFence(root.transform, "Fence_NW_W1", new Vector3(-42.5f, 0f, 16.8f), 90f, 4.8f);

            // Trees, bushes & lamps in NW Residential
            Color leafBright = new Color(0.32f, 0.78f, 0.36f);
            Color leafSpring = new Color(0.48f, 0.84f, 0.30f);
            Color sakura = new Color(0.98f, 0.62f, 0.74f);

            factory.CreateCartoonTree(root.transform, "Tree_NW_1", new Vector3(-11.8f, 0f, 22.0f), 1.0f, leafBright, false, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_NW_2", new Vector3(-25.5f, 0f, 24.5f), 1.15f, sakura, false, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_NW_3", new Vector3(-11.5f, 0f, 43.0f), 1.0f, leafSpring, false, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_NW_4", new Vector3(-44.0f, 0f, 44.0f), 1.2f, leafBright, false, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_NW_5", new Vector3(-51.0f, 0f, 49.0f), 1.15f, new Color(0.22f, 0.58f, 0.34f), true, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_NW_6", new Vector3(-43.0f, 0f, 51.0f), 1.05f, leafSpring, false, ambientLife);

            factory.CreateCartoonBush(root.transform, "Bush_NW_1", new Vector3(-14.2f, 0f, 18.2f), 0.9f, leafBright, true);
            factory.CreateCartoonBush(root.transform, "Bush_NW_2", new Vector3(-19.5f, 0f, 16.5f), 0.85f, leafSpring, true);
            factory.CreateCartoonBush(root.transform, "Bush_NW_3", new Vector3(-43.0f, 0f, 25.8f), 1.0f, leafBright, true);
            factory.CreateParkBench(root.transform, "Bench_NW_Parkette", new Vector3(-47.5f, 0f, 46.5f), 135f);
            factory.CreateParkRock(root.transform, "Rock_NW_1", new Vector3(-52.5f, 0f, 43.0f), 1.1f);

            factory.CreateStreetLamp(root.transform, "Lamp_NW_1", new Vector3(-27.0f, 0f, 27.0f), true);
            factory.CreateStreetLamp(root.transform, "Lamp_NW_2", new Vector3(-41.5f, 0f, 41.5f), true);
        }

        // ====================================================================
        // AREA B: PARQUE URBANO & BOSQUE DAS ÁRVORES (NORDESTE: X > 9, Z > 9)
        // ====================================================================
        private static void BuildParkAndForestNE(Transform parent, CityPropFactory factory, CartoonCityAmbientLife ambientLife)
        {
            var root = new GameObject("Area_NE_UrbanPark");
            root.transform.SetParent(parent, false);

            Texture2D stoneTex = DungeonTextureGenerator.GetOrCreateStoneFloorTexture();
            Texture2D wallTex = DungeonTextureGenerator.GetOrCreateStoneWallTexture();
            Mesh cube = DungeonTextureGenerator.GetOrCreateSmoothCubeMesh();
            Material pathMat = factory.GetOrCreateToonMat("ParkPathStone", new Color(0.92f, 0.88f, 0.82f), stoneTex, 0f, null, new Vector2(4f, 4f), useLite: true);
            Material curbMat = factory.GetOrCreateToonMat("ParkLakeCurb", new Color(0.86f, 0.88f, 0.94f), wallTex, 0.025f, null, new Vector2(3f, 1f));
            Material bridgeWoodMat = factory.GetOrCreateToonMat("ParkBridgeWood", new Color(0.68f, 0.44f, 0.24f), null, 0.025f);
            Material waterMat = GetOrCreateCartoonWaterMaterial(factory);

            // Inner Park Reflecting Pond at (19, 0, 19)
            CreateRimmedWaterPool(root.transform, "ParkPond_Inner", new Vector3(19f, 0f, 19f), new Vector2(6.2f, 6.2f), cube, curbMat, waterMat, 0.30f);

            // Grand Park Lake at (47, 0, 47) with central Fountain Island + Cross Bridges
            CreateFlatQuad(root.transform, "ParkPlaza_LakeApron", pathMat, new Vector3(47f, 0.012f, 47f), new Vector2(16.8f, 16.8f));
            CreateRimmedWaterPool(root.transform, "GrandParkLake", new Vector3(47f, 0f, 47f), new Vector2(13.2f, 13.2f), cube, curbMat, waterMat, 0.28f, leaveCenterOpenForBridges: true);
            CreateFlatQuad(root.transform, "LakeIsland_Deck", pathMat, new Vector3(47f, 0.06f, 47f), new Vector2(5.2f, 5.2f));
            CreateFlatQuad(root.transform, "LakeBridge_NS", bridgeWoodMat, new Vector3(47f, 0.055f, 47f), new Vector2(2.6f, 14.4f));
            CreateFlatQuad(root.transform, "LakeBridge_EW", bridgeWoodMat, new Vector3(47f, 0.055f, 47f), new Vector2(14.4f, 2.6f));

            // Cozy Park Ranger / Kiosk House in inner NE
            factory.CreateCartoonHouse(root.transform, "House_ParkKiosk", new Vector3(22.5f, 0f, 13.5f), -90f,
                new Vector3(5.2f, 3.2f, 4.6f), new Color(0.95f, 0.86f, 0.70f), new Color(0.24f, 0.62f, 0.36f), true, true, new Color(0.25f, 0.68f, 0.36f));

            // Grand Park Fountain at (47, 0, 47) + shoreline benches + lanterns
            factory.CreateParkFountain(root.transform, "GrandParkFountain", new Vector3(47f, 0f, 47f), ambientLife);
            factory.CreateParkBench(root.transform, "FountainBench_S", new Vector3(43.5f, 0f, 39.2f), 0f);
            factory.CreateParkBench(root.transform, "FountainBench_N", new Vector3(50.5f, 0f, 54.8f), 180f);
            factory.CreateParkBench(root.transform, "FountainBench_W", new Vector3(39.2f, 0f, 50.5f), 90f);
            factory.CreateParkBench(root.transform, "FountainBench_E", new Vector3(54.8f, 0f, 43.5f), -90f);

            factory.CreateStreetLamp(root.transform, "ParkLamp_F1", new Vector3(41.5f, 0f, 41.5f), true);
            factory.CreateStreetLamp(root.transform, "ParkLamp_F2", new Vector3(52.5f, 0f, 52.5f), false);
            factory.CreateStreetLamp(root.transform, "ParkLamp_Inner", new Vector3(16.0f, 0f, 22.0f), true);
            factory.CreateStreetLamp(root.transform, "ParkLamp_OuterN", new Vector3(22.0f, 0f, 46.0f), true);

            // Lush Forest Grove Trees (vibrant emerald, lime, autumn gold, teal-pine, sakura)
            Color greenA = new Color(0.28f, 0.75f, 0.34f);
            Color greenB = new Color(0.45f, 0.84f, 0.28f);
            Color pineDark = new Color(0.18f, 0.54f, 0.34f);
            Color autumnGold = new Color(0.98f, 0.68f, 0.22f);
            Color cherry = new Color(0.98f, 0.56f, 0.72f);

            // Inner NE Park trees
            factory.CreateCartoonTree(root.transform, "Tree_NE_1", new Vector3(12.2f, 0f, 18.0f), 1.1f, greenA, false, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_NE_2", new Vector3(13.5f, 0f, 25.5f), 1.2f, pineDark, true, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_NE_3", new Vector3(24.5f, 0f, 25.0f), 1.15f, autumnGold, false, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_NE_4", new Vector3(26.5f, 0f, 19.0f), 1.0f, greenB, false, ambientLife);

            // Outer NE-North Grove (X: 11..27, Z: 41..55)
            factory.CreateCartoonTree(root.transform, "Tree_NE_N1", new Vector3(12.5f, 0f, 43.0f), 1.25f, greenA, false, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_NE_N2", new Vector3(17.5f, 0f, 51.0f), 1.30f, pineDark, true, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_NE_N3", new Vector3(24.5f, 0f, 43.5f), 1.15f, cherry, false, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_NE_N4", new Vector3(26.5f, 0f, 52.0f), 1.20f, greenB, true, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_NE_N5", new Vector3(11.5f, 0f, 52.5f), 1.1f, autumnGold, false, ambientLife);

            // Outer NE-East Grove (X: 41..55, Z: 11..27)
            factory.CreateCartoonTree(root.transform, "Tree_NE_E1", new Vector3(43.5f, 0f, 13.0f), 1.2f, pineDark, true, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_NE_E2", new Vector3(51.5f, 0f, 16.5f), 1.25f, greenA, false, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_NE_E3", new Vector3(44.5f, 0f, 24.5f), 1.15f, greenB, false, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_NE_E4", new Vector3(52.5f, 0f, 26.0f), 1.3f, autumnGold, false, ambientLife);

            // Bushes, benches & boulders
            factory.CreateCartoonBush(root.transform, "Bush_NE_1", new Vector3(16.0f, 0f, 13.5f), 1.0f, greenB, true);
            factory.CreateCartoonBush(root.transform, "Bush_NE_2", new Vector3(19.5f, 0f, 26.5f), 1.1f, greenA, true);
            factory.CreateCartoonBush(root.transform, "Bush_NE_3", new Vector3(41.5f, 0f, 53.0f), 1.0f, greenB, true);
            factory.CreateCartoonBush(root.transform, "Bush_NE_4", new Vector3(53.0f, 0f, 41.5f), 1.05f, greenA, true);
            factory.CreateParkBench(root.transform, "ParkBench_Inner", new Vector3(14.5f, 0f, 19.0f), 90f);
            factory.CreateParkBench(root.transform, "ParkBench_Grove", new Vector3(18.0f, 0f, 45.5f), 0f);

            factory.CreateParkRock(root.transform, "Rock_NE_1", new Vector3(22.0f, 0f, 49.0f), 1.3f);
            factory.CreateParkRock(root.transform, "Rock_NE_2", new Vector3(48.0f, 0f, 19.5f), 1.2f);
            factory.CreateParkRock(root.transform, "Rock_NE_3", new Vector3(14.5f, 0f, 47.0f), 1.0f);
        }

        // ====================================================================
        // AREA C: CENTRO COMERCIAL, LOJAS, CARROS & OBSTÁCULOS (SUDESTE: X > 9, Z < -9)
        // ====================================================================
        private static void BuildCommercialAndTrafficSE(Transform parent, CityPropFactory factory, CartoonCityAmbientLife ambientLife)
        {
            var root = new GameObject("Area_SE_Commercial");
            root.transform.SetParent(parent, false);

            // Inner SE Block (X: 9..28, Z: -28..-9)
            factory.CreateCartoonHouse(root.transform, "Shop_RedBakery", new Vector3(16.5f, 0f, -15.5f), 0f,
                new Vector3(6.8f, 4.8f, 5.4f), new Color(0.98f, 0.90f, 0.78f), new Color(0.88f, 0.25f, 0.25f), false, true, new Color(0.95f, 0.24f, 0.24f));
            factory.CreateCartoonHouse(root.transform, "Shop_CyanMarket", new Vector3(23.5f, 0f, -23.5f), -90f,
                new Vector3(6.2f, 5.2f, 5.2f), new Color(0.86f, 0.94f, 1.0f), new Color(0.20f, 0.62f, 0.78f), false, true, new Color(0.20f, 0.78f, 0.94f));

            factory.CreateFireHydrant(root.transform, "Hydrant_SE_1", new Vector3(9.6f, 0f, -15.0f));
            factory.CreateParkBench(root.transform, "CafeBench_1", new Vector3(12.2f, 0f, -21.5f), 0f);
            factory.CreateWoodenCrate(root.transform, "ShopCrate_1", new Vector3(25.8f, 0f, -13.0f), 1.0f, 12f);
            factory.CreateTrafficCone(root.transform, "Cone_SE_1", new Vector3(11.5f, 0f, -25.5f));
            factory.CreateTrafficCone(root.transform, "Cone_SE_2", new Vector3(13.2f, 0f, -25.5f));

            // Outer SE Parking Plaza (X: 41..55, Z: -27..-11)
            Material asphaltMat = factory.GetOrCreateToonMat("ParkingAsphalt", new Color(0.25f, 0.27f, 0.34f), CityTextureAndMeshFactory.GetOrCreateAsphaltTexture(), 0f, null, new Vector2(3f, 3f), useLite: true);
            Material whiteLine = factory.GetOrCreateToonMat("RoadPaintWhite", new Color(0.94f, 0.95f, 0.98f), null, 0f, new Color(0.08f, 0.08f, 0.1f), useLite: true);
            CreateFlatQuad(root.transform, "ParkingLotFloor", asphaltMat, new Vector3(48f, 0.013f, -19f), new Vector2(14f, 16f));

            for (int i = 0; i < 4; i++)
            {
                float pz = -24.5f + i * 3.6f;
                CreateFlatQuad(root.transform, $"ParkingStripe_{i}", whiteLine, new Vector3(48f, 0.016f, pz - 1.7f), new Vector2(10.5f, 0.18f));
            }

            factory.CreateCartoonVehicle(root.transform, "LotCar_Taxi", new Vector3(45.5f, 0f, -23.0f), 90f,
                CityPropFactory.VehicleStyle.Taxi, Color.yellow, ambientLife, false, out _, out _);
            factory.CreateCartoonVehicle(root.transform, "LotCar_RedSport", new Vector3(45.5f, 0f, -19.2f), 90f,
                CityPropFactory.VehicleStyle.Sedan, new Color(0.94f, 0.20f, 0.24f), ambientLife, false, out _, out _);
            factory.CreateCartoonVehicle(root.transform, "LotCar_MintVan", new Vector3(45.5f, 0f, -15.4f), -90f,
                CityPropFactory.VehicleStyle.DeliveryVan, new Color(0.24f, 0.78f, 0.62f), ambientLife, false, out _, out _);
            factory.CreateCartoonVehicle(root.transform, "LotCar_WhiteSedan", new Vector3(51.5f, 0f, -15.4f), 90f,
                CityPropFactory.VehicleStyle.Sedan, new Color(0.95f, 0.96f, 0.98f), ambientLife, false, out _, out _);

            factory.CreateDumpsterOrContainer(root.transform, "Dumpster_SE_1", new Vector3(52.8f, 0f, -24.5f), 0f, new Vector3(2.2f, 1.35f, 1.4f), new Color(0.20f, 0.56f, 0.30f));

            // Outer SE-South & Corner Tall Buildings (Z: -54..-41)
            factory.CreateCartoonHouse(root.transform, "Apartment_SE_Amber", new Vector3(17.5f, 0f, -47.5f), 0f,
                new Vector3(7.4f, 5.8f, 5.8f), new Color(0.98f, 0.76f, 0.44f), new Color(0.32f, 0.34f, 0.44f), false, true, new Color(1.0f, 0.68f, 0.18f));
            factory.CreateCartoonHouse(root.transform, "Apartment_SE_Corner", new Vector3(47.5f, 0f, -47.5f), -90f,
                new Vector3(7.4f, 6.2f, 6.0f), new Color(0.80f, 0.86f, 0.96f), new Color(0.28f, 0.44f, 0.66f), false, true, new Color(0.96f, 0.34f, 0.62f));

            // Urban planter trees & obstacles in SE
            Color urbanLeaf = new Color(0.34f, 0.76f, 0.34f);
            factory.CreateCartoonTree(root.transform, "Tree_SE_Planter1", new Vector3(11.5f, 0f, -42.5f), 0.95f, urbanLeaf, false, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_SE_Planter2", new Vector3(25.5f, 0f, -42.5f), 0.95f, urbanLeaf, false, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_SE_Planter3", new Vector3(42.0f, 0f, -42.5f), 1.0f, urbanLeaf, false, ambientLife);
            factory.CreateRoadBarrier(root.transform, "Barrier_SE_1", new Vector3(23.5f, 0f, -11.5f), 0f);
            factory.CreateStreetLamp(root.transform, "Lamp_SE_1", new Vector3(26.5f, 0f, -26.5f), true);
            factory.CreateStreetLamp(root.transform, "Lamp_SE_2", new Vector3(42.0f, 0f, -11.5f), true);
            factory.CreateStreetLamp(root.transform, "Lamp_SE_3", new Vector3(42.0f, 0f, -41.5f), false);
        }

        // ====================================================================
        // AREA D: SUBÚRBIO & PÁTIO DE CARGAS / OBSTÁCULOS (SUDOESTE: X < -9, Z < -9)
        // ====================================================================
        private static void BuildSuburbAndCargoSW(Transform parent, CityPropFactory factory, CartoonCityAmbientLife ambientLife)
        {
            var root = new GameObject("Area_SW_SuburbCargo");
            root.transform.SetParent(parent, false);

            // Inner SW Workshop / Garage + Pickup + Crates
            factory.CreateCartoonHouse(root.transform, "Workshop_SW", new Vector3(-18.5f, 0f, -18.5f), 45f,
                new Vector3(6.8f, 3.8f, 5.4f), new Color(0.76f, 0.80f, 0.86f), new Color(0.86f, 0.42f, 0.18f), false, true, new Color(0.96f, 0.56f, 0.16f));

            factory.CreateCartoonVehicle(root.transform, "ParkedCar_SW_OrangeVan", new Vector3(-12.5f, 0f, -24.5f), 90f,
                CityPropFactory.VehicleStyle.DeliveryVan, new Color(0.96f, 0.52f, 0.14f), ambientLife, false, out _, out _);

            factory.CreateWoodenCrate(root.transform, "Crate_SW_1", new Vector3(-24.8f, 0f, -12.0f), 1.25f, 10f);
            factory.CreateWoodenCrate(root.transform, "Crate_SW_2", new Vector3(-26.2f, 0f, -13.5f), 1.0f, -14f);
            factory.CreateWoodenCrate(root.transform, "Crate_SW_3", new Vector3(-24.8f, 1.25f, -12.0f), 0.9f, 22f);

            // Outer SW-West Suburban Houses
            factory.CreateCartoonHouse(root.transform, "House_SW_Cream", new Vector3(-47.5f, 0f, -15.5f), 90f,
                new Vector3(6.2f, 3.8f, 5.2f), new Color(0.96f, 0.92f, 0.80f), new Color(0.28f, 0.54f, 0.68f), true, false);
            factory.CreateCartoonHouse(root.transform, "House_SW_Terra", new Vector3(-47.5f, 0f, -24.5f), 90f,
                new Vector3(5.8f, 3.6f, 5.0f), new Color(0.92f, 0.68f, 0.54f), new Color(0.56f, 0.24f, 0.22f), true, false);
            factory.CreatePicketFence(root.transform, "Fence_SW_1", new Vector3(-42.5f, 0f, -19.5f), 90f, 4.6f);

            // Outer SW Cargo Yard (Shipping containers, barriers, cones, crates, puddles)
            factory.CreateDumpsterOrContainer(root.transform, "Container_SW_Blue", new Vector3(-18.0f, 0f, -47.5f), 0f, new Vector3(6.2f, 2.6f, 2.6f), new Color(0.22f, 0.48f, 0.86f));
            factory.CreateDumpsterOrContainer(root.transform, "Container_SW_Orange", new Vector3(-24.5f, 0f, -43.5f), 90f, new Vector3(5.6f, 2.6f, 2.5f), new Color(0.94f, 0.44f, 0.16f));
            factory.CreateDumpsterOrContainer(root.transform, "Container_SW_Green", new Vector3(-46.5f, 0f, -47.5f), 0f, new Vector3(6.0f, 2.6f, 2.6f), new Color(0.24f, 0.68f, 0.42f));

            factory.CreateRoadBarrier(root.transform, "Barrier_SW_1", new Vector3(-12.0f, 0f, -42.0f), 0f);
            factory.CreateRoadBarrier(root.transform, "Barrier_SW_2", new Vector3(-42.0f, 0f, -42.0f), 45f);
            factory.CreateTrafficCone(root.transform, "Cone_SW_1", new Vector3(-14.5f, 0f, -42.5f));
            factory.CreateTrafficCone(root.transform, "Cone_SW_2", new Vector3(-51.5f, 0f, -43.5f));

            // Trees in SW
            Color oliveGreen = new Color(0.36f, 0.72f, 0.32f);
            factory.CreateCartoonTree(root.transform, "Tree_SW_1", new Vector3(-12.5f, 0f, -12.5f), 1.0f, oliveGreen, false, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_SW_2", new Vector3(-43.0f, 0f, -11.5f), 1.05f, oliveGreen, false, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_SW_3", new Vector3(-52.5f, 0f, -51.5f), 1.2f, new Color(0.22f, 0.56f, 0.34f), true, ambientLife);
            factory.CreateCartoonTree(root.transform, "Tree_SW_4", new Vector3(-12.5f, 0f, -52.5f), 1.1f, oliveGreen, false, ambientLife);

            factory.CreateStreetLamp(root.transform, "Lamp_SW_1", new Vector3(-41.5f, 0f, -27.0f), true);
            factory.CreateStreetLamp(root.transform, "Lamp_SW_2", new Vector3(-27.0f, 0f, -41.5f), false);
        }

        // ====================================================================
        // TRAFFIC SIGNALS & LIVE CRUISING CARS
        // ====================================================================
        private static void BuildIntersectionSignalsAndTrafficCars(Transform parent, CityPropFactory factory, CartoonCityAmbientLife ambientLife)
        {
            var trafficRoot = new GameObject("CityTrafficAndSignals");
            trafficRoot.transform.SetParent(parent, false);

            // Traffic Lights positioned cleanly on sidewalk corners (clear of road 29.5..38.5 and -6..+6)
            factory.CreateTrafficLight(trafficRoot.transform, "Signal_N_WestCorner", new Vector3(-7.6f, 0f, 28.4f), 0f, false, ambientLife);
            factory.CreateTrafficLight(trafficRoot.transform, "Signal_N_EastCorner", new Vector3(7.6f, 0f, 39.6f), 180f, true, ambientLife);

            factory.CreateTrafficLight(trafficRoot.transform, "Signal_S_EastCorner", new Vector3(7.6f, 0f, -28.4f), 180f, false, ambientLife);
            factory.CreateTrafficLight(trafficRoot.transform, "Signal_S_WestCorner", new Vector3(-7.6f, 0f, -39.6f), 0f, true, ambientLife);

            factory.CreateTrafficLight(trafficRoot.transform, "Signal_E_NorthCorner", new Vector3(28.4f, 0f, 7.6f), 90f, true, ambientLife);
            factory.CreateTrafficLight(trafficRoot.transform, "Signal_W_SouthCorner", new Vector3(-28.4f, 0f, -7.6f), -90f, true, ambientLife);

            // 2 Live Cruising Cartoon Cars along the clear +-34 Ring Boulevard!
            Vector3[] taxiLoop =
            {
                new Vector3(-34f, 0.02f,  34f),
                new Vector3( 34f, 0.02f,  34f),
                new Vector3( 34f, 0.02f, -34f),
                new Vector3(-34f, 0.02f, -34f),
            };
            factory.CreateCartoonVehicle(
                trafficRoot.transform, "CruisingCar_YellowTaxi", new Vector3(-34f, 0.02f, 0f), 0f,
                CityPropFactory.VehicleStyle.Taxi, Color.yellow, ambientLife, true,
                out Transform taxiBody, out Transform[] taxiWheels);
            ambientLife.RegisterTrafficCar(taxiBody.parent, taxiBody, taxiWheels, taxiLoop, 4.6f);

            Vector3[] policeLoop =
            {
                new Vector3( 34f, 0.02f, -34f),
                new Vector3(-34f, 0.02f, -34f),
                new Vector3(-34f, 0.02f,  34f),
                new Vector3( 34f, 0.02f,  34f),
            };
            factory.CreateCartoonVehicle(
                trafficRoot.transform, "CruisingCar_PolicePatrol", new Vector3(34f, 0.02f, 0f), 180f,
                CityPropFactory.VehicleStyle.Police, Color.blue, ambientLife, true,
                out Transform policeBody, out Transform[] policeWheels);
            ambientLife.RegisterTrafficCar(policeBody.parent, policeBody, policeWheels, policeLoop, 4.3f);
        }

        // ====================================================================
        // AVENUE CURB PARKED CARS & STREETLAMPS
        // ====================================================================
        private static void BuildAvenueParkedCarsAndStreetlamps(Transform parent, CityPropFactory factory, CartoonCityAmbientLife ambientLife)
        {
            var avRoot = new GameObject("AvenueProps");
            avRoot.transform.SetParent(parent, false);

            // Parked cars along Main Avenue curb bays (X = +-4.6 or Z = +-4.6, completely clear of Ring Road 29.5..38.5!)
            factory.CreateCartoonVehicle(avRoot.transform, "AvCar_N_Red", new Vector3(-4.6f, 0f, 21.5f), 0f,
                CityPropFactory.VehicleStyle.Sedan, new Color(0.92f, 0.24f, 0.24f), ambientLife, false, out _, out _);
            factory.CreateCartoonVehicle(avRoot.transform, "AvCar_N_Cream", new Vector3(4.6f, 0f, 46.5f), 180f,
                CityPropFactory.VehicleStyle.Sedan, new Color(0.96f, 0.92f, 0.76f), ambientLife, false, out _, out _);

            factory.CreateCartoonVehicle(avRoot.transform, "AvCar_S_Police", new Vector3(4.6f, 0f, -21.5f), 180f,
                CityPropFactory.VehicleStyle.Police, Color.blue, ambientLife, false, out _, out _);
            factory.CreateCartoonVehicle(avRoot.transform, "AvCar_S_Taxi", new Vector3(-4.6f, 0f, -46.5f), 0f,
                CityPropFactory.VehicleStyle.Taxi, Color.yellow, ambientLife, false, out _, out _);

            factory.CreateCartoonVehicle(avRoot.transform, "AvCar_E_Blue", new Vector3(21.5f, 0f, -4.6f), 90f,
                CityPropFactory.VehicleStyle.Sedan, new Color(0.24f, 0.56f, 0.96f), ambientLife, false, out _, out _);
            factory.CreateCartoonVehicle(avRoot.transform, "AvCar_E_GreenVan", new Vector3(46.5f, 0f, 4.6f), -90f,
                CityPropFactory.VehicleStyle.DeliveryVan, new Color(0.26f, 0.74f, 0.42f), ambientLife, false, out _, out _);

            factory.CreateCartoonVehicle(avRoot.transform, "AvCar_W_Coral", new Vector3(-21.5f, 0f, 4.6f), -90f,
                CityPropFactory.VehicleStyle.Sedan, new Color(0.98f, 0.46f, 0.34f), ambientLife, false, out _, out _);
            factory.CreateCartoonVehicle(avRoot.transform, "AvCar_W_Yellow", new Vector3(-46.5f, 0f, -4.6f), 90f,
                CityPropFactory.VehicleStyle.Taxi, Color.yellow, ambientLife, false, out _, out _);

            // Avenue Sidewalk Lamps (alternate point lights to stay lean + vibrant)
            float[] avSteps = { 21.5f, 46.5f };
            for (int i = 0; i < avSteps.Length; i++)
            {
                float p = avSteps[i];
                bool lightOn = (i % 2 == 0);
                factory.CreateStreetLamp(avRoot.transform, $"AvLamp_N_{i}", new Vector3(7.4f, 0f, p), lightOn);
                factory.CreateStreetLamp(avRoot.transform, $"AvLamp_S_{i}", new Vector3(-7.4f, 0f, -p), lightOn);
                factory.CreateStreetLamp(avRoot.transform, $"AvLamp_E_{i}", new Vector3(p, 0f, -7.4f), lightOn);
                factory.CreateStreetLamp(avRoot.transform, $"AvLamp_W_{i}", new Vector3(-p, 0f, 7.4f), lightOn);
            }
        }

        // ====================================================================
        // OUTER CITY PERIMETER WALLS & HORIZON BACKDROP
        // ====================================================================
        private static void BuildOuterPerimeterAndBackdrop(Transform parent, CityPropFactory factory, CartoonCityAmbientLife ambientLife)
        {
            var outerRoot = new GameObject("CityPerimeterAndBackdrop");
            outerRoot.transform.SetParent(parent, false);

            Texture2D wallTex = DungeonTextureGenerator.GetOrCreateStoneWallTexture();
            Texture2D asphaltTex = CityTextureAndMeshFactory.GetOrCreateAsphaltTexture();
            Mesh cube = DungeonTextureGenerator.GetOrCreateSmoothCubeMesh();
            Material borderWallMat = factory.GetOrCreateToonMat("CityBorderWall", new Color(0.84f, 0.86f, 0.92f), wallTex, 0.025f, null, new Vector2(18f, 1f));
            Material waterMat = GetOrCreateCartoonWaterMaterial(factory);
            Material bridgeMat = factory.GetOrCreateToonMat("RiverBridgeDeck", new Color(0.86f, 0.88f, 0.94f), asphaltTex, 0.02f, null, new Vector2(2f, 2f), useLite: true);

            // Clean low waterfront seawalls at +-57.2 (spanning 115.6m)
            float edge = 57.2f;
            float span = 115.6f;
            CreateObstacleBlock(outerRoot.transform, "CityWall_North", cube, borderWallMat, new Vector3(0f, 0.55f, edge), new Vector3(span, 1.1f, 1.1f));
            CreateObstacleBlock(outerRoot.transform, "CityWall_South", cube, borderWallMat, new Vector3(0f, 0.55f, -edge), new Vector3(span, 1.1f, 1.1f));
            CreateObstacleBlock(outerRoot.transform, "CityWall_East", cube, borderWallMat, new Vector3(edge, 0.55f, 0f), new Vector3(1.1f, 1.1f, span));
            CreateObstacleBlock(outerRoot.transform, "CityWall_West", cube, borderWallMat, new Vector3(-edge, 0.55f, 0f), new Vector3(1.1f, 1.1f, span));

            // Sparkling Cartoon River / Canal wrapping all 4 sides of the city (58..74)
            float riverCenter = 65.5f;
            float riverWidth = 15.6f;
            float riverLength = 148f;
            CreateFlatQuad(outerRoot.transform, "OuterRiver_North", waterMat, new Vector3(0f, 0.03f, riverCenter), new Vector2(riverLength, riverWidth));
            CreateFlatQuad(outerRoot.transform, "OuterRiver_South", waterMat, new Vector3(0f, 0.03f, -riverCenter), new Vector2(riverLength, riverWidth));
            CreateFlatQuad(outerRoot.transform, "OuterRiver_East", waterMat, new Vector3(riverCenter, 0.03f, 0f), new Vector2(riverWidth, riverLength));
            CreateFlatQuad(outerRoot.transform, "OuterRiver_West", waterMat, new Vector3(-riverCenter, 0.03f, 0f), new Vector2(riverWidth, riverLength));

            // 4 Scenic Avenue Bridges spanning the outer river
            CreateFlatQuad(outerRoot.transform, "RiverBridge_N", bridgeMat, new Vector3(0f, 0.12f, riverCenter), new Vector2(12f, riverWidth + 1.2f));
            CreateFlatQuad(outerRoot.transform, "RiverBridge_S", bridgeMat, new Vector3(0f, 0.12f, -riverCenter), new Vector2(12f, riverWidth + 1.2f));
            CreateFlatQuad(outerRoot.transform, "RiverBridge_E", bridgeMat, new Vector3(riverCenter, 0.12f, 0f), new Vector2(riverWidth + 1.2f, 12f));
            CreateFlatQuad(outerRoot.transform, "RiverBridge_W", bridgeMat, new Vector3(-riverCenter, 0.12f, 0f), new Vector2(riverWidth + 1.2f, 12f));

            // Outer Horizon Backdrop Trees & Distant Buildings outside +-60 so camera never sees void!
            Color[] treePalette =
            {
                new Color(0.28f, 0.74f, 0.34f),
                new Color(0.42f, 0.82f, 0.30f),
                new Color(0.20f, 0.56f, 0.34f),
                new Color(0.95f, 0.66f, 0.24f),
            };
            Color[] wallPalette =
            {
                new Color(0.96f, 0.88f, 0.78f),
                new Color(0.74f, 0.86f, 0.98f),
                new Color(0.98f, 0.72f, 0.64f),
                new Color(0.78f, 0.92f, 0.82f),
            };
            Color[] roofPalette =
            {
                new Color(0.84f, 0.30f, 0.26f),
                new Color(0.26f, 0.42f, 0.62f),
                new Color(0.24f, 0.58f, 0.44f),
                new Color(0.70f, 0.38f, 0.24f),
            };

            float[] along = { -52f, -38f, -22f, 22f, 38f, 52f };
            for (int i = 0; i < along.Length; i++)
            {
                float p = along[i];
                Color tCol = treePalette[i % treePalette.Length];
                bool pine = (i % 2 == 1);

                factory.CreateCartoonTree(outerRoot.transform, $"HorizonTree_N_{i}", new Vector3(p, 0f, 75.5f), 1.3f, tCol, pine, ambientLife);
                factory.CreateCartoonTree(outerRoot.transform, $"HorizonTree_S_{i}", new Vector3(p, 0f, -75.5f), 1.3f, tCol, !pine, ambientLife);
                factory.CreateCartoonTree(outerRoot.transform, $"HorizonTree_E_{i}", new Vector3(75.5f, 0f, p), 1.3f, tCol, pine, ambientLife);
                factory.CreateCartoonTree(outerRoot.transform, $"HorizonTree_W_{i}", new Vector3(-75.5f, 0f, p), 1.3f, tCol, !pine, ambientLife);

                if (i % 2 == 0)
                {
                    Color wCol = wallPalette[i % wallPalette.Length];
                    Color rCol = roofPalette[i % roofPalette.Length];
                    factory.CreateCartoonHouse(outerRoot.transform, $"HorizonHouse_N_{i}", new Vector3(p + 5f, 0f, 79.5f), 180f, new Vector3(7.5f, 5.2f, 6.0f), wCol, rCol, true, false);
                    factory.CreateCartoonHouse(outerRoot.transform, $"HorizonHouse_S_{i}", new Vector3(p - 5f, 0f, -79.5f), 0f, new Vector3(7.5f, 5.5f, 6.0f), wCol, rCol, false, true);
                    factory.CreateCartoonHouse(outerRoot.transform, $"HorizonHouse_E_{i}", new Vector3(79.5f, 0f, p + 5f), -90f, new Vector3(7.5f, 5.2f, 6.0f), wCol, rCol, true, false);
                    factory.CreateCartoonHouse(outerRoot.transform, $"HorizonHouse_W_{i}", new Vector3(-79.5f, 0f, p - 5f), 90f, new Vector3(7.5f, 5.0f, 6.0f), wCol, rCol, true, false);
                }
            }
        }

        // ====================================================================
        // AMBIENT FIREFLY PARTICLES (LIVING SPARKS ACROSS THE CITY)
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
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.75f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            main.maxParticles = 95;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.90f, 0.45f, 0.85f),
                new Color(0.45f, 0.92f, 1.0f, 0.85f)
            );

            var emission = ps.emission;
            emission.rateOverTime = 16f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(110f, 2.2f, 110f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.45f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.25f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = grad;

            var renderer = psObj.GetComponent<ParticleSystemRenderer>();
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Texture2D sparkTex = CityTextureAndMeshFactory.GetOrCreateSoftSparkTexture();
            Material mat = new Material(unlit);
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.One); // Additive glow
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetTexture("_BaseMap", sparkTex);
            mat.SetColor("_BaseColor", new Color(1.3f, 1.3f, 1.3f, 1f));

            string matPath = "Assets/_Game/Materials/City/Mat_CityFireflies.mat";
            if (File.Exists(matPath)) AssetDatabase.DeleteAsset(matPath);
            AssetDatabase.CreateAsset(mat, matPath);
            renderer.sharedMaterial = mat;
        }

        // ====================================================================
        // LIGHTING, URP, POST-PROCESSING, SPAWNER & CAMERA UPDATES
        // ====================================================================
        private static void UpdateURPShadowAndBatching()
        {
            string urpPath = $"{SettingsDir}/Hades3D_URP.asset";
            var urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpPath);
            if (urpAsset == null) return;

            var so = new SerializedObject(urpAsset);
            var shadowDist = so.FindProperty("m_ShadowDistance");
            if (shadowDist != null) shadowDist.floatValue = 60f;
            var addShadows = so.FindProperty("m_AdditionalLightShadowsSupported");
            if (addShadows != null) addShadows.boolValue = false;
            var srpBatch = so.FindProperty("m_UseSRPBatcher");
            if (srpBatch != null) srpBatch.boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urpAsset);
        }

        private static void EnsureLightingAndPostProcessing()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.36f, 0.48f);

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>($"{SettingsDir}/PostProcessProfile_Dungeon.asset");
            if (profile != null)
            {
                var volumes = Object.FindObjectsByType<Volume>();
                foreach (var vol in volumes)
                {
                    vol.sharedProfile = profile;
                    EditorUtility.SetDirty(vol);
                }
            }
        }

        private static void UpdateSpawnerForExpandedCity()
        {
            var spawner = Object.FindAnyObjectByType<IsometricSpawner>();
            if (spawner == null) return;

            var so = new SerializedObject(spawner);
            var boundsProp = so.FindProperty("arenaHalfBounds");
            if (boundsProp != null) boundsProp.floatValue = 54.5f;
            var maxProp = so.FindProperty("maxEnemies");
            if (maxProp != null && maxProp.intValue < 18) maxProp.intValue = 18;
            var radiusProp = so.FindProperty("spawnRadius");
            if (radiusProp != null) radiusProp.floatValue = 12.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(spawner);
        }

        private static void UpdateCameraForExpandedCity()
        {
            var camCtrl = Object.FindAnyObjectByType<IsometricCameraController>();
            if (camCtrl == null) return;

            var so = new SerializedObject(camCtrl);
            var maxZoom = so.FindProperty("maxZoom");
            if (maxZoom != null) maxZoom.floatValue = 18.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(camCtrl);

            if (camCtrl.TryGetComponent<Camera>(out var cam))
            {
                cam.farClipPlane = 200f;
                EditorUtility.SetDirty(cam);
            }
        }

        private static void EnsureCharacterOcclusionSilhouettes()
        {
            OcclusionSetupUtility.ApplyOcclusionPipelineSetup(false);

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                CharacterOcclusionSilhouette.AddOrUpdate(
                    player,
                    new Color(0f, 0.95f, 1f, 1f),
                    new Color(0.1f, 0.85f, 1f, 1f),
                    0.024f
                );
                EditorUtility.SetDirty(player);
            }

            var enemies = Object.FindObjectsByType<IsometricEnemy>();
            foreach (var e in enemies)
            {
                if (e != null)
                {
                    CharacterOcclusionSilhouette.AddOrUpdate(
                        e.gameObject,
                        new Color(1f, 0.22f, 0.22f, 1f),
                        new Color(1f, 0.45f, 0.2f, 1f),
                        0.020f
                    );
                    EditorUtility.SetDirty(e.gameObject);
                }
            }
        }

        // ====================================================================
        // SMALL HELPER BUILDERS
        // ====================================================================
        private static void CreateFlatQuad(Transform parent, string name, Material mat, Vector3 pos, Vector2 size)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.SetParent(parent, false);
            quad.transform.position = pos;
            quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            quad.isStatic = true;
            Object.DestroyImmediate(quad.GetComponent<Collider>());

            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        private static void CreateFloorDecal(Transform parent, string name, Texture2D tex, Vector3 pos, float scale, bool emissive, Color tint)
        {
            var decal = GameObject.CreatePrimitive(PrimitiveType.Quad);
            decal.name = name;
            decal.transform.SetParent(parent, false);
            decal.transform.position = pos;
            decal.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            decal.transform.localScale = new Vector3(scale, scale, 1f);
            decal.isStatic = true;
            Object.DestroyImmediate(decal.GetComponent<Collider>());

            Material mat = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Materials/Mat_{name}.mat");
            if (mat == null)
            {
                Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
                mat = new Material(unlit);
                mat.SetFloat("_Surface", 1f);
                mat.SetOverrideTag("RenderType", "Transparent");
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
            }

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

        private static void CreateObstacleCyl(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.tag = "Obstacle";
            go.isStatic = true;

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<CapsuleCollider>();
        }

        private static void CreateBrazier(Transform parent, CityPropFactory factory, Vector3 pos)
        {
            var brazier = new GameObject("Brazier");
            brazier.transform.SetParent(parent, false);
            brazier.transform.position = pos;
            brazier.tag = "Obstacle";

            Material ironMat = factory.GetOrCreateToonMat("BrazierIron", new Color(0.24f, 0.22f, 0.22f), null, 0.03f);
            Material fireMat = factory.GetOrCreateToonMat("BrazierFire", new Color(1f, 0.65f, 0.15f), null, 0f, new Color(2.8f, 1.2f, 0.2f), useLite: true);

            Mesh cyl = DungeonTextureGenerator.GetOrCreateSmoothCylinderMesh();
            Mesh sphere = CityTextureAndMeshFactory.GetOrCreateSmoothSphereMesh();

            factory.CreatePrimitivePart(brazier.transform, "Stand", cyl, ironMat, new Vector3(0, 0.45f, 0), new Vector3(0.75f, 0.45f, 0.75f));
            factory.CreatePrimitivePart(brazier.transform, "Flame", sphere, fireMat, new Vector3(0, 1.1f, 0), new Vector3(0.55f, 0.7f, 0.55f), castShadows: false, staticObj: false);

            var col = brazier.AddComponent<CapsuleCollider>();
            col.radius = 0.45f;
            col.height = 1.6f;
            col.center = new Vector3(0, 0.8f, 0);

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
            float curbHeight = 0.35f,
            bool leaveCenterOpenForBridges = false)
        {
            var pool = new GameObject(name);
            pool.transform.SetParent(parent, false);
            pool.transform.position = center;

            CreateFlatQuad(pool.transform, "WaterSurface", waterMat, new Vector3(0f, 0.035f, 0f), size);

            float rimT = 0.36f;
            float halfX = size.x * 0.5f + rimT * 0.4f;
            float halfZ = size.y * 0.5f + rimT * 0.4f;
            float y = curbHeight * 0.5f;

            if (!leaveCenterOpenForBridges)
            {
                CreateObstacleBlock(pool.transform, "Rim_N", cube, curbMat, new Vector3(0f, y, halfZ), new Vector3(size.x + rimT * 1.8f, curbHeight, rimT));
                CreateObstacleBlock(pool.transform, "Rim_S", cube, curbMat, new Vector3(0f, y, -halfZ), new Vector3(size.x + rimT * 1.8f, curbHeight, rimT));
                CreateObstacleBlock(pool.transform, "Rim_E", cube, curbMat, new Vector3(halfX, y, 0f), new Vector3(rimT, curbHeight, size.y));
                CreateObstacleBlock(pool.transform, "Rim_W", cube, curbMat, new Vector3(-halfX, y, 0f), new Vector3(rimT, curbHeight, size.y));
            }
            else
            {
                // Leave 2.8m center openings for the cross-bridges
                float bridgeHalf = 1.4f;
                float segX = (size.x * 0.5f - bridgeHalf) + rimT * 0.9f;
                float segZ = (size.y * 0.5f - bridgeHalf) + rimT * 0.9f;
                float offX = bridgeHalf + segX * 0.5f - rimT * 0.45f;
                float offZ = bridgeHalf + segZ * 0.5f - rimT * 0.45f;

                CreateObstacleBlock(pool.transform, "Rim_NW_N", cube, curbMat, new Vector3(-offX, y, halfZ), new Vector3(segX, curbHeight, rimT));
                CreateObstacleBlock(pool.transform, "Rim_NE_N", cube, curbMat, new Vector3(offX, y, halfZ), new Vector3(segX, curbHeight, rimT));
                CreateObstacleBlock(pool.transform, "Rim_SW_S", cube, curbMat, new Vector3(-offX, y, -halfZ), new Vector3(segX, curbHeight, rimT));
                CreateObstacleBlock(pool.transform, "Rim_SE_S", cube, curbMat, new Vector3(offX, y, -halfZ), new Vector3(segX, curbHeight, rimT));

                CreateObstacleBlock(pool.transform, "Rim_NW_W", cube, curbMat, new Vector3(-halfX, y, offZ), new Vector3(rimT, curbHeight, segZ));
                CreateObstacleBlock(pool.transform, "Rim_SW_W", cube, curbMat, new Vector3(-halfX, y, -offZ), new Vector3(rimT, curbHeight, segZ));
                CreateObstacleBlock(pool.transform, "Rim_NE_E", cube, curbMat, new Vector3(halfX, y, offZ), new Vector3(rimT, curbHeight, segZ));
                CreateObstacleBlock(pool.transform, "Rim_SE_E", cube, curbMat, new Vector3(halfX, y, -offZ), new Vector3(rimT, curbHeight, segZ));
            }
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
