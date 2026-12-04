using System.Collections.Generic;
using UnityEngine;

namespace Survival2D.Inventory
{
    public enum ItemRarity
    {
        Comum = 0,
        Incomum = 1,
        Raro = 2,
        Epico = 3,
        Lendario = 4
    }

    public enum ItemCategory
    {
        Equipamento,
        Arma,
        Armadura,
        Escudo,
        Consumivel,
        Material,
        Joia,
        Pergaminho,
        Especial
    }

    public enum EquipSlotType
    {
        None = -1,
        Mascote = 0,
        Elmo = 1,
        Asas = 2,
        Arma = 3,
        Colar = 4,
        Armadura = 5,
        Escudo = 6,
        Luvas = 7,
        AnelEsquerdo = 8,
        Calca = 9,
        AnelDireito = 10,
        Botas = 11
    }

    /// <summary>
    /// ScriptableObject definition for an ARKON item, including rarity, stats, slot compatibility, and stacking rules.
    /// </summary>
    [CreateAssetMenu(fileName = "NewArkonItem", menuName = "Arkon/Inventory/Item Data")]
    public class ItemData : ScriptableObject
    {
        public string itemId;
        public string displayName;
        [TextArea(2, 4)] public string description;
        public ItemRarity rarity = ItemRarity.Comum;
        public ItemCategory category = ItemCategory.Material;
        public EquipSlotType equipSlot = EquipSlotType.None;

        [Header("Requirements & Economy")]
        public int requiredLevel = 1;
        public int maxStack = 1;
        public bool isTradeable = true;
        public int sellValueZen = 100;

        [Header("Combat & Derived Stats")]
        public int attackBonus;
        public int defenseBonus;
        public int strengthBonus;
        public int agilityBonus;
        public int hpBonus;
        public int manaBonus;
        public float critChanceBonus;

        [Header("Visuals")]
        public string typeLabel = "Item";
        public string shortCode = "ITM";
        public bool usesLiveSword3DIcon;
        public bool usesLiveShield3DIcon;
        public bool usesLiveWings3DIcon;
        public bool usesLiveElixir3DIcon;
        public bool usesLiveHealthPotion3DIcon;

        public bool IsEquippable => equipSlot != EquipSlotType.None;

        public static Color GetRarityColor(ItemRarity r)
        {
            switch (r)
            {
                case ItemRarity.Incomum: return new Color(0.20f, 0.84f, 0.42f, 1f);
                case ItemRarity.Raro: return new Color(0.24f, 0.56f, 0.98f, 1f);
                case ItemRarity.Epico: return new Color(0.68f, 0.34f, 0.96f, 1f);
                case ItemRarity.Lendario: return new Color(0.98f, 0.74f, 0.18f, 1f);
                default: return new Color(0.64f, 0.68f, 0.74f, 1f);
            }
        }

        public static string GetRarityName(ItemRarity r)
        {
            switch (r)
            {
                case ItemRarity.Incomum: return "Incomum";
                case ItemRarity.Raro: return "Raro";
                case ItemRarity.Epico: return "Épico";
                case ItemRarity.Lendario: return "Lendário";
                default: return "Comum";
            }
        }

        public static string GetRarityHex(ItemRarity r)
        {
            return "#" + ColorUtility.ToHtmlStringRGB(GetRarityColor(r));
        }

        public static ItemData CreateRuntime(
            string id,
            string name,
            string desc,
            ItemRarity rarity,
            ItemCategory category,
            EquipSlotType slot,
            string typeLabel,
            string shortCode,
            int reqLevel = 1,
            int maxStack = 1,
            bool tradeable = true,
            int atk = 0,
            int def = 0,
            int str = 0,
            int agi = 0,
            int hp = 0,
            int mana = 0,
            float crit = 0f,
            bool liveSwordIcon = false)
        {
            var data = CreateInstance<ItemData>();
            data.name = id;
            data.itemId = id;
            data.displayName = name;
            data.description = desc;
            data.rarity = rarity;
            data.category = category;
            data.equipSlot = slot;
            data.typeLabel = typeLabel;
            data.shortCode = shortCode;
            data.requiredLevel = reqLevel;
            data.maxStack = Mathf.Max(1, maxStack);
            data.isTradeable = tradeable;
            data.attackBonus = atk;
            data.defenseBonus = def;
            data.strengthBonus = str;
            data.agilityBonus = agi;
            data.hpBonus = hp;
            data.manaBonus = mana;
            data.critChanceBonus = crit;
            data.usesLiveSword3DIcon = liveSwordIcon;
            return data;
        }
    }

    /// <summary>
    /// Runtime catalog resolving ItemData by itemId (loads ScriptableObjects from Resources/Items if present,
    /// and registers the player's real starting sword from the game).
    /// </summary>
    public static class ItemDatabase
    {
        private static Dictionary<string, ItemData> catalog;

