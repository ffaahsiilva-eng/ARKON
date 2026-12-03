using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Survival2D.Core;
using Survival2D.Player;
using Survival2D.Weapons;
using Survival2D.Enemies;
using Survival2D.UI;

namespace Survival2D.Editor
{
    public static class SurvivalGameSetup
    {
        [MenuItem("Survival Game/1. Criar Cena e Elementos Automaticamente")]
        public static void SetupCompleteGame()
        {
            RegisterTags();
            Sprite squareSprite = GetOrCreateSquareSprite();
            Sprite circleSprite = GetOrCreateCircleSprite();

            // 1. Criar ou abrir nova cena
            var newScene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // 2. Configurar Câmera
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.orthographic = true;
                mainCam.orthographicSize = 7f;
                mainCam.backgroundColor = new Color(0.12f, 0.12f, 0.16f);
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                if (!mainCam.TryGetComponent<CameraFollow2D>(out _))
                {
                    mainCam.gameObject.AddComponent<CameraFollow2D>();
                }
            }

            // 3. Criar Prefab de Projétil
            GameObject bulletPrefab = CreateBulletPrefab(circleSprite);

            // 4. Criar Prefab de Inimigo
            GameObject enemyPrefab = CreateEnemyPrefab(squareSprite);

            // 5. Criar Jogador
            GameObject playerObj = new GameObject("Player");
            playerObj.tag = "Player";
            playerObj.transform.position = Vector3.zero;

            var playerSr = playerObj.AddComponent<SpriteRenderer>();
            playerSr.sprite = circleSprite;
            playerSr.color = new Color(0.2f, 0.75f, 1f); // Ciano
            playerSr.sortingOrder = 5;

            var playerCollider = playerObj.AddComponent<CircleCollider2D>();
            playerCollider.radius = 0.5f;

            var playerRb = playerObj.AddComponent<Rigidbody2D>();
            playerRb.gravityScale = 0f;
            playerRb.freezeRotation = true;

            playerObj.AddComponent<PlayerController2D>();

            var playerHealth = playerObj.AddComponent<Health>();

            var shooter = playerObj.AddComponent<Shooter>();
            shooter.SetBulletPrefab(bulletPrefab);

            // FirePoint
            GameObject firePoint = new GameObject("FirePoint");
            firePoint.transform.SetParent(playerObj.transform);
            firePoint.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            shooter.SetFirePoint(firePoint.transform);

            // Atribuir alvo na Câmera
            if (mainCam != null && mainCam.TryGetComponent<CameraFollow2D>(out var camFollow))
            {
                camFollow.SetTarget(playerObj.transform);
            }

            // 6. Criar GameManager
            GameObject gmObj = new GameObject("GameManager");
            gmObj.AddComponent<GameManager>();

            // 7. Criar Enemy Spawner
            GameObject spawnerObj = new GameObject("EnemySpawner");
            var spawner = spawnerObj.AddComponent<EnemySpawner>();
            spawner.SetEnemyPrefab(enemyPrefab);

            // 8. Criar Arena / Chão e Paredes
            CreateArena(squareSprite);

            // 9. Criar UI / HUD
            CreateGameHUD();

            // Salvar a Cena
            string scenePath = "Assets/_Game/Scenes/SurvivalGame.unity";
            EditorSceneManager.SaveScene(newScene, scenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog(
                "Survival Game 2D Pronto!",
                "A cena completa foi gerada e salva em:\n" + scenePath + "\n\nVocê já pode clicar no botão PLAY da Unity para jogar!",
                "Jogar Agora"
            );
        }

        private static void RegisterTags()
        {
            var asset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (asset == null || asset.Length == 0) return;

            SerializedObject tagManager = new SerializedObject(asset[0]);
            SerializedProperty tagsProp = tagManager.FindProperty("tags");

            AddTagIfMissing(tagsProp, "Enemy");
            AddTagIfMissing(tagsProp, "Bullet");
            AddTagIfMissing(tagsProp, "Obstacle");

            tagManager.ApplyModifiedProperties();
        }

        private static void AddTagIfMissing(SerializedProperty tagsProp, string tagName)
        {
            for (int i = 0; i < tagsProp.arraySize; i++)
            {
                if (tagsProp.GetArrayElementAtIndex(i).stringValue.Equals(tagName))
                    return;
            }
            tagsProp.InsertArrayElementAtIndex(tagsProp.arraySize);
            tagsProp.GetArrayElementAtIndex(tagsProp.arraySize - 1).stringValue = tagName;
        }

