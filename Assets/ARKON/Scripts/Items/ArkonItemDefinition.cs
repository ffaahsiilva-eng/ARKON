using System;
using UnityEngine;
using Survival2D.Inventory;

namespace Arkon.Items
{
    /// <summary>
    /// ScriptableObject definition for ARKON resources and tradeable items with stable string IDs.
    /// Bridges cleanly into the existing Survival2D ItemDatabase without duplicating item IDs.
    /// </summary>
    [CreateAssetMenu(fileName = "ArkonItem_", menuName = "ARKON/Item Definition")]
    public class ArkonItemDefinition : ScriptableObject
    {
        [Header("Identificação Estável")]
        public string itemId;
        public string displayName;
        [TextArea(2, 4)] public string description;
        public Sprite icon;
        public ItemCategory category = ItemCategory.Material;
        public ItemRarity rarity = ItemRarity.Comum;

        [Header("Economia e Inventário")]
        public long referenceValueBetaCoin = 10;
        public int maxStack = 99;
        public float weight = 0.5f;
        public bool canSell = true;
        public string shortCode = "MAT";
    }

    /// <summary>
    /// Registers ARKON Etapa 01 resource items into the existing Survival2D.Inventory.ItemDatabase
    /// using stable IDs so InventoryManager and InventoryUIController work seamlessly.
    /// </summary>
    public static class ArkonItemRegistry
    {
        public static readonly (string id, string name, string desc, string code, long value, float weight)[] DefaultResources =
        {
            ("wood", "Madeira", "Toras resistentes obtidas de árvores de Pedra-Clara.", "MAD", 12, 1.2f),
            ("iron_ore", "Minério de Ferro", "Minério bruto extraído de veios rochosos.", "FER", 22, 2.0f),
            ("coal", "Carvão", "Combustível mineral essencial para forjas.", "CAR", 16, 1.0f),
            ("stone", "Pedra", "Blocos de pedra usados em construções e muralhas.", "PED", 8, 1.8f),
            ("plant_fiber", "Fibra Vegetal", "Fibras flexíveis usadas em tecelagem e cordas.", "FIB", 9, 0.3f),
            ("medicinal_herbs", "Ervas Medicinais", "Ervas aromáticas utilizadas em poções curativas.", "ERV", 18, 0.2f),
            ("wheat", "Trigo", "Grãos dourados colhidos nos campos da região.", "TRI", 10, 0.4f),
            ("fish", "Peixe", "Peixe fresco pescado nos rios e lagos locais.", "PEI", 15, 0.6f)
        };

        private static bool registered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void EnsureRegistered()
        {
            if (registered) return;
            registered = true;

            ItemDatabase.EnsureInitialized();
            var catalog = GetCatalogReflective();
            if (catalog == null) return;

            for (int i = 0; i < DefaultResources.Length; i++)
            {
                var r = DefaultResources[i];
                if (catalog.ContainsKey(r.id)) continue;

                var data = ItemData.CreateRuntime(
                    id: r.id,
                    name: r.name,
                    desc: r.desc,
                    rarity: ItemRarity.Comum,
                    category: ItemCategory.Material,
                    slot: EquipSlotType.None,
                    typeLabel: "Recurso",
                    shortCode: r.code,
                    reqLevel: 1,
                    maxStack: 99,
                    tradeable: r.value > 0,
                    atk: 0, def: 0, str: 0, agi: 0, hp: 0, mana: 0, crit: 0f
                );
                data.sellValueZen = (int)Math.Max(1, r.value);
                catalog[r.id] = data;
            }
        }

        public static long GetReferenceValue(string itemId)
        {
            for (int i = 0; i < DefaultResources.Length; i++)
            {
                if (DefaultResources[i].id == itemId) return DefaultResources[i].value;
            }
            var data = ItemDatabase.Get(itemId);
            return data != null ? Math.Max(1, data.sellValueZen) : 0;
        }

        private static System.Collections.Generic.Dictionary<string, ItemData> GetCatalogReflective()
        {
            var field = typeof(ItemDatabase).GetField("catalog",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            return field?.GetValue(null) as System.Collections.Generic.Dictionary<string, ItemData>;
        }
    }
}