        public const string MainSwordId = "arkon_frost_sword";
        public const string MainShieldId = "arkon_aegis_shield";
        public const string MainWingsId = "arkon_initial_wings";

        public static void EnsureInitialized()
        {
            if (catalog != null) return;
            catalog = new Dictionary<string, ItemData>();

            ItemData[] loaded = Resources.LoadAll<ItemData>("Items");
            for (int i = 0; i < loaded.Length; i++)
            {
                if (loaded[i] != null && !string.IsNullOrEmpty(loaded[i].itemId))
                {
                    catalog[loaded[i].itemId] = loaded[i];
                }
            }

            if (!catalog.ContainsKey(MainSwordId))
            {
                catalog[MainSwordId] = ItemData.CreateRuntime(
                    id: MainSwordId,
                    name: "Espada Gélida de Arkon",
                    desc: "Uma espada ancestral forjada nas terras congeladas de Arkon.",
                    rarity: ItemRarity.Lendario,
                    category: ItemCategory.Arma,
                    slot: EquipSlotType.Arma,
                    typeLabel: "Espada de duas mãos",
                    shortCode: "ESP",
                    reqLevel: 350,
                    maxStack: 1,
                    tradeable: false,
                    atk: 250,
                    def: 0,
                    str: 35,
                    agi: 20,
                    hp: 0,
                    mana: 0,
                    crit: 15f,
                    liveSwordIcon: true
                );
            }

            if (!catalog.ContainsKey(MainShieldId))
            {
                var shieldData = ItemData.CreateRuntime(
                    id: MainShieldId,
                    name: "Escudo Égide de Arkon",
                    desc: "Um escudo lendário forjado para suportar golpes brutais de monstros.",
                    rarity: ItemRarity.Lendario,
                    category: ItemCategory.Escudo,
                    slot: EquipSlotType.Escudo,
                    typeLabel: "Escudo Pesado",
                    shortCode: "ESC",
                    reqLevel: 350,
                    maxStack: 1,
                    tradeable: false,
                    atk: 0,
                    def: 120,
                    str: 10,
                    agi: 0,
                    hp: 180,
                    mana: 0,
                    crit: 0f,
                    liveSwordIcon: false
                );
                shieldData.usesLiveShield3DIcon = true;
                catalog[MainShieldId] = shieldData;
            }

            if (!catalog.ContainsKey(MainWingsId))
            {
                var wingsData = ItemData.CreateRuntime(
                    id: MainWingsId,
                    name: "Asas Iniciais de Arkon",
                    desc: "Asas celestiais que concedem agilidade e proteção ao herói.",
                    rarity: ItemRarity.Epico,
                    category: ItemCategory.Equipamento,
                    slot: EquipSlotType.Asas,
                    typeLabel: "Asas",
                    shortCode: "ASA",
                    reqLevel: 1,
                    maxStack: 1,
                    tradeable: false,
                    atk: 15,
                    def: 25,
                    str: 5,
                    agi: 18,
                    hp: 80,
                    mana: 40,
                    crit: 4f,
                    liveSwordIcon: false
                );
                wingsData.usesLiveWings3DIcon = true;
                catalog[MainWingsId] = wingsData;
            }

            if (!catalog.ContainsKey("potion_health_small"))
            {
                var hpPot = ItemData.CreateRuntime(
                    id: "potion_health_small",
                    name: "Poção de Vida",
                    desc: "Pote alquímico vermelho que restaura 35 pontos de vida (sangue).",
                    rarity: ItemRarity.Comum,
                    category: ItemCategory.Consumivel,
                    slot: EquipSlotType.None,
                    typeLabel: "Consumível",
                    shortCode: "VID",
                    reqLevel: 1,
                    maxStack: 99,
                    tradeable: true,
                    atk: 0, def: 0, str: 0, agi: 0, hp: 35, mana: 0, crit: 0f
                );
                hpPot.usesLiveHealthPotion3DIcon = true;
                catalog["potion_health_small"] = hpPot;
            }

            if (!catalog.ContainsKey("elixir_strength"))
            {
                var elixirData = ItemData.CreateRuntime(
                    id: "elixir_strength",
                    name: "Elixir de Poder",
                    desc: "Pote alquímico azul que aumenta seu Poder (+8 ATQ e +5 FOR).",
                    rarity: ItemRarity.Raro,
                    category: ItemCategory.Consumivel,
                    slot: EquipSlotType.None,
                    typeLabel: "Consumível",
                    shortCode: "POD",
                    reqLevel: 1,
                    maxStack: 99,
                    tradeable: true,
                    atk: 8, def: 0, str: 5, agi: 0, hp: 0, mana: 0, crit: 0f
                );
                elixirData.usesLiveElixir3DIcon = true;
                catalog["elixir_strength"] = elixirData;
            }
        }

        public static ItemData Get(string itemId)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(itemId)) return null;
            catalog.TryGetValue(itemId, out var data);
            return data;
        }
    }
}