        private static Sprite GetOrCreateSquareSprite()
        {
            string path = "Assets/_Game/Sprites/Square.png";
            if (File.Exists(path))
            {
                return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }

            Texture2D tex = new Texture2D(32, 32);
            Color[] colors = new Color[32 * 32];
            for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
            tex.SetPixels(colors);
            tex.Apply();

            byte[] bytes = tex.EncodeToPNG();
            File.WriteAllBytes(path, bytes);
            AssetDatabase.ImportAsset(path);

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 32;
                importer.filterMode = FilterMode.Point;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite GetOrCreateCircleSprite()
        {
            string path = "Assets/_Game/Sprites/Circle.png";
            if (File.Exists(path))
            {
                return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }

            int size = 64;
            Texture2D tex = new Texture2D(size, size);
            Color[] colors = new Color[size * size];
            float center = size / 2f;
            float radius = (size / 2f) - 1f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                    colors[y * size + x] = dist <= radius ? Color.white : Color.clear;
                }
            }

            tex.SetPixels(colors);
            tex.Apply();

            byte[] bytes = tex.EncodeToPNG();
            File.WriteAllBytes(path, bytes);
            AssetDatabase.ImportAsset(path);

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 64;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static GameObject CreateBulletPrefab(Sprite circleSprite)
        {
            string prefabPath = "Assets/_Game/Prefabs/Bullet.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null) return existing;

            GameObject bullet = new GameObject("Bullet");
            bullet.tag = "Bullet";

            var sr = bullet.AddComponent<SpriteRenderer>();
            sr.sprite = circleSprite;
            sr.color = new Color(1f, 0.85f, 0.2f); // Dourado/Amarelo
            bullet.transform.localScale = new Vector3(0.35f, 0.35f, 1f);
            sr.sortingOrder = 4;

            var col = bullet.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = 0.5f;

            bullet.AddComponent<Bullet2D>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(bullet, prefabPath);
            Object.DestroyImmediate(bullet);
            return prefab;
        }

        private static GameObject CreateEnemyPrefab(Sprite squareSprite)
        {
            string prefabPath = "Assets/_Game/Prefabs/Enemy.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null) return existing;

            GameObject enemy = new GameObject("Enemy");
            enemy.tag = "Enemy";

            var sr = enemy.AddComponent<SpriteRenderer>();
            sr.sprite = squareSprite;
            sr.color = new Color(0.95f, 0.25f, 0.3f); // Vermelho carmesim
            sr.sortingOrder = 3;

            var col = enemy.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;

            var rb = enemy.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;

            enemy.AddComponent<Health>();
            enemy.AddComponent<EnemyChaser>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(enemy, prefabPath);
            Object.DestroyImmediate(enemy);
            return prefab;
        }

        private static void CreateArena(Sprite squareSprite)
        {
            GameObject arena = new GameObject("Arena");

            // Chão
            GameObject ground = new GameObject("Ground");
            ground.transform.SetParent(arena.transform);
            var groundSr = ground.AddComponent<SpriteRenderer>();
            groundSr.sprite = squareSprite;
            groundSr.color = new Color(0.18f, 0.18f, 0.22f);
            ground.transform.localScale = new Vector3(40f, 40f, 1f);
            groundSr.sortingOrder = 0;

            // Paredes
            float size = 40f;
            float thickness = 1.5f;
            float half = size / 2f;

            CreateWall(arena.transform, squareSprite, "Wall_Top", new Vector3(0, half, 0), new Vector3(size + thickness, thickness, 1));
            CreateWall(arena.transform, squareSprite, "Wall_Bottom", new Vector3(0, -half, 0), new Vector3(size + thickness, thickness, 1));
            CreateWall(arena.transform, squareSprite, "Wall_Left", new Vector3(-half, 0, 0), new Vector3(thickness, size + thickness, 1));
            CreateWall(arena.transform, squareSprite, "Wall_Right", new Vector3(half, 0, 0), new Vector3(thickness, size + thickness, 1));
        }

        private static void CreateWall(Transform parent, Sprite sprite, string name, Vector3 pos, Vector3 scale)
        {
            GameObject wall = new GameObject(name);
            wall.transform.SetParent(parent);
            wall.transform.position = pos;
            wall.transform.localScale = scale;
            wall.tag = "Obstacle";

            var sr = wall.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = new Color(0.35f, 0.35f, 0.45f);
            sr.sortingOrder = 2;

            var col = wall.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;
        }

