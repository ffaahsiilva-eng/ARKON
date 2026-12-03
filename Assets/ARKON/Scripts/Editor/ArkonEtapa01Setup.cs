using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Arkon.Items;
using Arkon.NPCs;
using Arkon.Professions;
using Arkon.Economy;
using Arkon.Gathering;
using Arkon.Persistence;
using Arkon.Networking;

namespace Arkon.Editor
{
    /// <summary>
    /// Creates ARKON Etapa 01 ScriptableObjects (Items, Professions, Gareth NPC)
    /// and the isolated test scene Assets/ARKON/Scenes/Testes/ARKON_Multiplayer_Test.unity
    /// without modifying HadesStyle.unity or any existing gameplay maps.
    /// </summary>
    public static class ArkonEtapa01Setup
    {
        private const string SoBase = "Assets/ARKON/ScriptableObjects";
        private const string TestScenePath = "Assets/ARKON/Scenes/Testes/ARKON_Multiplayer_Test.unity";

        [MenuItem("ARKON/Etapa 01 - Gerar ScriptableObjects e Cena de Teste Multiplayer")]
        public static void GenerateAll()
        {
            EnsureDirectories();
            CreateItemAssets();
            CreateProfessionAssets();
            ArkonNpcDefinition garethDef = CreateGarethNpcAsset();
            CreateIsolatedTestScene(garethDef);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ARKON Etapa 01] ScriptableObjects e cena ARKON_Multiplayer_Test criados com sucesso!");
        }

        private static void EnsureDirectories()
        {
            string[] dirs =
            {
                $"{SoBase}/Items",
                $"{SoBase}/Professions",
                $"{SoBase}/NPCs",
                $"{SoBase}/Recipes",
                $"{SoBase}/Economy",
                "Assets/ARKON/Prefabs/NPCs",
                "Assets/ARKON/Prefabs/Resources",
                "Assets/ARKON/Prefabs/Interactions",
                "Assets/ARKON/Scenes/Testes"
            };
            for (int i = 0; i < dirs.Length; i++)
                Directory.CreateDirectory(dirs[i]);
        }

        private static void CreateItemAssets()
        {
            for (int i = 0; i < ArkonItemRegistry.DefaultResources.Length; i++)
            {
                var r = ArkonItemRegistry.DefaultResources[i];
                string path = $"{SoBase}/Items/Item_{r.id}.asset";
                if (File.Exists(path)) continue;

                var so = ScriptableObject.CreateInstance<ArkonItemDefinition>();
                so.itemId = r.id;
                so.displayName = r.name;
                so.description = r.desc;
                so.shortCode = r.code;
                so.referenceValueBetaCoin = r.value;
                so.weight = r.weight;
                so.maxStack = 99;
                so.canSell = true;
                AssetDatabase.CreateAsset(so, path);
            }
        }

        private static void CreateProfessionAssets()
        {
            for (int i = 0; i < ArkonProfessionService.CanonicalProfessions.Length; i++)
            {
                var p = ArkonProfessionService.CanonicalProfessions[i];
                string path = $"{SoBase}/Professions/Profession_{p.id}.asset";
                if (File.Exists(path)) continue;

                var so = ScriptableObject.CreateInstance<ArkonProfessionDefinition>();
                so.professionId = p.id;
                so.displayName = p.name;
                so.futureSpecialization = p.spec;
                so.enabledInEtapa01 = (p.id == "lenhador" || p.id == "minerador");
                AssetDatabase.CreateAsset(so, path);
            }
        }

        private static ArkonNpcDefinition CreateGarethNpcAsset()
        {
            string path = $"{SoBase}/NPCs/Npc_Gareth.asset";
            var existing = AssetDatabase.LoadAssetAtPath<ArkonNpcDefinition>(path);
            if (existing != null) return existing;

            var gareth = ScriptableObject.CreateInstance<ArkonNpcDefinition>();
            gareth.npcId = "npc_gareth";
            gareth.npcName = "Gareth";
            gareth.profession = "Comerciante";
            gareth.worldPosition = new Vector3(0f, 1.5f, 0f);
            gareth.interactionDistance = 3.0f;
            gareth.establishmentType = "Mercado Geral";
            gareth.tradeCategory = "Recursos e Matérias-Primas";
            gareth.initialBudgetBetaCoin = 25000;
            gareth.maxStorageCapacity = 1600;

            for (int i = 0; i < ArkonItemRegistry.DefaultResources.Length; i++)
            {
                var r = ArkonItemRegistry.DefaultResources[i];
                gareth.acceptedProducts.Add(new NpcPurchaseRule
                {
                    itemId = r.id,
                    unitPriceBetaCoin = r.value,
                    maxBuyQuantity = 200
                });
            }

            AssetDatabase.CreateAsset(gareth, path);
            return gareth;
        }

        private static void CreateIsolatedTestScene(ArkonNpcDefinition garethDef)
        {
            var prevScene = EditorSceneManager.GetActiveScene().path;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

#if ARKON_NGO
            var nmGo = new GameObject("ArkonNetworkManager");
            var nm = nmGo.AddComponent<Unity.Netcode.NetworkManager>();
            var utp = nmGo.AddComponent<Unity.Netcode.Transports.UTP.UnityTransport>();
            nm.NetworkConfig = new Unity.Netcode.NetworkConfig { NetworkTransport = utp };
            nmGo.AddComponent<ArkonNetworkBootstrapUI>();
#endif

            var servicesGo = new GameObject("ArkonServerServices");
            servicesGo.AddComponent<ArkonProfessionService>();
            servicesGo.AddComponent<ArkonEconomyService>();
            servicesGo.AddComponent<ArkonBackendClient>();

            var garethGo = new GameObject("NPC_Gareth");
            garethGo.transform.position = new Vector3(0f, 1.5f, 0f);
            var garethCtrl = garethGo.AddComponent<ArkonNpcController>();
            garethCtrl.AssignDefinition(garethDef);
#if ARKON_NGO
            garethGo.AddComponent<Unity.Netcode.NetworkObject>();
            garethGo.AddComponent<ArkonNetworkNpc>();
#endif

            var treeGo = new GameObject("Resource_Arvore_01");
            treeGo.transform.position = new Vector3(-4f, 0f, 0f);
            var treeNode = treeGo.AddComponent<ArkonResourceNode>();
            treeNode.nodeId = "tree_01";
            treeNode.nodeKind = ResourceNodeKind.Arvore;
#if ARKON_NGO
            treeGo.AddComponent<Unity.Netcode.NetworkObject>();
            treeGo.AddComponent<ArkonNetworkResourceNode>();
#endif

            var oreGo = new GameObject("Resource_Minerio_01");
            oreGo.transform.position = new Vector3(4f, 0f, 0f);
            var oreNode = oreGo.AddComponent<ArkonResourceNode>();
            oreNode.nodeId = "ore_01";
            oreNode.nodeKind = ResourceNodeKind.Minerio;
#if ARKON_NGO
            oreGo.AddComponent<Unity.Netcode.NetworkObject>();
            oreGo.AddComponent<ArkonNetworkResourceNode>();
#endif

            var playerGo = new GameObject("ArkonTestPlayer");
            playerGo.tag = "Player";
            playerGo.transform.position = new Vector3(0f, -2.5f, 0f);
            playerGo.AddComponent<ArkonNetworkPlayer>();

            EditorSceneManager.SaveScene(scene, TestScenePath);
            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene))
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
        }
    }
}
