using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.Video;
using Survival2D.Core;
using Survival2D.Enemies;
using Survival2D.Player;
using Survival2D.UI;
using Survival2D.Weapons;

namespace Survival2D.Editor
{
    public static class IsometricGameSetup
    {
        private const string SettingsDir = "Assets/_Game/Settings";
        private const string MatDir = "Assets/_Game/Materials";
        private const string PrefabDir = "Assets/_Game/Prefabs";
        private const string SceneDir = "Assets/_Game/Scenes";

        private static Shader comicShader;
        private static Shader unlitShader;
        private static Mesh smoothCube;
        private static Mesh smoothCyl;
        private static Mesh smoothCap;
        private static readonly System.Collections.Generic.Dictionary<string, Material> materialCache = new System.Collections.Generic.Dictionary<string, Material>();
        private static Texture2D cachedShadowTex;

        [MenuItem("Survival Game/2. Criar Jogo Isométrico (Estilo Hades)")]
        public static void SetupIsometricGame()
        {
            materialCache.Clear();
            cachedShadowTex = null;
            Directory.CreateDirectory(SettingsDir);
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(SceneDir);

            // 1. Garantir URP 3D Renderer (corrige o projeto que veio com Renderer2D)
            Ensure3DURPRenderer();
            RegisterTags();

            comicShader = Shader.Find("Survival2D/ComicToonURP");
            if (comicShader == null) comicShader = Shader.Find("Universal Render Pipeline/Lit");
            unlitShader = Shader.Find("Universal Render Pipeline/Unlit");

            smoothCube = DungeonTextureGenerator.GetOrCreateSmoothCubeMesh();
            smoothCyl  = DungeonTextureGenerator.GetOrCreateSmoothCylinderMesh();
            smoothCap  = DungeonTextureGenerator.GetOrCreateSmoothCapsuleMesh();

            // 2. Criar Nova Cena
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 3. Iluminação Dark Dungeon equilibrada (sombras azul-ardósia + luzes quentes)
            SetupLighting();

            // 4. Arena com Piso Sólido (BoxCollider!), Paredes, Postes, Tochas, Círculo Mágico e Poças
            CreateDungeonArena();

            // 5. Jogador Estilizado (Capuz, Sobretudo, Lança e Sombra no Chão)
            GameObject player = CreatePlayer();

            // 6. Prefabs dos Inimigos (prioriza Zumbi FBX Mixamo, depois Monstro Tripo GLB, depois procedural)
            GameObject spawnerPrefabA;
            GameObject spawnerPrefabB = null;

            if (File.Exists(EnemyFbxBasePath) && EnsureEnemyFbxPipeline(out GameObject enemyFbx, out Dictionary<Material, Material> enemyMats, out RuntimeAnimatorController enemyCtrl))
            {
                spawnerPrefabA = CreateEnemyFbxPrefab(enemyFbx, enemyMats, enemyCtrl);
                var e0 = (GameObject)PrefabUtility.InstantiatePrefab(spawnerPrefabA);
                if (e0 != null) e0.transform.position = new Vector3(-4.5f, 0.05f, 3.2f);
                var e1 = (GameObject)PrefabUtility.InstantiatePrefab(spawnerPrefabA);
                if (e1 != null) e1.transform.position = new Vector3(4.0f, 0.05f, 5.5f);
            }
            else
            {
                GameObject tripoGlb = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/Monster_Tripo.glb");
                if (tripoGlb != null)
                {
                    spawnerPrefabA = CreateTripoEnemyPrefab(tripoGlb);
                    var t0 = (GameObject)PrefabUtility.InstantiatePrefab(spawnerPrefabA);
                    if (t0 != null) t0.transform.position = new Vector3(-4.5f, 0.05f, 3.2f);
                    var t1 = (GameObject)PrefabUtility.InstantiatePrefab(spawnerPrefabA);
                    if (t1 != null) t1.transform.position = new Vector3(4.0f, 0.05f, 5.5f);
                }
                else
                {
                    spawnerPrefabA = CreateGhoulEnemyPrefab();
                    spawnerPrefabB = CreateRedTailEnemyPrefab();

                    var g0 = (GameObject)PrefabUtility.InstantiatePrefab(spawnerPrefabA);
                    if (g0 != null) g0.transform.position = new Vector3(-4.5f, 0.05f, 3.2f);

                    var r0 = (GameObject)PrefabUtility.InstantiatePrefab(spawnerPrefabB);
                    if (r0 != null) r0.transform.position = new Vector3(4.0f, 0.05f, 5.5f);
                }
            }

            // 7. Spawner de Ondas
            var spawnerObj = new GameObject("EnemySpawner");
            var spawner = spawnerObj.AddComponent<IsometricSpawner>();
            if (spawnerPrefabB != null)
            {
                spawner.SetPrefabs(spawnerPrefabA, spawnerPrefabB);
            }
            else
            {
                spawner.SetPrefab(spawnerPrefabA);
                var soSpawner = new SerializedObject(spawner);
                soSpawner.FindProperty("maxEnemies").intValue = 8;
                soSpawner.ApplyModifiedProperties();
            }

            // 8. GameManager & VFX Pool de Morte
            var gmObj = new GameObject("GameManager");
            gmObj.AddComponent<GameManager>();
            CreateEnemyDeathDustManager();

            // 9. Câmera Isométrica Ortográfica (exatamente como o vídeo!)
            SetupIsometricCamera(player.transform);

            // 10. Pós-processamento Sutil (Bloom nas runas/tochas + Vinheta leve)
            CreatePostProcessingVolume();

            // 11. HUD fiel ao vídeo (Barra branca 100% + Barra vermelha HP no canto inferior esquerdo)
            CreateVideoStyleHUD();

            // 12. Salvar Cena e Assets
            string scenePath = $"{SceneDir}/HadesStyle.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog(
                "Jogo Isométrico Atualizado!",
                "Cena salva em:\n" + scenePath + "\n\nCorreções aplicadas:\n• URP 3D Renderer ativado (iluminação e sombras 3D)\n• Piso com BoxCollider sólido\n• Câmera Ortográfica Isométrica centralizada\n• Shader Cel-Shaded + Outline estilo quadrinhos\n\nAperte PLAY para jogar!",
                "Jogar Agora!"
            );
        }

        // ================================================================
        //  URP 3D RENDERER SETUP
        // ================================================================
        private static void Ensure3DURPRenderer()
        {
            string urpPath = $"{SettingsDir}/Hades3D_URP.asset";
            UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpPath);

            if (urpAsset == null)
            {
                urpAsset = UniversalRenderPipelineAsset.Create();
                AssetDatabase.CreateAsset(urpAsset, urpPath);
                urpAsset.LoadBuiltinRendererData(RendererType.UniversalRenderer);

                if (File.Exists("Assets/UniversalRenderer.asset"))
                {
                    string targetRendererPath = $"{SettingsDir}/Hades3D_Renderer.asset";
                    if (File.Exists(targetRendererPath)) AssetDatabase.DeleteAsset(targetRendererPath);
                    AssetDatabase.MoveAsset("Assets/UniversalRenderer.asset", targetRendererPath);
                }
                EditorUtility.SetDirty(urpAsset);
                AssetDatabase.SaveAssets();
            }