        private static void CreateGameHUD()
        {
            // Criar Canvas
            GameObject canvasObj = new GameObject("Canvas_HUD");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObj.AddComponent<CanvasScaler>();
            canvasObj.AddComponent<GraphicRaycaster>();

            // EventSystem
            if (Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
                esObj.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }

            var hud = canvasObj.AddComponent<GameHUD>();

            // Painel Superior (Texto de Status)
            Font defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Texto de Vida
            GameObject hpTextObj = new GameObject("HealthText");
            hpTextObj.transform.SetParent(canvasObj.transform, false);
            Text hpText = hpTextObj.AddComponent<Text>();
            hpText.font = defaultFont;
            hpText.fontSize = 24;
            hpText.color = Color.green;
            hpText.text = "HP: 100 / 100";
            RectTransform hpRect = hpTextObj.GetComponent<RectTransform>();
            hpRect.anchorMin = new Vector2(0, 1);
            hpRect.anchorMax = new Vector2(0, 1);
            hpRect.pivot = new Vector2(0, 1);
            hpRect.anchoredPosition = new Vector2(20, -20);
            hpRect.sizeDelta = new Vector2(250, 40);

            // Texto de Pontos
            GameObject scoreTextObj = new GameObject("ScoreText");
            scoreTextObj.transform.SetParent(canvasObj.transform, false);
            Text scoreText = scoreTextObj.AddComponent<Text>();
            scoreText.font = defaultFont;
            scoreText.fontSize = 24;
            scoreText.color = Color.yellow;
            scoreText.text = "BetaCoin: 0";
            RectTransform scoreRect = scoreTextObj.GetComponent<RectTransform>();
            scoreRect.anchorMin = new Vector2(1, 1);
            scoreRect.anchorMax = new Vector2(1, 1);
            scoreRect.pivot = new Vector2(1, 1);
            scoreRect.anchoredPosition = new Vector2(-20, -20);
            scoreRect.sizeDelta = new Vector2(250, 40);
            scoreText.alignment = TextAnchor.MiddleRight;

            // Texto de Tempo
            GameObject timerTextObj = new GameObject("TimerText");
            timerTextObj.transform.SetParent(canvasObj.transform, false);
            Text timerText = timerTextObj.AddComponent<Text>();
            timerText.font = defaultFont;
            timerText.fontSize = 24;
            timerText.color = Color.white;
            timerText.text = "00:00";
            RectTransform timerRect = timerTextObj.GetComponent<RectTransform>();
            timerRect.anchorMin = new Vector2(0.5f, 1);
            timerRect.anchorMax = new Vector2(0.5f, 1);
            timerRect.pivot = new Vector2(0.5f, 1);
            timerRect.anchoredPosition = new Vector2(0, -20);
            timerRect.sizeDelta = new Vector2(200, 40);
            timerText.alignment = TextAnchor.MiddleCenter;

            // Painel Game Over
            GameObject goPanel = new GameObject("GameOverPanel");
            goPanel.transform.SetParent(canvasObj.transform, false);
            Image panelImg = goPanel.AddComponent<Image>();
            panelImg.color = new Color(0, 0, 0, 0.85f);
            RectTransform panelRect = goPanel.GetComponent<RectTransform>();
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.sizeDelta = Vector2.zero;

            GameObject goTextObj = new GameObject("GameOverText");
            goTextObj.transform.SetParent(goPanel.transform, false);
            Text goText = goTextObj.AddComponent<Text>();
            goText.font = defaultFont;
            goText.fontSize = 32;
            goText.alignment = TextAnchor.MiddleCenter;
            goText.color = Color.white;
            goText.text = "FIM DE JOGO\nPressione [R] para reiniciar";
            RectTransform goTextRect = goTextObj.GetComponent<RectTransform>();
            goTextRect.anchorMin = new Vector2(0.5f, 0.5f);
            goTextRect.anchorMax = new Vector2(0.5f, 0.5f);
            goTextRect.sizeDelta = new Vector2(500, 200);

            // Injetar referências no HUD usando SerializedObject
            SerializedObject serializedHud = new SerializedObject(hud);
            serializedHud.FindProperty("healthText").objectReferenceValue = hpText;
            serializedHud.FindProperty("scoreText").objectReferenceValue = scoreText;
            serializedHud.FindProperty("timerText").objectReferenceValue = timerText;
            serializedHud.FindProperty("gameOverPanel").objectReferenceValue = goPanel;
            serializedHud.FindProperty("finalScoreText").objectReferenceValue = goText;
            serializedHud.ApplyModifiedProperties();

            goPanel.SetActive(false);
        }
    }
}
