using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Survival2D.Core;

namespace Survival2D.Editor
{
    /// <summary>
    /// Automatically places CartoonGrass_Tripo.glb tufts around every MedievalTree in HadesStyle.unity.
    /// </summary>
    [InitializeOnLoad]
    public static class CartoonGrassAutoSetup
    {
        private const string GrassGlbPath = "Assets/_Game/Models/CartoonGrass_Tripo.glb";
        private const string ScenePath = "Assets/_Game/Scenes/HadesStyle.unity";
        private const string PrefKey = "Survival2D_CartoonGrassSetup_v2";

        static CartoonGrassAutoSetup()
        {
            EditorApplication.delayCall += RunOnce;
        }

        private static void RunOnce()
        {
            if (EditorPrefs.GetBool(PrefKey, false)) return;
            if (!File.Exists(GrassGlbPath) || !File.Exists(ScenePath)) return;

            PlaceGrassNearTrees();
        }

        [MenuItem("Survival Game/15. Adicionar Gramas Proximo as Arvores")]
        public static void PlaceGrassNearTrees()
        {
            if (!File.Exists(GrassGlbPath))
            {
                Debug.LogWarning($"[CartoonGrassAutoSetup] Modelo não encontrado em {GrassGlbPath}");
                return;
            }

            AssetDatabase.ImportAsset(GrassGlbPath, ImportAssetOptions.ForceUpdate);
            GameObject grassPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GrassGlbPath);
            if (grassPrefab == null) return;

            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != ScenePath)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            // Remove previous grass container if re-running
            var oldRoot = GameObject.Find("CartoonGrassClusters");
            if (oldRoot != null) Object.DestroyImmediate(oldRoot);

            Transform parent = GameObject.Find("CartoonCity")?.transform;
            var grassRoot = new GameObject("CartoonGrassClusters");
            if (parent != null) grassRoot.transform.SetParent(parent, false);

            // Find all MedievalTree_* in the village
            var trees = new List<Transform>();
            foreach (Transform t in Object.FindObjectsByType<Transform>())
            {
                if (t != null && t.name.StartsWith("MedievalTree_"))
                {
                    trees.Add(t);
                }
            }

            Bounds prefabBounds = MeasureBounds(grassPrefab);
            float baseWidth = Mathf.Max(0.1f, Mathf.Max(prefabBounds.size.x, prefabBounds.size.z));
            float baseScale = 1.05f / baseWidth;

            var rng = new System.Random(20261201);
            int placedCount = 0;

            for (int i = 0; i < trees.Count; i++)
            {
                Vector3 treePos = trees[i].position;
                int tuftsPerTree = 4;

                for (int k = 0; k < tuftsPerTree; k++)
                {
                    float angle = (k * (360f / tuftsPerTree) + (float)rng.NextDouble() * 45f) * Mathf.Deg2Rad;
                    float dist = 1.55f + (float)rng.NextDouble() * 1.95f;
                    Vector3 pos = new Vector3(
                        treePos.x + Mathf.Cos(angle) * dist,
                        0.012f,
                        treePos.z + Mathf.Sin(angle) * dist
                    );

                    // Keep grass strictly outside the central safe plaza
                    if (SafeZone.IsInsideSafePlaza(pos, 0.9f)) continue;

                    GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(grassPrefab, grassRoot.transform);
                    if (inst == null) inst = Object.Instantiate(grassPrefab, grassRoot.transform);
                    inst.name = $"CartoonGrass_{i}_{k}";

                    float scaleMul = 0.80f + (float)rng.NextDouble() * 0.45f;
                    float s = baseScale * scaleMul;
                    inst.transform.localScale = Vector3.one * s;
                    inst.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    inst.transform.position = new Vector3(pos.x, 0.012f - prefabBounds.min.y * s, pos.z);

                    // Ensure no colliders block movement
                    foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                    {
                        Object.DestroyImmediate(col);
                    }

                    placedCount++;
                }
            }

            if (placedCount > 0) EditorPrefs.SetBool(PrefKey, true);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"[CartoonGrassAutoSetup] {placedCount} tufos de grama adicionados próximo às {trees.Count} árvores!");
        }

        private static Bounds MeasureBounds(GameObject prefab)
        {
            var temp = Object.Instantiate(prefab);
            temp.transform.position = Vector3.zero;
            temp.transform.rotation = Quaternion.identity;
            temp.transform.localScale = Vector3.one;

            var rends = temp.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            Bounds b = new Bounds(Vector3.zero, Vector3.one);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (!hasBounds) { b = rends[i].bounds; hasBounds = true; }
                else b.Encapsulate(rends[i].bounds);
            }
            Object.DestroyImmediate(temp);
            return b;
        }
    }
}