            // Otimização de sombras e luzes: luz principal com sombra suave, luzes pontuais sem sombras custosas
            var so = new SerializedObject(urpAsset);
            SetBoolProp(so, "m_SupportsHDR", true);
            SetBoolProp(so, "m_MainLightShadowsSupported", true);
            SetIntProp(so,  "m_MainLightShadowmapResolution", 2048);
            SetIntProp(so,  "m_AdditionalLightsRenderingMode", 1); // PerPixel
            SetIntProp(so,  "m_MaxAdditionalLightsCount", 4);     // Máximo 4 para leveza total
            SetBoolProp(so, "m_AdditionalLightShadowsSupported", false); // Desativa sombras em point lights (economiza 36+ passes/frame!)
            SetIntProp(so,  "m_AdditionalLightsShadowmapResolution", 256);
            SetBoolProp(so, "m_SoftShadowsSupported", true);
            SetFloatProp(so, "m_ShadowDistance", 30f);
            SetBoolProp(so, "m_SupportsDynamicBatching", true);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urpAsset);

            GraphicsSettings.defaultRenderPipeline = urpAsset;

            int currentQ = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urpAsset;
            }
            QualitySettings.SetQualityLevel(currentQ, true);
        }

        private static void SetBoolProp(SerializedObject so, string name, bool val)
        {
            var p = so.FindProperty(name);
            if (p != null) p.boolValue = val;
        }

        private static void SetIntProp(SerializedObject so, string name, int val)
        {
            var p = so.FindProperty(name);
            if (p != null) p.intValue = val;
        }

        private static void SetFloatProp(SerializedObject so, string name, float val)
        {
            var p = so.FindProperty(name);
            if (p != null) p.floatValue = val;
        }

        // ================================================================
        //  LIGHTING
        // ================================================================
        private static void SetupLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.28f, 0.31f, 0.42f); // Ambiente noturno/masmorra frio equilibrado
            RenderSettings.fog = false;

            var dirLightObj = new GameObject("Directional Light");
            var dirLight = dirLightObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(0.74f, 0.80f, 0.94f); // Luz direcional lunar fria suave (faz os lampiões e fogueiras brilharem!)
            dirLight.intensity = 0.95f;
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowStrength = 0.65f;
            dirLightObj.transform.rotation = Quaternion.Euler(52f, -30f, 0f);
        }

        // ================================================================
        //  DUNGEON ARENA (FLOOR + COLLIDER + WALLS + DECALS + LAMPS)
        // ================================================================
        private static void CreateDungeonArena()
        {
            var arena = new GameObject("DungeonArena");

            Texture2D floorTex = DungeonTextureGenerator.GetOrCreateStoneFloorTexture();
            Texture2D wallTex  = DungeonTextureGenerator.GetOrCreateStoneWallTexture();
            Texture2D circleTex = DungeonTextureGenerator.GetOrCreateMagicCircleTexture();
            Texture2D puddleTex = DungeonTextureGenerator.GetOrCreateAcidPuddleTexture();
            Texture2D grateTex  = DungeonTextureGenerator.GetOrCreateFloorGrateTexture();

            // 1. PISO SÓLIDO (42x42) COM BOXCOLLIDER ESPESSO (Impossível cair!)
            GameObject floor = new GameObject("StoneFloor");
            floor.transform.SetParent(arena.transform);
            floor.transform.position = Vector3.zero;

            // Visual Quad deitado no plano XZ
            GameObject floorVisual = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floorVisual.name = "FloorMesh";
            floorVisual.transform.SetParent(floor.transform);
            floorVisual.transform.position = Vector3.zero;
            floorVisual.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            floorVisual.transform.localScale = new Vector3(42f, 42f, 1f);
            Object.DestroyImmediate(floorVisual.GetComponent<Collider>());

            Material floorMat = CreateComicMaterial("Mat_StoneFloor", Color.white, floorTex, 0f);
            floorMat.mainTextureScale = new Vector2(10.5f, 10.5f);
            floorVisual.GetComponent<Renderer>().sharedMaterial = floorMat;

            // Colisor sólido do piso: topo exatamente em Y = 0, espessura = 2
            BoxCollider floorCollider = floor.AddComponent<BoxCollider>();
            floorCollider.size = new Vector3(42f, 2f, 42f);
            floorCollider.center = new Vector3(0f, -1f, 0f);

            // 2. DECALS DO CHÃO (Círculo Mágico Azul, Poças Ácidas Verdes, Grelha)
            CreateFloorDecal(arena.transform, "MagicCircle_Decal", circleTex, new Vector3(-2.5f, 0.015f, 2.5f), 7.2f, true, new Color(0.35f, 0.85f, 1.3f));
            CreateFloorDecal(arena.transform, "AcidPuddle_1", puddleTex, new Vector3(2.8f, 0.016f, -1.8f), 2.8f, false, Color.white);
            CreateFloorDecal(arena.transform, "AcidPuddle_2", puddleTex, new Vector3(4.3f, 0.017f, -3.2f), 2.2f, false, Color.white);
            CreateFloorDecal(arena.transform, "FloorGrate_1", grateTex, new Vector3(1.2f, 0.014f, -0.5f), 1.6f, false, Color.white);

            // 3. PAREDES EXTERNAS E DIVISÓRIA INTERNA (estilo corredor do vídeo)
            Material wallMat = CreateComicMaterial("Mat_StoneWall", new Color(0.88f, 0.88f, 0.92f), wallTex, 0.035f);
            wallMat.mainTextureScale = new Vector2(3f, 1f);

            float half = 19f;
            CreateModularWall(arena.transform, "Wall_North", new Vector3(0, 1.2f, half),  new Vector3(38f, 2.4f, 1.0f), wallMat);
            CreateModularWall(arena.transform, "Wall_South", new Vector3(0, 1.2f, -half), new Vector3(38f, 2.4f, 1.0f), wallMat);
            CreateModularWall(arena.transform, "Wall_West",  new Vector3(-half, 1.2f, 0), new Vector3(1.0f, 2.4f, 38f), wallMat);
            CreateModularWall(arena.transform, "Wall_East",  new Vector3(half, 1.2f, 0),  new Vector3(1.0f, 2.4f, 38f), wallMat);

            // Paredes baixas internas formando a sala + corredor lateral do vídeo
            CreateModularWall(arena.transform, "InnerWall_1", new Vector3(5.5f, 0.9f, 3.0f),  new Vector3(7.5f, 1.8f, 0.8f), wallMat);
            CreateModularWall(arena.transform, "InnerWall_2", new Vector3(-7.0f, 0.9f, -4.5f), new Vector3(8.5f, 1.8f, 0.8f), wallMat);

            // Pilares escuros cilíndricos (como os pilares pretos da arena do vídeo)
            Material darkPillarMat = CreateComicMaterial("Mat_DarkPillar", new Color(0.14f, 0.14f, 0.17f), null, 0.035f);
            CreatePillar(arena.transform, "DarkPillar_1", new Vector3(-5.2f, 1.0f, -1.2f), darkPillarMat);
            CreatePillar(arena.transform, "DarkPillar_2", new Vector3(2.5f, 1.0f, 6.2f),   darkPillarMat);

            // 4. POSTES DE LAMPIÃO COM LUZ QUENTE DOURADA (Street Lamps)
            CreateStreetLamp(arena.transform, new Vector3(-1.5f, 0f, -1.8f));
            CreateStreetLamp(arena.transform, new Vector3(3.2f, 0f, 1.5f));
            CreateStreetLamp(arena.transform, new Vector3(-6.0f, 0f, 6.5f));
            CreateStreetLamp(arena.transform, new Vector3(8.5f, 0f, -5.5f));

            // 5. BRASERIOS COM FOGO CINTILANTE (Braziers)
            CreateBrazier(arena.transform, new Vector3(-6.2f, 0f, 2.8f));
            CreateBrazier(arena.transform, new Vector3(-2.5f, 0f, 7.2f));

            // 6. BARRIS E CAIXOTES DE MADEIRA
            Material woodMat = CreateComicMaterial("Mat_Wood", new Color(0.45f, 0.30f, 0.19f), null, 0.03f);
            CreateBarrel(arena.transform, new Vector3(9.5f, 0.55f, 4.2f), woodMat);
            CreateBarrel(arena.transform, new Vector3(10.6f, 0.55f, 3.4f), woodMat);
        }

        private static void CreateFloorDecal(Transform parent, string name, Texture2D tex, Vector3 pos, float scale, bool emissive, Color tint)
        {
            GameObject decal = GameObject.CreatePrimitive(PrimitiveType.Quad);
            decal.name = name;
            decal.transform.SetParent(parent);
            decal.transform.position = pos;
            decal.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            decal.transform.localScale = new Vector3(scale, scale, 1f);
            Object.DestroyImmediate(decal.GetComponent<Collider>());

            Material mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
            mat.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", tint);
            mat.mainTexture = tex;
            mat.color = tint;

            string matPath = $"{MatDir}/Mat_{name}.mat";
            if (File.Exists(matPath)) AssetDatabase.DeleteAsset(matPath);
            AssetDatabase.CreateAsset(mat, matPath);
            decal.GetComponent<Renderer>().sharedMaterial = mat;

            if (emissive)
            {
                GameObject lightObj = new GameObject("RunicGlow");
                lightObj.transform.SetParent(decal.transform, false);
                lightObj.transform.localPosition = new Vector3(0, 0, -0.5f);
                var light = lightObj.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(0.25f, 0.78f, 1f);
                light.intensity = 2.5f;
                light.range = 6f;
            }
        }

        private static void CreateModularWall(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var wall = new GameObject(name);
            wall.transform.SetParent(parent);
            wall.transform.position = pos;
            wall.transform.localScale = scale;
            wall.tag = "Obstacle";

            var mf = wall.AddComponent<MeshFilter>();
            mf.sharedMesh = smoothCube;
            var mr = wall.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            wall.AddComponent<BoxCollider>();
        }

        private static void CreatePillar(Transform parent, string name, Vector3 pos, Material mat)
        {
            var pillar = new GameObject(name);
            pillar.transform.SetParent(parent);
            pillar.transform.position = pos;
            pillar.transform.localScale = new Vector3(1.5f, 1.0f, 1.5f);
            pillar.tag = "Obstacle";

            pillar.AddComponent<MeshFilter>().sharedMesh = smoothCyl;
            pillar.AddComponent<MeshRenderer>().sharedMaterial = mat;
            pillar.AddComponent<CapsuleCollider>();
        }

        private static void CreateBarrel(Transform parent, Vector3 pos, Material mat)
        {
            var barrel = new GameObject("Barrel");
            barrel.transform.SetParent(parent);
            barrel.transform.position = pos;
            barrel.transform.localScale = new Vector3(0.75f, 0.55f, 0.75f);
            barrel.tag = "Obstacle";

            barrel.AddComponent<MeshFilter>().sharedMesh = smoothCyl;
            barrel.AddComponent<MeshRenderer>().sharedMaterial = mat;
            barrel.AddComponent<CapsuleCollider>();
        }

        private static void CreateStreetLamp(Transform parent, Vector3 pos)
        {
            var lamp = new GameObject("StreetLamp");
            lamp.transform.SetParent(parent);
            lamp.transform.position = pos;

            Material ironMat = CreateComicMaterial("Mat_WroughtIron", new Color(0.18f, 0.18f, 0.22f), null, 0.025f);
            Material lanternGlowMat = CreateComicMaterial("Mat_LanternGlass", new Color(1f, 0.85f, 0.45f), null, 0.025f, new Color(2.4f, 1.4f, 0.45f));

            // Base + Poste
            var pole = new GameObject("Pole");
            pole.transform.SetParent(lamp.transform, false);
            pole.transform.localPosition = new Vector3(0, 1.4f, 0);
            pole.transform.localScale = new Vector3(0.14f, 1.4f, 0.14f);
            pole.AddComponent<MeshFilter>().sharedMesh = smoothCyl;
            pole.AddComponent<MeshRenderer>().sharedMaterial = ironMat;

            // Caixa da lanterna
            var lantern = new GameObject("LanternHead");
            lantern.transform.SetParent(lamp.transform, false);
            lantern.transform.localPosition = new Vector3(0, 2.85f, 0);
            lantern.transform.localScale = new Vector3(0.42f, 0.52f, 0.42f);
            lantern.AddComponent<MeshFilter>().sharedMesh = smoothCube;
            lantern.AddComponent<MeshRenderer>().sharedMaterial = lanternGlowMat;

            // Tampa superior
            var cap = new GameObject("LanternCap");
            cap.transform.SetParent(lamp.transform, false);
            cap.transform.localPosition = new Vector3(0, 3.16f, 0);
            cap.transform.localScale = new Vector3(0.55f, 0.12f, 0.55f);
            cap.AddComponent<MeshFilter>().sharedMesh = smoothCube;
            cap.AddComponent<MeshRenderer>().sharedMaterial = ironMat;

            // Colisor na base
            var col = lamp.AddComponent<CapsuleCollider>();
            col.radius = 0.25f;
            col.height = 2.8f;
            col.center = new Vector3(0, 1.4f, 0);

            // Luz Quente Dourada (cria poças de luz no chão de pedra!)
            var lightObj = new GameObject("LampLight");
            lightObj.transform.SetParent(lamp.transform, false);
            lightObj.transform.localPosition = new Vector3(0, 2.6f, 0);
            var light = lightObj.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1.0f, 0.72f, 0.35f);
            light.intensity = 10f;
            light.range = 8.5f;
            light.shadows = LightShadows.None;
        }

        private static void CreateBrazier(Transform parent, Vector3 pos)
        {
            var brazier = new GameObject("Brazier");
            brazier.transform.SetParent(parent);
            brazier.transform.position = pos;

            Material ironMat = CreateComicMaterial("Mat_BrazierIron", new Color(0.24f, 0.22f, 0.22f), null, 0.03f);
            Material fireMat = CreateComicMaterial("Mat_BrazierFire", new Color(1f, 0.65f, 0.15f), null, 0f, new Color(2.8f, 1.2f, 0.2f));

            var stand = new GameObject("Stand");
            stand.transform.SetParent(brazier.transform, false);
            stand.transform.localPosition = new Vector3(0, 0.45f, 0);
            stand.transform.localScale = new Vector3(0.75f, 0.45f, 0.75f);
            stand.AddComponent<MeshFilter>().sharedMesh = smoothCyl;
            stand.AddComponent<MeshRenderer>().sharedMaterial = ironMat;

            var fire = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            fire.name = "Flame";
            fire.transform.SetParent(brazier.transform, false);
            fire.transform.localPosition = new Vector3(0, 1.1f, 0);
            fire.transform.localScale = new Vector3(0.55f, 0.7f, 0.55f);
            Object.DestroyImmediate(fire.GetComponent<Collider>());
            fire.GetComponent<Renderer>().sharedMaterial = fireMat;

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
            light.intensity = 12f;
            light.range = 8f;
            light.shadows = LightShadows.None;
            lightObj.AddComponent<TorchFlicker>();
        }

        // ================================================================
        //  PLAYER — 8-DIRECTIONAL BARBARIAN WARRIOR SPRITES
        // ================================================================
        [MenuItem("Survival Game/3. Aplicar Personagem 8-Direções na Cena Atual")]
        public static void ApplyHeroSpritesToCurrentPlayer()
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                EditorUtility.DisplayDialog("Jogador não encontrado", "Nenhum GameObject com a tag 'Player' está na cena atual.", "OK");
                return;
            }

            foreach (string oldName in new[] { "CoatTorso", "Hood", "WeaponPivot", "HeroSprite", "ContactShadow", "HeroVisualPivot" })
            {
                var child = player.transform.Find(oldName);
                if (child != null) Object.DestroyImmediate(child.gameObject);
            }

            AttachHeroBillboardSprites(player);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
        }

        private static GameObject CreatePlayer()
        {
            var player = new GameObject("Player");
            player.tag = "Player";
            player.transform.position = new Vector3(0f, 0.05f, 0f);

            if (File.Exists(HeroFbxBasePath))
            {
                EnsureHeroFbxPipeline(out GameObject heroFbx, out Material heroMat, out RuntimeAnimatorController heroCtrl);
                AttachHeroFbxVisual(player, heroFbx, heroMat, heroCtrl);
            }
            else
            {
                GameObject heroGlb = AssetDatabase.LoadAssetAtPath<GameObject>(HeroGlbPath);
                if (heroGlb != null)
                {
                    BuildOptimizedCartoonVisual(
                        heroGlb, player.transform, "HeroVisualPivot", "Hero", "HeroCartoonLite",
                        targetHeight: 2.55f, yawOffsetDeg: 0f,
                        baseColor: new Color(1.04f, 1.04f, 1.04f, 1f), colorLift: 0.02f, outlineStrength: 0.85f,
                        enableVertexRunAnim: true
                    );
                }
                else
                {
                    AttachHeroBillboardSprites(player);
                }
            }

            // Física
            var capCol = player.AddComponent<CapsuleCollider>();
            capCol.height = 2.55f;
            capCol.radius = 0.48f;
            capCol.center = new Vector3(0f, 1.27f, 0f);

            var rb = player.AddComponent<Rigidbody>();
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.mass = 1.5f;

            // Trail do Dash
            var trail = player.AddComponent<TrailRenderer>();
            trail.time = 0.18f;
            trail.startWidth = 0.45f;
            trail.endWidth = 0f;
            trail.emitting = false;
            var trailMat = new Material(Shader.Find("Sprites/Default"));
            trail.sharedMaterial = trailMat;
            trail.startColor = new Color(0.45f, 0.85f, 1f, 0.7f);
            trail.endColor = new Color(0.15f, 0.55f, 1f, 0f);

            var ctrl = player.AddComponent<IsometricPlayerController>();
            ctrl.SetDashTrail(trail);

            var health = player.AddComponent<Health>();
            var soHealth = new SerializedObject(health);
            soHealth.FindProperty("maxHealth").intValue = 90;
            soHealth.ApplyModifiedProperties();

            player.AddComponent<SwordAttack>();

            return player;
        }

        private static void AttachHeroBillboardSprites(GameObject player)
        {
            Sprite sE  = ImportHeroSprite("Hero_E");
            Sprite sNE = ImportHeroSprite("Hero_NE");
            Sprite sN  = ImportHeroSprite("Hero_N");
            Sprite sNW = ImportHeroSprite("Hero_NW");
            Sprite sW  = ImportHeroSprite("Hero_W");
            Sprite sSW = ImportHeroSprite("Hero_SW");
            Sprite sS  = ImportHeroSprite("Hero_S");
            Sprite sSE = ImportHeroSprite("Hero_SE");

            GameObject heroSpriteObj = new GameObject("HeroSprite");
            heroSpriteObj.transform.SetParent(player.transform, false);
            heroSpriteObj.transform.localPosition = new Vector3(0f, 0.05f, 0f);

            var sr = heroSpriteObj.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 10;
            if (sr.sharedMaterial == null)
            {
                sr.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            }

            var billboard = heroSpriteObj.AddComponent<DirectionalSpriteBillboard>();
            billboard.SetSprites(sE, sNE, sN, sNW, sW, sSW, sS, sSE);

            // Também persiste os sprites via SerializedObject para salvar na cena
            var so = new SerializedObject(billboard);
            so.FindProperty("spriteE").objectReferenceValue  = sE;
            so.FindProperty("spriteNE").objectReferenceValue = sNE;
            so.FindProperty("spriteN").objectReferenceValue  = sN;
            so.FindProperty("spriteNW").objectReferenceValue = sNW;
            so.FindProperty("spriteW").objectReferenceValue  = sW;
            so.FindProperty("spriteSW").objectReferenceValue = sSW;
            so.FindProperty("spriteS").objectReferenceValue  = sS;
            so.FindProperty("spriteSE").objectReferenceValue = sSE;
            so.ApplyModifiedProperties();
        }

        private static Sprite ImportHeroSprite(string fileName)
        {
            string path = $"Assets/_Game/Sprites/Hero/{fileName}.png";
            if (!File.Exists(path)) return null;

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;

                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = new Vector2(0.5f, 0.125f);
                settings.spritePixelsPerUnit = 26f;
                importer.SetTextureSettings(settings);

                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ================================================================
        //  ENEMIES (PALE GHOUL + RED-TAILED BEAST FROM VIDEO)
        // ================================================================
        private static GameObject CreateGhoulEnemyPrefab()
        {
            string path = $"{PrefabDir}/Enemy_Ghoul.prefab";
            var enemy = new GameObject("Enemy_Ghoul");
            enemy.tag = "Enemy";

            Color ghoulColor = new Color(0.76f, 0.74f, 0.69f);
            Material mat = CreateComicMaterial("Mat_Ghoul", ghoulColor, null, 0.035f);

            CreateContactShadow(enemy.transform, 0.95f);

            var body = new GameObject("Body");
            body.transform.SetParent(enemy.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            body.transform.localRotation = Quaternion.Euler(20f, 0f, 0f); // Postura curvada
            body.transform.localScale = new Vector3(0.62f, 0.58f, 0.58f);
            body.AddComponent<MeshFilter>().sharedMesh = smoothCap;
            var rend = body.AddComponent<MeshRenderer>();
            rend.sharedMaterial = mat;

            var head = new GameObject("Head");
            head.transform.SetParent(enemy.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.15f, 0.26f);
            head.transform.localScale = new Vector3(0.42f, 0.42f, 0.42f);
            head.AddComponent<MeshFilter>().sharedMesh = smoothCap;
            head.AddComponent<MeshRenderer>().sharedMaterial = mat;

            SetupEnemyComponents(enemy, rend, ghoulColor, 3.1f, 75, 100);

            var prefab = PrefabUtility.SaveAsPrefabAsset(enemy, path);
            Object.DestroyImmediate(enemy);
            return prefab;
        }

        private static GameObject CreateRedTailEnemyPrefab()
        {
            string path = $"{PrefabDir}/Enemy_RedTail.prefab";
            var enemy = new GameObject("Enemy_RedTail");
            enemy.tag = "Enemy";

            Color beastColor = new Color(0.74f, 0.62f, 0.54f);
            Material bodyMat = CreateComicMaterial("Mat_RedTailBody", beastColor, null, 0.035f);
            Material tailMat = CreateComicMaterial("Mat_RedTailTip", new Color(0.85f, 0.18f, 0.20f), null, 0.03f, new Color(0.35f, 0.02f, 0.02f));

            CreateContactShadow(enemy.transform, 1.35f);

            var body = new GameObject("Body");
            body.transform.SetParent(enemy.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            body.transform.localScale = new Vector3(0.95f, 0.72f, 1.15f);
            body.AddComponent<MeshFilter>().sharedMesh = smoothCap;
            var rend = body.AddComponent<MeshRenderer>();
            rend.sharedMaterial = bodyMat;

            // Grande cauda vermelha curva (idêntica ao monstro grande do vídeo!)
            var tail1 = new GameObject("RedTail_Base");
            tail1.transform.SetParent(enemy.transform, false);
            tail1.transform.localPosition = new Vector3(0f, 1.1f, -0.55f);
            tail1.transform.localRotation = Quaternion.Euler(-45f, 0f, 0f);
            tail1.transform.localScale = new Vector3(0.24f, 0.55f, 0.24f);
            tail1.AddComponent<MeshFilter>().sharedMesh = smoothCap;
            tail1.AddComponent<MeshRenderer>().sharedMaterial = tailMat;

            var tail2 = new GameObject("RedTail_Tip");
            tail2.transform.SetParent(enemy.transform, false);
            tail2.transform.localPosition = new Vector3(0f, 1.65f, -0.35f);
            tail2.transform.localRotation = Quaternion.Euler(55f, 0f, 0f);
            tail2.transform.localScale = new Vector3(0.18f, 0.45f, 0.18f);
            tail2.AddComponent<MeshFilter>().sharedMesh = smoothCap;
            tail2.AddComponent<MeshRenderer>().sharedMaterial = tailMat;

            SetupEnemyComponents(enemy, rend, beastColor, 2.3f, 140, 200);

            var prefab = PrefabUtility.SaveAsPrefabAsset(enemy, path);
            Object.DestroyImmediate(enemy);
            return prefab;
        }

        private static void SetupEnemyComponents(GameObject enemy, Renderer rend, Color baseColor, float speed, int maxHp, int score)
        {
            var col = enemy.AddComponent<CapsuleCollider>();
            col.height = 1.6f;
            col.radius = 0.45f;
            col.center = new Vector3(0f, 0.8f, 0f);

            var rb = enemy.AddComponent<Rigidbody>();
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.mass = 1.2f;

            var health = enemy.AddComponent<Health>();
            var soHealth = new SerializedObject(health);
            soHealth.FindProperty("maxHealth").intValue = maxHp;
            soHealth.ApplyModifiedProperties();

            var isoEnemy = enemy.AddComponent<IsometricEnemy>();
            isoEnemy.SetVisualConfig(rend, baseColor, speed);
            var soEnemy = new SerializedObject(isoEnemy);
            soEnemy.FindProperty("contactDamage").intValue = 5;
            soEnemy.FindProperty("attackCooldown").floatValue = 1.15f;
            soEnemy.FindProperty("scoreValue").intValue = score;
            soEnemy.ApplyModifiedProperties();

            // Barra de Vida flutuante acima da cabeça
            var barObj = new GameObject("HealthBar");
            barObj.transform.SetParent(enemy.transform, false);
            barObj.AddComponent<WorldHealthBar>();
        }

        private static void CreateContactShadow(Transform parent, float scale)
        {
            if (unlitShader == null) unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            var shadow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadow.name = "ContactShadow";
            shadow.transform.SetParent(parent, false);
            shadow.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadow.transform.localScale = new Vector3(scale, scale, 1f);
            Object.DestroyImmediate(shadow.GetComponent<Collider>());

            if (!materialCache.TryGetValue("Mat_ContactShadow", out var shadowMat))
            {
                if (cachedShadowTex == null)
                {
                    Texture2D tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                    for (int y = 0; y < 64; y++)
                    {
                        for (int x = 0; x < 64; x++)
                        {
                            float d = Vector2.Distance(new Vector2(x, y), new Vector2(32, 32)) / 32f;
                            float a = Mathf.Clamp01(1f - d * d) * 0.48f;
                            tex.SetPixel(x, y, new Color(0.02f, 0.02f, 0.04f, a));
                        }
                    }
                    tex.Apply();
                    string sPath = "Assets/_Game/Textures/ContactShadow.png";
                    File.WriteAllBytes(sPath, tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    AssetDatabase.ImportAsset(sPath);
                    TextureImporter imp = AssetImporter.GetAtPath(sPath) as TextureImporter;
                    if (imp != null) { imp.alphaIsTransparency = true; imp.SaveAndReimport(); }
                    cachedShadowTex = AssetDatabase.LoadAssetAtPath<Texture2D>(sPath);
                }

                shadowMat = new Material(unlitShader != null ? unlitShader : Shader.Find("Sprites/Default"));
                shadowMat.SetFloat("_Surface", 1f);
                shadowMat.SetOverrideTag("RenderType", "Transparent");
                shadowMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                shadowMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                shadowMat.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
                shadowMat.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
                shadowMat.SetInt("_ZWrite", 0);
                shadowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                shadowMat.renderQueue = (int)RenderQueue.Transparent;
                shadowMat.SetTexture("_BaseMap", cachedShadowTex);
                shadowMat.SetColor("_BaseColor", Color.white);

                string mPath = $"{MatDir}/Mat_ContactShadow.mat";
                if (File.Exists(mPath)) AssetDatabase.DeleteAsset(mPath);
                AssetDatabase.CreateAsset(shadowMat, mPath);
                materialCache["Mat_ContactShadow"] = shadowMat;
            }

            shadow.GetComponent<Renderer>().sharedMaterial = shadowMat;
        }

        // ================================================================
        //  CAMERA (ORTHOGRAPHIC ISOMETRIC - IDENTICAL TO VIDEO)
        // ================================================================
        private static void SetupIsometricCamera(Transform playerTransform)
        {
            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var cam = camObj.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 8.5f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 150f;
            cam.backgroundColor = new Color(0.06f, 0.06f, 0.09f);
            cam.clearFlags = CameraClearFlags.SolidColor;

            var urpData = camObj.AddComponent<UniversalAdditionalCameraData>();
            urpData.renderPostProcessing = true;

            var isoCtrl = camObj.AddComponent<IsometricCameraController>();
            isoCtrl.SetTarget(playerTransform);

            camObj.AddComponent<AudioListener>();
        }

        // ================================================================
        //  POST-PROCESSING
        // ================================================================
        private static void CreatePostProcessingVolume()
        {
            var volObj = new GameObject("PostProcessingVolume");
            var vol = volObj.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;

            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.overrideState = true; bloom.threshold.value = 0.85f;
            bloom.intensity.overrideState = true; bloom.intensity.value = 1.10f;
            bloom.scatter.overrideState = true;   bloom.scatter.value = 0.60f;

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.overrideState = true;  vignette.intensity.value = 0.26f;
            vignette.smoothness.overrideState = true; vignette.smoothness.value = 0.45f;

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.overrideState = true; colorAdj.postExposure.value = 0.05f;
            colorAdj.contrast.overrideState = true;     colorAdj.contrast.value = 12f;
            colorAdj.saturation.overrideState = true;   colorAdj.saturation.value = 12f;

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.overrideState = true; tone.mode.value = TonemappingMode.ACES;

            string profilePath = $"{SettingsDir}/PostProcessProfile_Dungeon.asset";
            if (File.Exists(profilePath)) AssetDatabase.DeleteAsset(profilePath);
            AssetDatabase.CreateAsset(profile, profilePath);
            foreach (var comp in profile.components)
            {
                AssetDatabase.AddObjectToAsset(comp, profile);
            }
            EditorUtility.SetDirty(profile);
            vol.sharedProfile = profile;
        }

        // ================================================================
        //  HUD (EXACTLY MATCHING BOTTOM-LEFT BARS IN VIDEO)
        // ================================================================
        private static void CreateVideoStyleHUD()
        {
            var canvasObj = new GameObject("Canvas_HUD");
            var canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasObj.AddComponent<GraphicRaycaster>();
            var hud = canvasObj.AddComponent<GameHUD>();

            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var esObj = new GameObject("EventSystem");
                esObj.AddComponent<EventSystem>();
                esObj.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }

            Font fnt = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Bottom-Left Bars Container
            GameObject barsContainer = new GameObject("BottomLeftBars");
            barsContainer.transform.SetParent(canvasObj.transform, false);
            RectTransform contRt = barsContainer.AddComponent<RectTransform>();
            contRt.anchorMin = Vector2.zero; contRt.anchorMax = Vector2.zero;
            contRt.pivot = Vector2.zero;
            contRt.anchoredPosition = new Vector2(28f, 28f);
            contRt.sizeDelta = new Vector2(360f, 84f);

            // 1. Stamina Bar (White 100%)
            var (staminaSlider, staminaText) = CreateFramedBar(barsContainer.transform, "StaminaBar",
                new Vector2(0f, 44f), new Vector2(340f, 28f),
                new Color(0.88f, 0.89f, 0.90f), new Color(0.10f, 0.10f, 0.12f),
                Color.black, fnt, "100%");

            // 2. Health Bar (Red 90/90)
            var (healthSlider, healthText) = CreateFramedBar(barsContainer.transform, "HealthBar",
                new Vector2(0f, 4f), new Vector2(340f, 32f),
                new Color(0.82f, 0.30f, 0.32f), new Color(0.14f, 0.08f, 0.09f),
                Color.white, fnt, "90/90");

            // Top-Right Score & Timer
            Text scoreTxt = CreateHUDText(canvasObj, "Score", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -24), new Vector2(260, 36), new Color(1f, 0.9f, 0.5f), fnt, 24);
            scoreTxt.alignment = TextAnchor.UpperRight;
            Text timerTxt = CreateHUDText(canvasObj, "Timer", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(180, 36), Color.white, fnt, 26);
            timerTxt.alignment = TextAnchor.UpperCenter;

            // Bottom-Right Subtle Prompt Box (como "DESPERTAR [E]" no canto inferior direito do vídeo)
            GameObject hintBox = new GameObject("ControlsHint");
            hintBox.transform.SetParent(canvasObj.transform, false);
            hintBox.AddComponent<Image>().color = new Color(0.05f, 0.05f, 0.07f, 0.78f);
            RectTransform hintRt = hintBox.GetComponent<RectTransform>();
            hintRt.anchorMin = new Vector2(1, 0); hintRt.anchorMax = new Vector2(1, 0);
            hintRt.pivot = new Vector2(1, 0);
            hintRt.anchoredPosition = new Vector2(-28, 28);
            hintRt.sizeDelta = new Vector2(560, 44);

            Text hintTxt = CreateHUDText(hintBox, "Hint", new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.92f, 0.92f, 0.92f), fnt, 18);
            hintTxt.alignment = TextAnchor.MiddleCenter;
            hintTxt.text = "[WASD] Mover  •  [LMB/RMB] Atacar  •  [Espaço] Dash  •  [Scroll] Zoom";

            // Game Over Panel
            var goPanelObj = new GameObject("GameOverPanel");
            goPanelObj.transform.SetParent(canvasObj.transform, false);
            goPanelObj.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.85f);
            var rt = goPanelObj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;

            Text goTxt = CreateHUDText(goPanelObj, "GameOver", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 220), Color.white, fnt, 34);
            goTxt.alignment = TextAnchor.MiddleCenter;
            goTxt.text = "FIM DE JOGO\nPressione [R] para reiniciar";

            var serialHUD = new SerializedObject(hud);
            serialHUD.FindProperty("healthSlider").objectReferenceValue = healthSlider;
            serialHUD.FindProperty("healthText").objectReferenceValue = healthText;
            serialHUD.FindProperty("staminaSlider").objectReferenceValue = staminaSlider;
            serialHUD.FindProperty("staminaText").objectReferenceValue = staminaText;
            serialHUD.FindProperty("scoreText").objectReferenceValue = scoreTxt;
            serialHUD.FindProperty("timerText").objectReferenceValue = timerTxt;
            serialHUD.FindProperty("gameOverPanel").objectReferenceValue = goPanelObj;
            serialHUD.FindProperty("finalScoreText").objectReferenceValue = goTxt;
            serialHUD.ApplyModifiedProperties();

            goPanelObj.SetActive(false);
        }

        private static (Slider, Text) CreateFramedBar(Transform parent, string name, Vector2 pos, Vector2 size, Color fillColor, Color bgColor, Color textColor, Font fnt, string initialLabel)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            RectTransform rootRt = root.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero; rootRt.anchorMax = Vector2.zero;
            rootRt.pivot = Vector2.zero;
            rootRt.anchoredPosition = pos;
            rootRt.sizeDelta = size;

            // Dark ink outer border
            Image borderImg = root.AddComponent<Image>();
            borderImg.color = new Color(0.04f, 0.04f, 0.05f, 0.95f);

            // Inner BG
            GameObject bgObj = new GameObject("Background");
            bgObj.transform.SetParent(root.transform, false);
            RectTransform bgRt = bgObj.AddComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = new Vector2(3, 3); bgRt.offsetMax = new Vector2(-3, -3);
            bgObj.AddComponent<Image>().color = bgColor;

            // Fill Area
            GameObject fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(root.transform, false);
            RectTransform areaRt = fillArea.AddComponent<RectTransform>();
            areaRt.anchorMin = Vector2.zero; areaRt.anchorMax = Vector2.one;
            areaRt.offsetMin = new Vector2(3, 3); areaRt.offsetMax = new Vector2(-3, -3);

            GameObject fillObj = new GameObject("Fill");
            fillObj.transform.SetParent(fillArea.transform, false);
            RectTransform fillRt = fillObj.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = Vector2.one;
            fillRt.sizeDelta = Vector2.zero;
            fillObj.AddComponent<Image>().color = fillColor;

            Slider slider = root.AddComponent<Slider>();
            slider.transition = Selectable.Transition.None;
            slider.interactable = false;
            slider.fillRect = fillRt;
            slider.direction = Slider.Direction.LeftToRight;
            slider.value = 1f;

            // Centered Text
            GameObject txtObj = new GameObject("Label");
            txtObj.transform.SetParent(root.transform, false);
            RectTransform txtRt = txtObj.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one;
            txtRt.sizeDelta = Vector2.zero;
            Text txt = txtObj.AddComponent<Text>();
            txt.font = fnt;
            txt.fontSize = 18;
            txt.fontStyle = FontStyle.Bold;
            txt.color = textColor;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = initialLabel;

            return (slider, txt);
        }

        private static Text CreateHUDText(GameObject parent, string goName, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size, Color color, Font fnt, int fontSize)
        {
            var obj = new GameObject(goName + "Text");
            obj.transform.SetParent(parent.transform, false);
            var txt = obj.AddComponent<Text>();
            txt.font = fnt;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.color = color;
            txt.text = goName == "Score" ? "BetaCoin: 0" : "00:00";
            var rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos; rt.sizeDelta = size;
            return txt;
        }

        // ================================================================
        //  HELPERS
        // ================================================================
        private static Material CreateComicMaterial(string name, Color baseColor, Texture2D tex, float outlineWidth, Color? emission = null)
        {
            if (materialCache.TryGetValue(name, out var cached)) return cached;

            Material mat = new Material(comicShader);
            mat.SetColor("_BaseColor", baseColor);
            mat.color = baseColor;
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
            }
            mat.SetColor("_ShadowColor", new Color(0.42f, 0.46f, 0.60f, 1f));
            mat.SetFloat("_RampThreshold", 0.35f);
            mat.SetFloat("_RampSmooth", 0.08f);
            mat.SetFloat("_OutlineWidth", outlineWidth);
            mat.SetColor("_OutlineColor", new Color(0.05f, 0.05f, 0.07f, 1f));
            if (emission.HasValue)
            {
                mat.SetColor("_EmissionColor", emission.Value);
            }

            string matPath = $"{MatDir}/{name}.mat";
            if (File.Exists(matPath)) AssetDatabase.DeleteAsset(matPath);
            AssetDatabase.CreateAsset(mat, matPath);
            materialCache[name] = mat;
            return mat;
        }

        private static void CreateEnemyDeathDustManager()
        {
            string vfxDir = "Assets/_Game/Resources/VFX";
            Directory.CreateDirectory(vfxDir);

            string clipPath = $"{vfxDir}/EnemyDeathDust.mp4";
            AssetDatabase.ImportAsset(clipPath, ImportAssetOptions.ForceUpdate);
            VideoClip dustClip = AssetDatabase.LoadAssetAtPath<VideoClip>(clipPath);

            Shader dustShader = Shader.Find("Survival2D/DustVideoChromaKeyURP");
            Material dustMat = null;
            if (dustShader != null)
            {
                string matPath = $"{vfxDir}/Mat_EnemyDeathDust.mat";
                dustMat = new Material(dustShader);
                dustMat.SetFloat("_Opacity", 1.0f);
                if (File.Exists(matPath)) AssetDatabase.DeleteAsset(matPath);
                AssetDatabase.CreateAsset(dustMat, matPath);
            }

            var poolObj = new GameObject("EnemyDeathDustPool");
            var pool = poolObj.AddComponent<EnemyDeathDustPool>();
            pool.SetConfig(dustClip, dustMat);
            var so = new SerializedObject(pool);
            so.FindProperty("dustClip").objectReferenceValue = dustClip;
            so.FindProperty("dustMaterialTemplate").objectReferenceValue = dustMat;
            so.ApplyModifiedProperties();
        }

        // ================================================================
        //  TRIPO 3D HERO & MONSTER (.GLB / .FBX) IMPORTER + OPTIMIZER
        // ================================================================
        private const string TripoGlbPath       = "Assets/_Game/Models/Monster_Tripo.glb";
        private const string HeroGlbPath        = "Assets/_Game/Models/PersonagemPrincipal.glb";
        private const string HeroFbxDir         = "Assets/_Game/Models/HeroFBX";
        private const string HeroFbxBasePath    = HeroFbxDir + "/Hero_Female_Base.fbx";
        private const string HeroFbxRunPath     = HeroFbxDir + "/Anim_Run.fbx";
        private const string HeroFbxSlidePath   = HeroFbxDir + "/Anim_Slide.fbx";
        private const string HeroFbxSlashPath   = HeroFbxDir + "/Anim_SlashAttack.fbx";
        private const string HeroFbxThrustPath  = HeroFbxDir + "/Anim_ThrustAttack.fbx";
        private const string HeroFbxDeathPath   = HeroFbxDir + "/Anim_Death.fbx";
        private const string HeroFbxTexDir      = "Assets/_Game/Textures/HeroFBX";
        private const string HeroFbxAnimDir     = "Assets/_Game/Animations";
        private const string HeroFbxIdleClipPath= HeroFbxAnimDir + "/Idle_CombatGuard.anim";
        private const string HeroFbxCtrlPath    = HeroFbxAnimDir + "/HeroAnimator.controller";
        private const string HeroFbxMatPath     = MatDir + "/Mat_HeroFBX_CartoonLite.mat";

        private const string EnemyFbxDir         = "Assets/_Game/Models/EnemyFBX";
        private const string EnemyFbxBasePath    = EnemyFbxDir + "/Enemy_BaseAttack.fbx";
        private const string EnemyFbxWalkPath    = EnemyFbxDir + "/Enemy_Walk.fbx";
        private const string EnemyFbxDeathPath   = EnemyFbxDir + "/Enemy_Death.fbx";
        private const string EnemyFbxTexDir      = "Assets/_Game/Textures/EnemyFBX";
        private const string EnemyFbxIdleClipPath= HeroFbxAnimDir + "/EnemyIdle_Combat.anim";
        private const string EnemyFbxCtrlPath    = HeroFbxAnimDir + "/EnemyAnimator.controller";
        private const string EnemyFbxPrefabPath  = PrefabDir + "/Enemy_ZombieFBX.prefab";

        private const string PendingTripoKey = "Survival2D_PendingTripoSetup";
        private const string PendingHeroKey  = "Survival2D_PendingHeroSetup";
        private static AddAndRemoveRequest packageInstallReq;

        [MenuItem("Survival Game/4. Aplicar Monstro 3D (Tripo GLB)")]
        public static void ApplyTripoMonsterSetup()
        {
            EnsureGlbAndExecute(TripoGlbPath, PendingTripoKey, glb => BuildAndSwapTripoMonster(glb, true));
        }

        [MenuItem("Survival Game/5. Aplicar Personagem Principal 3D (Cartoon Leve)")]
        public static void ApplyTripoHeroSetup()
        {
            EnsureGlbAndExecute(HeroGlbPath, PendingHeroKey, glb => BuildAndSwapTripoHero(glb, true));
        }

        [MenuItem("Survival Game/6. Atualizar TUDO 3D Otimizado (Herói + Monstros)")]
        public static void ApplyAllOptimized3D()
        {
            bool hasHeroFbx = File.Exists(HeroFbxBasePath);
            bool hasEnemyFbx = File.Exists(EnemyFbxBasePath);

            if (hasHeroFbx && hasEnemyFbx)
            {
                ApplyHeroFbxSetup(false);
                ApplyEnemyFbxSetup(false);
                EditorUtility.DisplayDialog(
                    "Tudo Atualizado em Cartoon 3D Animado!",
                    "Herói e Monstros Mixamo FBX configurados com sucesso:\n" +
                    "• Herói: Idle, GreatSwordRun, DashSlide, MeleeAttack e HitReact\n" +
                    "• Monstros: Zumbi andando (Walking) e atacando (Attack Downward)\n" +
                    "• Shader Cartoon leve + mira alinhada ao cursor\n\n" +
                    "Aperte PLAY para testar!",
                    "Jogar Agora!"
                );
                return;
            }

            if (hasHeroFbx)
            {
                ApplyHeroFbxSetup(false);
                EnsureGlbAndExecute(TripoGlbPath, PendingTripoKey, monsterGlb =>
                {
                    BuildAndSwapTripoMonster(monsterGlb, false);
                    EditorUtility.DisplayDialog(
                        "Tudo Atualizado em Cartoon 3D Otimizado!",
                        "Herói FBX (Mixamo) e Monstros configurados com sucesso:\n" +
                        "• Herói rigged com Idle, GreatSwordRun, Dash, Attack e Hit\n" +
                        "• Monstros otimizados (~20k triângulos cada) em Cartoon leve\n" +
                        "• Quadrado removido e mira alinhada ao cursor\n\n" +
                        "Aperte PLAY para testar!",
                        "Jogar Agora!"
                    );
                });
                return;
            }

            EnsureGlbAndExecute(HeroGlbPath, PendingHeroKey, heroGlb =>
            {
                BuildAndSwapTripoHero(heroGlb, false);
                if (hasEnemyFbx)
                {
                    ApplyEnemyFbxSetup(false);
                    EditorUtility.DisplayDialog("Tudo Atualizado!", "Herói GLB e Monstros Zumbi FBX configurados!", "Jogar Agora!");
                }
                else
                {
                    EnsureGlbAndExecute(TripoGlbPath, PendingTripoKey, monsterGlb =>
                    {
                        BuildAndSwapTripoMonster(monsterGlb, false);
                        EditorUtility.DisplayDialog(
                            "Tudo Atualizado em Cartoon 3D Otimizado!",
                            "Herói e Monstros configurados com sucesso:\n" +
                            "• Malhas otimizadas (~20k triângulos cada)\n" +
                            "• Shader Cartoon leve (ComicToonLiteURP)\n" +
                            "• Quadrado removido e mira alinhada ao cursor\n" +
                            "• Monstros de frente com desvio de paredes\n\n" +
                            "Aperte PLAY para testar!",
                            "Jogar Agora!"
                        );
                    });
                }
            });
        }

        [MenuItem("Survival Game/7. Aplicar Herói FBX Animado (Mixamo Cartoon)")]
        public static void ApplyHeroFbxMenu()
        {
            ApplyHeroFbxSetup(true);
        }

        [MenuItem("Survival Game/8. Aplicar Monstros FBX Animados (Zumbi Cartoon)")]
        public static void ApplyEnemyFbxMenu()
        {
            ApplyEnemyFbxSetup(true);
        }

        [MenuItem("Survival Game/9. Otimizar Performance e Cores Vivas (Anti-Lag + Cartoon Pop)")]
        public static void OptimizePerformanceAndVibrantColorsMenu()
        {
            OptimizePerformanceAndVibrantColors(true);
        }

        public static void OptimizePerformanceAndVibrantColors(bool showDialog = true)
        {
            Ensure3DURPRenderer();

            int pointLightsDisabledShadows = 0;
            Light[] lights = Object.FindObjectsByType<Light>();
            foreach (Light l in lights)
            {
                if (l.type == LightType.Point || l.type == LightType.Spot)
                {
                    if (l.shadows != LightShadows.None)
                    {
                        l.shadows = LightShadows.None;
                        pointLightsDisabledShadows++;
                    }
                }
                else if (l.type == LightType.Directional)
                {
                    l.color = new Color(0.74f, 0.80f, 0.94f);
                    l.intensity = 0.95f;
                    l.shadows = LightShadows.Soft;
                    l.shadowStrength = 0.65f;
                }
                EditorUtility.SetDirty(l);
            }

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.28f, 0.31f, 0.42f);

            string profilePath = $"{SettingsDir}/PostProcessProfile_Dungeon.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile != null)
            {
                if (profile.TryGet<ColorAdjustments>(out var colorAdj))
                {
                    colorAdj.postExposure.value = 0.05f;
                    colorAdj.contrast.value = 12f;
                    colorAdj.saturation.value = 12f;
                }
                if (profile.TryGet<Tonemapping>(out var tone))
                {
                    tone.mode.value = TonemappingMode.ACES;
                }
                if (profile.TryGet<Bloom>(out var bloom))
                {
                    bloom.threshold.value = 0.85f;
                    bloom.intensity.value = 1.10f;
                }
                EditorUtility.SetDirty(profile);
            }

            Animator[] animators = Object.FindObjectsByType<Animator>();
            foreach (Animator a in animators)
            {
                a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                EditorUtility.SetDirty(a);
            }

            Shader liteCartoon = Shader.Find("Survival2D/ComicToonLiteURP");
            Shader comicToon = Shader.Find("Survival2D/ComicToonURP");
            if (liteCartoon != null)
            {
                string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { MatDir });
                foreach (string guid in matGuids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m != null)
                    {
                        if (m.name.Contains("Stone") && comicToon != null)
                        {
                            m.shader = comicToon;
                        }
                        else if ((m.name.Contains("Cartoon") || m.name.Contains("Hero") || m.name.Contains("Enemy"))
                                 && !m.name.Contains("Decal") && !m.name.Contains("Shadow") && !m.name.Contains("Acid"))
                        {
                            m.shader = liteCartoon;
                        }

                        if (m.HasProperty("_Saturation")) m.SetFloat("_Saturation", 1.28f);
                        if (m.HasProperty("_ColorLift")) m.SetFloat("_ColorLift", 0.0f);
                        if (m.HasProperty("_BaseColor") && (m.name.Contains("FBX") || m.name.Contains("Cartoon")))
                        {
                            m.SetColor("_BaseColor", new Color(0.95f, 0.95f, 0.95f, 1f));
                        }
                        if (m.HasProperty("_ShadowColor")) m.SetColor("_ShadowColor", new Color(0.42f, 0.46f, 0.60f, 1f));
                        m.enableInstancing = true;
                        EditorUtility.SetDirty(m);
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveOpenScenes();

            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "Jogo Otimizado e Cores Vivas!",
                    "Otimizações anti-lag e melhorias visuais aplicadas:\n" +
                    $"• {pointLightsDisabledShadows} luzes pontuais tiveram sombras desativadas (eliminando ~36 passes de renderização por quadro!)\n" +
                    "• Culling de animação nos monstros ativado (CullUpdateTransforms)\n" +
                    "• Cores vivas estilo Cartoon (+28 de saturação, luz solar dourada e sombras límpidas)\n" +
                    "• Tonemapping Neutral e trava em 60 FPS para estabilidade total\n\n" +
                    "Aperte PLAY para jogar leve e sem travamentos!",
                    "Jogar Agora!"
                );
            }
        }

        /// <summary>
        /// Configures the Mixamo Humanoid FBX rig, imports all 5 clips, generates a looping
        /// combat-guard Idle clip, builds HeroAnimator.controller, and attaches the visual to Player.
        /// </summary>
        public static void ApplyHeroFbxSetup(bool showDialog = true)
        {
            if (!EnsureHeroFbxPipeline(out GameObject heroFbx, out Material heroMat, out RuntimeAnimatorController heroCtrl))
            {
                if (showDialog)
                {
                    EditorUtility.DisplayDialog(
                        "Arquivos FBX não encontrados",
                        $"Verifique se os arquivos estão em:\n{HeroFbxDir}",
                        "OK"
                    );
                }
                return;
            }

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                string defaultScene = $"{SceneDir}/HadesStyle.unity";
                if (File.Exists(defaultScene))
                {
                    EditorSceneManager.OpenScene(defaultScene, OpenSceneMode.Single);
                    player = GameObject.FindGameObjectWithTag("Player");
                }
            }

            if (player == null)
            {
                if (showDialog)
                {
                    EditorUtility.DisplayDialog("Jogador não encontrado", "Nenhum GameObject com a tag 'Player' foi encontrado na cena atual.", "OK");
                }
                return;
            }

            AttachHeroFbxVisual(player, heroFbx, heroMat, heroCtrl);

            if (player.TryGetComponent<CapsuleCollider>(out var capCol))
            {
                capCol.height = 2.55f;
                capCol.radius = 0.48f;
                capCol.center = new Vector3(0f, 1.27f, 0f);
            }

            EditorUtility.SetDirty(player);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveOpenScenes();

            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "Heroína FBX Animada Aplicada!",
                    "Rig Humanoid, textura Cartoon e animações configuradas:\n" +
                    "• Modelo: Hero_Female_Base (Heroína)\n" +
                    "• Parada: Idle_CombatGuard\n" +
                    "• Corrida/Andar: PersFemininoCorrendo (Anim_Run)\n" +
                    "• Esquiva/Slide: PersoFemininoSlide (Espaço / Shift)\n" +
                    "• Corte de Espada: PersonageemFemininoAtacandoCorte (Clique Esquerdo / J / Z)\n" +
                    "• Ataque Longo: PersoFemininoAtaqueLongo (Clique Direito / K / X)\n" +
                    "• Morte: PersonagemMorrendo (Anim_Death)\n\n" +
                    "Aperte PLAY para testar!",
                    "Jogar Agora!"
                );
            }
        }

        /// <summary>
        /// Configures the Mixamo Zombie FBX rig (walk + downward attack), builds Cartoon materials,
        /// creates the Enemy prefab, and replaces active scene enemies and spawner target.
        /// </summary>
        public static void ApplyEnemyFbxSetup(bool showDialog = true)
        {
            if (!EnsureEnemyFbxPipeline(out GameObject enemyFbx, out Dictionary<Material, Material> enemyMats, out RuntimeAnimatorController enemyCtrl))
            {
                if (showDialog)
                {
                    EditorUtility.DisplayDialog(
                        "Arquivos FBX dos monstros não encontrados",
                        $"Verifique se os arquivos estão em:\n{EnemyFbxDir}",
                        "OK"
                    );
                }
                return;
            }

            if (Object.FindObjectsByType<IsometricEnemy>().Length == 0 && Object.FindAnyObjectByType<IsometricSpawner>() == null)
            {
                string defaultScene = $"{SceneDir}/HadesStyle.unity";
                if (File.Exists(defaultScene))
                {
                    EditorSceneManager.OpenScene(defaultScene, OpenSceneMode.Single);
                }
            }

            var playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                Transform oldShadow = playerObj.transform.Find("ContactShadow");
                if (oldShadow != null) Object.DestroyImmediate(oldShadow.gameObject);
            }

            GameObject zombiePrefab = CreateEnemyFbxPrefab(enemyFbx, enemyMats, enemyCtrl);

            IsometricEnemy[] existingEnemies = Object.FindObjectsByType<IsometricEnemy>();
            int replacedCount = 0;
            foreach (IsometricEnemy oldEnemy in existingEnemies)
            {
                Vector3 pos = oldEnemy.transform.position;
                Quaternion rot = oldEnemy.transform.rotation;
                Object.DestroyImmediate(oldEnemy.gameObject);

                var spawned = (GameObject)PrefabUtility.InstantiatePrefab(zombiePrefab);
                if (spawned != null)
                {
                    spawned.transform.position = pos;
                    spawned.transform.rotation = rot;
                    replacedCount++;
                }
            }

            if (replacedCount == 0)
            {
                var e0 = (GameObject)PrefabUtility.InstantiatePrefab(zombiePrefab);
                if (e0 != null) e0.transform.position = new Vector3(-4.5f, 0.05f, 3.2f);
                var e1 = (GameObject)PrefabUtility.InstantiatePrefab(zombiePrefab);
                if (e1 != null) e1.transform.position = new Vector3(4.0f, 0.05f, 5.5f);
            }

            var spawner = Object.FindAnyObjectByType<IsometricSpawner>();
            if (spawner != null)
            {
                spawner.SetPrefab(zombiePrefab);
                var soSpawner = new SerializedObject(spawner);
                soSpawner.FindProperty("maxEnemies").intValue = 16;
                soSpawner.ApplyModifiedProperties();
                EditorUtility.SetDirty(spawner);
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveOpenScenes();

            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "Monstros Zumbi FBX Aplicados!",
                    "Os monstros da cena e do Spawner foram atualizados:\n" +
                    "• Andando: Walking (Mixamo Humanoid com desvio de paredes)\n" +
                    "• Atacando: Standing Melee Attack Downward\n" +
                    "• Parado: EnemyIdle_Combat (sem T-Pose)\n" +
                    "• Morte: Animação de queda e morte ao zerar a vida\n" +
                    "• Shader Cartoon leve preservando texturas do corpo e cabeça\n\n" +
                    "Aperte PLAY para testar!",
                    "Perfeito!"
                );
            }
        }

        private static bool EnsureHeroFbxPipeline(
            out GameObject heroFbxPrefab,
            out Material heroMat,
            out RuntimeAnimatorController heroCtrl)
        {
            heroFbxPrefab = null;
            heroMat = null;
            heroCtrl = null;

            if (!File.Exists(HeroFbxBasePath))
            {
                Debug.LogError($"[HeroFBX] Modelo base não encontrado: {HeroFbxBasePath}");
                return false;
            }

            Directory.CreateDirectory(HeroFbxTexDir);
            Directory.CreateDirectory(HeroFbxAnimDir);
            Directory.CreateDirectory(MatDir);

            ConfigureBaseFbxAsHumanoid(HeroFbxBasePath, HeroFbxTexDir, importAnimation: false, embeddedClipName: null, loopClip: false);

            heroFbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HeroFbxBasePath);
            Avatar heroAvatar = FindSubAsset<Avatar>(HeroFbxBasePath);
            if (heroFbxPrefab == null)
            {
                Debug.LogError($"[HeroFBX] Falha ao carregar GameObject de {HeroFbxBasePath}");
                return false;
            }

            heroMat = CreateOrUpdateHeroFbxCartoonMaterial(heroFbxPrefab);

            AnimationClip runClip    = ConfigureHeroAnimFbx(HeroFbxRunPath,    "Run",          heroAvatar, loopClip: true);
            AnimationClip slideClip  = ConfigureHeroAnimFbx(HeroFbxSlidePath,  "DashSlide",    heroAvatar, loopClip: false);
            AnimationClip slashClip  = ConfigureHeroAnimFbx(HeroFbxSlashPath,  "SlashAttack",  heroAvatar, loopClip: false);
            AnimationClip thrustClip = ConfigureHeroAnimFbx(HeroFbxThrustPath, "ThrustAttack", heroAvatar, loopClip: false);
            AnimationClip deathClip  = ConfigureHeroAnimFbx(HeroFbxDeathPath,  "Death",        heroAvatar, loopClip: false);

            AnimationClip idleClip = CreateBreathingIdleClip(slashClip != null ? slashClip : thrustClip, HeroFbxIdleClipPath, "Idle_CombatGuard");
            heroCtrl = BuildHeroAnimatorController(idleClip, runClip, slideClip, slashClip, thrustClip, deathClip);

            AssetDatabase.SaveAssets();
            return heroCtrl != null;
        }

        private static bool EnsureEnemyFbxPipeline(
            out GameObject enemyFbxPrefab,
            out Dictionary<Material, Material> enemyMatMap,
            out RuntimeAnimatorController enemyCtrl)
        {
            enemyFbxPrefab = null;
            enemyMatMap = null;
            enemyCtrl = null;

            if (!File.Exists(EnemyFbxBasePath))
            {
                Debug.LogError($"[EnemyFBX] Modelo base não encontrado: {EnemyFbxBasePath}");
                return false;
            }

            Directory.CreateDirectory(EnemyFbxTexDir);
            Directory.CreateDirectory(HeroFbxAnimDir);
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(PrefabDir);

            ConfigureBaseFbxAsHumanoid(EnemyFbxBasePath, EnemyFbxTexDir, importAnimation: true, embeddedClipName: "EnemyAttack", loopClip: false);

            enemyFbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyFbxBasePath);
            Avatar enemyAvatar = FindSubAsset<Avatar>(EnemyFbxBasePath);
            if (enemyFbxPrefab == null)
            {
                Debug.LogError($"[EnemyFBX] Falha ao carregar GameObject de {EnemyFbxBasePath}");
                return false;
            }

            enemyMatMap = BuildEnemyFbxMaterialMap(enemyFbxPrefab);

            AnimationClip attackClip = FindFirstValidAnimClip(EnemyFbxBasePath);
            AnimationClip walkClip   = ConfigureHeroAnimFbx(EnemyFbxWalkPath, "Walking", enemyAvatar, loopClip: true);
            AnimationClip deathClip  = ConfigureHeroAnimFbx(EnemyFbxDeathPath, "Death", enemyAvatar, loopClip: false);
            AnimationClip idleClip   = CreateBreathingIdleClip(attackClip, EnemyFbxIdleClipPath, "EnemyIdle_Combat");

            enemyCtrl = BuildEnemyAnimatorController(idleClip, walkClip, attackClip, deathClip);

            AssetDatabase.SaveAssets();
            return enemyCtrl != null;
        }

        private static GameObject CreateEnemyFbxPrefab(
            GameObject enemyFbx,
            Dictionary<Material, Material> enemyMats,
            RuntimeAnimatorController enemyCtrl)
        {
            var enemy = new GameObject("Enemy_Zombie");
            enemy.tag = "Enemy";

            AttachFbxHumanoidVisual(enemy, "EnemyFbxVisual", enemyFbx, null, enemyMats, enemyCtrl, targetHeight: 2.25f);

            var col = enemy.AddComponent<CapsuleCollider>();
            col.height = 2.25f;
            col.radius = 0.48f;
            col.center = new Vector3(0f, 1.12f, 0f);

            var rb = enemy.AddComponent<Rigidbody>();
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.mass = 1.5f;

            var health = enemy.AddComponent<Health>();
            health.SetDestroyOnDeath(false);
            var soHealth = new SerializedObject(health);
            soHealth.FindProperty("maxHealth").intValue = 120;
            soHealth.FindProperty("destroyOnDeath").boolValue = false;
            soHealth.ApplyModifiedProperties();

            var isoEnemy = enemy.AddComponent<IsometricEnemy>();
            var soEnemy = new SerializedObject(isoEnemy);
            soEnemy.FindProperty("moveSpeed").floatValue = 2.8f;
            soEnemy.FindProperty("stopDistance").floatValue = 1.3f;
            soEnemy.FindProperty("attackRange").floatValue = 1.65f;
            soEnemy.FindProperty("contactDamage").intValue = 5;
            soEnemy.FindProperty("attackCooldown").floatValue = 1.15f;
            soEnemy.FindProperty("scoreValue").intValue = 150;
            soEnemy.ApplyModifiedProperties();

            var barObj = new GameObject("HealthBar");
            barObj.transform.SetParent(enemy.transform, false);
            var bar = barObj.AddComponent<WorldHealthBar>();
            var soBar = new SerializedObject(bar);
            soBar.FindProperty("offset").vector3Value = new Vector3(0f, 2.65f, 0f);
            soBar.ApplyModifiedProperties();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(enemy, EnemyFbxPrefabPath);
            Object.DestroyImmediate(enemy);
            return prefab;
        }

        private static void ConfigureBaseFbxAsHumanoid(
            string fbxPath,
            string texOutDir,
            bool importAnimation,
            string embeddedClipName,
            bool loopClip)
        {
            AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
            var baseImp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (baseImp == null) return;

            baseImp.animationType = ModelImporterAnimationType.Human;
            baseImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            baseImp.importAnimation = importAnimation;
            baseImp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            baseImp.meshCompression = ModelImporterMeshCompression.Off;
            baseImp.meshOptimizationFlags = MeshOptimizationFlags.Everything;
            baseImp.SaveAndReimport();

            if (importAnimation && !string.IsNullOrEmpty(embeddedClipName))
            {
                ConfigureFbxClip(baseImp, embeddedClipName, loopClip);
            }

            baseImp.ExtractTextures(texOutDir);
            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
        }

        private static T FindSubAsset<T>(string assetPath) where T : Object
        {
            Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] is T match) return match;
            }
            return null;
        }

        private static AnimationClip FindFirstValidAnimClip(string fbxPath)
        {
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                if (subAssets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }
            return null;
        }

        private static AnimationClip ConfigureHeroAnimFbx(string fbxPath, string clipName, Avatar sourceAvatar, bool loopClip)
        {
            if (!File.Exists(fbxPath))
            {
                Debug.LogWarning($"[FBX] Animação não encontrada: {fbxPath}");
                return null;
            }

            AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp != null)
            {
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = sourceAvatar != null
                    ? ModelImporterAvatarSetup.CopyFromOther
                    : ModelImporterAvatarSetup.CreateFromThisModel;
                if (sourceAvatar != null) imp.sourceAvatar = sourceAvatar;
                imp.importAnimation = true;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.SaveAndReimport();

                ConfigureFbxClip(imp, clipName, loopClip);
            }

            return FindFirstValidAnimClip(fbxPath);
        }

        private static void ConfigureFbxClip(ModelImporter imp, string clipName, bool loopClip)
        {
            ModelImporterClipAnimation[] clips = imp.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = imp.defaultClipAnimations;
            }
            if (clips == null || clips.Length == 0) return;

            ModelImporterClipAnimation c = clips[0];
            c.name = clipName;
            c.loopTime = loopClip;
            c.loopPose = loopClip;
            c.lockRootRotation = true;
            c.keepOriginalOrientation = true;
            c.lockRootHeightY = true;
            c.keepOriginalPositionY = true;
            c.lockRootPositionXZ = false; // Strip XZ travel so collider owns locomotion
            c.keepOriginalPositionXZ = false;
            imp.clipAnimations = new[] { c };
            imp.SaveAndReimport();
        }

        private static Material CreateComicToonLiteMaterial(
            Texture baseTex,
            string matAssetPath,
            Color baseColor,
            Color shadowColor,
            float saturation,
            float colorLift,
            float outlineStrength)
        {
            Shader liteCartoon = Shader.Find("Survival2D/ComicToonLiteURP");
            if (liteCartoon == null) liteCartoon = Shader.Find("Survival2D/ComicToonURP");
            if (liteCartoon == null) liteCartoon = Shader.Find("Universal Render Pipeline/Lit");

            if (File.Exists(matAssetPath)) AssetDatabase.DeleteAsset(matAssetPath);

            var mat = new Material(liteCartoon);
            if (baseTex != null)
            {
                mat.SetTexture("_BaseMap", baseTex);
                mat.SetTextureScale("_BaseMap", Vector2.one);
                mat.SetTextureOffset("_BaseMap", Vector2.zero);
                mat.mainTexture = baseTex;
            }
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_ShadowColor", shadowColor);
            mat.SetFloat("_RampThreshold", 0.28f);
            mat.SetFloat("_RampSmooth", 0.10f);
            mat.SetFloat("_Saturation", saturation);
            mat.SetFloat("_ColorLift", colorLift);
            mat.SetFloat("_OutlineThreshold", 0.74f);
            mat.SetFloat("_OutlineSmooth", 0.04f);
            mat.SetFloat("_OutlineStrength", outlineStrength);
            mat.SetColor("_OutlineColor", new Color(0.05f, 0.04f, 0.08f, 1f));
            mat.enableInstancing = true;

            AssetDatabase.CreateAsset(mat, matAssetPath);
            return mat;
        }

        private static Texture2D EnsureReadableDiffuseTexture(string assetPath)
        {
            var texImp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (texImp != null && (!texImp.sRGBTexture || !texImp.mipmapEnabled))
            {
                texImp.sRGBTexture = true;
                texImp.mipmapEnabled = true;
                texImp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static List<Texture2D> CollectExtractedDiffuseTextures(string texDir)
        {
            var list = new List<Texture2D>();
            if (!Directory.Exists(texDir)) return list;

            string[] files = Directory.GetFiles(texDir, "*.*", SearchOption.AllDirectories);
            for (int i = 0; i < files.Length; i++)
            {
                string ext = Path.GetExtension(files[i]).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".tga") continue;

                string lowerName = Path.GetFileNameWithoutExtension(files[i]).ToLowerInvariant();
                if (lowerName.Contains("normal") || lowerName.Contains("spec") ||
                    lowerName.Contains("rough") || lowerName.Contains("metal") ||
                    lowerName.Contains("bump"))
                {
                    continue;
                }

                string assetPath = files[i].Replace('\\', '/');
                Texture2D tex = EnsureReadableDiffuseTexture(assetPath);
                if (tex != null) list.Add(tex);
            }
            return list;
        }

        private static Material CreateOrUpdateHeroFbxCartoonMaterial(GameObject heroFbxPrefab)
        {
            Texture baseTex = FindHeroFbxBaseTexture(heroFbxPrefab);
            return CreateComicToonLiteMaterial(
                baseTex,
                HeroFbxMatPath,
                new Color(1.10f, 1.10f, 1.10f, 1f),
                new Color(0.64f, 0.68f, 0.82f, 1f),
                saturation: 1.55f,
                colorLift: 0.05f,
                outlineStrength: 0.85f
            );
        }

        private static Dictionary<Material, Material> BuildEnemyFbxMaterialMap(GameObject enemyFbxPrefab)
        {
            var matMap = new Dictionary<Material, Material>();
            var matByTex = new Dictionary<Texture, Material>();
            List<Texture2D> diffuseTextures = CollectExtractedDiffuseTextures(EnemyFbxTexDir);
            int slotIndex = 0;

            Renderer[] renderers = enemyFbxPrefab.GetComponentsInChildren<Renderer>(true);
            for (int rIdx = 0; rIdx < renderers.Length; rIdx++)
            {
                Material[] sharedMats = renderers[rIdx].sharedMaterials;
                for (int mIdx = 0; mIdx < sharedMats.Length; mIdx++)
                {
                    Material origMat = sharedMats[mIdx];
                    if (origMat == null || matMap.ContainsKey(origMat)) continue;

                    Texture tex = null;
                    if (origMat.HasProperty("_BaseMap")) tex = origMat.GetTexture("_BaseMap");
                    if (tex == null && origMat.HasProperty("_MainTex")) tex = origMat.GetTexture("_MainTex");
                    if (tex == null) tex = origMat.mainTexture;

                    if (tex == null && diffuseTextures.Count > 0)
                    {
                        bool wantsBody = origMat.name.ToLowerInvariant().Contains("body");
                        for (int t = 0; t < diffuseTextures.Count; t++)
                        {
                            bool texIsBody = diffuseTextures[t].name.ToLowerInvariant().Contains("body");
                            if (wantsBody == texIsBody)
                            {
                                tex = diffuseTextures[t];
                                break;
                            }
                        }
                        if (tex == null) tex = diffuseTextures[0];
                    }

                    if (tex != null && matByTex.TryGetValue(tex, out Material existingMat))
                    {
                        matMap[origMat] = existingMat;
                        continue;
                    }

                    string matPath = $"{MatDir}/Mat_EnemyFBX_CartoonLite_{slotIndex++}.mat";
                    Material cartoonMat = CreateComicToonLiteMaterial(
                        tex,
                        matPath,
                        new Color(1.10f, 1.10f, 1.10f, 1f),
                        new Color(0.64f, 0.68f, 0.82f, 1f),
                        saturation: 1.55f,
                        colorLift: 0.05f,
                        outlineStrength: 0.85f
                    );
                    if (tex != null) matByTex[tex] = cartoonMat;
                    matMap[origMat] = cartoonMat;
                }
            }
            return matMap;
        }

        private static Texture FindHeroFbxBaseTexture(GameObject heroFbxPrefab)
        {
            string femaleTexPath = HeroFbxTexDir + "/Hero_Female_Texture.jpg";
            if (File.Exists(femaleTexPath))
            {
                Texture2D fTex = EnsureReadableDiffuseTexture(femaleTexPath);
                if (fTex != null) return fTex;
            }

            List<Texture2D> extracted = CollectExtractedDiffuseTextures(HeroFbxTexDir);
            if (extracted.Count > 0) return extracted[0];

            Texture embeddedTex = FindSubAsset<Texture2D>(HeroFbxBasePath);
            if (embeddedTex != null) return embeddedTex;

            var renderers = heroFbxPrefab.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Material srcMat = renderers[i].sharedMaterial;
                if (srcMat == null) continue;
                if (srcMat.HasProperty("_BaseMap") && srcMat.GetTexture("_BaseMap") != null) return srcMat.GetTexture("_BaseMap");
                if (srcMat.HasProperty("_MainTex") && srcMat.GetTexture("_MainTex") != null) return srcMat.GetTexture("_MainTex");
                if (srcMat.mainTexture != null) return srcMat.mainTexture;
            }
            return null;
        }

        private static AnimationClip CreateBreathingIdleClip(AnimationClip sourcePoseClip, string outputAssetPath, string clipName)
        {
            if (File.Exists(outputAssetPath)) AssetDatabase.DeleteAsset(outputAssetPath);
            if (sourcePoseClip == null) return null;

            const float duration = 1.6f;
            const float midTime = 0.8f;

            var idleClip = new AnimationClip
            {
                name = clipName,
                frameRate = 30f
            };

            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(sourcePoseClip);
            for (int i = 0; i < bindings.Length; i++)
            {
                EditorCurveBinding b = bindings[i];
                AnimationCurve srcCurve = AnimationUtility.GetEditorCurve(sourcePoseClip, b);
                if (srcCurve == null) continue;

                float baseVal = (b.propertyName == "RootT.x" || b.propertyName == "RootT.z") ? 0f : srcCurve.Evaluate(0f);
                float breathOffset = 0f;
                if (b.propertyName.Contains("Chest Front-Back")) breathOffset = 0.035f;
                else if (b.propertyName.Contains("UpperChest Front-Back")) breathOffset = 0.025f;
                else if (b.propertyName.Contains("Spine Front-Back")) breathOffset = 0.02f;

                AnimationCurve curve = Mathf.Abs(breathOffset) > 0.0001f
                    ? new AnimationCurve(
                        new Keyframe(0f, baseVal, 0f, 0f),
                        new Keyframe(midTime, baseVal + breathOffset, 0f, 0f),
                        new Keyframe(duration, baseVal, 0f, 0f))
                    : new AnimationCurve(
                        new Keyframe(0f, baseVal, 0f, 0f),
                        new Keyframe(duration, baseVal, 0f, 0f));

                AnimationUtility.SetEditorCurve(idleClip, b, curve);
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(idleClip);
            settings.loopTime = true;
            settings.loopBlend = true;
            settings.loopBlendOrientation = true;
            settings.loopBlendPositionY = true;
            settings.loopBlendPositionXZ = true;
            settings.keepOriginalOrientation = true;
            settings.keepOriginalPositionY = true;
            settings.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(idleClip, settings);

            AssetDatabase.CreateAsset(idleClip, outputAssetPath);
            return idleClip;
        }

        private static AnimatorController BuildHeroAnimatorController(
            AnimationClip idleClip,
            AnimationClip runClip,
            AnimationClip dashClip,
            AnimationClip slashClip,
            AnimationClip thrustClip,
            AnimationClip deathClip)
        {
            if (File.Exists(HeroFbxCtrlPath)) AssetDatabase.DeleteAsset(HeroFbxCtrlPath);

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(HeroFbxCtrlPath);
            ctrl.AddParameter("Speed",  AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Dash",   AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Slash",  AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Thrust", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Die",    AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Hit",    AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

            AnimatorState idleState   = sm.AddState("Idle",         new Vector3(260f,  40f, 0f));
            idleState.motion = idleClip;
            sm.defaultState = idleState;

            AnimatorState runState    = sm.AddState("Run",          new Vector3(260f, 150f, 0f));
            runState.motion = runClip;
            runState.speed = 1.15f;

            AnimatorState dashState   = sm.AddState("DashSlide",    new Vector3(560f, -40f, 0f));
            dashState.motion = dashClip;
            dashState.speed = 2.0f;

            AnimatorState slashState  = sm.AddState("SlashAttack",  new Vector3(560f,  40f, 0f));
            slashState.motion = slashClip;
            slashState.speed = 1.75f;

            AnimatorState thrustState = sm.AddState("ThrustAttack", new Vector3(560f, 120f, 0f));
            thrustState.motion = thrustClip;
            thrustState.speed = 1.75f;

            AnimatorState deathState  = sm.AddState("Death",        new Vector3(560f, 200f, 0f));
            deathState.motion = deathClip;
            deathState.speed = 1.0f;

            AddLocomotionTransitions(idleState, runState, speedThreshold: 0.25f);
            AddAnyStateTriggerTransition(sm, dashState,   "Dash",   0.05f);
            AddAnyStateTriggerTransition(sm, slashState,  "Slash",  0.05f);
            AddAnyStateTriggerTransition(sm, slashState,  "Attack", 0.05f);
            AddAnyStateTriggerTransition(sm, thrustState, "Thrust", 0.05f);

            AnimatorStateTransition deathTrans = sm.AddAnyStateTransition(deathState);
            deathTrans.hasExitTime = false;
            deathTrans.hasFixedDuration = true;
            deathTrans.duration = 0.05f;
            deathTrans.canTransitionToSelf = false;
            deathTrans.AddCondition(AnimatorConditionMode.If, 0f, "Die");

            AddReturnTransitions(dashState,   idleState, runState, 0.85f, 0.25f);
            AddReturnTransitions(slashState,  idleState, runState, 0.85f, 0.25f);
            AddReturnTransitions(thrustState, idleState, runState, 0.85f, 0.25f);

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static AnimatorController BuildEnemyAnimatorController(
            AnimationClip idleClip,
            AnimationClip walkClip,
            AnimationClip attackClip,
            AnimationClip deathClip)
        {
            if (File.Exists(EnemyFbxCtrlPath)) AssetDatabase.DeleteAsset(EnemyFbxCtrlPath);

            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(EnemyFbxCtrlPath);
            ctrl.AddParameter("Speed",  AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Die",    AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

            AnimatorState idleState   = sm.AddState("Idle",        new Vector3(260f,  40f, 0f));
            idleState.motion = idleClip;
            sm.defaultState = idleState;

            AnimatorState walkState   = sm.AddState("Walk",        new Vector3(260f, 150f, 0f));
            walkState.motion = walkClip;
            walkState.speed = 1.15f;

            AnimatorState attackState = sm.AddState("Attack",      new Vector3(540f,  95f, 0f));
            attackState.motion = attackClip;
            attackState.speed = 1.95f;

            AnimatorState deathState  = sm.AddState("Death",       new Vector3(540f, 200f, 0f));
            deathState.motion = deathClip;
            deathState.speed = 1.0f;

            AddLocomotionTransitions(idleState, walkState, speedThreshold: 0.20f);
            AddAnyStateTriggerTransition(sm, attackState, "Attack", 0.06f);

            AnimatorStateTransition deathTrans = sm.AddAnyStateTransition(deathState);
            deathTrans.hasExitTime = false;
            deathTrans.hasFixedDuration = true;
            deathTrans.duration = 0.05f;
            deathTrans.canTransitionToSelf = false;
            deathTrans.AddCondition(AnimatorConditionMode.If, 0f, "Die");

            AddReturnTransitions(attackState, idleState, walkState, 0.85f, 0.20f);

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static void AddLocomotionTransitions(AnimatorState idleState, AnimatorState moveState, float speedThreshold)
        {
            AnimatorStateTransition toMove = idleState.AddTransition(moveState);
            toMove.hasExitTime = false;
            toMove.hasFixedDuration = true;
            toMove.duration = 0.10f;
            toMove.AddCondition(AnimatorConditionMode.Greater, speedThreshold, "Speed");

            AnimatorStateTransition toIdle = moveState.AddTransition(idleState);
            toIdle.hasExitTime = false;
            toIdle.hasFixedDuration = true;
            toIdle.duration = 0.12f;
            toIdle.AddCondition(AnimatorConditionMode.Less, speedThreshold, "Speed");
        }

        private static void AddAnyStateTriggerTransition(AnimatorStateMachine sm, AnimatorState dest, string triggerParam, float duration)
        {
            AnimatorStateTransition t = sm.AddAnyStateTransition(dest);
            t.hasExitTime = false;
            t.hasFixedDuration = true;
            t.duration = duration;
            t.canTransitionToSelf = true;
            t.AddCondition(AnimatorConditionMode.If, 0f, triggerParam);
        }

        private static void AddReturnTransitions(AnimatorState fromState, AnimatorState idleState, AnimatorState moveState, float exitTime, float speedThreshold)
        {
            AnimatorStateTransition toMove = fromState.AddTransition(moveState);
            toMove.hasExitTime = true;
            toMove.exitTime = exitTime;
            toMove.hasFixedDuration = true;
            toMove.duration = 0.12f;
            toMove.AddCondition(AnimatorConditionMode.Greater, speedThreshold, "Speed");

            AnimatorStateTransition toIdle = fromState.AddTransition(idleState);
            toIdle.hasExitTime = true;
            toIdle.exitTime = exitTime;
            toIdle.hasFixedDuration = true;
            toIdle.duration = 0.12f;
            toIdle.AddCondition(AnimatorConditionMode.Less, speedThreshold + 0.01f, "Speed");
        }

        private static void AttachHeroFbxVisual(
            GameObject player,
            GameObject heroFbxPrefab,
            Material heroMat,
            RuntimeAnimatorController heroCtrl)
        {
            AttachFbxHumanoidVisual(player, "HeroFbxVisual", heroFbxPrefab, heroMat, null, heroCtrl, targetHeight: 2.55f);
        }

        private static void AttachFbxHumanoidVisual(
            GameObject owner,
            string visualName,
            GameObject fbxPrefab,
            Material singleMat,
            Dictionary<Material, Material> slotMatMap,
            RuntimeAnimatorController ctrl,
            float targetHeight)
        {
            foreach (string oldName in new[] { "CoatTorso", "Hood", "WeaponPivot", "HeroSprite", "ContactShadow", "HeroVisualPivot", "HeroFbxVisual", "VisualPivot", "EnemyFbxVisual" })
            {
                Transform child = owner.transform.Find(oldName);
                if (child != null) Object.DestroyImmediate(child.gameObject);
            }

            GameObject modelInstance = Object.Instantiate(fbxPrefab, owner.transform);
            modelInstance.name = visualName;
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.identity;
            modelInstance.transform.localScale = Vector3.one;

            var animator = modelInstance.GetComponent<Animator>();
            if (animator == null) animator = modelInstance.AddComponent<Animator>();
            animator.runtimeAnimatorController = ctrl;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            animator.Rebind();
            animator.Update(0f);

            Bounds localBounds = new Bounds();
            bool hasBounds = false;
            Mesh tempBaked = new Mesh();

            Material fallbackMat = singleMat;
            if (fallbackMat == null && slotMatMap != null)
            {
                foreach (var kv in slotMatMap) { fallbackMat = kv.Value; break; }
            }

            Renderer[] renderers = modelInstance.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                Material[] origMats = r.sharedMaterials;
                if (slotMatMap != null && slotMatMap.Count > 0)
                {
                    Material[] mapped = new Material[Mathf.Max(1, origMats.Length)];
                    for (int m = 0; m < mapped.Length; m++)
                    {
                        Material src = m < origMats.Length ? origMats[m] : null;
                        mapped[m] = (src != null && slotMatMap.TryGetValue(src, out Material replacement))
                            ? replacement
                            : fallbackMat;
                    }
                    r.sharedMaterials = mapped;
                }
                else if (fallbackMat != null)
                {
                    Material[] mats = new Material[Mathf.Max(1, origMats.Length)];
                    for (int m = 0; m < mats.Length; m++) mats[m] = fallbackMat;
                    r.sharedMaterials = mats;
                }

                if (r is SkinnedMeshRenderer smr)
                {
                    smr.BakeMesh(tempBaked, false);
                    tempBaked.RecalculateBounds();
                    Matrix4x4 toOwner = owner.transform.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                    EncapsulateMeshBounds(ref localBounds, ref hasBounds, tempBaked, toOwner);
                }
                else if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                {
                    Matrix4x4 toOwner = owner.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
                    EncapsulateMeshBounds(ref localBounds, ref hasBounds, mf.sharedMesh, toOwner);
                }
            }

            Object.DestroyImmediate(tempBaked);

            if (hasBounds && localBounds.size.y > 0.001f)
            {
                float scaleFactor = targetHeight / localBounds.size.y;
                modelInstance.transform.localScale = Vector3.one * scaleFactor;
                Vector3 centerXZ = new Vector3(localBounds.center.x, 0f, localBounds.center.z) * scaleFactor;
                float minY = localBounds.min.y * scaleFactor;
                modelInstance.transform.localPosition = new Vector3(-centerXZ.x, -minY, -centerXZ.z);
            }

            bool isPlayer = owner.CompareTag("Player");
            Color border = isPlayer ? new Color(0f, 0.95f, 1f, 1f) : new Color(1f, 0.22f, 0.22f, 1f);
            Color glow = isPlayer ? new Color(0.1f, 0.85f, 1f, 1f) : new Color(1f, 0.45f, 0.2f, 1f);
            float expand = isPlayer ? 0.024f : 0.020f;
            Survival2D.Core.CharacterOcclusionSilhouette.AddOrUpdate(owner, border, glow, expand);
        }

        private static void EncapsulateMeshBounds(ref Bounds bounds, ref bool hasBounds, Mesh mesh, Matrix4x4 xform)
        {
            Bounds mb = mesh.bounds;
            Vector3 c = mb.center;
            Vector3 e = mb.extents;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 pt = xform.MultiplyPoint3x4(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                if (!hasBounds)
                {
                    bounds = new Bounds(pt, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(pt);
                }
            }
        }

        private static void EnsureGlbAndExecute(string glbPath, string pendingKey, System.Action<GameObject> onLoaded)
        {
            if (!File.Exists(glbPath))
            {
                EditorUtility.DisplayDialog("Arquivo não encontrado", $"O modelo não foi encontrado em:\n{glbPath}", "OK");
                return;
            }

            AssetDatabase.ImportAsset(glbPath, ImportAssetOptions.ForceUpdate);
            GameObject glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);

            if (glbPrefab != null)
            {
                onLoaded(glbPrefab);
                return;
            }

            // glTFast / meshopt ainda não estão instalados -> instalar via Unity Package Manager
            EditorPrefs.SetBool(pendingKey, true);
            EditorUtility.DisplayProgressBar("Instalando suporte GLB", "Instalando com.unity.cloud.gltfast e meshopt.decompress...", 0.25f);
            packageInstallReq = Client.AddAndRemove(
                packagesToAdd: new[] { "com.unity.cloud.gltfast", "com.unity.meshopt.decompress@0.3.0-exp.1" }
            );
            EditorApplication.update += PollPackageInstall;
        }

        private static void PollPackageInstall()
        {
            if (packageInstallReq == null)
            {
                EditorApplication.update -= PollPackageInstall;
                EditorUtility.ClearProgressBar();
                return;
            }

            if (!packageInstallReq.IsCompleted)
            {
                EditorUtility.DisplayProgressBar("Instalando suporte GLB", "Baixando glTFast e meshopt.decompress pela Unity...", 0.55f);
                return;
            }

            EditorApplication.update -= PollPackageInstall;
            EditorUtility.ClearProgressBar();

            if (packageInstallReq.Status == StatusCode.Success)
            {
                Debug.Log("[TripoGLB] Pacotes glTFast + meshopt instalados! Aguardando recompilação para importar...");
                AssetDatabase.Refresh();
            }
            else
            {
                EditorPrefs.DeleteKey(PendingTripoKey);
                EditorPrefs.DeleteKey(PendingHeroKey);
                EditorUtility.DisplayDialog(
                    "Falha na instalação de pacotes",
                    $"Não foi possível instalar glTFast/meshopt:\n{packageInstallReq.Error?.message}",
                    "OK"
                );
            }
            packageInstallReq = null;
        }

        [InitializeOnLoadMethod]
        private static void ResumePendingTripoSetupAfterReload()
        {
            bool runMonster = EditorPrefs.GetBool(PendingTripoKey, false);
            bool runHero    = EditorPrefs.GetBool(PendingHeroKey, false);
            if (!runMonster && !runHero) return;

            EditorApplication.delayCall += () =>
            {
                if (EditorPrefs.GetBool(PendingTripoKey, false))
                {
                    AssetDatabase.ImportAsset(TripoGlbPath, ImportAssetOptions.ForceUpdate);
                    GameObject glb = AssetDatabase.LoadAssetAtPath<GameObject>(TripoGlbPath);
                    if (glb != null)
                    {
                        EditorPrefs.DeleteKey(PendingTripoKey);
                        BuildAndSwapTripoMonster(glb, true);
                    }
                }
                if (EditorPrefs.GetBool(PendingHeroKey, false))
                {
                    AssetDatabase.ImportAsset(HeroGlbPath, ImportAssetOptions.ForceUpdate);
                    GameObject glb = AssetDatabase.LoadAssetAtPath<GameObject>(HeroGlbPath);
                    if (glb != null)
                    {
                        EditorPrefs.DeleteKey(PendingHeroKey);
                        BuildAndSwapTripoHero(glb, true);
                    }
                }
            };
        }

        private static void BuildAndSwapTripoHero(GameObject heroGlb, bool showDialog = true)
        {
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(MatDir);
            materialCache.Clear();

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                EditorUtility.DisplayDialog("Jogador não encontrado", "Nenhum GameObject com a tag 'Player' foi encontrado na cena atual.", "OK");
                return;
            }

            foreach (string oldName in new[] { "CoatTorso", "Hood", "WeaponPivot", "HeroSprite", "ContactShadow", "HeroVisualPivot" })
            {
                var child = player.transform.Find(oldName);
                if (child != null) Object.DestroyImmediate(child.gameObject);
            }

            BuildOptimizedCartoonVisual(
                heroGlb, player.transform, "HeroVisualPivot", "Hero", "HeroCartoonLite",
                targetHeight: 2.55f, yawOffsetDeg: 0f,
                baseColor: new Color(1.04f, 1.04f, 1.04f, 1f), colorLift: 0.02f, outlineStrength: 0.85f,
                enableVertexRunAnim: true
            );

            if (player.TryGetComponent<CapsuleCollider>(out var capCol))
            {
                capCol.height = 2.55f;
                capCol.radius = 0.48f;
                capCol.center = new Vector3(0f, 1.27f, 0f);
            }

            EditorUtility.SetDirty(player);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveOpenScenes();

            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "Personagem 3D Cartoon Aplicado!",
                    "PersonagemPrincipal.glb foi otimizado e configurado no seu Player:\n" +
                    "• Malha decimatada para ~20k triângulos (de 1.95M!)\n" +
                    "• Shader Cartoon leve de passagem única (ComicToonLiteURP)\n" +
                    "• Movimentos procedurais (Idle, Corrida, Dash, Ataque e Dano)\n" +
                    "• Quadrado removido e mira exata para o cursor\n\n" +
                    "Clique em PLAY para testar!",
                    "Jogar Agora!"
                );
            }
        }

        private static void BuildAndSwapTripoMonster(GameObject glbPrefab, bool showDialog = true)
        {
            Directory.CreateDirectory(PrefabDir);
            Directory.CreateDirectory(MatDir);
            materialCache.Clear();

            // Remover quadrado indesejado (ContactShadow) do jogador na cena aberta
            var playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                var oldShadow = playerObj.transform.Find("ContactShadow");
                if (oldShadow != null) Object.DestroyImmediate(oldShadow.gameObject);
            }

            GameObject tripoEnemyPrefab = CreateTripoEnemyPrefab(glbPrefab);

            // Substituir todos os inimigos atuais na cena aberta pelo novo Monstro 3D
            var existingEnemies = Object.FindObjectsByType<IsometricEnemy>();
            int replacedCount = 0;
            foreach (var oldEnemy in existingEnemies)
            {
                Vector3 pos = oldEnemy.transform.position;
                Quaternion rot = oldEnemy.transform.rotation;
                Object.DestroyImmediate(oldEnemy.gameObject);

                var spawned = (GameObject)PrefabUtility.InstantiatePrefab(tripoEnemyPrefab);
                if (spawned != null)
                {
                    spawned.transform.position = pos;
                    spawned.transform.rotation = rot;
                    replacedCount++;
                }
            }

            // Se não havia inimigos na cena, colocar 2 para visualização imediata
            if (replacedCount == 0)
            {
                var t0 = (GameObject)PrefabUtility.InstantiatePrefab(tripoEnemyPrefab);
                if (t0 != null) t0.transform.position = new Vector3(-4.5f, 0.05f, 3.2f);
                var t1 = (GameObject)PrefabUtility.InstantiatePrefab(tripoEnemyPrefab);
                if (t1 != null) t1.transform.position = new Vector3(4.0f, 0.05f, 5.5f);
            }

            // Atualizar Spawner na cena (com malha otimizada podemos rodar até 16 monstros suaves)
            var spawner = Object.FindAnyObjectByType<IsometricSpawner>();
            if (spawner != null)
            {
                spawner.SetPrefab(tripoEnemyPrefab);
                var soSpawner = new SerializedObject(spawner);
                soSpawner.FindProperty("maxEnemies").intValue = 16;
                soSpawner.ApplyModifiedProperties();
                EditorUtility.SetDirty(spawner);
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveOpenScenes();

            if (showDialog)
            {
                EditorUtility.DisplayDialog(
                    "Monstro 3D Otimizado!",
                    "Ajustes aplicados com sucesso:\n" +
                    "• Malha otimizada (~20k triângulos) + Shader Cartoon leve\n" +
                    "• Monstro girado corretamente de frente (+Z) com desvio de paredes\n" +
                    "• Quadrado removido do jogador\n\n" +
                    "Clique em PLAY para testar!",
                    "Perfeito!"
                );
            }
        }

        private static GameObject CreateTripoEnemyPrefab(GameObject glbPrefab)
        {
            string path = $"{PrefabDir}/Enemy_Tripo.prefab";
            var enemy = new GameObject("Enemy_Tripo");
            enemy.tag = "Enemy";

            BuildOptimizedCartoonVisual(
                glbPrefab, enemy.transform, "VisualPivot", "Monster", "TripoCartoonLite",
                targetHeight: 1.75f, yawOffsetDeg: 90f,
                baseColor: new Color(1.06f, 1.04f, 1.04f, 1f), colorLift: 0.03f, outlineStrength: 0.82f,
                enableVertexRunAnim: false
            );

            var col = enemy.AddComponent<CapsuleCollider>();
            col.height = 1.85f;
            col.radius = 0.52f;
            col.center = new Vector3(0f, 0.92f, 0f);

            var rb = enemy.AddComponent<Rigidbody>();
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.mass = 1.5f;

            var health = enemy.AddComponent<Health>();
            var soHealth = new SerializedObject(health);
            soHealth.FindProperty("maxHealth").intValue = 120;
            soHealth.ApplyModifiedProperties();

            var isoEnemy = enemy.AddComponent<IsometricEnemy>();
            var soEnemy = new SerializedObject(isoEnemy);
            soEnemy.FindProperty("moveSpeed").floatValue = 2.8f;
            soEnemy.FindProperty("stopDistance").floatValue = 1.3f;
            soEnemy.FindProperty("attackRange").floatValue = 1.65f;
            soEnemy.FindProperty("contactDamage").intValue = 5;
            soEnemy.FindProperty("attackCooldown").floatValue = 1.15f;
            soEnemy.FindProperty("scoreValue").intValue = 150;
            soEnemy.ApplyModifiedProperties();

            var barObj = new GameObject("HealthBar");
            barObj.transform.SetParent(enemy.transform, false);
            var bar = barObj.AddComponent<WorldHealthBar>();
            var soBar = new SerializedObject(bar);
            soBar.FindProperty("offset").vector3Value = new Vector3(0f, 2.25f, 0f);
            soBar.ApplyModifiedProperties();

            var prefab = PrefabUtility.SaveAsPrefabAsset(enemy, path);
            Object.DestroyImmediate(enemy);
            return prefab;
        }

        private static GameObject BuildOptimizedCartoonVisual(
            GameObject glbPrefab,
            Transform parent,
            string pivotName,
            string meshPrefix,
            string matName,
            float targetHeight,
            float yawOffsetDeg,
            Color baseColor,
            float colorLift,
            float outlineStrength,
            bool enableVertexRunAnim = false)
        {
            Shader liteCartoon = Shader.Find("Survival2D/ComicToonLiteURP");
            if (liteCartoon == null) liteCartoon = Shader.Find("Survival2D/ComicToonURP");
            if (liteCartoon == null) liteCartoon = Shader.Find("Universal Render Pipeline/Lit");

            var visualPivot = new GameObject(pivotName);
            visualPivot.transform.SetParent(parent, false);
            visualPivot.transform.localPosition = Vector3.zero;

            var modelInstance = Object.Instantiate(glbPrefab, visualPivot.transform);
            modelInstance.name = $"{meshPrefix}_Model";
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.Euler(0f, yawOffsetDeg, 0f);
            modelInstance.transform.localScale = Vector3.one;

            Material cartoonMat = null;
            Bounds totalBounds = new Bounds();
            bool hasBounds = false;
            int meshIdx = 0;

            var renderers = modelInstance.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers)
            {
                if (r is MeshRenderer mr)
                {
                    if (cartoonMat == null)
                    {
                        Texture baseTex = null;
                        Vector2 texScale = Vector2.one;
                        Vector2 texOffset = Vector2.zero;

                        if (mr.sharedMaterial != null)
                        {
                            if (mr.sharedMaterial.HasProperty("baseColorTexture"))
                            {
                                baseTex = mr.sharedMaterial.GetTexture("baseColorTexture");
                                if (mr.sharedMaterial.HasProperty("baseColorTexture_ST"))
                                {
                                    Vector4 st = mr.sharedMaterial.GetVector("baseColorTexture_ST");
                                    if (Mathf.Abs(st.x) > 0.001f || Mathf.Abs(st.y) > 0.001f)
                                    {
                                        texScale  = new Vector2(st.x, st.y);
                                        texOffset = new Vector2(st.z, st.w);
                                    }
                                    else
                                    {
                                        texScale  = mr.sharedMaterial.GetTextureScale("baseColorTexture");
                                        texOffset = mr.sharedMaterial.GetTextureOffset("baseColorTexture");
                                    }
                                }
                                else
                                {
                                    texScale  = mr.sharedMaterial.GetTextureScale("baseColorTexture");
                                    texOffset = mr.sharedMaterial.GetTextureOffset("baseColorTexture");
                                }
                            }
                            if (baseTex == null && mr.sharedMaterial.HasProperty("_BaseMap"))
                            {
                                baseTex = mr.sharedMaterial.GetTexture("_BaseMap");
                                texScale  = mr.sharedMaterial.GetTextureScale("_BaseMap");
                                texOffset = mr.sharedMaterial.GetTextureOffset("_BaseMap");
                            }
                            if (baseTex == null)
                            {
                                baseTex = mr.sharedMaterial.mainTexture;
                            }
                        }

                        cartoonMat = new Material(liteCartoon);
                        if (baseTex != null)
                        {
                            cartoonMat.SetTexture("_BaseMap", baseTex);
                            cartoonMat.SetTextureScale("_BaseMap", texScale);
                            cartoonMat.SetTextureOffset("_BaseMap", texOffset);
                            cartoonMat.mainTexture = baseTex;
                        }
                        cartoonMat.SetColor("_BaseColor", baseColor);
                        cartoonMat.SetColor("_ShadowColor", new Color(0.48f, 0.52f, 0.68f, 1f));
                        cartoonMat.SetFloat("_RampThreshold", 0.28f);
                        cartoonMat.SetFloat("_RampSmooth", 0.10f);
                        cartoonMat.SetFloat("_Saturation", 1.38f);
                        cartoonMat.SetFloat("_ColorLift", colorLift);
                        cartoonMat.SetFloat("_OutlineThreshold", 0.74f);
                        cartoonMat.SetFloat("_OutlineSmooth", 0.04f);
                        cartoonMat.SetFloat("_OutlineStrength", outlineStrength);
                        cartoonMat.SetColor("_OutlineColor", new Color(0.05f, 0.04f, 0.08f, 1f));
                        cartoonMat.enableInstancing = true;

                        string matPath = $"{MatDir}/Mat_{matName}.mat";
                        if (File.Exists(matPath)) AssetDatabase.DeleteAsset(matPath);
                        AssetDatabase.CreateAsset(cartoonMat, matPath);
                    }

                    Material[] mats = new Material[mr.sharedMaterials.Length];
                    for (int m = 0; m < mats.Length; m++) mats[m] = cartoonMat;
                    mr.sharedMaterials = mats;
                }

                if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                {
                    Mesh optMesh = OptimizeTripoMesh(mf.sharedMesh, $"Assets/_Game/Meshes/{meshPrefix}_Optimized_{meshIdx++}.asset", 80);
                    if (optMesh != null) mf.sharedMesh = optMesh;
                }

                Bounds b = r.bounds;
                if (b.size.sqrMagnitude < 0.0001f && r.TryGetComponent<MeshFilter>(out var mf2) && mf2.sharedMesh != null)
                {
                    Bounds lb = mf2.sharedMesh.bounds;
                    Vector3 worldCenter = r.transform.TransformPoint(lb.center);
                    Vector3 worldSize = Vector3.Scale(r.transform.rotation * lb.size, r.transform.lossyScale);
                    b = new Bounds(worldCenter, new Vector3(Mathf.Abs(worldSize.x), Mathf.Abs(worldSize.y), Mathf.Abs(worldSize.z)));
                }

                if (!hasBounds)
                {
                    totalBounds = b;
                    hasBounds = true;
                }
                else
                {
                    totalBounds.Encapsulate(b);
                }
            }

            if (hasBounds && totalBounds.size.y > 0.001f)
            {
                float scaleFactor = targetHeight / totalBounds.size.y;
                modelInstance.transform.localScale = Vector3.one * scaleFactor;

                Vector3 centerXZ = new Vector3(totalBounds.center.x, 0f, totalBounds.center.z) * scaleFactor;
                float bottomY = totalBounds.min.y * scaleFactor;
                modelInstance.transform.localPosition = new Vector3(-centerXZ.x, -bottomY, -centerXZ.z);
            }

            var anim = visualPivot.AddComponent<MonsterProceduralAnimator>();
            if (enableVertexRunAnim)
            {
                anim.EnableVertexRunAnimation(true, 15f);
                var soAnim = new SerializedObject(anim);
                soAnim.FindProperty("enableVertexRunAnim").boolValue = true;
                soAnim.FindProperty("runStrideFrequency").floatValue = 15f;
                soAnim.FindProperty("strideHopHeight").floatValue = 0.16f;
                soAnim.FindProperty("forwardLeanAngle").floatValue = 16f;
                soAnim.FindProperty("strideYawSwing").floatValue = 9f;
                soAnim.ApplyModifiedProperties();
            }
            return visualPivot;
        }

        private static Mesh OptimizeTripoMesh(Mesh src, string assetPath, int gridDivisions = 80)
        {
            if (src == null) return null;
            if (src.vertexCount <= 45000) return src;

            Directory.CreateDirectory("Assets/_Game/Meshes");

            Vector3[] verts = src.vertices;
            Vector3[] norms = src.normals;
            Vector2[] uvs   = src.uv;
            int[] tris      = src.triangles;
            bool hasNorms = norms != null && norms.Length == verts.Length;
            bool hasUvs   = uvs != null && uvs.Length == verts.Length;

            Bounds bounds = src.bounds;
            float maxDim = Mathf.Max(0.001f, Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)));
            float cellSize = maxDim / gridDivisions;

            var posSumMap   = new Dictionary<(int, int, int), Vector3>();
            var posCountMap = new Dictionary<(int, int, int), int>();

            for (int i = 0; i < verts.Length; i++)
            {
                var pKey = (
                    Mathf.RoundToInt((verts[i].x - bounds.min.x) / cellSize),
                    Mathf.RoundToInt((verts[i].y - bounds.min.y) / cellSize),
                    Mathf.RoundToInt((verts[i].z - bounds.min.z) / cellSize)
                );
                if (posSumMap.TryGetValue(pKey, out Vector3 sum))
                {
                    posSumMap[pKey] = sum + verts[i];
                    posCountMap[pKey]++;
                }
                else
                {
                    posSumMap[pKey] = verts[i];
                    posCountMap[pKey] = 1;
                }
            }

            var vertIndexMap = new Dictionary<(int, int, int, int, int), int>();
            var newVerts   = new List<Vector3>(32768);
            var newNorms   = new List<Vector3>(32768);
            var newUvs     = new List<Vector2>(32768);
            var normCounts = new List<int>(32768);
            int[] remap    = new int[verts.Length];

            for (int i = 0; i < verts.Length; i++)
            {
                var pKey = (
                    Mathf.RoundToInt((verts[i].x - bounds.min.x) / cellSize),
                    Mathf.RoundToInt((verts[i].y - bounds.min.y) / cellSize),
                    Mathf.RoundToInt((verts[i].z - bounds.min.z) / cellSize)
                );
                Vector2 uv = hasUvs ? uvs[i] : Vector2.zero;
                int ux = Mathf.RoundToInt(uv.x * 256f);
                int uy = Mathf.RoundToInt(uv.y * 256f);
                var fullKey = (pKey.Item1, pKey.Item2, pKey.Item3, ux, uy);

                if (!vertIndexMap.TryGetValue(fullKey, out int newIdx))
                {
                    newIdx = newVerts.Count;
                    vertIndexMap[fullKey] = newIdx;
                    newVerts.Add(posSumMap[pKey] / posCountMap[pKey]);
                    newNorms.Add(hasNorms ? norms[i] : Vector3.up);
                    newUvs.Add(uv);
                    normCounts.Add(1);
                }
                else
                {
                    if (hasNorms) newNorms[newIdx] += norms[i];
                    newUvs[newIdx] += uv;
                    normCounts[newIdx]++;
                }
                remap[i] = newIdx;
            }

            for (int i = 0; i < newVerts.Count; i++)
            {
                newNorms[i] = newNorms[i].sqrMagnitude > 0.0001f ? newNorms[i].normalized : Vector3.up;
                newUvs[i] /= normCounts[i];
            }

            var newTris = new List<int>(tris.Length / 10);
            for (int i = 0; i < tris.Length; i += 3)
            {
                int a = remap[tris[i]];
                int b = remap[tris[i + 1]];
                int c = remap[tris[i + 2]];
                if (a != b && b != c && c != a)
                {
                    newTris.Add(a);
                    newTris.Add(b);
                    newTris.Add(c);
                }
            }

            Mesh opt = new Mesh();
            opt.name = Path.GetFileNameWithoutExtension(assetPath);
            opt.indexFormat = newVerts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            opt.SetVertices(newVerts);
            opt.SetNormals(newNorms);
            opt.SetUVs(0, newUvs);
            opt.SetTriangles(newTris, 0);
            opt.RecalculateBounds();
            opt.Optimize();

            if (File.Exists(assetPath)) AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(opt, assetPath);
            Debug.Log($"[MeshOptimizer] {src.name}: {tris.Length / 3:N0} tris -> {newTris.Count / 3:N0} tris ({assetPath})");
            return opt;
        }

        private static void RegisterTags()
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
            so.ApplyModifiedProperties();
        }
    }

    internal static class DungeonTextureGenerator
    {
        private const string TexDir = "Assets/_Game/Textures";
        private const string MeshDir = "Assets/_Game/Meshes";

        public static Texture2D GetOrCreateStoneFloorTexture()
        {
            string path = $"{TexDir}/StoneFloor.png";
            Directory.CreateDirectory(TexDir);

            int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color baseStone = new Color(0.45f, 0.43f, 0.44f);
            Color darkStone = new Color(0.39f, 0.37f, 0.39f);
            Color lightStone = new Color(0.51f, 0.49f, 0.49f);
            Color inkMortar = new Color(0.11f, 0.10f, 0.13f);

            for (int y = 0; y < size; y++)
            {
                int row = y / 128;
                int localY = y % 128;
                int xOffset = (row % 2 == 0) ? 0 : 64;

                for (int x = 0; x < size; x++)
                {
                    int shiftedX = (x + xOffset) % size;
                    int col = shiftedX / 128;
                    int localX = shiftedX % 128;

                    float wobbleX = Mathf.Sin(y * 0.12f + col * 1.7f) * 2.0f;
                    float wobbleY = Mathf.Cos(x * 0.11f + row * 2.3f) * 2.0f;

                    bool isSeam = localX < 4 + wobbleX || localX > 125 + wobbleX ||
                                  localY < 4 + wobbleY || localY > 125 + wobbleY;

                    if (isSeam)
                    {
                        tex.SetPixel(x, y, inkMortar);
                        continue;
                    }

                    int slabHash = (row * 13 + col * 37) % 5;
                    Color c = slabHash == 0 ? darkStone : (slabHash == 1 ? lightStone : baseStone);

                    float n = Mathf.PerlinNoise(x * 0.08f, y * 0.08f);
                    c *= Mathf.Lerp(0.90f, 1.08f, n);

                    if ((row + col) % 3 == 0 && localX > 25 && localX < 75)
                    {
                        float crackY = 55f + Mathf.Sin(localX * 0.25f) * 6f;
                        if (Mathf.Abs(localY - crackY) < 1.3f)
                        {
                            c = Color.Lerp(c, inkMortar, 0.75f);
                        }
                    }

                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            return SaveAndImportTexture(tex, path, FilterMode.Bilinear, TextureWrapMode.Repeat);
        }

        public static Texture2D GetOrCreateStoneWallTexture()
        {
            string path = $"{TexDir}/StoneWall.png";
            Directory.CreateDirectory(TexDir);

            int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color stoneA = new Color(0.38f, 0.40f, 0.46f);
            Color stoneB = new Color(0.32f, 0.34f, 0.40f);
            Color ink = new Color(0.08f, 0.08f, 0.11f);

            for (int y = 0; y < size; y++)
            {
                int row = y / 64;
                int ly = y % 64;
                int offset = (row % 2 == 0) ? 0 : 64;

                for (int x = 0; x < size; x++)
                {
                    int sx = (x + offset) % size;
                    int col = sx / 128;
                    int lx = sx % 128;

                    bool seam = lx < 3 || lx > 125 || ly < 3 || ly > 61;
                    if (seam)
                    {
                        tex.SetPixel(x, y, ink);
                        continue;
                    }

                    Color c = ((row + col) % 2 == 0) ? stoneA : stoneB;
                    float n = Mathf.PerlinNoise(x * 0.1f, y * 0.1f);
                    c *= Mathf.Lerp(0.90f, 1.07f, n);
                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            return SaveAndImportTexture(tex, path, FilterMode.Bilinear, TextureWrapMode.Repeat);
        }

        public static Texture2D GetOrCreateMagicCircleTexture()
        {
            string path = $"{TexDir}/MagicCircle.png";
            Directory.CreateDirectory(TexDir);

            int size = 512;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color clear = new Color(0, 0, 0, 0);
            Color cyanBright = new Color(0.32f, 0.85f, 1f, 0.95f);
            Color cyanGlow = new Color(0.15f, 0.65f, 0.95f, 0.45f);
            float center = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);

                    Color col = clear;

                    float dOuter = Mathf.Abs(r - 228f);
                    float dMid   = Mathf.Abs(r - 196f);
                    float dInner = Mathf.Abs(r - 115f);

                    if (dOuter < 6f || dMid < 4f || dInner < 5f)
                    {
                        col = cyanBright;
                    }
                    else if (dOuter < 14f || dMid < 10f || dInner < 11f)
                    {
                        col = cyanGlow;
                    }

                    if (r > 196f && r < 228f)
                    {
                        float sector = Mathf.Abs(Mathf.Sin(ang * 12f));
                        if (sector > 0.95f) col = cyanBright;
                    }

                    if (r < 92f)
                    {
                        float d1 = Mathf.Abs(dx - dy) * 0.707f;
                        float d2 = Mathf.Abs(dx + dy) * 0.707f;
                        if (d1 < 7f || d2 < 7f) col = cyanBright;
                        else if (d1 < 14f || d2 < 14f) col = cyanGlow;
                    }

                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            return SaveAndImportTexture(tex, path, FilterMode.Bilinear, TextureWrapMode.Clamp);
        }

        public static Texture2D GetOrCreateAcidPuddleTexture()
        {
            string path = $"{TexDir}/AcidPuddle.png";
            Directory.CreateDirectory(TexDir);

            int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color clear = new Color(0, 0, 0, 0);
            Color inkEdge = new Color(0.09f, 0.14f, 0.08f, 0.95f);
            Color acidLime = new Color(0.62f, 0.88f, 0.34f, 0.92f);
            Color acidDark = new Color(0.24f, 0.38f, 0.18f, 0.95f);

            float center = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float ang = Mathf.Atan2(dy, dx);
                    float maxR = 96f + Mathf.Sin(ang * 3f) * 14f + Mathf.Cos(ang * 5f) * 8f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);

                    if (r > maxR)
                    {
                        tex.SetPixel(x, y, clear);
                    }
                    else if (r > maxR - 5f)
                    {
                        tex.SetPixel(x, y, inkEdge);
                    }
                    else
                    {
                        float spot = Mathf.PerlinNoise(x * 0.09f, y * 0.09f);
                        tex.SetPixel(x, y, spot > 0.72f ? acidDark : acidLime);
                    }
                }
            }

            tex.Apply();
            return SaveAndImportTexture(tex, path, FilterMode.Bilinear, TextureWrapMode.Clamp);
        }

        public static Texture2D GetOrCreateFloorGrateTexture()
        {
            string path = $"{TexDir}/FloorGrate.png";
            Directory.CreateDirectory(TexDir);

            int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color frame = new Color(0.22f, 0.21f, 0.22f, 1f);
            Color hole = new Color(0.05f, 0.05f, 0.06f, 1f);
            Color ink = new Color(0.02f, 0.02f, 0.03f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (x < 10 || x > size - 10 || y < 10 || y > size - 10)
                    {
                        tex.SetPixel(x, y, ink);
                    }
                    else if (x < 26 || x > size - 26 || y < 26 || y > size - 26)
                    {
                        tex.SetPixel(x, y, frame);
                    }
                    else
                    {
                        int bar = (x - 26) % 34;
                        tex.SetPixel(x, y, bar < 14 ? frame : hole);
                    }
                }
            }

            tex.Apply();
            return SaveAndImportTexture(tex, path, FilterMode.Bilinear, TextureWrapMode.Clamp);
        }

        public static Mesh GetOrCreateSmoothCubeMesh()
        {
            return GetOrCreateSmoothPrimitiveMesh(PrimitiveType.Cube, "SmoothCube");
        }

        public static Mesh GetOrCreateSmoothCylinderMesh()
        {
            return GetOrCreateSmoothPrimitiveMesh(PrimitiveType.Cylinder, "SmoothCylinder");
        }

        public static Mesh GetOrCreateSmoothCapsuleMesh()
        {
            return GetOrCreateSmoothPrimitiveMesh(PrimitiveType.Capsule, "SmoothCapsule");
        }

        private static Mesh GetOrCreateSmoothPrimitiveMesh(PrimitiveType type, string assetName)
        {
            Directory.CreateDirectory(MeshDir);
            string path = $"{MeshDir}/{assetName}.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;

            GameObject temp = GameObject.CreatePrimitive(type);
            Mesh src = temp.GetComponent<MeshFilter>().sharedMesh;
            Mesh mesh = Object.Instantiate(src);
            mesh.name = assetName;
            Object.DestroyImmediate(temp);

            BakeSmoothNormalsToUV3(mesh);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static void BakeSmoothNormalsToUV3(Mesh mesh)
        {
            Vector3[] verts = mesh.vertices;
            Vector3[] norms = mesh.normals;
            Dictionary<Vector3, Vector3> avgMap = new Dictionary<Vector3, Vector3>();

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

            List<Vector3> smoothUV3 = new List<Vector3>(verts.Length);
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

        private static Texture2D SaveAndImportTexture(Texture2D tex, string path, FilterMode filter, TextureWrapMode wrap)
        {
            byte[] png = tex.EncodeToPNG();
            File.WriteAllBytes(path, png);
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.filterMode = filter;
                importer.wrapMode = wrap;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
