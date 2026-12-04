using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Survival2D.Inventory
{
    /// <summary>
    /// Manages the 8x4 (expandable) item bag grid: adding, stacking, moving, swapping, removing,
    /// server-validation hooks, and JSON persistence.
    /// </summary>
    public class InventoryManager : MonoBehaviour
    {
        public static InventoryManager Instance { get; private set; }

        public const int Columns = 6;
        public const int TabCount = 3; // 0 = Itens, 1 = Consumiveis, 2 = Outros
        public int Rows { get; private set; } = 4;
        public int Capacity => Columns * Rows;
        public int ActiveTab { get; private set; } = 0;

        private readonly List<InventoryItem>[] tabSlots =
        {
            new List<InventoryItem>(),
            new List<InventoryItem>(),
            new List<InventoryItem>()
        };

        private List<InventoryItem> slots => tabSlots[ActiveTab];

        public event Action OnInventoryChanged;
        public event Action<int> OnItemAcquired;

        [Serializable]
        private class SavedSlotEntry
        {
            public int tab;
            public int index;
            public InventoryItem item;
        }

        [Serializable]
        private class SavedEquipEntry
        {
            public int slotType;
            public InventoryItem item;
        }

        [Serializable]
        private class InventorySaveData
        {
            public int bagRows = 4;
            public long zen = 12500;
            public int gems = 0;
            public int arkonCoins = 0;
            public List<SavedSlotEntry> bagItems = new List<SavedSlotEntry>();
            public List<SavedEquipEntry> equippedItems = new List<SavedEquipEntry>();
        }

        private string SaveFilePath => Path.Combine(Application.persistentDataPath, "arkon_inventory.json");

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            EnsureSlotListSize();
        }

        private void EnsureSlotListSize()
        {
            for (int t = 0; t < TabCount; t++)
            {
                while (tabSlots[t].Count < Capacity) tabSlots[t].Add(null);
                while (tabSlots[t].Count > Capacity) tabSlots[t].RemoveAt(tabSlots[t].Count - 1);
            }
        }

        public void SetActiveTab(int tab)
        {
            int clamped = Mathf.Clamp(tab, 0, TabCount - 1);
            if (ActiveTab == clamped) return;
            ActiveTab = clamped;
            OnInventoryChanged?.Invoke();
        }

        public InventoryItem GetSlot(int index)
        {
            if (index < 0 || index >= slots.Count) return null;
            return slots[index];
        }

        public int FindFirstFreeSlot()
        {
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i] == null || !slots[i].IsValid) return i;
            }
            return -1;
        }

        public bool HasFreeSpace() => FindFirstFreeSlot() >= 0;

        public bool TryAddItem(InventoryItem newItem, out int placedIndex)
        {
            placedIndex = -1;
            if (newItem == null || !newItem.IsValid) return false;

            int targetTab = (newItem.Data.category == ItemCategory.Consumivel || newItem.Data.category == ItemCategory.Pergaminho)
                ? 1
                : ActiveTab;
            List<InventoryItem> targetList = tabSlots[targetTab];
            EnsureTabSize(targetList);

            // Stack onto existing compatible slots first
            if (newItem.Data.maxStack > 1)
            {
                for (int i = 0; i < targetList.Count; i++)
                {
                    InventoryItem cur = targetList[i];
                    if (cur != null && cur.CanStackWith(newItem) && cur.quantity < cur.Data.maxStack)
                    {
                        int space = cur.Data.maxStack - cur.quantity;
                        int transfer = Mathf.Min(space, newItem.quantity);
                        cur.quantity += transfer;
                        newItem.quantity -= transfer;
                        placedIndex = i;
                        if (newItem.quantity <= 0)
                        {
                            OnInventoryChanged?.Invoke();
                            if (targetTab == ActiveTab) OnItemAcquired?.Invoke(i);
                            SaveAll();
                            return true;
                        }
                    }
                }
            }

            int free = -1;
            for (int i = 0; i < targetList.Count; i++)
            {
                if (targetList[i] == null || !targetList[i].IsValid) { free = i; break; }
            }
            if (free < 0) return false;

            targetList[free] = newItem;
            placedIndex = free;
            OnInventoryChanged?.Invoke();
            if (targetTab == ActiveTab) OnItemAcquired?.Invoke(free);
            SaveAll();
            return true;
        }

        private void EnsureTabSize(List<InventoryItem> list)
        {
            while (list.Count < Capacity) list.Add(null);
        }

        public int GetItemCount(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return 0;
            int total = 0;
            for (int t = 0; t < TabCount; t++)
            {
                var list = tabSlots[t];
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] != null && list[i].IsValid && list[i].itemId == itemId)
                        total += list[i].quantity;
                }
            }
            return total;
        }

        public bool TryConsumeItemById(string itemId, int amount = 1)
        {
            if (string.IsNullOrEmpty(itemId) || amount <= 0) return false;
            if (GetItemCount(itemId) < amount) return false;

            int remaining = amount;
            int[] tabOrder = { 1, 0, 2 };
            for (int ti = 0; ti < tabOrder.Length && remaining > 0; ti++)
            {
                var list = tabSlots[tabOrder[ti]];
                for (int i = 0; i < list.Count && remaining > 0; i++)
                {
                    var cur = list[i];
                    if (cur == null || !cur.IsValid || cur.itemId != itemId) continue;

                    int take = Mathf.Min(remaining, cur.quantity);
                    cur.quantity -= take;
                    remaining -= take;
                    if (cur.quantity <= 0) list[i] = null;
                }
            }

            OnInventoryChanged?.Invoke();
            SaveAll();
            return true;
        }

        public bool TryPlaceAt(int index, InventoryItem item)
        {
            if (index < 0 || index >= slots.Count) return false;
            if (slots[index] != null && slots[index].IsValid) return false;
            slots[index] = item;
            OnInventoryChanged?.Invoke();
            SaveAll();
            return true;
        }

        public InventoryItem RemoveAt(int index)
        {
            if (index < 0 || index >= slots.Count) return null;
            InventoryItem removed = slots[index];
            slots[index] = null;
            OnInventoryChanged?.Invoke();
            SaveAll();
            return removed;
        }

        public bool MoveOrSwap(int fromIndex, int toIndex)
        {
            if (!ValidateServerMove(fromIndex, toIndex)) return false;
            if (fromIndex == toIndex) return true;
            if (fromIndex < 0 || fromIndex >= slots.Count || toIndex < 0 || toIndex >= slots.Count) return false;

            InventoryItem src = slots[fromIndex];
            if (src == null || !src.IsValid) return false;

            InventoryItem dst = slots[toIndex];
            if (dst != null && dst.IsValid && dst.CanStackWith(src) && dst.quantity < dst.Data.maxStack)
            {
                int space = dst.Data.maxStack - dst.quantity;
                int moveAmt = Mathf.Min(space, src.quantity);
                dst.quantity += moveAmt;
                src.quantity -= moveAmt;
                if (src.quantity <= 0) slots[fromIndex] = null;
            }
            else
            {
                slots[toIndex] = src;
                slots[fromIndex] = dst;
            }

            OnInventoryChanged?.Invoke();
            SaveAll();
            return true;
        }

        public bool ExpandRows(int extraRows)
        {
            if (extraRows <= 0 || Rows + extraRows > 8) return false;
            Rows += extraRows;
            EnsureSlotListSize();
            OnInventoryChanged?.Invoke();
            SaveAll();
            return true;
        }

        /// <summary>
        /// Server-authority validation hook for future multiplayer synchronization.
        /// </summary>
        protected virtual bool ValidateServerMove(int fromIndex, int toIndex)
        {
            return fromIndex >= 0 && toIndex >= 0 && fromIndex < slots.Count && toIndex < slots.Count;
        }

        public void SaveAll()
        {
            var data = new InventorySaveData
            {
                bagRows = Rows,
                zen = CurrencyManager.Instance != null ? CurrencyManager.Instance.Zen : 12500,
                gems = CurrencyManager.Instance != null ? CurrencyManager.Instance.Gems : 0,
                arkonCoins = CurrencyManager.Instance != null ? CurrencyManager.Instance.ArkonCoins : 0
            };

            for (int t = 0; t < TabCount; t++)
            {
                for (int i = 0; i < tabSlots[t].Count; i++)
                {
                    if (tabSlots[t][i] != null && tabSlots[t][i].IsValid)
                    {
                        data.bagItems.Add(new SavedSlotEntry { tab = t, index = i, item = tabSlots[t][i] });
                    }
                }
            }

            if (EquipmentManager.Instance != null)
            {
                foreach (var kvp in EquipmentManager.Instance.EquippedItems)
                {
                    if (kvp.Value != null && kvp.Value.IsValid)
                    {
                        data.equippedItems.Add(new SavedEquipEntry
                        {
                            slotType = (int)kvp.Key,
                            item = kvp.Value
                        });
                    }
                }
            }

            try
            {
                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(SaveFilePath, json);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[InventoryManager] Failed to save inventory: {e.Message}");
            }
        }

        public bool LoadAll(EquipmentManager equipMgr, CurrencyManager currencyMgr)
        {
            if (!File.Exists(SaveFilePath)) return false;

            try
            {
                string json = File.ReadAllText(SaveFilePath);
                var data = JsonUtility.FromJson<InventorySaveData>(json);
                if (data == null) return false;

                Rows = Mathf.Clamp(data.bagRows, 4, 8);
                for (int t = 0; t < TabCount; t++) tabSlots[t].Clear();
                EnsureSlotListSize();

                for (int i = 0; i < data.bagItems.Count; i++)
                {
                    var entry = data.bagItems[i];
                    int tab = Mathf.Clamp(entry.tab, 0, TabCount - 1);
                    if (entry.index >= 0 && entry.index < tabSlots[tab].Count && entry.item != null && entry.item.IsValid)
                    {
                        tabSlots[tab][entry.index] = entry.item;
                    }
                }

                if (currencyMgr != null)
                {
                    currencyMgr.SetCurrencies(data.zen, data.gems, data.arkonCoins);
                }

                if (equipMgr != null)
                {
                    var filtered = new List<(EquipSlotType slot, InventoryItem item)>();
                    for (int i = 0; i < data.equippedItems.Count; i++)
                    {
                        var e = data.equippedItems[i];
                        if (e.item != null && e.item.IsValid)
                        {
                            filtered.Add(((EquipSlotType)e.slotType, e.item));
                        }
                    }
                    equipMgr.LoadFromSave(filtered);
                }

                OnInventoryChanged?.Invoke();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[InventoryManager] Failed to load inventory: {e.Message}");
                return false;
            }
        }
    }
}
