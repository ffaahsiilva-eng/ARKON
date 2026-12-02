using System;
using UnityEngine;

namespace Survival2D.Inventory
{
    /// <summary>
    /// Serializable runtime instance of an item stored in the inventory or an equipment slot.
    /// </summary>
    [Serializable]
    public class InventoryItem
    {
        public string instanceUid;
        public string itemId;
        public int quantity = 1;
        public int upgradeLevel = 0;

        [NonSerialized] private ItemData cachedData;

        public InventoryItem() { }

        public InventoryItem(string itemId, int quantity = 1, int upgradeLevel = 0)
        {
            this.instanceUid = Guid.NewGuid().ToString("N");
            this.itemId = itemId;
            this.quantity = Mathf.Max(1, quantity);
            this.upgradeLevel = Mathf.Max(0, upgradeLevel);
        }

        public ItemData Data
        {
            get
            {
                if (cachedData == null && !string.IsNullOrEmpty(itemId))
                {
                    cachedData = ItemDatabase.Get(itemId);
                }
                return cachedData;
            }
        }

        public bool IsValid => Data != null && quantity > 0;

        public string GetDisplayTitle()
        {
            if (Data == null) return itemId;
            return upgradeLevel > 0 ? $"{Data.displayName} +{upgradeLevel}" : Data.displayName;
        }

        public int GetAttack() => Data == null ? 0 : Data.attackBonus + upgradeLevel * 8;
        public int GetDefense() => Data == null ? 0 : Data.defenseBonus + upgradeLevel * 5;
        public int GetStrength() => Data == null ? 0 : Data.strengthBonus;
        public int GetAgility() => Data == null ? 0 : Data.agilityBonus;
        public int GetHpBonus() => Data == null ? 0 : Data.hpBonus;
        public int GetManaBonus() => Data == null ? 0 : Data.manaBonus;
        public float GetCritBonus() => Data == null ? 0f : Data.critChanceBonus;

        public bool CanStackWith(InventoryItem other)
        {
            if (other == null || Data == null || other.Data == null) return false;
            return Data.maxStack > 1 && itemId == other.itemId && upgradeLevel == other.upgradeLevel;
        }
    }
}
